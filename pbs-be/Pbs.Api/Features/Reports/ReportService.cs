using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;

namespace Pbs.Api.Features.Reports;

public sealed class ReportService(AppDbContext db, CurrentUser currentUser, PolicyService policyService)
{
    private const int MaxRangeDays = 365;

    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-001
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-002
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-003
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-004
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-005
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-006
    public async Task<object> GetManagementReportAsync(
        string? type,
        DateOnly? from,
        DateOnly? to,
        int? branchId,
        string? period,
        CancellationToken ct = default)
    {
        var scopedBranchId = ResolveManagementBranchId(branchId);
        var normalizedType = (type ?? "dashboard").Trim().ToLowerInvariant();

        return normalizedType switch
        {
            "dashboard" => await GetDashboardAsync(scopedBranchId, ct),
            "cashflow" => await GetCashflowAsync(scopedBranchId, from, to, ct),
            "revenue" => await GetRevenueAsync(scopedBranchId, from, to, ct),
            "revenue-detail" => await GetRevenueDetailAsync(scopedBranchId, from, to, ct),
            "payroll" => await GetPayrollAsync(scopedBranchId, from, to, ct),
            "productivity" => await GetProductivityAsync(scopedBranchId, from, to, ct),
            "leaderboard" => await GetManagementLeaderboardAsync(scopedBranchId, period, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Loại báo cáo không hợp lệ (chỉ hỗ trợ dashboard, cashflow, revenue, revenue-detail, payroll, productivity, leaderboard).", 400)
        };
    }

    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-001
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-007
    // @ears .sdd/features/feat-008-reports-leaderboard/SPEC.md#REQ-008
    public async Task<object> GetBarberReportAsync(
        string? type,
        DateOnly? from,
        DateOnly? to,
        string? period,
        CancellationToken ct = default)
    {
        var normalizedType = (type ?? "commissions").Trim().ToLowerInvariant();

        return normalizedType switch
        {
            "commissions" => await GetBarberCommissionsAsync(from, to, ct),
            "leaderboard" => await GetBarberLeaderboardAsync(period, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Loại báo cáo thợ không hợp lệ (chỉ hỗ trợ commissions, leaderboard).", 400)
        };
    }

    private int? ResolveManagementBranchId(int? requestedBranchId)
    {
        if (currentUser.Role == "ADMIN") return requestedBranchId;

        var ownBranchId = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản quản lý chưa được gán chi nhánh.", 403);

        if (requestedBranchId.HasValue && requestedBranchId.Value != ownBranchId)
            throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền truy cập báo cáo của chi nhánh khác.", 403);

        return ownBranchId;
    }

    private static (DateOnly From, DateOnly To, DateTime StartDt, DateTime EndExclusiveDt) ResolveDateRange(
        DateOnly? from, DateOnly? to)
    {
        var resolvedTo = to ?? DateOnly.FromDateTime(DateTime.Today);
        var resolvedFrom = from ?? new DateOnly(resolvedTo.Year, resolvedTo.Month, 1);

        if (resolvedFrom > resolvedTo)
            throw new BusinessException("VALIDATION_ERROR", "Ngày bắt đầu không được lớn hơn ngày kết thúc.", 400);

        if (resolvedTo.DayNumber - resolvedFrom.DayNumber > MaxRangeDays)
            throw new BusinessException("VALIDATION_ERROR", $"Khoảng thời gian báo cáo tối đa là {MaxRangeDays} ngày.", 400);

        return (
            resolvedFrom,
            resolvedTo,
            resolvedFrom.ToDateTime(TimeOnly.MinValue),
            resolvedTo.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    private static (string Period, DateOnly From, DateOnly To, DateTime StartDt, DateTime EndExclusiveDt) ResolveLeaderboardPeriod(
        string? period)
    {
        var normalized = string.IsNullOrWhiteSpace(period) ? "month" : period.Trim().ToLowerInvariant();
        var today = DateOnly.FromDateTime(DateTime.Today);

        return normalized switch
        {
            "week" => BuildPeriod("week", StartOfWeekMonday(today), StartOfWeekMonday(today).AddDays(6)),
            "month" => BuildPeriod("month", new DateOnly(today.Year, today.Month, 1),
                new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),
            _ => throw new BusinessException("VALIDATION_ERROR", "Chu kỳ xếp hạng không hợp lệ (chỉ hỗ trợ week hoặc month).", 400)
        };
    }

    private static (string, DateOnly, DateOnly, DateTime, DateTime) BuildPeriod(string p, DateOnly from, DateOnly to) =>
        (p, from, to, from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));

    private static DateOnly StartOfWeekMonday(DateOnly date)
    {
        var diff = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-diff);
    }

    private async Task<ManagementDashboardDto> GetDashboardAsync(int? branchId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var todayStart = today.ToDateTime(TimeOnly.MinValue);
        var tomorrowStart = today.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var weekStart = StartOfWeekMonday(today).ToDateTime(TimeOnly.MinValue);
        var monthStart = new DateOnly(today.Year, today.Month, 1).ToDateTime(TimeOnly.MinValue);

        var todayKpi = await ComputePeriodKpiAsync(branchId, todayStart, tomorrowStart, ct);
        var weekKpi = await ComputePeriodKpiAsync(branchId, weekStart, tomorrowStart, ct);
        var monthKpi = await ComputePeriodKpiAsync(branchId, monthStart, tomorrowStart, ct);

        var pendingCount = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "PENDING_CONFIRMATION" && (!branchId.HasValue || b.BranchId == branchId.Value))
            .CountAsync(ct);

        List<BranchDashboardRowDto> branchRows = [];
        if (currentUser.Role == "ADMIN" && !branchId.HasValue)
        {
            var branches = await db.Branches.AsNoTracking()
                .Where(b => b.IsActive)
                .OrderBy(b => b.BranchId)
                .Select(b => new { b.BranchId, b.Code, b.Name })
                .ToListAsync(ct);

            var monthBookings = await db.Bookings.AsNoTracking()
                .Where(b => b.Status == "COMPLETED" && b.CompletedAt >= monthStart && b.CompletedAt < tomorrowStart)
                .Select(b => new { b.BranchId, b.CompletedAt, b.FinalAmount })
                .ToListAsync(ct);

            var monthOrders = await db.Orders.AsNoTracking()
                .Where(o => o.Status == "COMPLETED" && o.CreatedAt >= monthStart && o.CreatedAt < tomorrowStart)
                .Select(o => new { o.BranchId, o.CreatedAt, o.FinalAmount })
                .ToListAsync(ct);

            var pendingByBranch = await db.Bookings.AsNoTracking()
                .Where(b => b.Status == "PENDING_CONFIRMATION")
                .GroupBy(b => b.BranchId)
                .Select(g => new { BranchId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);

            branchRows = branches.Select(br =>
            {
                var brMonthBookings = monthBookings.Where(x => x.BranchId == br.BranchId).ToList();
                var brMonthOrders = monthOrders.Where(x => x.BranchId == br.BranchId).ToList();
                var brTodayBookings = brMonthBookings.Where(x => x.CompletedAt >= todayStart).ToList();
                var brTodayOrders = brMonthOrders.Where(x => x.CreatedAt >= todayStart).ToList();

                return new BranchDashboardRowDto(
                    br.BranchId,
                    br.Code,
                    br.Name,
                    brTodayBookings.Count,
                    brTodayBookings.Sum(x => x.FinalAmount) + brTodayOrders.Sum(x => x.FinalAmount),
                    brMonthBookings.Count,
                    brMonthBookings.Sum(x => x.FinalAmount) + brMonthOrders.Sum(x => x.FinalAmount),
                    pendingByBranch.GetValueOrDefault(br.BranchId, 0));
            }).ToList();
        }

        return new ManagementDashboardDto(branchId, today, pendingCount, todayKpi, weekKpi, monthKpi, branchRows);
    }

    private async Task<DashboardPeriodKpiDto> ComputePeriodKpiAsync(
        int? branchId, DateTime startDt, DateTime endExclusiveDt, CancellationToken ct)
    {
        var bookingAgg = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.CompletedAt >= startDt && b.CompletedAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Revenue = g.Sum(x => x.FinalAmount) })
            .FirstOrDefaultAsync(ct);

        var posRevenue = await db.Orders.AsNoTracking()
            .Where(o => o.Status == "COMPLETED"
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value))
            .SumAsync(o => (decimal?)o.FinalAmount, ct) ?? 0m;

