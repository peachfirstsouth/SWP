using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Hubs;

namespace Pbs.Api.Features.Bookings;

public sealed class BookingService(
    AppDbContext db,
    PolicyService policies,
    IMemoryCache cache,
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    IHostEnvironment env,
    CurrentUser currentUser,
    IReceptionNotifier? notifier = null)
{
    private static readonly string[] HardLockStatuses = ["CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];
    private static readonly string[] OpenStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-001
    public async Task<SlotQueryResponse> GetSlotsAsync(SlotQueryRequest req, CancellationToken ct)
    {
        var now = DateTime.Now;
        var isCustomer = currentUser.IsAuthenticated && currentUser.Role == "CUSTOMER";
        var branch = await RequireActiveBranchAsync(req.BranchId, ct);
        await ValidateDateRangeAsync(req.Date, now, ct);

        var (seatInputs, _) = await ResolveAndValidateSeatsAsync(req.Seats, req.BranchId, isCustomer, ct);
        var closure = await FindClosureAsync(req.BranchId, req.Date, ct);
        if (closure is not null)
        {
            return new SlotQueryResponse(
                req.BranchId, req.Date, seatInputs.Max(s => s.DurationMinutes),
                true, closure.Reason, []);
        }

        var ctx = await LoadDayContextAsync(branch, req.Date, now, null, ct);
        var slots = SlotCalculator.ComputeSlots(ctx, seatInputs);
        return new SlotQueryResponse(
            req.BranchId, req.Date, seatInputs.Max(s => s.DurationMinutes),
            false, null, slots);
    }

    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-006
    public async Task<(CreateBookingResponse Response, string? GuestAccessToken)> CreateBookingAsync(
        CreateBookingRequest req,
        string? guestCookieToken,
        string clientIp,
        string? deviceFingerprint,
        CancellationToken ct)
    {
        var isAuthenticated = currentUser.IsAuthenticated;
        if (isAuthenticated && currentUser.Role is not ("CUSTOMER" or "STAFF"))
            throw new BusinessException("FORBIDDEN", "Tài khoản nội bộ không được đặt lịch qua luồng khách hàng.", 403);

        // STAFF đặt hộ khách gọi tổng đài: đi luồng Guest (nhập tên + SĐT) nhưng nguồn PHONE, vào thẳng CONFIRMED.
        var isStaffPhone = isAuthenticated && currentUser.Role == "STAFF";
        var isCustomer = isAuthenticated && !isStaffPhone;

        if (isStaffPhone)
            currentUser.EnsureBranchAccess(req.BranchId);

        // Guest pre-transaction anti-spam gate (strictly outside DB Transaction)
        if (!isCustomer && !isStaffPhone)
        {
            if (!string.IsNullOrWhiteSpace(req.Honeypot))
                throw new BusinessException("CAPTCHA_INVALID", "Yêu cầu không hợp lệ.");

            CheckGuestRateLimit(clientIp, deviceFingerprint);
            await VerifyTurnstileAsync(req.TurnstileToken, clientIp, ct);
        }

        var now = DateTime.Now;
        var startAt = req.StartAt;
        var date = DateOnly.FromDateTime(startAt);

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var branch = await RequireActiveBranchAsync(req.BranchId, ct);
        await ValidateDateRangeAsync(date, now, ct);

        var closure = await FindClosureAsync(branch.BranchId, date, ct);
        if (closure is not null)
            throw new BusinessException("BRANCH_CLOSED", $"Chi nhánh nghỉ ngày {date:dd/MM/yyyy}: {closure.Reason}.");

        var (seatInputs, serviceMap) = await ResolveAndValidateSeatsAsync(req.Seats, branch.BranchId, isCustomer, ct);

        // Resolve Customer & enforce only the technical time-overlap guardrail (no account blocks or open-booking caps)
        Customer customer;
        if (!isCustomer)
        {
            var fullName = req.FullName?.Trim() ?? "";
            var phone = NormalizePhone(req.MobilePhone);
            if (string.IsNullOrWhiteSpace(fullName) || phone.Length < 9 || phone.Length > 15)
                throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập đầy đủ họ tên và số điện thoại hợp lệ.");

            // Link to existing registered customer by phone if present so violation history stays unified
            var linkedUserId = await db.Users.AsNoTracking()
                .Where(u => u.MobilePhone == phone)
                .Select(u => (int?)u.UserId)
                .FirstOrDefaultAsync(ct);

            customer = await db.Customers.FirstOrDefaultAsync(
                c => (c.UserId == null && c.GuestMobilePhone == phone)
                    || (linkedUserId != null && c.UserId == linkedUserId), ct)
                ?? await CreateGuestCustomerAsync(fullName, phone, now, ct);

            if (customer.UserId is null && !string.IsNullOrWhiteSpace(fullName))
                customer.GuestFullName = fullName;
        }
        else
        {
            customer = await db.Customers.FirstOrDefaultAsync(c => c.UserId == currentUser.UserId, ct)
                ?? await CreateRegisteredCustomerAsync(currentUser.UserId, now, ct);
        }

        // Admin đã bấm Khóa (ADM-18 SET_BLOCK): chặn khách tự đặt online, kể cả đăng xuất đặt kiểu Guest bằng cùng SĐT
        // (Guest được gắn vào đúng hồ sơ theo SĐT ở trên). Hệ thống không tự khóa; Staff đặt hộ & Walk-in vẫn được (spec §3.6).
        if (!isStaffPhone && customer.BlockedUntilAt.HasValue && customer.BlockedUntilAt.Value > now)
            throw new BusinessException("CUSTOMER_BLOCKED",
                $"Số điện thoại này đang bị tạm khóa đặt lịch online đến {customer.BlockedUntilAt.Value:HH:mm dd/MM/yyyy}. Vui lòng gọi chi nhánh để được hỗ trợ.", 403);

        // Technical guardrail: prevent accidental double-booking on the exact same overlapping time slot
        var maxEnd = startAt.AddMinutes(seatInputs.Max(s => s.DurationMinutes));
        var hasOverlap = await db.Bookings.AnyAsync(
            b => b.CustomerId == customer.CustomerId
                && OpenStatuses.Contains(b.Status)
                && b.StartAt < maxEnd
                && b.EndAt > startAt, ct);
        if (hasOverlap)
            throw new BusinessException("BOOKING_TIME_OVERLAP", "Bạn đã có lịch hẹn khác trùng khung giờ này.", 409);

        // Verify slot availability (kiểm tra lại ngay trong Tx tạo lịch)
        var ctx = await LoadDayContextAsync(branch, date, now, null, ct);
        var slotErr = SlotCalculator.ValidateStartAt(ctx, seatInputs, startAt);
        if (slotErr is not null)
            throw new BusinessException("SLOT_UNAVAILABLE", "Khung giờ này vừa kín chỗ, vui lòng chọn khung giờ khác.", 409);

        // Chemical Safety & Allergy Profile (§3.9)
        if (req.AllergyTags is not null)
        {
            var tags = req.AllergyTags.Trim();
            if (tags.Length > 200)
                throw new BusinessException("VALIDATION_ERROR", "Thẻ dị ứng không được vượt quá 200 ký tự.");
            customer.AllergyTags = string.IsNullOrEmpty(tags) ? null : tags;
            customer.UpdatedAt = now;
        }
        if (req.AllergyNote is not null)
        {
            var note = req.AllergyNote.Trim();
            if (note.Length > 300)
                throw new BusinessException("VALIDATION_ERROR", "Ghi chú dị ứng không được vượt quá 300 ký tự.");
            customer.AllergyNote = string.IsNullOrEmpty(note) ? null : note;
            customer.UpdatedAt = now;
        }

        var hasChemicalService = seatInputs.SelectMany(s => s.ServiceIds).Any(id => serviceMap[id].HasChemical);
        var hasAllergy = !string.IsNullOrWhiteSpace(customer.AllergyTags) || !string.IsNullOrWhiteSpace(customer.AllergyNote);
        if (hasChemicalService && hasAllergy && !req.ChemicalAlertAck)
            throw new BusinessException("CHEMICAL_ALERT_ACK_REQUIRED", "Vui lòng xác nhận cảnh báo an toàn hóa chất trước khi đặt lịch.");

        // Validate Lounge Pre-order BEFORE writing any Booking rows (ZERO stock deduction)
        ValidatedPreOrder? validatedPreOrder = null;
        if (req.Refreshments is { Count: > 0 })
        {
            validatedPreOrder = await ValidateLoungePreOrderAsync(
                branch.BranchId, seatInputs.Count, req.Refreshments, req.ConfirmAge18, ct);
        }

        // Determine initial status (Soft Lock vs Hard Lock)
        var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
        var activeViolations = await db.Violations.CountAsync(
            v => v.CustomerId == customer.CustomerId && !v.IsExcused && v.CreatedAt >= now.AddDays(-windowDays), ct);
        var requireConfirm = await policies.GetBoolAsync("REQUIRE_CONFIRM_FOR_CUSTOMERS", false, ct);
        var isRegular = isCustomer && customer.CompletedBookingCount >= 1 && activeViolations == 0;
        var initialStatus = isStaffPhone || (isRegular && !requireConfirm) ? "CONFIRMED" : "PENDING_CONFIRMATION";

        var commissionPct = await policies.GetIntAsync("BARBER_COMMISSION_PERCENT", 10, ct);
        var groupCode = seatInputs.Count >= 2 ? GenerateCode("GRP") : null;
        var newGuestToken = !isCustomer && !isStaffPhone ? Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) : null;
        var customerNote = string.IsNullOrWhiteSpace(req.CustomerNote) ? null : req.CustomerNote.Trim();
        if (customerNote is not null && customerNote.Length > 300)
            throw new BusinessException("VALIDATION_ERROR", "Ghi chú khách hàng không được vượt quá 300 ký tự.");

        var createdBookings = new List<Booking>(seatInputs.Count);
        foreach (var seat in seatInputs)
        {
            var subtotal = seat.ServiceIds.Sum(id => serviceMap[id].Price);
            var booking = new Booking
            {
                BookingCode = GenerateCode("BK"),
                GroupCode = groupCode,
                BranchId = branch.BranchId,
                CustomerId = customer.CustomerId,
                BarberId = seat.BarberId,
                BookingSource = isStaffPhone ? "PHONE" : isCustomer ? "ONLINE_CUSTOMER" : "ONLINE_GUEST",
                Status = initialStatus,
                StartAt = startAt,
                EndAt = startAt.AddMinutes(seat.DurationMinutes),
                TotalDurationMinutes = seat.DurationMinutes,
                Subtotal = subtotal,
                DiscountAmount = 0,
                FinalAmount = subtotal,
                CommissionPercentSnapshot = commissionPct,
                CommissionAmount = 0,
                GuestAccessToken = newGuestToken,
                CustomerNote = customerNote,
                ChemicalAlertAck = hasChemicalService && hasAllergy && req.ChemicalAlertAck,
                ConfirmedAt = initialStatus == "CONFIRMED" ? now : null,
                CreatedByUserId = isCustomer || isStaffPhone ? currentUser.UserId : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Bookings.Add(booking);
            createdBookings.Add(booking);
        }

        await db.SaveChangesAsync(ct);

        for (var i = 0; i < createdBookings.Count; i++)
        {
            var b = createdBookings[i];
            foreach (var svcId in seatInputs[i].ServiceIds)
            {
                var svc = serviceMap[svcId];
                db.BookingServices.Add(new BookingServiceItem
                {
                    BookingId = b.BookingId,
                    ServiceId = svc.ServiceId,
                    ServiceNameSnapshot = svc.Name,
                    DurationMinutesSnapshot = svc.DurationMinutes,
                    UnitPrice = svc.Price
                });
            }
        }

        // Lounge Pre-order (§3.8) — attach to primary booking, ZERO stock deduction
        if (validatedPreOrder is not null)
        {
            await PersistLoungePreOrderAsync(
                createdBookings[0], customer.CustomerId, validatedPreOrder, req.ConfirmAge18, now, ct);
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        // Consume hold token & record guest rate-limit usage after commit
        if (!isCustomer && !isStaffPhone) RecordGuestRateLimit(clientIp, deviceFingerprint);

        // Post-commit SignalR notification (HUB-01)
        if (notifier is not null)
        {
            var first = createdBookings[0];
            if (initialStatus == "PENDING_CONFIRMATION")
            {
                await notifier.NotifyPendingBookingCreatedAsync(branch.BranchId, new
                {
                    branchId = branch.BranchId,
                    bookingId = first.BookingId,
                    bookingCode = first.BookingCode,
                    groupCode,
                    count = createdBookings.Count
                }, ct);
            }
            await notifier.NotifyBoardChangedAsync(branch.BranchId, new { branchId = branch.BranchId, reason = "BOOKING_CREATED" }, ct);
        }

        var dtos = await BuildCustomerBookingDtosAsync(
            createdBookings.Select(b => b.BookingId).ToList(), isCustomer, now, ct);

        return (new CreateBookingResponse(groupCode, dtos, dtos.FirstOrDefault()?.PreOrder), newGuestToken);
    }

    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-008
    public async Task<(List<CustomerBookingDto> Items, int Total)> GetMyBookingsAsync(
        string? guestCookieToken,
        int? bookingId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var now = DateTime.Now;

        if (currentUser.IsAuthenticated)
        {
            if (currentUser.Role != "CUSTOMER")
                throw new BusinessException("FORBIDDEN", "Chỉ khách hàng mới xem được lịch hẹn cá nhân tại đây.", 403);

            var customerId = await db.Customers.AsNoTracking()
                .Where(c => c.UserId == currentUser.UserId)
                .Select(c => (int?)c.CustomerId)
                .FirstOrDefaultAsync(ct);

            if (!customerId.HasValue)
                return ([], 0);

            var q = db.Bookings.AsNoTracking().Where(b => b.CustomerId == customerId.Value);
            if (bookingId.HasValue)
            {
                var exists = await q.AnyAsync(b => b.BookingId == bookingId.Value, ct);
                if (!exists)
                    throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);
                var single = await BuildCustomerBookingDtosAsync([bookingId.Value], true, now, ct);
                return (single, 1);
            }

            var total = await q.CountAsync(ct);
            var ids = await q.OrderByDescending(b => b.StartAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(b => b.BookingId)
                .ToListAsync(ct);
            var items = await BuildCustomerBookingDtosAsync(ids, true, now, ct);
            return (items, total);
        }

        if (string.IsNullOrWhiteSpace(guestCookieToken))
            return ([], 0);

        var guestIds = await db.Bookings.AsNoTracking()
            .Where(b => b.GuestAccessToken == guestCookieToken)
            .OrderByDescending(b => b.StartAt)
            .Select(b => b.BookingId)
            .ToListAsync(ct);

        if (guestIds.Count == 0)
            return ([], 0);

        var guestItems = await BuildCustomerBookingDtosAsync(guestIds, false, now, ct);
        return (guestItems, guestItems.Count);
    }

    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-009
    public async Task<(List<CustomerBookingDto> Bookings, string GuestAccessToken)> LookupGuestBookingAsync(
        GuestLookupRequest req,
        string clientIp,
        CancellationToken ct)
    {
        var phone = NormalizePhone(req.MobilePhone);
        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        if (phone.Length < 9 || string.IsNullOrWhiteSpace(code))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập số điện thoại và mã lịch hẹn.");

        await VerifyTurnstileAsync(req.TurnstileToken, clientIp, ct);

        var matchingCustomerIds = await (
            from c in db.Customers.AsNoTracking()
            join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
            from u in uj.DefaultIfEmpty()
            where c.GuestMobilePhone == phone || (u != null && u.MobilePhone == phone)
            select c.CustomerId
        ).ToListAsync(ct);

        if (matchingCustomerIds.Count == 0)
            throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn khớp với SĐT và mã này.", 404);

        var matched = await db.Bookings
            .Where(b => matchingCustomerIds.Contains(b.CustomerId)
                && (b.BookingCode == code || b.GroupCode == code))
            .OrderBy(b => b.BookingId)
            .ToListAsync(ct);

        if (matched.Count == 0)
            throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn khớp với SĐT và mã này.", 404);

        var token = matched.Select(b => b.GuestAccessToken).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))
            ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

        var dirty = false;
        foreach (var b in matched)
        {
            if (b.GuestAccessToken != token)
            {
                b.GuestAccessToken = token;
                dirty = true;
            }
        }
        if (dirty) await db.SaveChangesAsync(ct);

        var dtos = await BuildCustomerBookingDtosAsync(
            matched.Select(b => b.BookingId).ToList(), false, DateTime.Now, ct);
        return (dtos, token);
    }

    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-011
    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-012
    public async Task<CustomerBookingDto> PatchMyBookingAsync(
        int bookingId,
        PatchMyBookingRequest req,
        string? guestCookieToken,
        CancellationToken ct)
    {
        var action = req.Action?.Trim().ToUpperInvariant();
        if (action is not ("CANCEL" or "RESCHEDULE"))
            throw new BusinessException("VALIDATION_ERROR", "Hành động phải là CANCEL hoặc RESCHEDULE.");

        var isCustomer = currentUser.IsAuthenticated;
        if (isCustomer && currentUser.Role != "CUSTOMER")
            throw new BusinessException("FORBIDDEN", "Tài khoản nội bộ không được thao tác qua luồng tự phục vụ.", 403);

        if (action == "RESCHEDULE" && !isCustomer)
            throw new BusinessException("FORBIDDEN", "Khách vãng lai không thể tự dời lịch; vui lòng hủy và đặt lại hoặc đăng nhập.", 403);

        if (!isCustomer && string.IsNullOrWhiteSpace(guestCookieToken))
            throw new BusinessException("GUEST_COOKIE_REQUIRED", "Không tìm thấy phiên khách hàng; vui lòng tra cứu lại lịch hẹn.", 401);

        var now = DateTime.Now;
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingId == bookingId, ct)
            ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);

        var customer = await db.Customers.FirstAsync(c => c.CustomerId == booking.CustomerId, ct);
        if (isCustomer)
        {
            if (customer.UserId != currentUser.UserId)
                throw new BusinessException("FORBIDDEN", "Bạn không có quyền thao tác lịch hẹn này.", 403);
        }
        else if (!string.Equals(booking.GuestAccessToken, guestCookieToken, StringComparison.Ordinal))
        {
            throw new BusinessException("FORBIDDEN", "Phiên tra cứu không khớp với lịch hẹn này.", 403);
        }

        if (action == "CANCEL")
            await ExecuteCancelAsync(booking, customer, req.CancelReasonId, now, ct);
        else
            await ExecuteRescheduleAsync(booking, req, now, ct);

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        if (notifier is not null)
            await notifier.NotifyBoardChangedAsync(booking.BranchId, new { branchId = booking.BranchId, bookingId = booking.BookingId, reason = action }, ct);

        var list = await BuildCustomerBookingDtosAsync([booking.BookingId], isCustomer, now, ct);
        return list[0];
    }

    private async Task ExecuteCancelAsync(
        Booking booking,
        Customer customer,
        int? cancelReasonId,
        DateTime now,
        CancellationToken ct)
    {
        if (booking.Status is not ("PENDING_CONFIRMATION" or "CONFIRMED"))
            throw new BusinessException("BOOKING_CANNOT_BE_CANCELLED", "Chỉ có thể hủy lịch ở trạng thái Chờ xác nhận hoặc Đã xác nhận.", 409);

        // Lý do hủy phía khách chỉ để thống kê; vi phạm vẫn tính theo thời gian (FREE_CANCEL_MINUTES) để khách không tự miễn phạt
        if (cancelReasonId.HasValue)
        {
            var reasonOk = await db.CancelReasons.AsNoTracking().AnyAsync(r =>
                r.CancelReasonId == cancelReasonId.Value && r.IsActive
                && (r.ApplicableTo == "CUSTOMER" || r.ApplicableTo == "BOTH"), ct);
            if (!reasonOk)
                throw new BusinessException("VALIDATION_ERROR", "Lý do hủy không hợp lệ.");
        }

        var wasConfirmed = booking.Status == "CONFIRMED";
        booking.Status = "CANCELLED";
        booking.CancelledAt = now;
        booking.CancelReasonId = cancelReasonId;
        booking.UpdatedAt = now;

        // Auto-cancel attached Lounge pre-order WITHOUT touching BranchInventories
        var preOrders = await db.Orders
            .Where(o => o.BookingId == booking.BookingId && (o.Status == "PREORDER_PENDING" || o.Status == "LOUNGE_SERVED"))
            .ToListAsync(ct);
        foreach (var po in preOrders)
            po.Status = "CANCELLED";

        if (wasConfirmed)
        {
            var freeCancelMins = await policies.GetIntAsync("FREE_CANCEL_MINUTES", 120, ct);
            if ((booking.StartAt - now).TotalMinutes < freeCancelMins)
            {
                // Flag-only policy: record LateCancel violation for staff visibility, never auto-block
                db.Violations.Add(new Violation
                {
                    CustomerId = customer.CustomerId,
                    BookingId = booking.BookingId,
                    ViolationType = ViolationTypes.LateCancel,
                    IsExcused = false,
                    CreatedAt = now
                });
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private async Task ExecuteRescheduleAsync(
        Booking booking,
        PatchMyBookingRequest req,
        DateTime now,
        CancellationToken ct)
    {
        if (booking.Status is not ("PENDING_CONFIRMATION" or "CONFIRMED"))
            throw new BusinessException("BOOKING_CANNOT_BE_CANCELLED", "Chỉ có thể dời lịch ở trạng thái Chờ xác nhận hoặc Đã xác nhận.", 409);

        var freeCancelMins = await policies.GetIntAsync("FREE_CANCEL_MINUTES", 120, ct);
        if ((booking.StartAt - now).TotalMinutes < freeCancelMins)
            throw new BusinessException("RESCHEDULE_TOO_LATE", $"Chỉ được tự dời lịch trước giờ hẹn ít nhất {freeCancelMins} phút.");

        var maxReschedules = await policies.GetIntAsync("MAX_RESCHEDULES_PER_BOOKING", 2, ct);
        if (booking.RescheduleCount >= maxReschedules)
            throw new BusinessException("RESCHEDULE_LIMIT_EXCEEDED", $"Lịch hẹn đã đạt giới hạn dời lịch ({maxReschedules} lần).", 409);

        if (!req.StartAt.HasValue)
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng chọn thời gian mới.");

        var newStart = req.StartAt.Value;
        var newEnd = newStart.AddMinutes(booking.TotalDurationMinutes);
        var date = DateOnly.FromDateTime(newStart);

        var branch = await RequireActiveBranchAsync(booking.BranchId, ct);
        await ValidateDateRangeAsync(date, now, ct);

        var closure = await FindClosureAsync(branch.BranchId, date, ct);
        if (closure is not null)
            throw new BusinessException("BRANCH_CLOSED", $"Chi nhánh nghỉ ngày {date:dd/MM/yyyy}: {closure.Reason}.");

        var hasOverlap = await db.Bookings.AnyAsync(
            b => b.CustomerId == booking.CustomerId
                && b.BookingId != booking.BookingId
                && OpenStatuses.Contains(b.Status)
                && b.StartAt < newEnd
                && b.EndAt > newStart, ct);
        if (hasOverlap)
            throw new BusinessException("BOOKING_TIME_OVERLAP", "Khung giờ mới bị trùng với một lịch hẹn khác của bạn.", 409);

        var svcIds = await db.BookingServices.AsNoTracking()
            .Where(bs => bs.BookingId == booking.BookingId)
            .Select(bs => bs.ServiceId)
            .ToListAsync(ct);

        var targetBarberId = req.BarberId ?? booking.BarberId;
        var seatInputs = new List<SeatCalcInput> { new(booking.TotalDurationMinutes, svcIds, targetBarberId) };
        var ctx = await LoadDayContextAsync(branch, date, now, booking.BookingId, ct);
        var slotErr = SlotCalculator.ValidateStartAt(ctx, seatInputs, newStart);
        if (slotErr is not null)
            throw new BusinessException("SLOT_UNAVAILABLE", "Khung giờ mới không khả dụng, vui lòng chọn khung giờ khác.", 409);

        booking.StartAt = newStart;
        booking.EndAt = newEnd;
        booking.BarberId = targetBarberId;
        booking.RescheduleCount += 1;
        booking.RescheduledByUserId = currentUser.UserId;
        booking.RescheduledAt = now;
        booking.UpdatedAt = now;
    }

    private sealed record ValidatedPreOrderItem(Product Product, int Quantity, string? PrepNote);
    private sealed record ValidatedPreOrder(decimal Subtotal, List<ValidatedPreOrderItem> Items);

    private async Task<ValidatedPreOrder> ValidateLoungePreOrderAsync(
        int branchId,
        int seatCount,
        List<RefreshmentItemRequest> items,
        bool confirmAge18,
        CancellationToken ct)
    {
        if (items.Any(i => i.Quantity <= 0))
            throw new BusinessException("VALIDATION_ERROR", "Số lượng món Lounge phải lớn hơn 0.");

        var merged = items
            .GroupBy(i => i.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                PrepNote = g.Select(x => x.PrepNote?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
            })
            .ToList();

        if (merged.Any(m => m.PrepNote is not null && m.PrepNote.Length > 200))
            throw new BusinessException("VALIDATION_ERROR", "Ghi chú pha chế không được vượt quá 200 ký tự.");

        var maxItems = await policies.GetIntAsync("MAX_LOUNGE_ITEMS_PER_BOOKING", 5, ct);
        var maxCocktailsPerGuest = await policies.GetIntAsync("MAX_COCKTAILS_PER_GUEST", 2, ct);

        if (merged.Sum(m => m.Quantity) > maxItems)
            throw new BusinessException("LOUNGE_LIMIT_EXCEEDED", $"Mỗi lịch hẹn chỉ được đặt trước tối đa {maxItems} món Lounge.");

        var prodIds = merged.Select(m => m.ProductId).ToList();
        var products = await db.Products.AsNoTracking()
            .Where(p => prodIds.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId, ct);

        var inventories = await db.BranchInventories.AsNoTracking()
            .Where(bi => bi.BranchId == branchId && prodIds.Contains(bi.ProductId))
            .ToDictionaryAsync(bi => bi.ProductId, bi => bi.StockQuantity, ct);

        var cocktailQty = 0;
        decimal subtotal = 0;
        var validatedItems = new List<ValidatedPreOrderItem>(merged.Count);
        foreach (var item in merged)
        {
            if (!products.TryGetValue(item.ProductId, out var prod) || !prod.IsActive || !prod.IsPreorderable)
                throw new BusinessException("PRODUCT_NOT_PREORDERABLE", "Sản phẩm không hỗ trợ đặt trước tại quầy Lounge.");

            var stock = inventories.GetValueOrDefault(item.ProductId, 0);
            if (stock < item.Quantity)
                throw new BusinessException("INSUFFICIENT_STOCK", $"Món \"{prod.Name}\" hiện không đủ tồn kho tại chi nhánh.", 409);

            if (prod.RequiresAge18) cocktailQty += item.Quantity;
            subtotal += prod.UnitPrice * item.Quantity;
            validatedItems.Add(new ValidatedPreOrderItem(prod, item.Quantity, item.PrepNote));
        }

        if (cocktailQty > seatCount * maxCocktailsPerGuest)
            throw new BusinessException("LOUNGE_LIMIT_EXCEEDED", $"Tối đa {maxCocktailsPerGuest} ly đồ uống có cồn cho mỗi khách.");

        if (cocktailQty > 0 && !confirmAge18)
            throw new BusinessException("AGE_18_CONFIRMATION_REQUIRED", "Vui lòng xác nhận đủ 18 tuổi khi đặt trước đồ uống có cồn.");

        return new ValidatedPreOrder(subtotal, validatedItems);
    }

    private async Task PersistLoungePreOrderAsync(
        Booking primaryBooking,
        int customerId,
        ValidatedPreOrder validated,
        bool confirmAge18,
        DateTime now,
        CancellationToken ct)
    {
        var order = new Order
        {
            OrderCode = GenerateCode("ORD"),
            BranchId = primaryBooking.BranchId,
            BookingId = primaryBooking.BookingId,
            StaffUserId = null,
            CustomerId = customerId,
            Status = "PREORDER_PENDING",
            Age18Confirmed = confirmAge18,
            Subtotal = validated.Subtotal,
            DiscountAmount = 0,
            FinalAmount = validated.Subtotal,
            CreatedAt = now
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        foreach (var item in validated.Items)
        {
            db.OrderItems.Add(new OrderItem
            {
                OrderId = order.OrderId,
                ProductId = item.Product.ProductId,
                ProductNameSnapshot = item.Product.Name,
                Quantity = item.Quantity,
                UnitPrice = item.Product.UnitPrice,
                UnitCost = item.Product.CostPrice,
                PrepNote = item.PrepNote
            });
        }
    }

    private async Task<SlotDayContext> LoadDayContextAsync(
        Branch branch,
        DateOnly date,
        DateTime now,
        int? excludeBookingId,
        CancellationToken ct)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var workingBarbers = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where b.IsWorking && u.IsActive && u.Role == "BARBER" && u.BranchId == branch.BranchId
            select new { b.BarberId, b.TierLevel }
        ).ToListAsync(ct);

        var barberIds = workingBarbers.Select(b => b.BarberId).ToList();
        var barberServices = barberIds.Count == 0
            ? []
            : await db.BarberServices.AsNoTracking()
                .Where(bs => barberIds.Contains(bs.BarberId))
                .ToListAsync(ct);

        var activeShifts = await db.Shifts.AsNoTracking()
            .Where(s => s.IsActive)
            .ToListAsync(ct);

        var schedules = await db.WorkSchedules.AsNoTracking()
            .Where(ws => ws.BranchId == branch.BranchId && ws.WorkDate == date && barberIds.Contains(ws.UserId))
            .ToListAsync(ct);

        var hardBookings = await db.Bookings.AsNoTracking()
            .Where(b => b.BranchId == branch.BranchId
                && b.StartAt >= dayStart && b.StartAt < dayEnd
                && HardLockStatuses.Contains(b.Status)
                && (!excludeBookingId.HasValue || b.BookingId != excludeBookingId.Value))
            .Select(b => new { b.BarberId, b.StartAt, b.EndAt })
            .ToListAsync(ct);

        var unit = Math.Max(20, await policies.GetIntAsync("SLOT_BASE_UNIT_MINUTES", 20, ct));
        var minGap = await policies.GetIntAsync("MIN_SLOT_GAP_MINUTES", 40, ct);
        var leadMins = await policies.GetIntAsync("MIN_BOOKING_LEAD_MINS", 30, ct);

        var shiftMap = activeShifts.ToDictionary(s => s.ShiftId);
        var hasSchedules = schedules.Count > 0;

        // Mỗi lịch chỉ khóa đúng 1 mốc [StartAt, StartAt + unit) thay vì khóa cả cục EndAt (VD nhuộm 120p vẫn cắt khách khác lúc chờ thuốc).
        var unassignedOccupied = hardBookings
            .Where(b => !b.BarberId.HasValue)
            .Select(b => new TimeWindow(b.StartAt, b.StartAt.AddMinutes(unit)))
            .ToList();

        var barberInputs = new List<BarberAvailabilityInput>(workingBarbers.Count);
        foreach (var wb in workingBarbers)
        {
            var svcSet = barberServices.Where(bs => bs.BarberId == wb.BarberId).Select(bs => bs.ServiceId).ToHashSet();
            var segs = new List<TimeWindow>();

            IEnumerable<Shift> shiftsForBarber = hasSchedules
                ? schedules.Where(s => s.UserId == wb.BarberId && shiftMap.ContainsKey(s.ShiftId)).Select(s => shiftMap[s.ShiftId])
                : activeShifts;

            foreach (var sh in shiftsForBarber)
            {
                var sStart = sh.StartTime < branch.OpenTime ? branch.OpenTime : sh.StartTime;
                var sEnd = sh.EndTime > branch.CloseTime ? branch.CloseTime : sh.EndTime;
                if (sEnd > sStart)
                    segs.Add(new TimeWindow(date.ToDateTime(sStart), date.ToDateTime(sEnd)));
            }

            var occ = hardBookings
                .Where(b => b.BarberId == wb.BarberId)
                .Select(b => new TimeWindow(b.StartAt, b.StartAt.AddMinutes(unit)))
                .ToList();

            barberInputs.Add(new BarberAvailabilityInput(wb.BarberId, wb.TierLevel, svcSet, segs, occ));
        }

        return new SlotDayContext(
            date, branch.OpenTime, branch.CloseTime,
            unit, minGap, leadMins, now,
            barberInputs, unassignedOccupied);
    }

    private async Task<(List<SeatCalcInput> Seats, Dictionary<int, Service> ServiceMap)> ResolveAndValidateSeatsAsync(
        List<SeatRequest> seats,
        int branchId,
        bool isCustomer,
        CancellationToken ct)
    {
        var maxGroup = await policies.GetIntAsync("MAX_GROUP_SIZE", 3, ct);
        if (seats is null || seats.Count < 1 || seats.Count > maxGroup)
            throw new BusinessException("VALIDATION_ERROR", $"Số lượng ghế phải từ 1 đến {maxGroup}.");

        var requestedBarbers = seats.Where(s => s.BarberId.HasValue).Select(s => s.BarberId!.Value).ToList();
        if (requestedBarbers.Count != requestedBarbers.Distinct().Count())
            throw new BusinessException("VALIDATION_ERROR", "Không thể chọn trùng cùng một thợ cho nhiều ghế trong cùng khung giờ.");

        var allSvcIds = seats.SelectMany(s => s.ServiceIds ?? []).Distinct().ToList();
        if (allSvcIds.Count == 0 || seats.Any(s => s.ServiceIds is null || s.ServiceIds.Count == 0))
            throw new BusinessException("VALIDATION_ERROR", "Mỗi ghế phải chọn ít nhất 1 dịch vụ.");

        var serviceMap = await db.Services.AsNoTracking()
            .Where(s => allSvcIds.Contains(s.ServiceId) && s.IsActive)
            .ToDictionaryAsync(s => s.ServiceId, ct);

        if (serviceMap.Count != allSvcIds.Count)
            throw new BusinessException("VALIDATION_ERROR", "Một hoặc nhiều dịch vụ không tồn tại hoặc đã ngừng phục vụ.");

        Dictionary<int, string> barberTiers = [];
        if (requestedBarbers.Count > 0)
        {
            barberTiers = await (
                from b in db.Barbers.AsNoTracking()
                join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
                where requestedBarbers.Contains(b.BarberId) && b.IsWorking && u.IsActive && u.BranchId == branchId
                select new { b.BarberId, b.TierLevel }
            ).ToDictionaryAsync(x => x.BarberId, x => x.TierLevel, ct);

            if (barberTiers.Count != requestedBarbers.Count)
                throw new BusinessException("VALIDATION_ERROR", "Thợ được chọn không làm việc tại chi nhánh này.");
        }

        var result = new List<SeatCalcInput>(seats.Count);
        foreach (var seat in seats)
        {
            var distinctIds = seat.ServiceIds.Distinct().ToList();
            var duration = distinctIds.Sum(id => serviceMap[id].DurationMinutes);

            result.Add(new SeatCalcInput(duration, distinctIds, seat.BarberId));
        }

        return (result, serviceMap);
    }

    private async Task<List<CustomerBookingDto>> BuildCustomerBookingDtosAsync(
        List<int> bookingIds,
        bool isCustomer,
        DateTime now,
        CancellationToken ct)
    {
        if (bookingIds.Count == 0) return [];

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => bookingIds.Contains(b.BookingId))
            .ToListAsync(ct);

        var branchIds = bookings.Select(b => b.BranchId).Distinct().ToList();
        var barberIds = bookings.Where(b => b.BarberId.HasValue).Select(b => b.BarberId!.Value).Distinct().ToList();

        var branches = await db.Branches.AsNoTracking()
            .Where(b => branchIds.Contains(b.BranchId))
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var barbers = barberIds.Count == 0
            ? []
            : await db.Users.AsNoTracking()
                .Where(u => barberIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var bServices = await db.BookingServices.AsNoTracking()
            .Where(bs => bookingIds.Contains(bs.BookingId))
            .ToListAsync(ct);

        var svcIds = bServices.Select(bs => bs.ServiceId).Distinct().ToList();
        var svcChemMap = svcIds.Count == 0
            ? []
            : await db.Services.AsNoTracking()
                .Where(s => svcIds.Contains(s.ServiceId))
                .ToDictionaryAsync(s => s.ServiceId, s => s.HasChemical, ct);

        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.BookingId.HasValue && bookingIds.Contains(o.BookingId.Value))
            .ToListAsync(ct);

        var orderIds = orders.Select(o => o.OrderId).ToList();
        var orderItems = orderIds.Count == 0
            ? []
            : await db.OrderItems.AsNoTracking()
                .Where(oi => orderIds.Contains(oi.OrderId))
                .ToListAsync(ct);

        var prodIds = orderItems.Select(oi => oi.ProductId).Distinct().ToList();
        var prodAgeMap = prodIds.Count == 0
            ? []
            : await db.Products.AsNoTracking()
                .Where(p => prodIds.Contains(p.ProductId))
                .ToDictionaryAsync(p => p.ProductId, p => p.RequiresAge18, ct);

        var freeCancelMins = await policies.GetIntAsync("FREE_CANCEL_MINUTES", 120, ct);
        var maxReschedules = await policies.GetIntAsync("MAX_RESCHEDULES_PER_BOOKING", 2, ct);

        var orderMap = orders.GroupBy(o => o.BookingId!.Value).ToDictionary(g => g.Key, g => g.First());
        var bookingById = bookings.ToDictionary(b => b.BookingId);

        var result = new List<CustomerBookingDto>(bookingIds.Count);
        foreach (var id in bookingIds)
        {
            if (!bookingById.TryGetValue(id, out var b)) continue;
            var canModify = b.Status is "PENDING_CONFIRMATION" or "CONFIRMED";
            var minsUntilStart = (b.StartAt - now).TotalMinutes;
            var canReschedule = isCustomer && canModify && minsUntilStart >= freeCancelMins && b.RescheduleCount < maxReschedules;
            var isLateCancelWarning = b.Status == "CONFIRMED" && minsUntilStart < freeCancelMins;

            var svcs = bServices.Where(bs => bs.BookingId == b.BookingId)
                .Select(bs => new BookingServiceDto(
                    bs.ServiceId,
                    bs.ServiceNameSnapshot,
                    bs.DurationMinutesSnapshot,
                    bs.UnitPrice,
                    svcChemMap.GetValueOrDefault(bs.ServiceId)))
                .ToList();

            PreOrderSummaryDto? preOrder = null;
            if (orderMap.TryGetValue(b.BookingId, out var ord))
            {
                var oItems = orderItems.Where(oi => oi.OrderId == ord.OrderId)
                    .Select(oi => new PreOrderItemDto(
                        oi.ProductId,
                        oi.ProductNameSnapshot,
                        oi.Quantity,
                        oi.UnitPrice,
                        oi.PrepNote,
                        prodAgeMap.GetValueOrDefault(oi.ProductId)))
                    .ToList();

                preOrder = new PreOrderSummaryDto(
                    ord.OrderId, ord.OrderCode, ord.Status,
                    ord.Age18Confirmed, ord.Subtotal, ord.FinalAmount, oItems);
            }

            result.Add(new CustomerBookingDto(
                b.BookingId,
                b.BookingCode,
                b.GroupCode,
                b.BranchId,
                branches.GetValueOrDefault(b.BranchId, ""),
                b.BarberId,
                b.BarberId.HasValue ? barbers.GetValueOrDefault(b.BarberId.Value) : null,
                b.BookingSource,
                b.Status,
                b.StartAt,
                b.EndAt,
                b.TotalDurationMinutes,
                b.Subtotal,
                b.DiscountAmount,
                b.FinalAmount,
                b.RescheduleCount,
                b.CustomerNote,
                b.ChemicalAlertAck,
                b.ConfirmedAt,
                b.CheckedInAt,
                b.CompletedAt,
                b.CancelledAt,
                b.CreatedAt,
                canReschedule,
                canModify,
                isLateCancelWarning,
                svcs,
                preOrder));
        }

        return result;
    }

    private async Task<Branch> RequireActiveBranchAsync(int branchId, CancellationToken ct) =>
        await db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.BranchId == branchId && b.IsActive, ct)
            ?? throw new BusinessException("BRANCH_NOT_FOUND", "Chi nhánh không tồn tại hoặc đang ngừng hoạt động.", 404);

    private async Task ValidateDateRangeAsync(DateOnly date, DateTime now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now);
        var maxDays = await policies.GetIntAsync("MAX_ADVANCE_BOOKING_DAYS", 14, ct);
        if (date < today || date > today.AddDays(maxDays))
            throw new BusinessException("VALIDATION_ERROR", $"Chỉ hỗ trợ đặt lịch từ hôm nay đến tối đa {maxDays} ngày tới.");
    }

    private Task<BranchClosure?> FindClosureAsync(int branchId, DateOnly date, CancellationToken ct) =>
        db.BranchClosures.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClosureDate <= date && c.ClosureEndDate >= date && (c.BranchId == null || c.BranchId == branchId), ct);

    private async Task<Customer> CreateGuestCustomerAsync(string fullName, string phone, DateTime now, CancellationToken ct)
    {
        var c = new Customer
        {
            UserId = null,
            GuestFullName = fullName,
            GuestMobilePhone = phone,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Customers.Add(c);
        await db.SaveChangesAsync(ct);
        return c;
    }

    private async Task<Customer> CreateRegisteredCustomerAsync(int userId, DateTime now, CancellationToken ct)
    {
        var c = new Customer { UserId = userId, CreatedAt = now, UpdatedAt = now };
        db.Customers.Add(c);
        await db.SaveChangesAsync(ct);
        return c;
    }

    private void CheckGuestRateLimit(string clientIp, string? fingerprint)
    {
        var day = DateTime.Now.ToString("yyyyMMdd");
        CheckBucket($"book:15m:ip:{clientIp}", 3);
        CheckBucket($"book:day:ip:{clientIp}:{day}", 5);
        if (!string.IsNullOrWhiteSpace(fingerprint))
        {
            CheckBucket($"book:15m:fp:{fingerprint}", 3);
            CheckBucket($"book:day:fp:{fingerprint}:{day}", 5);
        }
    }

    private void CheckBucket(string key, int limit)
    {
        if (cache.Get<int>(key) >= limit)
            throw new BusinessException("RATE_LIMIT_EXCEEDED", "Bạn đã đặt quá số lần cho phép trong khoảng thời gian ngắn, vui lòng thử lại sau.", 429);
    }

    private void RecordGuestRateLimit(string clientIp, string? fingerprint)
    {
        var now = DateTime.Now;
        var day = now.ToString("yyyyMMdd");
        var untilMidnight = now.Date.AddDays(1) - now;
        IncrementBucket($"book:15m:ip:{clientIp}", TimeSpan.FromMinutes(15));
        IncrementBucket($"book:day:ip:{clientIp}:{day}", untilMidnight);
        if (!string.IsNullOrWhiteSpace(fingerprint))
        {
            IncrementBucket($"book:15m:fp:{fingerprint}", TimeSpan.FromMinutes(15));
            IncrementBucket($"book:day:fp:{fingerprint}:{day}", untilMidnight);
        }
    }

    private void IncrementBucket(string key, TimeSpan ttl)
    {
        var cur = cache.Get<int>(key);
        cache.Set(key, cur + 1, ttl);
    }

    private async Task VerifyTurnstileAsync(string? token, string clientIp, CancellationToken ct)
    {
        var secret = config["Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            if (env.IsDevelopment()) return;
            throw new BusinessException("CAPTCHA_INVALID", "Thiếu cấu hình xác thực CAPTCHA.");
        }

        if (string.IsNullOrWhiteSpace(token))
            throw new BusinessException("CAPTCHA_INVALID", "Vui lòng hoàn thành xác thực CAPTCHA.");

        try
        {
            var client = httpClientFactory.CreateClient("Turnstile");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = secret,
                ["response"] = token,
                ["remoteip"] = clientIp
            });
            using var resp = await client.PostAsync("turnstile/v0/siteverify", form, ct);
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("success", out var ok) || !ok.GetBoolean())
                throw new BusinessException("CAPTCHA_INVALID", "Xác thực CAPTCHA không hợp lệ, vui lòng thử lại.");
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("EXTERNAL_SERVICE_TIMEOUT", "Dịch vụ xác thực CAPTCHA phản hồi chậm, vui lòng thử lại.", 504);
        }
    }

    private static string NormalizePhone(string? raw) =>
        new((raw ?? "").Where(char.IsDigit).ToArray());

    private static string GenerateCode(string prefix)
    {
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
        return $"{prefix}-{DateTime.Now:yyyyMMdd}-{suffix}";
    }
}
