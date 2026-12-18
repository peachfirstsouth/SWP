using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Hubs;

namespace Pbs.Api.Features.Reception;

public sealed class ReceptionService(
    AppDbContext db,
    PolicyService policies,
    CurrentUser currentUser,
    ReceptionQueryService queryService,
    IReceptionNotifier notifier)
{
    private static readonly string[] HardLockStatuses = ["CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-005
    public async Task<ConsoleBookingCardDto> CreateWalkInAsync(WalkInBookingRequest req, CancellationToken ct)
    {
        if (currentUser.Role != "STAFF")
            throw new BusinessException("FORBIDDEN", "Chỉ lễ tân (STAFF) được tạo lịch Walk-in tại quầy.", 403);

        var branchId = currentUser.BranchId
            ?? throw new BusinessException("BRANCH_ACCESS_DENIED", "Tài khoản chưa được gắn chi nhánh.", 403);

        var fullName = req.FullName?.Trim() ?? "";
        var phone = new string((req.MobilePhone ?? "").Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(fullName) || phone.Length < 9 || phone.Length > 15)
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập họ tên và số điện thoại hợp lệ.");
        if (req.ServiceIds is null || req.ServiceIds.Count == 0)
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng chọn ít nhất 1 dịch vụ.");
        if (req.StartImmediately && !req.BarberId.HasValue)
            throw new BusinessException("BARBER_REQUIRED_FOR_START", "Cần gán thợ khi đưa khách lên ghế cắt ngay.");

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var branch = await db.Branches.FirstOrDefaultAsync(b => b.BranchId == branchId && b.IsActive, ct)
            ?? throw new BusinessException("BRANCH_NOT_FOUND", "Chi nhánh không hoạt động.", 404);

        if (branch.WalkInPausedDate == today)
            throw new BusinessException("WALKIN_PAUSED", "Chi nhánh đang tạm ngưng nhận khách Walk-in hôm nay.", 409);

        var closure = await db.BranchClosures.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClosureDate <= today && c.ClosureEndDate >= today && (c.BranchId == null || c.BranchId == branchId), ct);
        if (closure is not null)
            throw new BusinessException("BRANCH_CLOSED", $"Chi nhánh đóng cửa hôm nay: {closure.Reason}.");

        var distinctSvcIds = req.ServiceIds.Distinct().ToList();
        var services = await db.Services.AsNoTracking()
            .Where(s => distinctSvcIds.Contains(s.ServiceId) && s.IsActive)
            .ToListAsync(ct);
        if (services.Count != distinctSvcIds.Count)
            throw new BusinessException("VALIDATION_ERROR", "Một hoặc nhiều dịch vụ không hợp lệ.");

        var totalDuration = services.Sum(s => s.DurationMinutes);
        var subtotal = services.Sum(s => s.Price);
        var endAt = now.AddMinutes(totalDuration);

        if (req.BarberId.HasValue)
            await EnsureBarberQualifiedAndFreeAsync(req.BarberId.Value, branchId, distinctSvcIds, now, endAt, null, req.StartImmediately, ct);

        // Resolve/create customer (Walk-in allows blocked customers)
        var linkedUserId = await db.Users.AsNoTracking()
            .Where(u => u.MobilePhone == phone)
            .Select(u => (int?)u.UserId)
            .FirstOrDefaultAsync(ct);

        var customer = await db.Customers.FirstOrDefaultAsync(
            c => (c.UserId == null && c.GuestMobilePhone == phone)
                || (linkedUserId != null && c.UserId == linkedUserId), ct);
        if (customer is null)
        {
            customer = new Customer
            {
                UserId = null,
                GuestFullName = fullName,
                GuestMobilePhone = phone,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Customers.Add(customer);
            await db.SaveChangesAsync(ct);
        }

        var commissionPct = await policies.GetIntAsync("BARBER_COMMISSION_PERCENT", 10, ct);
        var booking = new Booking
        {
            BookingCode = $"BK-{now:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}",
            BranchId = branchId,
            CustomerId = customer.CustomerId,
            BarberId = req.BarberId,
            BookingSource = "WALK_IN",
            Status = req.StartImmediately ? "IN_PROGRESS" : "CHECKED_IN",
            StartAt = now,
            EndAt = endAt,
            TotalDurationMinutes = totalDuration,
            Subtotal = subtotal,
            DiscountAmount = 0,
            FinalAmount = subtotal,
            CommissionPercentSnapshot = commissionPct,
            CommissionAmount = 0,
            CustomerNote = string.IsNullOrWhiteSpace(req.CustomerNote) ? null : req.CustomerNote.Trim(),
            ConfirmedAt = now,
            CheckedInAt = now,
            CreatedByUserId = currentUser.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync(ct);

        foreach (var svc in services)
        {
            db.BookingServices.Add(new BookingServiceItem
            {
                BookingId = booking.BookingId,
                ServiceId = svc.ServiceId,
                ServiceNameSnapshot = svc.Name,
                DurationMinutesSnapshot = svc.DurationMinutes,
                UnitPrice = svc.Price
            });
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        await notifier.NotifyBoardChangedAsync(branchId, new { branchId, bookingId = booking.BookingId, reason = "WALK_IN_CREATED" }, ct);
        if (booking.BarberId.HasValue)
            await notifier.NotifyBarberAssignedAsync(booking.BarberId.Value, new { bookingId = booking.BookingId, bookingCode = booking.BookingCode }, ct);

        return (await queryService.BuildCardsAsync([booking.BookingId], now, ct))[0];
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-009
    public async Task<PatchConsoleBookingResponse> PatchBookingAsync(int bookingId, PatchConsoleBookingRequest req, CancellationToken ct)
    {
        var action = req.Action?.Trim().ToUpperInvariant() ?? "";
        var role = currentUser.Role;
        var now = DateTime.Now;

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingId == bookingId, ct)
            ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);

        if (role != "ADMIN" && currentUser.BranchId != booking.BranchId)
            throw new BusinessException("BRANCH_ACCESS_DENIED", "Bạn không có quyền thao tác lịch của chi nhánh khác.", 403);

        List<ConsoleBookingCardDto>? walkInCandidates = null;
        int? notifyBarberId = null;

        switch (action)
        {
            case "CONFIRM":
                RequireRoles(role, "STAFF", "ADMIN");
                if (booking.Status != "PENDING_CONFIRMATION")
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ duyệt được lịch ở trạng thái Chờ xác nhận.", 409);

                var targetBarberConfirm = req.BarberId ?? booking.BarberId;
                var targetStartConfirm = req.StartAt ?? booking.StartAt;
                var targetEndConfirm = targetStartConfirm.AddMinutes(booking.TotalDurationMinutes);
                if (targetBarberConfirm.HasValue)
                {
                    var svcIds = await GetBookingServiceIdsAsync(booking.BookingId, ct);
                    await EnsureBarberQualifiedAndFreeAsync(targetBarberConfirm.Value, booking.BranchId, svcIds, targetStartConfirm, targetEndConfirm, booking.BookingId, false, ct);
                }
                booking.BarberId = targetBarberConfirm;
                booking.StartAt = targetStartConfirm;
                booking.EndAt = targetEndConfirm;
                booking.Status = "CONFIRMED";
                booking.ConfirmedAt = now;
                booking.UpdatedAt = now;
                notifyBarberId = booking.BarberId;
                break;

            case "REJECT":
                RequireRoles(role, "STAFF", "ADMIN");
                if (booking.Status != "PENDING_CONFIRMATION")
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ từ chối được lịch ở trạng thái Chờ xác nhận.", 409);
                booking.Status = "CANCELLED";
                booking.CancelledAt = now;
                booking.UpdatedAt = now;
                await AutoCancelPreOrdersAsync(booking.BookingId, ct);
                break;

            case "CHECK_IN":
                RequireRoles(role, "STAFF");
                if (booking.Status != "CONFIRMED")
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ check-in được lịch ở trạng thái Đã xác nhận.", 409);
                if (DateOnly.FromDateTime(booking.StartAt) != DateOnly.FromDateTime(now))
                    throw new BusinessException("CHECKIN_WRONG_DATE", "Chỉ được check-in cho lịch hẹn trong ngày hôm nay.", 409);
                if ((booking.StartAt - now).TotalMinutes > 60)
                {
                    var hasFreeBarber = await HasAnyFreeBarberAsync(booking.BranchId, ct);
                    if (!hasFreeBarber)
                        throw new BusinessException("CHECKIN_TOO_EARLY", "Chưa đến khung check-in (trước 60 phút) và hiện không có ghế trống.", 409);
                }
                booking.Status = "CHECKED_IN";
                booking.CheckedInAt = now;
                booking.UpdatedAt = now;
                break;

            case "ASSIGN_BARBER":
                RequireRoles(role, "STAFF");
                if (booking.Status is not ("CONFIRMED" or "CHECKED_IN" or "IN_PROGRESS"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Không thể gán thợ ở trạng thái hiện tại.", 409);
                if (!req.BarberId.HasValue)
                    throw new BusinessException("VALIDATION_ERROR", "Vui lòng chọn thợ cần gán.");
                var assignSvcIds = await GetBookingServiceIdsAsync(booking.BookingId, ct);
                await EnsureBarberQualifiedAndFreeAsync(req.BarberId.Value, booking.BranchId, assignSvcIds, booking.StartAt, booking.EndAt, booking.BookingId, booking.Status == "IN_PROGRESS", ct);
                booking.BarberId = req.BarberId.Value;
                booking.UpdatedAt = now;
                notifyBarberId = req.BarberId.Value;
                db.Notifications.Add(new Notification
                {
                    UserId = req.BarberId.Value,
                    Type = "BARBER_ASSIGNED",
                    Title = "Bạn có lịch phục vụ mới",
                    Body = $"Lịch {booking.BookingCode} lúc {booking.StartAt:HH:mm dd/MM} đã được gán cho bạn.",
                    ReferenceId = booking.BookingId,
                    CreatedAt = now
                });
                break;

            case "START":
                RequireRoles(role, "STAFF");
                if (booking.Status != "CHECKED_IN")
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ bắt đầu cắt được cho khách đã Check-in.", 409);
                if (DateOnly.FromDateTime(booking.StartAt) != DateOnly.FromDateTime(now))
                    throw new BusinessException("START_WRONG_DATE", "Chỉ được đưa lên ghế cắt cho lịch hẹn trong ngày hôm nay.", 409);
                var startBarberId = req.BarberId ?? booking.BarberId;
                if (!startBarberId.HasValue)
                    throw new BusinessException("BARBER_REQUIRED_FOR_START", "Bắt buộc chọn thợ trước khi lên ghế cắt.");
                var startSvcIds = await GetBookingServiceIdsAsync(booking.BookingId, ct);
                await EnsureBarberQualifiedAndFreeAsync(startBarberId.Value, booking.BranchId, startSvcIds, now, now.AddMinutes(booking.TotalDurationMinutes), booking.BookingId, true, ct);
                booking.BarberId = startBarberId.Value;
                booking.Status = "IN_PROGRESS";
                booking.UpdatedAt = now;
                notifyBarberId = startBarberId.Value;
                db.Notifications.Add(new Notification
                {
                    UserId = startBarberId.Value,
                    Type = "BARBER_ASSIGNED",
                    Title = "Khách đã lên ghế",
                    Body = $"Lịch {booking.BookingCode} đã bắt đầu phục vụ.",
                    ReferenceId = booking.BookingId,
                    CreatedAt = now
                });
                break;

            case "UPDATE_SERVICES":
                RequireRoles(role, "STAFF");
                if (booking.Status is not ("CHECKED_IN" or "IN_PROGRESS"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ sửa dịch vụ khi khách đang Check-in hoặc Đang cắt.", 409);
                if (req.ServiceIds is null || req.ServiceIds.Count == 0)
                    throw new BusinessException("VALIDATION_ERROR", "Cần ít nhất 1 dịch vụ.");
                var newSvcIds = req.ServiceIds.Distinct().ToList();
                var newSvcs = await db.Services.AsNoTracking()
                    .Where(s => newSvcIds.Contains(s.ServiceId) && s.IsActive)
                    .ToListAsync(ct);
                if (newSvcs.Count != newSvcIds.Count)
                    throw new BusinessException("VALIDATION_ERROR", "Dịch vụ không hợp lệ.");

                if (booking.BarberId.HasValue)
                {
                    var barberSkills = (await db.BarberServices.AsNoTracking()
                        .Where(bs => bs.BarberId == booking.BarberId.Value)
                        .Select(bs => bs.ServiceId)
                        .ToListAsync(ct)).ToHashSet();
                    if (!newSvcIds.All(barberSkills.Contains))
                        throw new BusinessException("BARBER_SKILL_MISMATCH", "Thợ hiện tại không có kỹ năng thực hiện dịch vụ vừa chọn. Vui lòng đổi thợ trước.", 400);
                }

                var oldItems = await db.BookingServices.Where(bs => bs.BookingId == booking.BookingId).ToListAsync(ct);
                db.BookingServices.RemoveRange(oldItems);
                foreach (var svc in newSvcs)
                {
                    db.BookingServices.Add(new BookingServiceItem
                    {
                        BookingId = booking.BookingId,
                        ServiceId = svc.ServiceId,
                        ServiceNameSnapshot = svc.Name,
                        DurationMinutesSnapshot = svc.DurationMinutes,
                        UnitPrice = svc.Price
                    });
                }
                booking.TotalDurationMinutes = newSvcs.Sum(s => s.DurationMinutes);
                booking.EndAt = booking.StartAt.AddMinutes(booking.TotalDurationMinutes);
                booking.Subtotal = newSvcs.Sum(s => s.Price);
                booking.FinalAmount = Math.Max(0, booking.Subtotal - booking.DiscountAmount);
                booking.UpdatedAt = now;
                break;

            case "MARK_LOUNGE_SERVED":
                RequireRoles(role, "STAFF");
                if (booking.Status is not ("CHECKED_IN" or "IN_PROGRESS"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ xác nhận phục vụ Lounge khi khách đã Check-in hoặc Đang cắt.", 409);
                var pendingOrder = await db.Orders.FirstOrDefaultAsync(
                    o => o.BookingId == booking.BookingId && o.Status == "PREORDER_PENDING", ct)
                    ?? throw new BusinessException("PREORDER_NOT_FOUND", "Không có đơn Lounge chờ pha chế cho lịch này.", 404);
                pendingOrder.Status = "LOUNGE_SERVED";
                break;

            case "UPDATE_PREORDER":
                RequireRoles(role, "STAFF");
                if (booking.Status is not ("CONFIRMED" or "CHECKED_IN" or "IN_PROGRESS"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Không thể cập nhật Pre-order ở trạng thái này.", 409);
                var preOrder = await db.Orders.FirstOrDefaultAsync(
                    o => o.BookingId == booking.BookingId && (o.Status == "PREORDER_PENDING" || o.Status == "LOUNGE_SERVED"), ct)
                    ?? throw new BusinessException("PREORDER_NOT_FOUND", "Không tìm thấy Pre-order Lounge kèm lịch này.", 404);

                var existingOrderItems = await db.OrderItems.Where(oi => oi.OrderId == preOrder.OrderId).ToListAsync(ct);
                var updatedMap = (req.Items ?? [])
                    .Where(i => i.Quantity > 0)
                    .GroupBy(i => i.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

                foreach (var oi in existingOrderItems)
                {
                    if (!updatedMap.TryGetValue(oi.ProductId, out var newQty))
                    {
                        db.OrderItems.Remove(oi);
                    }
                    else
                    {
                        if (newQty > oi.Quantity)
                            throw new BusinessException("VALIDATION_ERROR", "Chỉ được giảm hoặc bỏ món trong Pre-order hiện có.");
                        oi.Quantity = newQty;
                    }
                }

                var remaining = existingOrderItems.Where(oi => updatedMap.ContainsKey(oi.ProductId)).ToList();
                if (remaining.Count == 0)
                {
                    preOrder.Status = "CANCELLED";
                    preOrder.Subtotal = 0;
                    preOrder.FinalAmount = 0;
                }
                else
                {
                    preOrder.Subtotal = remaining.Sum(oi => oi.UnitPrice * updatedMap[oi.ProductId]);
                    preOrder.FinalAmount = Math.Max(0, preOrder.Subtotal - preOrder.DiscountAmount);
                }
                break;

            case "RESCHEDULE_BY_SHOP":
                RequireRoles(role, "STAFF", "ADMIN");
                if (booking.Status is not ("PENDING_CONFIRMATION" or "CONFIRMED"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ dời lịch ở trạng thái Chờ xác nhận hoặc Đã xác nhận.", 409);
                if (string.IsNullOrWhiteSpace(req.RescheduleReason))
                    throw new BusinessException("RESCHEDULE_REASON_REQUIRED", "Vui lòng nhập lý do dời lịch.");
                if (!req.StartAt.HasValue)
                    throw new BusinessException("VALIDATION_ERROR", "Vui lòng chọn thời gian mới.");

                var rsStart = req.StartAt.Value;
                var rsEnd = rsStart.AddMinutes(booking.TotalDurationMinutes);
                var rsBarber = req.BarberId ?? booking.BarberId;
                if (rsBarber.HasValue && !req.ForceCapacityOverride)
                {
                    var rsUnit = Math.Max(20, await policies.GetIntAsync("SLOT_BASE_UNIT_MINUTES", 20, ct));
                    var rsBefore = rsStart.AddMinutes(-rsUnit);
                    var rsAfter = rsStart.AddMinutes(rsUnit);
                    var conflict = await db.Bookings.AsNoTracking().AnyAsync(
                        b => b.BookingId != booking.BookingId
                            && b.BarberId == rsBarber.Value
                            && HardLockStatuses.Contains(b.Status)
                            && b.StartAt > rsBefore && b.StartAt < rsAfter, ct);
                    if (conflict)
                        throw new BusinessException("CAPACITY_WARNING", "Thợ đang trùng lịch ở khung giờ mới; bật forceCapacityOverride để xác nhận ghi đè.", 409);
                }
                booking.StartAt = rsStart;
                booking.EndAt = rsEnd;
                booking.BarberId = rsBarber;
                booking.RescheduleReason = req.RescheduleReason.Trim();
                booking.RescheduledByUserId = currentUser.UserId;
                booking.RescheduledAt = now;
                booking.UpdatedAt = now;
                break;

            case "NO_SHOW":
                RequireRoles(role, "STAFF", "ADMIN");
                if (booking.Status != "CONFIRMED")
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ đánh dấu No-Show cho lịch Đã xác nhận.", 409);
                if (DateOnly.FromDateTime(booking.StartAt) > DateOnly.FromDateTime(now))
                    throw new BusinessException("NOSHOW_FUTURE_DATE", "Không thể đánh dấu No-Show cho lịch hẹn ở ngày tương lai.", 409);
                booking.Status = "NO_SHOW";
                booking.UpdatedAt = now;
                await AutoCancelPreOrdersAsync(booking.BookingId, ct);
                await RecordViolationAndMaybeBlockAsync(booking.CustomerId, booking.BookingId, ViolationTypes.NoShow, now, ct);

                var candidateIds = await db.Bookings.AsNoTracking()
                    .Where(b => b.BranchId == booking.BranchId && b.Status == "CHECKED_IN")
                    .OrderBy(b => b.CheckedInAt)
                    .Take(5)
                    .Select(b => b.BookingId)
                    .ToListAsync(ct);
                walkInCandidates = await queryService.BuildCardsAsync(candidateIds, now, ct);
                break;

            case "CANCEL_BY_SHOP":
                RequireRoles(role, "STAFF", "ADMIN");
                if (booking.Status is not ("CONFIRMED" or "CHECKED_IN" or "IN_PROGRESS"))
                    throw new BusinessException("INVALID_BOOKING_STATUS", "Không thể hủy lịch ở trạng thái hiện tại.", 409);
                if (!req.CancelReasonId.HasValue)
                    throw new BusinessException("CANCEL_REASON_REQUIRED", "Vui lòng chọn lý do hủy lịch.");
                var reason = await db.CancelReasons.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.CancelReasonId == req.CancelReasonId.Value
                        && r.IsActive && (r.ApplicableTo == "SHOP" || r.ApplicableTo == "BOTH"), ct)
                    ?? throw new BusinessException("VALIDATION_ERROR", "Lý do hủy không hợp lệ.");

                var wasConfirmed = booking.Status == "CONFIRMED";
                booking.Status = "CANCELLED";
                booking.CancelReasonId = reason.CancelReasonId;
                booking.CancelledAt = now;
                booking.CommissionAmount = 0;
                booking.UpdatedAt = now;
                await AutoCancelPreOrdersAsync(booking.BookingId, ct);
                if (wasConfirmed && reason.HasViolation)
                    await RecordViolationAndMaybeBlockAsync(booking.CustomerId, booking.BookingId, ViolationTypes.LateCancel, now, ct);
                break;

            case "UPDATE_NOTE":
                RequireRoles(role, "BARBER");
                if (booking.BarberId != currentUser.UserId)
                    throw new BusinessException("FORBIDDEN", "Chỉ thợ đứng tên lịch mới được cập nhật ghi chú kỹ thuật.", 403);
                var note = req.BarberNote?.Trim() ?? "";
                if (note.Length > 500)
                    throw new BusinessException("VALIDATION_ERROR", "Ghi chú kỹ thuật không được vượt quá 500 ký tự.");
                var editable = booking.Status == "IN_PROGRESS"
                    || (booking.Status == "COMPLETED" && booking.CompletedAt.HasValue && (now - booking.CompletedAt.Value).TotalHours <= 24);
                if (!editable)
                    throw new BusinessException("BARBER_NOTE_LOCKED", "Chỉ được sửa BarberNote khi đang cắt hoặc trong vòng 24 giờ sau khi hoàn tất.", 409);
                booking.BarberNote = note;
                booking.UpdatedAt = now;
                break;

            default:
                throw new BusinessException("VALIDATION_ERROR", "Hành động không hợp lệ.");
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        await notifier.NotifyBoardChangedAsync(booking.BranchId, new { branchId = booking.BranchId, bookingId = booking.BookingId, reason = action }, ct);
        if (notifyBarberId.HasValue)
            await notifier.NotifyBarberAssignedAsync(notifyBarberId.Value, new { bookingId = booking.BookingId, bookingCode = booking.BookingCode, reason = action }, ct);

        var updatedCard = (await queryService.BuildCardsAsync([booking.BookingId], now, ct))[0];
        return new PatchConsoleBookingResponse(updatedCard, walkInCandidates);
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-007
    public async Task<BranchOpsResponse> PatchBranchOpsAsync(BranchOpsRequest req, CancellationToken ct)
    {
        var action = req.Action?.Trim().ToUpperInvariant() ?? "";
        var role = currentUser.Role;
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        int branchId;
        if (role == "ADMIN")
        {
            branchId = req.BranchId
                ?? await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).Select(b => b.BranchId).FirstOrDefaultAsync(ct);
        }
        else
        {
            branchId = currentUser.BranchId
                ?? throw new BusinessException("BRANCH_ACCESS_DENIED", "Tài khoản chưa được gắn chi nhánh.", 403);
            if (req.BranchId.HasValue && req.BranchId.Value != branchId)
                throw new BusinessException("BRANCH_ACCESS_DENIED", "Không có quyền thao tác chi nhánh khác.", 403);
        }

        var branch = await db.Branches.FirstOrDefaultAsync(b => b.BranchId == branchId, ct)
            ?? throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh.", 404);

        switch (action)
        {
            case "PAUSE_WALKIN":
                RequireRoles(role, "BRANCH_MANAGER", "ADMIN");
                branch.WalkInPausedDate = (req.Paused ?? false) ? today : null;
                branch.UpdatedAt = now;
                break;

            case "SAVE_HANDOVER":
                RequireRoles(role, "STAFF", "BRANCH_MANAGER");
                var note = req.HandoverNote?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(note) || note.Length > 500)
                    throw new BusinessException("VALIDATION_ERROR", "Ghi chú ca phải từ 1 đến 500 ký tự.");
                branch.HandoverNote = note;
                branch.HandoverDate = today;
                branch.HandoverByUserId = currentUser.UserId;
                branch.HandoverAckByUserId = null;
                branch.UpdatedAt = now;
                break;

            case "ACK_HANDOVER":
                RequireRoles(role, "STAFF", "BRANCH_MANAGER");
                if (branch.HandoverDate != today || string.IsNullOrWhiteSpace(branch.HandoverNote))
                    throw new BusinessException("NO_HANDOVER_TODAY", "Hôm nay chưa có ghi chú ca để xác nhận.", 409);
                if (branch.HandoverByUserId == currentUser.UserId)
                    throw new BusinessException("HANDOVER_SELF_ACK_FORBIDDEN", "Người viết ghi chú ca không thể tự xác nhận đã đọc ghi chú của chính mình.", 409);
                branch.HandoverAckByUserId = currentUser.UserId;
                branch.UpdatedAt = now;
                break;

            default:
                throw new BusinessException("VALIDATION_ERROR", "Hành động vận hành chi nhánh không hợp lệ.");
        }

        await db.SaveChangesAsync(ct);
        await notifier.NotifyBoardChangedAsync(branch.BranchId, new { branchId = branch.BranchId, reason = action }, ct);

        HandoverNoteDto? handoverDto = null;
        if (branch.HandoverDate == today && !string.IsNullOrWhiteSpace(branch.HandoverNote))
        {
            var uids = new[] { branch.HandoverByUserId, branch.HandoverAckByUserId }
                .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
            var uMap = await db.Users.AsNoTracking()
                .Where(u => uids.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

            handoverDto = new HandoverNoteDto(
                branch.HandoverNote,
                today,
                branch.HandoverByUserId,
                branch.HandoverByUserId.HasValue ? uMap.GetValueOrDefault(branch.HandoverByUserId.Value) : null,
                branch.HandoverAckByUserId,
                branch.HandoverAckByUserId.HasValue ? uMap.GetValueOrDefault(branch.HandoverAckByUserId.Value) : null,
                branch.HandoverAckByUserId.HasValue);
        }

        return new BranchOpsResponse(branch.BranchId, branch.WalkInPausedDate == today, handoverDto);
    }

    private async Task AutoCancelPreOrdersAsync(int bookingId, CancellationToken ct)
    {
        var preOrders = await db.Orders
            .Where(o => o.BookingId == bookingId && (o.Status == "PREORDER_PENDING" || o.Status == "LOUNGE_SERVED"))
            .ToListAsync(ct);
        foreach (var po in preOrders)
            po.Status = "CANCELLED";
    }

    private async Task RecordViolationAndMaybeBlockAsync(int customerId, int bookingId, string type, DateTime now, CancellationToken ct)
    {
        // Flag-only policy: record violation for Reception Traffic Light badges, never auto-block
        db.Violations.Add(new Violation
        {
            CustomerId = customerId,
            BookingId = bookingId,
            ViolationType = type,
            IsExcused = false,
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureBarberQualifiedAndFreeAsync(
        int barberId,
        int branchId,
        List<int> serviceIds,
        DateTime startAt,
        DateTime endAt,
        int? excludeBookingId,
        bool checkInProgressOnly,
        CancellationToken ct)
    {
        var barberOk = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where b.BarberId == barberId && b.IsWorking && u.IsActive && u.Role == "BARBER" && u.BranchId == branchId
            select b.BarberId
        ).AnyAsync(ct);
        if (!barberOk)
            throw new BusinessException("BARBER_NOT_FOUND", "Thợ không tồn tại hoặc không làm việc tại chi nhánh này.", 404);

        var skills = (await db.BarberServices.AsNoTracking()
            .Where(bs => bs.BarberId == barberId)
            .Select(bs => bs.ServiceId)
            .ToListAsync(ct)).ToHashSet();
        if (!serviceIds.All(skills.Contains))
            throw new BusinessException("BARBER_SKILL_MISMATCH", "Thợ được chọn chưa có kỹ năng cho một hoặc nhiều dịch vụ trong lịch.");

        var unit = Math.Max(20, await policies.GetIntAsync("SLOT_BASE_UNIT_MINUTES", 20, ct));
        var slotBefore = startAt.AddMinutes(-unit);
        var slotAfter = startAt.AddMinutes(unit);

        var busy = checkInProgressOnly
            ? await db.Bookings.AsNoTracking().AnyAsync(
                b => b.BarberId == barberId && b.Status == "IN_PROGRESS" && (!excludeBookingId.HasValue || b.BookingId != excludeBookingId.Value), ct)
            : await db.Bookings.AsNoTracking().AnyAsync(
                b => b.BarberId == barberId
                    && HardLockStatuses.Contains(b.Status)
                    && (!excludeBookingId.HasValue || b.BookingId != excludeBookingId.Value)
                    && b.StartAt > slotBefore && b.StartAt < slotAfter, ct);
        if (busy)
            throw new BusinessException("BARBER_BUSY", "Thợ đang bận phục vụ khách khác trong khung giờ này.", 409);
    }

    private async Task<bool> HasAnyFreeBarberAsync(int branchId, CancellationToken ct)
    {
        var totalWorking = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where b.IsWorking && u.IsActive && u.Role == "BARBER" && u.BranchId == branchId
            select b.BarberId
        ).CountAsync(ct);

        var busyCount = await db.Bookings.AsNoTracking()
            .Where(b => b.BranchId == branchId && b.Status == "IN_PROGRESS" && b.BarberId != null)
            .Select(b => b.BarberId!.Value)
            .Distinct()
            .CountAsync(ct);

        return totalWorking > busyCount;
    }

    private Task<List<int>> GetBookingServiceIdsAsync(int bookingId, CancellationToken ct) =>
        db.BookingServices.AsNoTracking().Where(bs => bs.BookingId == bookingId).Select(bs => bs.ServiceId).ToListAsync(ct);

    // REC-08: Staff/BM báo cáo khách vi phạm. Chỉ tạo báo cáo PENDING + báo Admin; KHÔNG ghi vi phạm, KHÔNG khóa.
    public async Task<CreateCustomerReportResponse> CreateCustomerReportAsync(CreateCustomerReportRequest req, CancellationToken ct)
    {
        RequireRoles(currentUser.Role, "STAFF", "BRANCH_MANAGER");
        var branchId = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa được gán chi nhánh.", 403);

        var reason = (req.ReasonCode ?? "").Trim().ToUpperInvariant();
        if (!CustomerReportReasons.All.Contains(reason))
            throw new BusinessException("VALIDATION_ERROR", "Lý do báo cáo không hợp lệ.");
        var note = (req.Note ?? "").Trim();
        if (note.Length == 0 || note.Length > 500)
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng mô tả vi phạm (tối đa 500 ký tự).");

        if (!await db.Customers.AnyAsync(c => c.CustomerId == req.CustomerId, ct))
            throw new BusinessException("CUSTOMER_NOT_FOUND", "Không tìm thấy khách hàng.", 404);

        if (req.BookingId.HasValue)
        {
            var bookingOk = await db.Bookings.AnyAsync(b =>
                b.BookingId == req.BookingId.Value && b.CustomerId == req.CustomerId && b.BranchId == branchId, ct);
            if (!bookingOk)
                throw new BusinessException("VALIDATION_ERROR", "Lịch hẹn không thuộc khách này hoặc không thuộc chi nhánh của bạn.");
        }

        var reporterId = currentUser.UserId;
        if (await db.CustomerReports.AnyAsync(r => r.CustomerId == req.CustomerId
                && r.ReportedByUserId == reporterId && r.Status == CustomerReportStatuses.Pending, ct))
            throw new BusinessException("REPORT_ALREADY_PENDING", "Bạn đã báo cáo khách này và đang chờ Admin duyệt.", 409);

        var now = DateTime.Now;
        var report = new CustomerReport
        {
            CustomerId = req.CustomerId,
            BookingId = req.BookingId,
            BranchId = branchId,
            ReportedByUserId = reporterId,
            ReasonCode = reason,
            Note = note,
            Status = CustomerReportStatuses.Pending,
            CreatedAt = now
        };
        db.CustomerReports.Add(report);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu trùng cùng lúc: filtered unique index UX_CustomerReports_PendingPerReporter chặn lại
            throw new BusinessException("REPORT_ALREADY_PENDING", "Bạn đã báo cáo khách này và đang chờ Admin duyệt.", 409);
        }

        var adminIds = await db.Users.AsNoTracking()
            .Where(u => u.Role == "ADMIN" && u.IsActive)
            .Select(u => u.UserId)
            .ToListAsync(ct);
        foreach (var adminId in adminIds)
        {
            db.Notifications.Add(new Notification
            {
                UserId = adminId,
                Type = "CUSTOMER_REPORT",
                Title = "Báo cáo khách vi phạm mới",
                Body = $"Có báo cáo vi phạm mới từ chi nhánh, chờ Admin duyệt (#{report.ReportId}).",
                ReferenceId = report.ReportId,
                CreatedAt = now
            });
        }
        await db.SaveChangesAsync(ct);

        return new CreateCustomerReportResponse(report.ReportId, report.Status, report.CreatedAt);
    }

    private static void RequireRoles(string role, params string[] allowed)
    {
        if (!allowed.Contains(role))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền thực hiện thao tác này.", 403);
    }
}