        var cashflowTotal = await db.Payments.AsNoTracking()
            .Where(p => p.Status == "PAID"
                && p.PaidAt >= startDt && p.PaidAt < endExclusiveDt
                && (!branchId.HasValue || p.BranchId == branchId.Value))
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var serviceRev = bookingAgg?.Revenue ?? 0m;
        return new DashboardPeriodKpiDto(
            bookingAgg?.Count ?? 0,
            serviceRev,
            posRevenue,
            serviceRev + posRevenue,
            cashflowTotal);
    }

    // Axis 1: Payments.PaidAt + Payments.BranchId (strictly 0 JOIN)
    private async Task<CashflowReportDto> GetCashflowAsync(
        int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);

        var rawBreakdown = await db.Payments.AsNoTracking()
            .Where(p => p.Status == "PAID"
                && p.PaidAt >= startDt && p.PaidAt < endExclusiveDt
                && (!branchId.HasValue || p.BranchId == branchId.Value))
            .GroupBy(p => new { p.Method, p.Purpose })
            .Select(g => new
            {
                g.Key.Method,
                g.Key.Purpose,
                TransactionCount = g.Count(),
                TotalAmount = g.Sum(x => x.Amount)
            })
            .ToListAsync(ct);

        var breakdown = rawBreakdown
            .OrderBy(r => r.Method)
            .ThenBy(r => r.Purpose)
            .Select(r => new CashflowBreakdownRowDto(r.Method, r.Purpose, r.TransactionCount, r.TotalAmount))
            .ToList();

        var total = breakdown.Sum(r => r.TotalAmount);
        var cashTotal = breakdown.Where(r => r.Method == "CASH").Sum(r => r.TotalAmount);
        var payosTotal = breakdown.Where(r => r.Method == "PAYOS").Sum(r => r.TotalAmount);
        var bookingTotal = breakdown.Where(r => r.Purpose == "BOOKING").Sum(r => r.TotalAmount);
        var posTotal = breakdown.Where(r => r.Purpose == "POS").Sum(r => r.TotalAmount);

        return new CashflowReportDto(
            fromDate, toDate, "Payments.PaidAt", branchId,
            total, cashTotal, payosTotal, bookingTotal, posTotal, breakdown);
    }

    // Axis 2: Bookings.CompletedAt & Orders.CreatedAt (Status == COMPLETED)
    private async Task<RevenueReportDto> GetRevenueAsync(
        int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);

        var bookingAgg = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.CompletedAt >= startDt && b.CompletedAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Revenue = g.Sum(x => x.FinalAmount),
                Commission = g.Sum(x => x.CommissionAmount),
                Discount = g.Sum(x => x.DiscountAmount)
            })
            .FirstOrDefaultAsync(ct);

        var orderAgg = await db.Orders.AsNoTracking()
            .Where(o => o.Status == "COMPLETED"
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value))
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Revenue = g.Sum(x => x.FinalAmount),
                Discount = g.Sum(x => x.DiscountAmount)
            })
            .FirstOrDefaultAsync(ct);

        var cogs = await (
            from oi in db.OrderItems.AsNoTracking()
            join o in db.Orders.AsNoTracking() on oi.OrderId equals o.OrderId
            where o.Status == "COMPLETED"
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value)
            select (decimal?)(oi.Quantity * oi.UnitCost)
        ).SumAsync(ct) ?? 0m;

        var discountedBookings = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.DiscountAmount > 0
                && b.CompletedAt >= startDt && b.CompletedAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .Select(b => new
            {
                SourceType = "BOOKING",
                Code = b.BookingCode,
                b.BranchId,
                b.Subtotal,
                b.DiscountAmount,
                b.FinalAmount,
                b.DiscountReason,
                b.DiscountByUserId,
                OccurredAt = b.CompletedAt!.Value
            })
            .ToListAsync(ct);

        var discountedOrders = await db.Orders.AsNoTracking()
            .Where(o => o.Status == "COMPLETED"
                && o.DiscountAmount > 0
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value))
            .Select(o => new
            {
                SourceType = "ORDER",
                Code = o.OrderCode,
                o.BranchId,
                o.Subtotal,
                o.DiscountAmount,
                o.FinalAmount,
                o.DiscountReason,
                o.DiscountByUserId,
                OccurredAt = o.CreatedAt
            })
            .ToListAsync(ct);

        var actorIds = discountedBookings.Select(x => x.DiscountByUserId)
            .Concat(discountedOrders.Select(x => x.DiscountByUserId))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var actorNames = actorIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.AsNoTracking()
                .Where(u => actorIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var discountedBills = discountedBookings.Concat(discountedOrders)
            .OrderByDescending(x => x.OccurredAt)
            .Select(x => new DiscountAuditRowDto(
                x.SourceType,
                x.Code,
                x.BranchId,
                x.Subtotal,
                x.DiscountAmount,
                x.FinalAmount,
                x.DiscountReason,
                x.DiscountByUserId,
                x.DiscountByUserId.HasValue ? actorNames.GetValueOrDefault(x.DiscountByUserId.Value) : null,
                x.OccurredAt))
            .ToList();

        var serviceRev = bookingAgg?.Revenue ?? 0m;
        var posRev = orderAgg?.Revenue ?? 0m;
        var totalRev = serviceRev + posRev;

        return new RevenueReportDto(
            fromDate, toDate, "Bookings.CompletedAt & Orders.CreatedAt", branchId,
            bookingAgg?.Count ?? 0,
            orderAgg?.Count ?? 0,
            serviceRev,
            posRev,
            totalRev,
            cogs,
            totalRev - cogs,
            bookingAgg?.Commission ?? 0m,
            (bookingAgg?.Discount ?? 0m) + (orderAgg?.Discount ?? 0m),
            discountedBills);
    }

    // Cùng điều kiện lọc và trục ngày với GetRevenueAsync, để tổng file Excel khớp số trên màn hình.
    private async Task<RevenueDetailDto> GetRevenueDetailAsync(
        int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.CompletedAt >= startDt && b.CompletedAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .Select(b => new { At = b.CompletedAt!.Value, b.BranchId, Code = b.BookingCode, b.FinalAmount })
            .ToListAsync(ct);

        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.Status == "COMPLETED"
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value))
            .Select(o => new { o.OrderId, At = o.CreatedAt, o.BranchId, Code = o.OrderCode, o.FinalAmount })
            .ToListAsync(ct);

        var cogsByOrder = await (
            from oi in db.OrderItems.AsNoTracking()
            join o in db.Orders.AsNoTracking() on oi.OrderId equals o.OrderId
            where o.Status == "COMPLETED"
                && o.CreatedAt >= startDt && o.CreatedAt < endExclusiveDt
                && (!branchId.HasValue || o.BranchId == branchId.Value)
            group oi.Quantity * oi.UnitCost by o.OrderId into g
            select new { OrderId = g.Key, Cogs = g.Sum() }
        ).ToDictionaryAsync(x => x.OrderId, x => x.Cogs, ct);

        var branchNames = await db.Branches.AsNoTracking()
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var lines = bookings
            .Select(b => new RevenueLineDto(DateOnly.FromDateTime(b.At), b.BranchId,
                branchNames.GetValueOrDefault(b.BranchId, ""), "SERVICE", b.Code, b.FinalAmount, 0m))
            .Concat(orders.Select(o => new RevenueLineDto(DateOnly.FromDateTime(o.At), o.BranchId,
                branchNames.GetValueOrDefault(o.BranchId, ""), "POS", o.Code, o.FinalAmount,
                cogsByOrder.GetValueOrDefault(o.OrderId))))
            .OrderBy(x => x.Date)
            .ThenBy(x => x.BranchId)
            .ThenBy(x => x.Code)
            .ToList();

        return new RevenueDetailDto(fromDate, toDate, branchId, lines);
    }

    // Dữ liệu tính lương thợ và lễ tân. Ca của đơn nghỉ đã duyệt bị xóa khỏi lịch nên không tính là vắng.
    private async Task<PayrollDto> GetPayrollAsync(
        int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);
        var today = DateOnly.FromDateTime(DateTime.Today);

        var schedules = await (
            from w in db.WorkSchedules.AsNoTracking()
            join sh in db.Shifts.AsNoTracking() on w.ShiftId equals sh.ShiftId
            where w.WorkDate >= fromDate && w.WorkDate <= toDate
                && (!branchId.HasValue || w.BranchId == branchId.Value)
            select new { w.UserId, w.WorkDate, ShiftName = sh.Name, sh.StartTime, w.AttendedAt }
        ).ToListAsync(ct);

        var commissions = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED" && b.BarberId != null
                && b.CompletedAt >= startDt && b.CompletedAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .Select(b => new { UserId = b.BarberId!.Value, At = b.CompletedAt!.Value, b.BookingCode, b.FinalAmount, b.CommissionAmount })
            .ToListAsync(ct);

        var workedIds = schedules.Select(x => x.UserId).Concat(commissions.Select(x => x.UserId)).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => (u.Role == "BARBER" || u.Role == "STAFF")
                && (workedIds.Contains(u.UserId)
                    || (u.IsActive && (!branchId.HasValue || u.BranchId == branchId.Value))))
            .Select(u => new { u.UserId, u.FullName, u.Role, u.BranchId })
            .ToListAsync(ct);
        var userIds = users.Select(u => u.UserId).ToList();

        var leaves = await db.LeaveRequests.AsNoTracking()
            .Where(l => l.Status == "APPROVED" && l.StartDate <= toDate && l.EndDate >= fromDate
                && userIds.Contains(l.UserId))
            .Select(l => new { l.UserId, l.StartDate, l.EndDate })
            .ToListAsync(ct);

        var branchNames = await db.Branches.AsNoTracking()
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        // Ca hôm nay chưa điểm danh thì chưa coi là vắng.
        var shifts = schedules
            .Where(x => userIds.Contains(x.UserId))
            .OrderBy(x => x.UserId).ThenBy(x => x.WorkDate).ThenBy(x => x.StartTime)
            .Select(x => new PayrollShiftDto(x.UserId, x.WorkDate, x.ShiftName,
                x.AttendedAt != null ? "PRESENT" : x.WorkDate < today ? "ABSENT" : "UPCOMING"))
            .ToList();

        var people = users
            .OrderBy(u => u.BranchId).ThenBy(u => u.Role).ThenBy(u => u.FullName)
            .Select(u =>
            {
                var own = shifts.Where(x => x.UserId == u.UserId).ToList();
                var done = commissions.Where(x => x.UserId == u.UserId).ToList();
                var leaveDays = leaves.Where(l => l.UserId == u.UserId).Sum(l =>
                    (l.EndDate < toDate ? l.EndDate : toDate).DayNumber
                    - (l.StartDate > fromDate ? l.StartDate : fromDate).DayNumber + 1);
                return new PayrollPersonDto(u.UserId, u.FullName, u.Role,
                    u.BranchId.HasValue ? branchNames.GetValueOrDefault(u.BranchId.Value, "") : "",
                    own.Count,
                    own.Count(x => x.Status == "PRESENT"),
                    own.Count(x => x.Status == "ABSENT"),
                    leaveDays,
                    done.Count,
                    done.Sum(x => x.CommissionAmount));
            })
            .ToList();

        var commissionLines = commissions
            .Where(x => userIds.Contains(x.UserId))
            .OrderBy(x => x.UserId).ThenBy(x => x.At)
            .Select(x => new PayrollCommissionDto(x.UserId, DateOnly.FromDateTime(x.At), x.BookingCode, x.FinalAmount, x.CommissionAmount))
            .ToList();

        var kpiTarget = await policyService.GetIntAsync("BARBER_MONTHLY_KPI_BOOKINGS", 80, ct);
        return new PayrollDto(fromDate, toDate, today, kpiTarget, people, shifts, commissionLines);
    }

    // Axis 3: Bookings.StartAt + snapshot CommissionAmount + V4.3 Barber Retention Rate
    private async Task<ProductivityReportDto> GetProductivityAsync(
        int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);

        var completed = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.BarberId != null
                && b.StartAt >= startDt && b.StartAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .Select(b => new
            {
                BarberId = b.BarberId!.Value,
                b.CustomerId,
                b.FinalAmount,
                b.CommissionAmount
            })
            .ToListAsync(ct);

        var barberIds = completed.Select(x => x.BarberId).Distinct().ToList();
        var barberMeta = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            join br in db.Branches.AsNoTracking() on u.BranchId equals br.BranchId
            where barberIds.Contains(b.BarberId)
            select new { b.BarberId, u.FullName, b.TierLevel, br.BranchId, BranchName = br.Name }
        ).ToDictionaryAsync(x => x.BarberId, ct);

        var rows = completed
            .GroupBy(x => x.BarberId)
            .Select(g =>
            {
                var customerCounts = g.GroupBy(x => x.CustomerId).Select(cg => cg.Count()).ToList();
                var uniqueCustomers = customerCounts.Count;
                var returningCustomers = customerCounts.Count(c => c >= 2);
                var retentionRate = uniqueCustomers == 0
                    ? 0m
                    : Math.Round(returningCustomers * 100m / uniqueCustomers, 1);

                barberMeta.TryGetValue(g.Key, out var meta);
                return new ProductivityRowDto(
                    g.Key,
                    meta?.FullName ?? $"Barber #{g.Key}",
                    meta?.TierLevel ?? "JUNIOR",
                    meta?.BranchId ?? branchId ?? 0,
                    meta?.BranchName ?? "",
                    g.Count(),
                    g.Sum(x => x.FinalAmount),
                    g.Sum(x => x.CommissionAmount),
                    uniqueCustomers,
                    returningCustomers,
                    retentionRate);
            })
            .OrderByDescending(r => r.CompletedBookings)
            .ThenByDescending(r => r.ServiceRevenue)
            .ToList();

        return new ProductivityReportDto(
            fromDate, toDate, "Bookings.StartAt", branchId,
            rows.Sum(r => r.CompletedBookings),
            rows.Sum(r => r.ServiceRevenue),
            rows.Sum(r => r.CommissionAmount),
            rows);
    }

    private async Task<ManagementLeaderboardDto> GetManagementLeaderboardAsync(
        int? branchId, string? period, CancellationToken ct)
    {
        var (normPeriod, fromDate, toDate, startDt, endExclusiveDt) = ResolveLeaderboardPeriod(period);
        var kpiTarget = await policyService.GetIntAsync("BARBER_MONTHLY_KPI_BOOKINGS", 80, ct);
        var raw = await LoadLeaderboardStatsAsync(branchId, startDt, endExclusiveDt, ct);

        var rows = raw
            .Select((x, idx) => new ManagementLeaderboardRowDto(
                idx + 1,
                x.BarberId,
                x.BarberName,
                x.TierLevel,
                x.BranchId,
                x.BranchName,
                x.CompletedBookings,
                kpiTarget <= 0 ? 0m : Math.Round(x.CompletedBookings * 100m / kpiTarget, 1),
                x.CompletedBookings >= kpiTarget,
                x.CommissionAmount))
            .ToList();

        return new ManagementLeaderboardDto(normPeriod, fromDate, toDate, "Bookings.StartAt", branchId, kpiTarget, rows);
    }

    private async Task<BarberCommissionsReportDto> GetBarberCommissionsAsync(
        DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (fromDate, toDate, startDt, endExclusiveDt) = ResolveDateRange(from, to);
        var barberId = currentUser.UserId;

        var items = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.BarberId == barberId
                && b.StartAt >= startDt && b.StartAt < endExclusiveDt)
            .OrderByDescending(b => b.StartAt)
            .Select(b => new BarberCommissionItemDto(
                b.BookingId,
                b.BookingCode,
                b.StartAt,
                b.CompletedAt,
                b.FinalAmount,
                b.CommissionPercentSnapshot,
                b.CommissionAmount))
            .ToListAsync(ct);

        return new BarberCommissionsReportDto(
            fromDate, toDate, "Bookings.StartAt",
            items.Count,
            items.Sum(i => i.FinalAmount),
            items.Sum(i => i.CommissionAmount),
            items);
    }

    private async Task<BarberLeaderboardDto> GetBarberLeaderboardAsync(string? period, CancellationToken ct)
    {
        var ownBranchId = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản thợ chưa được gán chi nhánh.", 403);

        var (normPeriod, fromDate, toDate, startDt, endExclusiveDt) = ResolveLeaderboardPeriod(period);
        var kpiTarget = await policyService.GetIntAsync("BARBER_MONTHLY_KPI_BOOKINGS", 80, ct);
        var raw = await LoadLeaderboardStatsAsync(ownBranchId, startDt, endExclusiveDt, ct);
        var me = currentUser.UserId;

        var rows = raw
            .Select((x, idx) => new BarberLeaderboardRowDto(
                idx + 1,
                x.BarberId,
                x.BarberName,
                x.TierLevel,
                x.BranchId,
                x.BranchName,
                x.CompletedBookings,
                kpiTarget <= 0 ? 0m : Math.Round(x.CompletedBookings * 100m / kpiTarget, 1),
                x.CompletedBookings >= kpiTarget,
                x.BarberId == me))
            .ToList();

        return new BarberLeaderboardDto(normPeriod, fromDate, toDate, "Bookings.StartAt", ownBranchId, kpiTarget, rows);
    }

    private sealed record LeaderboardRawRow(
        int BarberId,
        string BarberName,
        string TierLevel,
        int BranchId,
        string BranchName,
        int CompletedBookings,
        decimal CommissionAmount);

    private async Task<List<LeaderboardRawRow>> LoadLeaderboardStatsAsync(
        int? branchId, DateTime startDt, DateTime endExclusiveDt, CancellationToken ct)
    {
        var barbers = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            join br in db.Branches.AsNoTracking() on u.BranchId equals br.BranchId
            where u.IsActive && b.IsWorking && (!branchId.HasValue || br.BranchId == branchId.Value)
            select new { b.BarberId, BarberName = u.FullName, b.TierLevel, br.BranchId, BranchName = br.Name }
        ).ToListAsync(ct);

        var bookingStats = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "COMPLETED"
                && b.BarberId != null
                && b.StartAt >= startDt && b.StartAt < endExclusiveDt
                && (!branchId.HasValue || b.BranchId == branchId.Value))
            .GroupBy(b => b.BarberId!.Value)
            .Select(g => new
            {
                BarberId = g.Key,
                CompletedBookings = g.Count(),
                CommissionAmount = g.Sum(x => x.CommissionAmount)
            })
            .ToDictionaryAsync(x => x.BarberId, ct);

        return barbers
            .Select(b =>
            {
                bookingStats.TryGetValue(b.BarberId, out var stat);
                return new LeaderboardRawRow(
                    b.BarberId,
                    b.BarberName,
                    b.TierLevel,
                    b.BranchId,
                    b.BranchName,
                    stat?.CompletedBookings ?? 0,
                    stat?.CommissionAmount ?? 0m);
            })
            .OrderByDescending(r => r.CompletedBookings)
            .ThenBy(r => r.BarberName)
            .ToList();
    }
}
