using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Bookings;

namespace Pbs.Api.Features.Reception;

public sealed class ReceptionQueryService(
    AppDbContext db,
    PolicyService policies,
    CurrentUser currentUser)
{
    private static readonly string[] OpenStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-001
    public async Task<ConsoleBoardResponse> GetBoardAsync(
        DateOnly? date,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? branchId,
        CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        if (currentUser.Role == "BARBER")
        {
            var from = fromDate ?? date ?? today;
            var to = toDate ?? from;
            var startDt = from.ToDateTime(TimeOnly.MinValue);
            var endDt = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var ids = await db.Bookings.AsNoTracking()
                .Where(b => b.BarberId == currentUser.UserId && b.StartAt >= startDt && b.StartAt < endDt)
                .OrderBy(b => b.StartAt)
                .Select(b => b.BookingId)
                .ToListAsync(ct);

            var cards = await BuildCardsAsync(ids, now, ct);
            return new ConsoleBoardResponse("BARBER", null, new BarberBoardResponse(currentUser.UserId, from, to, cards));
        }

        var targetBranchId = ResolveTargetBranchId(branchId);
        var branch = await db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.BranchId == targetBranchId, ct)
            ?? throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh.", 404);

        var targetDate = date ?? today;
        var dayStart = targetDate.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var dayIds = await db.Bookings.AsNoTracking()
            .Where(b => b.BranchId == targetBranchId
                && ((b.StartAt >= dayStart && b.StartAt < dayEnd)
                    || (targetDate == today && OpenStatuses.Contains(b.Status))))
            .Select(b => b.BookingId)
            .ToListAsync(ct);

        var allCards = await BuildCardsAsync(dayIds, now, ct);

        var pending = allCards.Where(c => c.Status == "PENDING_CONFIRMATION").OrderBy(c => c.CreatedAt).ToList();
        var checkedIn = allCards.Where(c => c.Status == "CHECKED_IN").OrderBy(c => c.CheckedInAt ?? c.CreatedAt).ToList();
        var inProgress = allCards.Where(c => c.Status == "IN_PROGRESS").OrderBy(c => c.StartAt).ToList();
        var confirmed = allCards.Where(c => c.Status == "CONFIRMED").OrderBy(c => c.StartAt).ToList();

        var hangingCount = await db.Bookings.AsNoTracking()
            .CountAsync(b => b.BranchId == targetBranchId && OpenStatuses.Contains(b.Status) && b.EndAt < now, ct);

        // Barbers in branch + busy status
        var rawBarbers = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where b.IsWorking && u.IsActive && u.Role == "BARBER" && u.BranchId == targetBranchId
            orderby u.FullName
            select new { b.BarberId, u.FullName, b.TierLevel }
        ).ToListAsync(ct);

        var barberIds = rawBarbers.Select(b => b.BarberId).ToList();
        var bSvcs = barberIds.Count == 0
            ? []
            : await db.BarberServices.AsNoTracking()
                .Where(bs => barberIds.Contains(bs.BarberId))
                .ToListAsync(ct);

        var activeByBarber = inProgress
            .Where(c => c.BarberId.HasValue)
            .GroupBy(c => c.BarberId!.Value)
            .ToDictionary(g => g.Key, g => g.First().BookingCode);

        var barbers = rawBarbers.Select(rb => new BoardBarberDto(
            rb.BarberId,
            rb.FullName,
            rb.TierLevel,
            activeByBarber.ContainsKey(rb.BarberId),
            activeByBarber.GetValueOrDefault(rb.BarberId),
            bSvcs.Where(x => x.BarberId == rb.BarberId).Select(x => x.ServiceId).ToList())).ToList();

        // Human-in-the-loop Early Pull-Up suggestions (§3.10) — strictly read-only
        var suggestions = new List<EarlyPullUpSuggestionDto>();
        var suggestedBookings = new HashSet<int>();
        foreach (var freeBarber in barbers.Where(b => !b.IsBusy))
        {
            var skillSet = freeBarber.ServiceIds.ToHashSet();
            var match = checkedIn
                .Where(c => !suggestedBookings.Contains(c.BookingId)
                    && c.Services.All(s => skillSet.Contains(s.ServiceId)))
                .OrderByDescending(c => c.BarberId == freeBarber.BarberId)
                .ThenBy(c => c.CheckedInAt ?? c.CreatedAt)
                .FirstOrDefault();

            if (match is not null)
            {
                suggestedBookings.Add(match.BookingId);
                var reason = match.BarberId == freeBarber.BarberId
                    ? "Khách đặt đích danh thợ này và đã check-in."
                    : "Thợ đang trống ghế, phù hợp kỹ năng và khách chờ lâu nhất.";
                suggestions.Add(new EarlyPullUpSuggestionDto(
                    freeBarber.BarberId,
                    freeBarber.FullName,
                    match.BookingId,
                    match.BookingCode,
                    match.CustomerName,
                    match.CheckedInAt ?? match.CreatedAt,
                    reason));
            }
        }

        // Báo trùng giờ cho lịch chờ duyệt (chỉ đọc): trùng lịch đã khóa, trùng lịch chờ khác, thợ rảnh để đổi
        var pendingConflicts = BuildPendingConflicts(pending, allCards, barbers);

        // Shift handover note for today (§3.12)
        HandoverNoteDto? handover = null;
        if (branch.HandoverDate == today && !string.IsNullOrWhiteSpace(branch.HandoverNote))
        {
            var uids = new[] { branch.HandoverByUserId, branch.HandoverAckByUserId }
                .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            var uMap = uids.Count == 0
                ? []
                : await db.Users.AsNoTracking()
                    .Where(u => uids.Contains(u.UserId))
                    .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

            handover = new HandoverNoteDto(
                branch.HandoverNote,
                today,
                branch.HandoverByUserId,
                branch.HandoverByUserId.HasValue ? uMap.GetValueOrDefault(branch.HandoverByUserId.Value) : null,
                branch.HandoverAckByUserId,
                branch.HandoverAckByUserId.HasValue ? uMap.GetValueOrDefault(branch.HandoverAckByUserId.Value) : null,
                branch.HandoverAckByUserId.HasValue);
        }

        var board = new ReceptionBoardResponse(
            branch.BranchId,
            branch.Name,
            targetDate,
            branch.WalkInPausedDate == today,
            handover,
            hangingCount,
            pending,
            checkedIn,
            inProgress,
            confirmed,
            barbers,
            suggestions,
            pendingConflicts);

        return new ConsoleBoardResponse("RECEPTION", board, null);
    }

    private static readonly string[] LockedStatuses = ["CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    private static bool Overlaps(ConsoleBookingCardDto a, ConsoleBookingCardDto b) =>
        a.StartAt < b.EndAt && a.EndAt > b.StartAt;

    private static ConflictBookingDto ToConflict(ConsoleBookingCardDto c) =>
        new(c.BookingId, c.BookingCode, c.CustomerName, c.Status, c.StartAt, c.EndAt);

    private static List<PendingConflictDto> BuildPendingConflicts(
        List<ConsoleBookingCardDto> pending,
        List<ConsoleBookingCardDto> allCards,
        List<BoardBarberDto> barbers)
    {
        var locked = allCards.Where(c => LockedStatuses.Contains(c.Status) && c.BarberId.HasValue).ToList();
        var result = new List<PendingConflictDto>(pending.Count);

        foreach (var p in pending)
        {
            // 1. Trùng với lịch đã khóa của cùng thợ (đúng điều kiện CONFIRM sẽ chặn)
            var lockedHits = p.BarberId.HasValue
                ? locked.Where(l => l.BarberId == p.BarberId && l.BookingId != p.BookingId && Overlaps(l, p))
                    .OrderBy(l => l.StartAt).Select(ToConflict).ToList()
                : [];

            // 2. Trùng với lịch chờ khác cùng thợ (chỉ duyệt được một trong hai)
            var pendingHits = p.BarberId.HasValue
                ? pending.Where(o => o.BookingId != p.BookingId && o.BarberId == p.BarberId && Overlaps(o, p))
                    .OrderBy(o => o.StartAt).Select(ToConflict).ToList()
                : [];

            // 3. Thợ còn rảnh giờ này, đủ kỹ năng (để gợi ý đổi thợ / xem sức chứa lịch chưa gán)
            var svcIds = p.Services.Select(s => s.ServiceId).ToList();
            var free = barbers
                .Where(b => b.BarberId != p.BarberId
                    && svcIds.All(b.ServiceIds.Contains)
                    && !locked.Any(l => l.BarberId == b.BarberId && l.BookingId != p.BookingId && Overlaps(l, p)))
                .Select(b => new FreeBarberSuggestionDto(b.BarberId, b.FullName, b.TierLevel))
                .ToList();

            // Lịch đã chọn đích danh thợ và đang rảnh: vẫn trả danh sách để UI biết "không có xung đột"
            if (p.BarberId.HasValue && lockedHits.Count == 0 && pendingHits.Count == 0)
                free = [];

            result.Add(new PendingConflictDto(p.BookingId, lockedHits, pendingHits, free));
        }

        return result;
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-002
    public async Task<(List<ConsoleBookingCardDto> Items, int Total)> SearchBookingsAsync(
        int? branchId,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? status,
        string? phone,
        int? barberId,
        bool hangingOnly,
        int page,
        int pageSize,
        CancellationToken ct,
        string? source = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var now = DateTime.Now;

        var q = db.Bookings.AsNoTracking().AsQueryable();

        if (currentUser.Role != "ADMIN")
        {
            var myBranch = RequireOwnBranchId(branchId);
            q = q.Where(b => b.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            q = q.Where(b => b.BranchId == branchId.Value);
        }

        if (fromDate.HasValue)
            q = q.Where(b => b.StartAt >= fromDate.Value.ToDateTime(TimeOnly.MinValue));
        if (toDate.HasValue)
            q = q.Where(b => b.StartAt < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(b => b.Status == status.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(source))
        {
            var src = source.Trim().ToUpperInvariant();
            if (src == "ONLINE")
                q = q.Where(b => b.BookingSource == "ONLINE_GUEST" || b.BookingSource == "ONLINE_CUSTOMER");
            else
                q = q.Where(b => b.BookingSource == src);
        }
        if (barberId.HasValue)
            q = q.Where(b => b.BarberId == barberId.Value);
        if (hangingOnly)
            q = q.Where(b => OpenStatuses.Contains(b.Status) && b.EndAt < now);

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var p = phone.Trim();
            var matchingCustIds = await (
                from c in db.Customers.AsNoTracking()
                join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
                from u in uj.DefaultIfEmpty()
                where (c.GuestMobilePhone != null && c.GuestMobilePhone.Contains(p))
                    || (u != null && u.MobilePhone.Contains(p))
                select c.CustomerId
            ).ToListAsync(ct);
            q = q.Where(b => matchingCustIds.Contains(b.CustomerId));
        }

        var total = await q.CountAsync(ct);
        var ids = await q.OrderByDescending(b => b.StartAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => b.BookingId)
            .ToListAsync(ct);

        var items = await BuildCardsAsync(ids, now, ct);
        return (items, total);
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-003
    public async Task<ConsoleBookingDetailDto> GetBookingDetailAsync(int bookingId, CancellationToken ct)
    {
        var now = DateTime.Now;
        var booking = await db.Bookings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.BookingId == bookingId, ct)
            ?? throw new BusinessException("BOOKING_NOT_FOUND", "Không tìm thấy lịch hẹn.", 404);

        EnsureBranchScope(booking.BranchId);

        if (currentUser.Role == "BARBER" && booking.BarberId != currentUser.UserId)
            throw new BusinessException("FORBIDDEN", "Thợ chỉ được xem chi tiết lịch hẹn gán cho mình.", 403);

        var cards = await BuildCardsAsync([bookingId], now, ct);
        var card = cards[0];

        var canEditNote = currentUser.Role == "BARBER"
            && booking.BarberId == currentUser.UserId
            && (booking.Status == "IN_PROGRESS"
                || (booking.Status == "COMPLETED" && booking.CompletedAt.HasValue && (now - booking.CompletedAt.Value).TotalHours <= 24));

        // 3-5 most recent chain-wide COMPLETED bookings with BarberNote
        var historyRaw = await db.Bookings.AsNoTracking()
            .Where(b => b.CustomerId == booking.CustomerId
                && b.Status == "COMPLETED"
                && b.BarberNote != null
                && b.BarberNote != "")
            .OrderByDescending(b => b.CompletedAt ?? b.StartAt)
            .Take(5)
            .Select(b => new { b.BookingId, b.BookingCode, b.BranchId, b.BarberId, b.CompletedAt, b.BarberNote })
            .ToListAsync(ct);

        var hBranchIds = historyRaw.Select(h => h.BranchId).Distinct().ToList();
        var hBarberIds = historyRaw.Where(h => h.BarberId.HasValue).Select(h => h.BarberId!.Value).Distinct().ToList();
        var branchMap = hBranchIds.Count == 0
            ? []
            : await db.Branches.AsNoTracking().Where(b => hBranchIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var barberMap = hBarberIds.Count == 0
            ? []
            : await db.Users.AsNoTracking().Where(u => hBarberIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var history = historyRaw.Select(h => new BarberNoteHistoryItemDto(
            h.BookingId,
            h.BookingCode,
            branchMap.GetValueOrDefault(h.BranchId, ""),
            h.BarberId.HasValue ? barberMap.GetValueOrDefault(h.BarberId.Value) : null,
            h.CompletedAt,
            h.BarberNote!)).ToList();

        return new ConsoleBookingDetailDto(card, canEditNote, history);
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-002
    public async Task<List<ConsoleCustomerItemDto>> SearchCustomersAsync(string? query, CancellationToken ct)
    {
        var now = DateTime.Now;
        var q = query?.Trim() ?? "";
        var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
        var since = now.AddDays(-windowDays);

        var raw = await (
            from c in db.Customers.AsNoTracking()
            join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
            from u in uj.DefaultIfEmpty()
            where string.IsNullOrEmpty(q)
                || (c.GuestMobilePhone != null && c.GuestMobilePhone.Contains(q))
                || (c.GuestFullName != null && c.GuestFullName.Contains(q))
                || (u != null && (u.MobilePhone.Contains(q) || u.FullName.Contains(q)))
            orderby c.UpdatedAt descending
            select new
            {
                c.CustomerId,
                c.UserId,
                FullName = u != null ? u.FullName : (c.GuestFullName ?? ""),
                MobilePhone = u != null ? u.MobilePhone : (c.GuestMobilePhone ?? ""),
                c.CompletedBookingCount,
                c.BlockedUntilAt,
                c.AllergyTags,
                c.AllergyNote
            }
        ).Take(20).ToListAsync(ct);

        if (raw.Count == 0) return [];
        var cIds = raw.Select(r => r.CustomerId).ToList();

        var violations = await db.Violations.AsNoTracking()
            .Where(v => cIds.Contains(v.CustomerId) && !v.IsExcused && v.CreatedAt >= since)
            .GroupBy(v => v.CustomerId)
            .Select(g => new { CustomerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Count, ct);

        var recentBookingRows = await db.Bookings.AsNoTracking()
            .Where(b => cIds.Contains(b.CustomerId))
            .OrderByDescending(b => b.StartAt)
            .Select(b => new { b.BookingId, b.CustomerId, b.BarberNote, b.Status })
            .ToListAsync(ct);

        var selectedIds = recentBookingRows
            .GroupBy(b => b.CustomerId)
            .SelectMany(g => g.Take(5).Select(x => x.BookingId))
            .ToList();
        var cardMap = (await BuildCardsAsync(selectedIds, now, ct)).ToDictionary(c => c.BookingId);

        return raw.Select(r =>
        {
            var vCount = violations.GetValueOrDefault(r.CustomerId, 0);
            var custRecentIds = recentBookingRows.Where(b => b.CustomerId == r.CustomerId).Take(5).Select(b => b.BookingId);
            var recentCards = custRecentIds.Where(cardMap.ContainsKey).Select(id => cardMap[id]).ToList();
            var latestNote = recentBookingRows
                .Where(b => b.CustomerId == r.CustomerId && b.Status == "COMPLETED" && !string.IsNullOrWhiteSpace(b.BarberNote))
                .Select(b => b.BarberNote)
                .FirstOrDefault();

            return new ConsoleCustomerItemDto(
                r.CustomerId,
                r.UserId,
                r.FullName,
                r.MobilePhone,
                r.UserId.HasValue && r.CompletedBookingCount >= 1 && vCount == 0,
                r.CompletedBookingCount,
                vCount,
                r.BlockedUntilAt,
                r.AllergyTags,
                r.AllergyNote,
                latestNote,
                recentCards);
        }).ToList();
    }

    public async Task<List<ConsoleBookingCardDto>> BuildCardsAsync(List<int> bookingIds, DateTime now, CancellationToken ct)
    {
        if (bookingIds.Count == 0) return [];

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => bookingIds.Contains(b.BookingId))
            .ToListAsync(ct);

        var branchIds = bookings.Select(b => b.BranchId).Distinct().ToList();
        var custIds = bookings.Select(b => b.CustomerId).Distinct().ToList();
        var barberIds = bookings.Where(b => b.BarberId.HasValue).Select(b => b.BarberId!.Value).Distinct().ToList();

        var branches = await db.Branches.AsNoTracking()
            .Where(b => branchIds.Contains(b.BranchId))
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var customers = await (
            from c in db.Customers.AsNoTracking()
            join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
            from u in uj.DefaultIfEmpty()
            where custIds.Contains(c.CustomerId)
            select new
            {
                c.CustomerId,
                c.UserId,
                FullName = u != null ? u.FullName : (c.GuestFullName ?? "Khách"),
                Phone = u != null ? u.MobilePhone : (c.GuestMobilePhone ?? ""),
                c.CompletedBookingCount,
                c.AllergyTags,
                c.AllergyNote
            }
        ).ToDictionaryAsync(x => x.CustomerId, ct);

        var barbers = barberIds.Count == 0
            ? []
            : await db.Users.AsNoTracking()
                .Where(u => barberIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var bServices = await db.BookingServices.AsNoTracking()
            .Where(bs => bookingIds.Contains(bs.BookingId))
            .ToListAsync(ct);

        var svcIds = bServices.Select(bs => bs.ServiceId).Distinct().ToList();
        var svcChem = svcIds.Count == 0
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
        var prodAge = prodIds.Count == 0
            ? []
            : await db.Products.AsNoTracking()
                .Where(p => prodIds.Contains(p.ProductId))
                .ToDictionaryAsync(p => p.ProductId, p => p.RequiresAge18, ct);

        var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
        var confirmExpireMins = await policies.GetIntAsync("GUEST_CONFIRM_EXPIRE_MINUTES", 30, ct);
        var guestGraceMins = await policies.GetIntAsync("NOSHOW_ALERT_MINUTES", 10, ct);
        var custGraceMins = await policies.GetIntAsync("GRACE_PERIOD_CUSTOMER_MINUTES", 15, ct);

        var activeViols = await db.Violations.AsNoTracking()
            .Where(v => custIds.Contains(v.CustomerId) && !v.IsExcused && v.CreatedAt >= now.AddDays(-windowDays))
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new { v.CustomerId, v.ViolationType })
            .ToListAsync(ct);

        var activeViolStats = activeViols
            .GroupBy(v => v.CustomerId)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), LastType: g.First().ViolationType));

        var orderMap = orders.GroupBy(o => o.BookingId!.Value).ToDictionary(g => g.Key, g => g.First());
        var byId = bookings.ToDictionary(b => b.BookingId);

        var list = new List<ConsoleBookingCardDto>(bookingIds.Count);
        foreach (var id in bookingIds)
        {
            if (!byId.TryGetValue(id, out var b)) continue;
            customers.TryGetValue(b.CustomerId, out var cust);

            var svcs = bServices.Where(bs => bs.BookingId == b.BookingId)
                .Select(bs => new BookingServiceDto(
                    bs.ServiceId,
                    bs.ServiceNameSnapshot,
                    bs.DurationMinutesSnapshot,
                    bs.UnitPrice,
                    svcChem.GetValueOrDefault(bs.ServiceId)))
                .ToList();

            var hasChem = svcs.Any(s => s.HasChemical);
            var hasAllergy = cust is not null
                && (!string.IsNullOrWhiteSpace(cust.AllergyTags) || !string.IsNullOrWhiteSpace(cust.AllergyNote));
            activeViolStats.TryGetValue(b.CustomerId, out var violStat);
            var isRegular = cust is not null && cust.CompletedBookingCount >= 1 && violStat.Count == 0;

            var grace = b.BookingSource == "ONLINE_CUSTOMER" ? custGraceMins : guestGraceMins;
            var isOverdueConfirm = b.Status == "PENDING_CONFIRMATION" && (now - b.CreatedAt).TotalMinutes > confirmExpireMins;
            var isOverdueGrace = b.Status == "CONFIRMED" && (now - b.StartAt).TotalMinutes > grace;

            PreOrderSummaryDto? preOrder = null;
            if (orderMap.TryGetValue(b.BookingId, out var ord))
            {
                var oItems = orderItems.Where(oi => oi.OrderId == ord.OrderId)
                    .Select(oi => new PreOrderItemDto(
                        oi.ProductId, oi.ProductNameSnapshot, oi.Quantity, oi.UnitPrice, oi.PrepNote, prodAge.GetValueOrDefault(oi.ProductId)))
                    .ToList();
                preOrder = new PreOrderSummaryDto(
                    ord.OrderId, ord.OrderCode, ord.Status, ord.Age18Confirmed, ord.Subtotal, ord.FinalAmount, oItems);
            }

            list.Add(new ConsoleBookingCardDto(
                b.BookingId,
                b.BookingCode,
                b.GroupCode,
                b.BranchId,
                branches.GetValueOrDefault(b.BranchId, ""),
                b.CustomerId,
                cust?.FullName ?? "Khách",
                cust?.Phone ?? "",
                isRegular,
                violStat.Count,
                violStat.LastType,
                b.BarberId,
                b.BarberId.HasValue ? barbers.GetValueOrDefault(b.BarberId.Value) : null,
                b.BookingSource,
                b.Status,
                b.StartAt,
                b.EndAt,
                b.TotalDurationMinutes,
                b.FinalAmount,
                b.CustomerNote,
                b.BarberNote,
                hasChem && hasAllergy,
                cust?.AllergyTags,
                cust?.AllergyNote,
                b.ChemicalAlertAck,
                isOverdueConfirm,
                isOverdueGrace,
                b.ConfirmedAt,
                b.CheckedInAt,
                b.CompletedAt,
                b.CreatedAt,
                svcs,
                preOrder));
        }

        return list;
    }

    private int ResolveTargetBranchId(int? requestedBranchId)
    {
        if (currentUser.Role == "ADMIN")
        {
            if (requestedBranchId.HasValue) return requestedBranchId.Value;
            return db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).Select(b => b.BranchId).FirstOrDefault();
        }
        return RequireOwnBranchId(requestedBranchId);
    }

    private int RequireOwnBranchId(int? requestedBranchId)
    {
        var own = currentUser.BranchId
            ?? throw new BusinessException("BRANCH_ACCESS_DENIED", "Tài khoản chưa được gắn chi nhánh.", 403);
        if (requestedBranchId.HasValue && requestedBranchId.Value != own)
            throw new BusinessException("BRANCH_ACCESS_DENIED", "Bạn không có quyền truy cập chi nhánh khác.", 403);
        return own;
    }

    private void EnsureBranchScope(int branchId)
    {
        if (currentUser.Role == "ADMIN") return;
        if (currentUser.BranchId != branchId)
            throw new BusinessException("BRANCH_ACCESS_DENIED", "Bạn không có quyền truy cập dữ liệu của chi nhánh này.", 403);
    }
}
