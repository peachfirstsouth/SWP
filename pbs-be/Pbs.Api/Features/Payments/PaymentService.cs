using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Hubs;

namespace Pbs.Api.Features.Payments;

public sealed record CachedPosItem(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal UnitCost);

public sealed record PayosPendingEntry(
    long OrderCode,
    string Purpose,
    int BranchId,
    int StaffUserId,
    int? BookingId,
    int? PreOrderId,
    int? CustomerId,
    decimal Subtotal,
    decimal DiscountAmount,
    string? DiscountReason,
    int? DiscountByUserId,
    decimal FinalAmount,
    List<CachedPosItem>? PosItems,
    DateTime ExpiresAt);

public sealed class PaymentService(
    AppDbContext db,
    PolicyService policies,
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    IHostEnvironment env,
    CurrentUser currentUser,
    IReceptionNotifier notifier)
{
    // Đơn PayOS chờ được lưu xuống DB (bảng PayosPendingOrders), KHÔNG dùng IMemoryCache:
    // cache mất khi API khởi động lại và hết hạn cùng lúc với mã QR -> khách trả tiền nhưng webhook không tìm thấy đơn.
    private static readonly TimeSpan PendingRetention = TimeSpan.FromDays(2);

    private async Task SavePendingAsync(PayosPendingEntry entry, CancellationToken ct)
    {
        // Dọn đơn chờ quá cũ (webhook không còn có thể tới nữa).
        var cutoff = DateTime.Now - PendingRetention;
        db.PayosPendingOrders.RemoveRange(await db.PayosPendingOrders.Where(x => x.ExpiresAt < cutoff).ToListAsync(ct));

        db.PayosPendingOrders.Add(new PayosPendingOrder
        {
            OrderCode = entry.OrderCode,
            Purpose = entry.Purpose,
            BranchId = entry.BranchId,
            PayloadJson = JsonSerializer.Serialize(entry),
            ExpiresAt = entry.ExpiresAt,
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<PayosPendingEntry?> LoadPendingAsync(long orderCode, CancellationToken ct)
    {
        var row = await db.PayosPendingOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        return row is null ? null : JsonSerializer.Deserialize<PayosPendingEntry>(row.PayloadJson);
    }

    private async Task RemovePendingAsync(long orderCode, CancellationToken ct)
    {
        var row = await db.PayosPendingOrders.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (row is not null)
        {
            db.PayosPendingOrders.Remove(row);
            await db.SaveChangesAsync(ct);
        }
    }

    // Khóa dòng (UPDLOCK) trong transaction để hai quầy thu cùng lúc không đọc cùng trạng thái cũ.
    // Chỉ có tác dụng với SQL Server trong transaction; InMemory (test) bỏ qua.
    private async Task LockBookingAsync(int bookingId, CancellationToken ct)
    {
        if (!db.Database.IsRelational() || db.Database.CurrentTransaction is null) return;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT BookingId FROM dbo.Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {bookingId}", ct);
    }

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-002
    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-003
    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-004
    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-005
    public async Task<CreatePaymentResponse> CreatePaymentAsync(CreatePaymentRequest req, CancellationToken ct)
    {
        var purpose = req.Purpose?.Trim().ToUpperInvariant() ?? "";
        var method = req.Method?.Trim().ToUpperInvariant() ?? "";

        if (purpose is not ("BOOKING" or "POS"))
            throw new BusinessException("VALIDATION_ERROR", "Purpose phải là BOOKING hoặc POS.");
        if (method is not ("CASH" or "PAYOS"))
            throw new BusinessException("VALIDATION_ERROR", "Method phải là CASH hoặc PAYOS.");

        var branchId = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa được gắn chi nhánh.", 403);

        return (purpose, method) switch
        {
            ("BOOKING", "CASH") => await CollectBookingCashAsync(req, branchId, ct),
            ("BOOKING", "PAYOS") => await CreateBookingPayosAsync(req, branchId, ct),
            ("POS", "CASH") => await CollectPosCashAsync(req, branchId, ct),
            ("POS", "PAYOS") => await CreatePosPayosAsync(req, branchId, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Tổ hợp thanh toán không hợp lệ.")
        };
    }

    private async Task<CreatePaymentResponse> CollectBookingCashAsync(CreatePaymentRequest req, int branchId, CancellationToken ct)
    {
        if (!req.BookingId.HasValue)
            throw new BusinessException("VALIDATION_ERROR", "Thiếu bookingId.");

        var now = DateTime.Now;
        var commPct = await policies.GetIntAsync("BARBER_COMMISSION_PERCENT", 10, ct);

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        await LockBookingAsync(req.BookingId.Value, ct);
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingId == req.BookingId.Value, ct)
            ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);

        if (booking.BranchId != branchId)
            throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền thu tiền lịch của chi nhánh khác.", 403);
        if (booking.Status != "IN_PROGRESS" || !booking.BarberId.HasValue)
            throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ thu tiền được cho lịch đang ở trạng thái Đang cắt (IN_PROGRESS).", 409);

        var (discAmt, discReason) = PayosHelper.RejectDiscount(req.DiscountAmount);

        booking.DiscountAmount = discAmt;
        booking.DiscountReason = discReason;
        booking.DiscountByUserId = discAmt > 0 ? currentUser.UserId : null;
        booking.FinalAmount = booking.Subtotal - discAmt;

        var (bkPayment, preOrderPayment, preOrder) = await FinalizeBookingAndPreOrderInTxAsync(
            booking, "CASH", null, currentUser.UserId, commPct, now, ct);

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        await notifier.NotifyBoardChangedAsync(branchId, new { branchId, bookingId = booking.BookingId, reason = "COMPLETED" }, ct);

        var preAmt = preOrder?.FinalAmount ?? 0;
        return new CreatePaymentResponse(
            "BOOKING", "CASH", "PAID",
            booking.FinalAmount + preAmt,
            booking.FinalAmount,
            preAmt,
            bkPayment.PaymentId,
            preOrderPayment?.PaymentId,
            booking.BookingId,
            preOrder?.OrderId,
            preOrder?.OrderCode,
            booking.CommissionAmount);
    }

    private async Task<CreatePaymentResponse> CreateBookingPayosAsync(CreatePaymentRequest req, int branchId, CancellationToken ct)
    {
        if (!req.BookingId.HasValue)
            throw new BusinessException("VALIDATION_ERROR", "Thiếu bookingId.");


        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingId == req.BookingId.Value, ct)
            ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);

        if (booking.BranchId != branchId)
            throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền thu tiền lịch của chi nhánh khác.", 403);
        if (booking.Status != "IN_PROGRESS" || !booking.BarberId.HasValue)
            throw new BusinessException("INVALID_BOOKING_STATUS", "Chỉ tạo mã PayOS cho lịch Đang cắt (IN_PROGRESS).", 409);

        var (discAmt, discReason) = PayosHelper.RejectDiscount(req.DiscountAmount);

        var serviceFinal = booking.Subtotal - discAmt;

        // Read-only stock check for attached active Lounge pre-order
        var preOrder = await db.Orders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.BookingId == booking.BookingId && (o.Status == "PREORDER_PENDING" || o.Status == "LOUNGE_SERVED"), ct);
        if (preOrder is not null)
            await VerifyPreOrderStockReadOnlyAsync(preOrder.OrderId, branchId, ct);

        var preAmt = preOrder?.FinalAmount ?? 0;
        var totalCharge = serviceFinal + preAmt;
        if (totalCharge <= 0)
            throw new BusinessException("PAYOS_ZERO_AMOUNT", "Số tiền thanh toán PayOS phải lớn hơn 0₫; vui lòng thu tiền mặt 0₫.");

        // KHÔNG ghi giảm giá xem trước vào booking: giảm giá nằm trong PayosPendingOrders và chỉ áp lên lịch khi webhook xác nhận.
        // Nếu ghi ở đây, booking.FinalAmount bị đổi trước khi khách trả; mở lại cửa sổ thu tiền sẽ hiện số đã giảm
        // trong khi backend tính lại từ Subtotal -> nút hiển thị 170.000đ nhưng ghi nhận 220.000đ.
        var discountByUserId = discAmt > 0 ? currentUser.UserId : (int?)null;

        var orderCode = PayosHelper.GenerateOrderCode();
        var link = await PayosHelper.CreateLinkAsync(
            httpClientFactory, config, env, orderCode, totalCharge, $"PBS {booking.BookingCode}", 30, ct);

        var entry = new PayosPendingEntry(
            orderCode, "BOOKING", branchId, currentUser.UserId,
            booking.BookingId, preOrder?.OrderId, booking.CustomerId,
            booking.Subtotal, discAmt, discReason, discountByUserId,
            totalCharge, null, link.ExpiresAt);
        await SavePendingAsync(entry, ct);

        return new CreatePaymentResponse(
            "BOOKING", "PAYOS", "PENDING",
            totalCharge, serviceFinal, preAmt,
            BookingId: booking.BookingId,
            OrderId: preOrder?.OrderId,
            OrderCode: preOrder?.OrderCode,
            PayosOrderCode: orderCode,
            CheckoutUrl: link.CheckoutUrl,
            QrCode: link.QrCode,
            ExpiresAt: link.ExpiresAt);
    }

    private async Task<CreatePaymentResponse> CollectPosCashAsync(CreatePaymentRequest req, int branchId, CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        await EnsureBranchOpenTodayAsync(branchId, today, ct);
        var (cartItems, subtotal) = await ResolvePosCartAsync(req.Items, branchId, ct);
        var (discAmt, discReason) = PayosHelper.RejectDiscount(req.DiscountAmount);
        var finalAmt = subtotal - discAmt;

        var (order, payment) = await FinalizePosOrderInTxAsync(
            branchId, currentUser.UserId, req.CustomerId, cartItems,
            subtotal, discAmt, discReason, discAmt > 0 ? currentUser.UserId : null, finalAmt,
            "CASH", null, now, ct);

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new CreatePaymentResponse(
            "POS", "CASH", "PAID", finalAmt, 0, finalAmt,
            PaymentId: payment.PaymentId, OrderId: order.OrderId, OrderCode: order.OrderCode);
    }

    private async Task<CreatePaymentResponse> CreatePosPayosAsync(CreatePaymentRequest req, int branchId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);

        await EnsureBranchOpenTodayAsync(branchId, today, ct);
        var (cartItems, subtotal) = await ResolvePosCartAsync(req.Items, branchId, ct);
        var (discAmt, discReason) = PayosHelper.RejectDiscount(req.DiscountAmount);
        var finalAmt = subtotal - discAmt;
        if (finalAmt <= 0)
            throw new BusinessException("PAYOS_ZERO_AMOUNT", "Số tiền thanh toán PayOS phải lớn hơn 0₫.");

        // Không ghi Order/Payment/kho khi tạo QR POS; chỉ lưu giỏ hàng vào PayosPendingOrders, gọi PayOS ngoài DB Tx
        var orderCode = PayosHelper.GenerateOrderCode();
        var link = await PayosHelper.CreateLinkAsync(
            httpClientFactory, config, env, orderCode, finalAmt, $"PBS POS {orderCode}", 15, ct);

        var entry = new PayosPendingEntry(
            orderCode, "POS", branchId, currentUser.UserId,
            null, null, req.CustomerId,
            subtotal, discAmt, discReason, discAmt > 0 ? currentUser.UserId : null,
            finalAmt, cartItems, link.ExpiresAt);
        await SavePendingAsync(entry, ct);

        return new CreatePaymentResponse(
            "POS", "PAYOS", "PENDING", finalAmt, 0, finalAmt,
            PayosOrderCode: orderCode, CheckoutUrl: link.CheckoutUrl, QrCode: link.QrCode, ExpiresAt: link.ExpiresAt);
    }

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-007
    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-008
    public async Task<PayosWebhookResponse> HandlePayosWebhookAsync(PayosWebhookRequest req, CancellationToken ct)
    {
        var checksumKey = config["PayOS:ChecksumKey"] ?? (env.IsDevelopment() ? "dev-checksum-key" : "");
        if (!PayosHelper.VerifyWebhookSignature(req.Data, req.Signature, checksumKey))
            throw new BusinessException("INVALID_WEBHOOK_SIGNATURE", "Chữ ký webhook PayOS không hợp lệ.", 401);

        if (!req.Success && req.Code != "00")
            return new PayosWebhookResponse(false, false, null, null);

        if (!req.Data.TryGetProperty("orderCode", out var ocEl) || !ocEl.TryGetInt64(out var orderCode))
            throw new BusinessException("VALIDATION_ERROR", "Thiếu orderCode trong webhook PayOS.");

        // Idempotency guard
        if (await db.Payments.AsNoTracking().AnyAsync(p => p.PayosOrderCode == orderCode, ct))
            return new PayosWebhookResponse(false, true, orderCode, null);

        var entry = await LoadPendingAsync(orderCode, ct);
        if (entry is null)
            return new PayosWebhookResponse(false, false, orderCode, null);

        // Số tiền PayOS báo đã thu phải đúng bằng số tiền của mã QR này (không tin booking.FinalAmount hiện tại).
        if (req.Data.TryGetProperty("amount", out var amtEl) && amtEl.TryGetDecimal(out var paidAmount)
            && paidAmount != entry.FinalAmount)
            throw new BusinessException("PAYOS_AMOUNT_MISMATCH",
                $"Số tiền PayOS ({paidAmount:N0}₫) không khớp đơn chờ ({entry.FinalAmount:N0}₫).", 409);

        var now = DateTime.Now;
        var commPct = await policies.GetIntAsync("BARBER_COMMISSION_PERCENT", 10, ct);

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (entry.Purpose == "BOOKING" && entry.BookingId.HasValue)
        {
            await LockBookingAsync(entry.BookingId.Value, ct);
            var booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingId == entry.BookingId.Value, ct)
                ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);
            if (booking.Status == "COMPLETED")
                return new PayosWebhookResponse(false, true, orderCode, "BOOKING");

            // Áp lại đúng giảm giá/số tiền của mã QR đã thanh toán: nếu nhân viên tạo QR lần 2 với mức giảm khác,
            // booking.FinalAmount trong DB đã bị ghi đè và sẽ không còn khớp số tiền khách thực trả.
            booking.DiscountAmount = entry.DiscountAmount;
            booking.DiscountReason = entry.DiscountReason;
            booking.DiscountByUserId = entry.DiscountByUserId;
            booking.FinalAmount = entry.Subtotal - entry.DiscountAmount;

            var (_, preOrderPayment, _) = await FinalizeBookingAndPreOrderInTxAsync(
                booking, "PAYOS", orderCode, entry.StaffUserId, commPct, now, ct);

            // Tổng ghi nhận phải bằng số tiền QR (Pre-order có thể đã đổi sau khi tạo QR) -> hủy cả giao dịch nếu lệch.
            var recorded = booking.FinalAmount + (preOrderPayment?.Amount ?? 0);
            if (recorded != entry.FinalAmount)
                throw new BusinessException("PAYOS_AMOUNT_MISMATCH",
                    $"Tổng ghi nhận ({recorded:N0}₫) khác số tiền khách đã trả ({entry.FinalAmount:N0}₫); cần xử lý thủ công.", 409);

            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            await RemovePendingAsync(orderCode, ct);
            await notifier.NotifyBoardChangedAsync(booking.BranchId, new { branchId = booking.BranchId, bookingId = booking.BookingId, reason = "COMPLETED" }, ct);
            return new PayosWebhookResponse(true, false, orderCode, "BOOKING");
        }

        if (entry.Purpose == "POS" && entry.PosItems is { Count: > 0 })
        {
            await FinalizePosOrderInTxAsync(
                entry.BranchId, entry.StaffUserId, entry.CustomerId, entry.PosItems,
                entry.Subtotal, entry.DiscountAmount, entry.DiscountReason, entry.DiscountByUserId, entry.FinalAmount,
                "PAYOS", orderCode, now, ct);
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            await RemovePendingAsync(orderCode, ct);
            return new PayosWebhookResponse(true, false, orderCode, "POS");
        }

        return new PayosWebhookResponse(false, false, orderCode, entry.Purpose);
    }

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-009
    public async Task<PayosOrderStatusDto> GetPayosStatusAsync(long orderCode, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PayosOrderCode == orderCode, ct);
        if (payment is not null)
        {
            return new PayosOrderStatusDto(orderCode, "PAID", payment.PaymentId, payment.BookingId, payment.OrderId, payment.PaidAt);
        }

        var entry = await LoadPendingAsync(orderCode, ct);
        if (entry is not null && entry.ExpiresAt > DateTime.Now)
        {
            return new PayosOrderStatusDto(orderCode, "PENDING", null, entry.BookingId, entry.PreOrderId, null);
        }

        return new PayosOrderStatusDto(orderCode, "EXPIRED", null, null, null, null);
    }

    public async Task<(List<PaymentItemDto> Items, int Total)> ListPaymentsAsync(
        int? branchId, DateOnly? fromDate, DateOnly? toDate, string? method, string? purpose, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var q = db.Payments.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
        {
            var myBranch = currentUser.BranchId ?? throw new BusinessException("FORBIDDEN_BRANCH", "Chưa gắn chi nhánh.", 403);
            q = q.Where(p => p.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            q = q.Where(p => p.BranchId == branchId.Value);
        }

        if (fromDate.HasValue) q = q.Where(p => (p.PaidAt ?? p.CreatedAt) >= fromDate.Value.ToDateTime(TimeOnly.MinValue));
        if (toDate.HasValue) q = q.Where(p => (p.PaidAt ?? p.CreatedAt) < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (!string.IsNullOrWhiteSpace(method)) q = q.Where(p => p.Method == method.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(purpose)) q = q.Where(p => p.Purpose == purpose.Trim().ToUpperInvariant());

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var brIds = rows.Select(r => r.BranchId).Distinct().ToList();
        var bkIds = rows.Where(r => r.BookingId.HasValue).Select(r => r.BookingId!.Value).Distinct().ToList();
        var ordIds = rows.Where(r => r.OrderId.HasValue).Select(r => r.OrderId!.Value).Distinct().ToList();

        var brMap = await db.Branches.AsNoTracking().Where(b => brIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var bkMap = bkIds.Count == 0
            ? new Dictionary<int, (string BookingCode, decimal DiscountAmount, string? DiscountReason, int? DiscountByUserId)>()
            : (await db.Bookings.AsNoTracking()
                .Where(b => bkIds.Contains(b.BookingId))
                .Select(b => new { b.BookingId, b.BookingCode, b.DiscountAmount, b.DiscountReason, b.DiscountByUserId })
                .ToListAsync(ct))
                .ToDictionary(b => b.BookingId, b => (b.BookingCode, b.DiscountAmount, b.DiscountReason, b.DiscountByUserId));
        var ordMap = ordIds.Count == 0
            ? new Dictionary<int, (string OrderCode, decimal DiscountAmount, string? DiscountReason, int? DiscountByUserId, int? StaffUserId)>()
            : (await db.Orders.AsNoTracking()
                .Where(o => ordIds.Contains(o.OrderId))
                .Select(o => new { o.OrderId, o.OrderCode, o.DiscountAmount, o.DiscountReason, o.DiscountByUserId, o.StaffUserId })
                .ToListAsync(ct))
                .ToDictionary(o => o.OrderId, o => (o.OrderCode, o.DiscountAmount, o.DiscountReason, o.DiscountByUserId, o.StaffUserId));

        var staffIds = rows.Select(r => r.CreatedByUserId)
            .Concat(bkMap.Values.Select(v => v.DiscountByUserId))
            .Concat(ordMap.Values.Select(v => v.DiscountByUserId))
            .Concat(ordMap.Values.Select(v => v.StaffUserId))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var staffMap = staffIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.AsNoTracking()
                .Where(u => staffIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var items = rows.Select(p =>
        {
            string? bookingCode = null;
            string? orderCode = null;
            decimal discountAmount = 0m;
            string? discountReason = null;
            int? actorId = p.CreatedByUserId;

            if (p.BookingId.HasValue && bkMap.TryGetValue(p.BookingId.Value, out var bk))
            {
                bookingCode = bk.BookingCode;
                discountAmount = bk.DiscountAmount;
                discountReason = bk.DiscountReason;
                actorId = bk.DiscountByUserId ?? actorId;
            }
            if (p.OrderId.HasValue && ordMap.TryGetValue(p.OrderId.Value, out var ord))
            {
                orderCode = ord.OrderCode;
                discountAmount = ord.DiscountAmount;
                discountReason = ord.DiscountReason;
                actorId = ord.DiscountByUserId ?? actorId ?? ord.StaffUserId;
            }

            return new PaymentItemDto(
                p.PaymentId, p.BranchId, brMap.GetValueOrDefault(p.BranchId, ""),
                p.BookingId, bookingCode,
                p.OrderId, orderCode,
                p.Purpose, p.Method, p.Status, p.Amount, p.PayosOrderCode, p.PaidAt, p.CreatedAt,
                discountAmount, discountReason,
                actorId.HasValue ? staffMap.GetValueOrDefault(actorId.Value) : null);
        }).ToList();
        return (items, total);
    }

    public async Task<(List<OrderListItemDto> Items, int Total)> ListOrdersAsync(
        int? orderId, int? branchId, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var showCost = currentUser.Role == "ADMIN";

        var q = db.Orders.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
        {
            var myBranch = currentUser.BranchId ?? throw new BusinessException("FORBIDDEN_BRANCH", "Chưa gắn chi nhánh.", 403);
            q = q.Where(o => o.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            q = q.Where(o => o.BranchId == branchId.Value);
        }

        if (orderId.HasValue) q = q.Where(o => o.OrderId == orderId.Value);
        if (fromDate.HasValue) q = q.Where(o => o.CreatedAt >= fromDate.Value.ToDateTime(TimeOnly.MinValue));
        if (toDate.HasValue) q = q.Where(o => o.CreatedAt < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(o => o.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        if (orderId.HasValue && rows.Count == 0)
            throw new BusinessException("ORDER_NOT_FOUND", "Không tìm thấy đơn hàng.", 404);

        var oIds = rows.Select(o => o.OrderId).ToList();
        var brIds = rows.Select(o => o.BranchId).Distinct().ToList();
        var stIds = rows.Where(o => o.StaffUserId.HasValue).Select(o => o.StaffUserId!.Value).Distinct().ToList();

        var itemsMap = oIds.Count == 0 ? [] : (await db.OrderItems.AsNoTracking().Where(oi => oIds.Contains(oi.OrderId)).ToListAsync(ct))
            .GroupBy(oi => oi.OrderId).ToDictionary(g => g.Key, g => g.ToList());
        var brMap = await db.Branches.AsNoTracking().Where(b => brIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var stMap = stIds.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => stIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var dtos = rows.Select(o => new OrderListItemDto(
            o.OrderId, o.OrderCode, o.BranchId, brMap.GetValueOrDefault(o.BranchId, ""),
            o.BookingId, o.StaffUserId, o.StaffUserId.HasValue ? stMap.GetValueOrDefault(o.StaffUserId.Value) : null,
            o.CustomerId, o.Status, o.Age18Confirmed, o.Subtotal, o.DiscountAmount, o.DiscountReason, o.FinalAmount, o.CreatedAt,
            (itemsMap.GetValueOrDefault(o.OrderId) ?? []).Select(oi => new OrderItemDetailDto(
                oi.ProductId, oi.ProductNameSnapshot, oi.Quantity, oi.UnitPrice, showCost ? oi.UnitCost : null, oi.PrepNote)).ToList())).ToList();
        return (dtos, total);
    }

    private async Task<(Payment BookingPayment, Payment? PreOrderPayment, Order? PreOrder)> FinalizeBookingAndPreOrderInTxAsync(
        Booking booking,
        string method,
        long? payosOrderCode,
        int staffUserId,
        int commissionPct,
        DateTime now,
        CancellationToken ct)
    {
        booking.Status = "COMPLETED";
        booking.CompletedAt = now;
        booking.CommissionPercentSnapshot = commissionPct;
        booking.CommissionAmount = Math.Floor(booking.FinalAmount * commissionPct / 100m);
        booking.UpdatedAt = now;

        var cust = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == booking.CustomerId, ct);
        if (cust is not null)
        {
            cust.CompletedBookingCount += 1;
            cust.UpdatedAt = now;
        }

        // Row 1: Payments(BOOKING) — BookingId NOT NULL, OrderId NULL (Exclusive Arc)
        var bkPayment = new Payment
        {
            BranchId = booking.BranchId,
            BookingId = booking.BookingId,
            OrderId = null,
            Purpose = "BOOKING",
            Method = method,
            Status = "PAID",
            Amount = booking.FinalAmount,
            PayosOrderCode = payosOrderCode,
            PaidAt = now,
            CreatedByUserId = staffUserId,
            CreatedAt = now
        };
        db.Payments.Add(bkPayment);

        // Attached active Lounge Pre-order? Finalize atomically + deduct stock + Row 2 Payments(POS)
        Payment? preOrderPayment = null;
        var preOrder = await db.Orders.FirstOrDefaultAsync(
            o => o.BookingId == booking.BookingId && (o.Status == "PREORDER_PENDING" || o.Status == "LOUNGE_SERVED"), ct);

        if (preOrder is not null)
        {
            var orderItems = await db.OrderItems.Where(oi => oi.OrderId == preOrder.OrderId).ToListAsync(ct);
            var prodIds = orderItems.Select(oi => oi.ProductId).ToList();
            await db.LockBranchInventoryAsync(preOrder.BranchId, prodIds, ct);
            var invs = await db.BranchInventories
                .Where(bi => bi.BranchId == preOrder.BranchId && prodIds.Contains(bi.ProductId))
                .ToDictionaryAsync(bi => bi.ProductId, ct);

            foreach (var item in orderItems)
            {
                if (!invs.TryGetValue(item.ProductId, out var inv) || inv.StockQuantity < item.Quantity)
                    throw new BusinessException("INSUFFICIENT_STOCK", $"Món \"{item.ProductNameSnapshot}\" không đủ tồn kho; vui lòng bỏ món khỏi Pre-order trước khi thu tiền.", 409);

                inv.StockQuantity -= item.Quantity;
                inv.UpdatedAt = now;
                db.InventoryTransactions.Add(new InventoryTransaction
                {
                    BranchId = preOrder.BranchId,
                    ProductId = item.ProductId,
                    Type = "SALE",
                    QuantityDelta = -item.Quantity,
                    ReferenceCode = preOrder.OrderCode,
                    Note = "Bán lẻ Lounge pre-order",
                    PerformedByUserId = staffUserId,
                    CreatedAt = now
                });
            }

            preOrder.Status = "COMPLETED";
            preOrder.StaffUserId = staffUserId;

            // Row 2: Payments(POS) — BookingId NULL, OrderId NOT NULL (Exclusive Arc, PayosOrderCode NULL to avoid unique clash with Row 1)
            preOrderPayment = new Payment
            {
                BranchId = preOrder.BranchId,
                BookingId = null,
                OrderId = preOrder.OrderId,
                Purpose = "POS",
                Method = method,
                Status = "PAID",
                Amount = preOrder.FinalAmount,
                PayosOrderCode = null,
                PaidAt = now,
                CreatedByUserId = staffUserId,
                CreatedAt = now
            };
            db.Payments.Add(preOrderPayment);
        }

        await db.SaveChangesAsync(ct);
        return (bkPayment, preOrderPayment, preOrder);
    }

    private async Task<(Order Order, Payment Payment)> FinalizePosOrderInTxAsync(
        int branchId,
        int staffUserId,
        int? customerId,
        List<CachedPosItem> items,
        decimal subtotal,
        decimal discountAmount,
        string? discountReason,
        int? discountByUserId,
        decimal finalAmount,
        string method,
        long? payosOrderCode,
        DateTime now,
        CancellationToken ct)
    {
        var prodIds = items.Select(i => i.ProductId).ToList();
        await db.LockBranchInventoryAsync(branchId, prodIds, ct);
        var invs = await db.BranchInventories
            .Where(bi => bi.BranchId == branchId && prodIds.Contains(bi.ProductId))
            .ToDictionaryAsync(bi => bi.ProductId, ct);

        foreach (var item in items)
        {
            if (!invs.TryGetValue(item.ProductId, out var inv) || inv.StockQuantity < item.Quantity)
                throw new BusinessException("INSUFFICIENT_STOCK", $"Sản phẩm \"{item.ProductName}\" không đủ tồn kho.", 409);
            inv.StockQuantity -= item.Quantity;
            inv.UpdatedAt = now;
        }

        var orderCode = $"ORD-{now:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}";
        var order = new Order
        {
            OrderCode = orderCode,
            BranchId = branchId,
            BookingId = null,
            StaffUserId = staffUserId,
            CustomerId = customerId,
            Status = "COMPLETED",
            Age18Confirmed = false,
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            DiscountReason = discountReason,
            DiscountByUserId = discountByUserId,
            FinalAmount = finalAmount,
            CreatedAt = now
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        foreach (var item in items)
        {
            db.OrderItems.Add(new OrderItem
            {
                OrderId = order.OrderId,
                ProductId = item.ProductId,
                ProductNameSnapshot = item.ProductName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                UnitCost = item.UnitCost
            });
            db.InventoryTransactions.Add(new InventoryTransaction
            {
                BranchId = branchId,
                ProductId = item.ProductId,
                Type = "SALE",
                QuantityDelta = -item.Quantity,
                ReferenceCode = order.OrderCode,
                Note = "Bán lẻ POS tại quầy",
                PerformedByUserId = staffUserId,
                CreatedAt = now
            });
        }

        var payment = new Payment
        {
            BranchId = branchId,
            BookingId = null,
            OrderId = order.OrderId,
            Purpose = "POS",
            Method = method,
            Status = "PAID",
            Amount = finalAmount,
            PayosOrderCode = payosOrderCode,
            PaidAt = now,
            CreatedByUserId = staffUserId,
            CreatedAt = now
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        return (order, payment);
    }

    private async Task EnsureBranchOpenTodayAsync(int branchId, DateOnly today, CancellationToken ct)
    {
        var closure = await db.BranchClosures.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClosureDate <= today && c.ClosureEndDate >= today && (c.BranchId == null || c.BranchId == branchId), ct);
        if (closure is not null)
            throw new BusinessException("BRANCH_CLOSED", $"Chi nhánh đóng cửa hôm nay: {closure.Reason}.");
    }

    private async Task<(List<CachedPosItem> Items, decimal Subtotal)> ResolvePosCartAsync(
        List<PosCartItemRequest>? items, int branchId, CancellationToken ct)
    {
        if (items is null || items.Count == 0 || items.Any(i => i.Quantity <= 0))
            throw new BusinessException("VALIDATION_ERROR", "Giỏ hàng POS phải có ít nhất 1 sản phẩm hợp lệ.");

        var merged = items.GroupBy(i => i.ProductId).Select(g => (ProductId: g.Key, Quantity: g.Sum(x => x.Quantity))).ToList();
        var ids = merged.Select(m => m.ProductId).ToList();
        var prods = await db.Products.AsNoTracking().Where(p => ids.Contains(p.ProductId) && p.IsActive).ToDictionaryAsync(p => p.ProductId, ct);
        if (prods.Count != ids.Count)
            throw new BusinessException("PRODUCT_NOT_FOUND", "Một hoặc nhiều sản phẩm không tồn tại hoặc đã ngừng bán.", 404);

        var invs = await db.BranchInventories.AsNoTracking()
            .Where(bi => bi.BranchId == branchId && ids.Contains(bi.ProductId))
            .ToDictionaryAsync(bi => bi.ProductId, bi => bi.StockQuantity, ct);

        var result = new List<CachedPosItem>(merged.Count);
        decimal sub = 0;
        foreach (var (pid, qty) in merged)
        {
            var prod = prods[pid];
            if (invs.GetValueOrDefault(pid, 0) < qty)
                throw new BusinessException("INSUFFICIENT_STOCK", $"Sản phẩm \"{prod.Name}\" không đủ tồn kho.", 409);
            result.Add(new CachedPosItem(prod.ProductId, prod.Name, qty, prod.UnitPrice, prod.CostPrice));
            sub += prod.UnitPrice * qty;
        }
        return (result, sub);
    }

    private async Task VerifyPreOrderStockReadOnlyAsync(int orderId, int branchId, CancellationToken ct)
    {
        var items = await db.OrderItems.AsNoTracking().Where(oi => oi.OrderId == orderId).ToListAsync(ct);
        var pids = items.Select(i => i.ProductId).ToList();
        var invs = await db.BranchInventories.AsNoTracking()
            .Where(bi => bi.BranchId == branchId && pids.Contains(bi.ProductId))
            .ToDictionaryAsync(bi => bi.ProductId, bi => bi.StockQuantity, ct);
        foreach (var item in items)
        {
            if (invs.GetValueOrDefault(item.ProductId, 0) < item.Quantity)
                throw new BusinessException("INSUFFICIENT_STOCK", $"Món \"{item.ProductNameSnapshot}\" trong Pre-order không đủ tồn kho.", 409);
        }
    }
}
