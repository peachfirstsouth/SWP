namespace Pbs.Api.Features.Reports;

// ── RPT-01: Management Reports ──────────────────────────────────────────────

public sealed record DashboardPeriodKpiDto(
    int CompletedBookings,
    decimal ServiceRevenue,
    decimal PosRevenue,
    decimal TotalRevenue,
    decimal CashflowTotal);

public sealed record BranchDashboardRowDto(
    int BranchId,
    string BranchCode,
    string BranchName,
    int TodayBookings,
    decimal TodayRevenue,
    int MonthBookings,
    decimal MonthRevenue,
    int PendingConfirmations);

public sealed record ManagementDashboardDto(
    int? BranchId,
    DateOnly AsOfDate,
    int PendingConfirmations,
    DashboardPeriodKpiDto Today,
    DashboardPeriodKpiDto Week,
    DashboardPeriodKpiDto Month,
    IReadOnlyList<BranchDashboardRowDto> Branches);

public sealed record CashflowBreakdownRowDto(
    string Method,
    string Purpose,
    int TransactionCount,
    decimal TotalAmount);

public sealed record CashflowReportDto(
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int? BranchId,
    decimal TotalAmount,
    decimal CashTotal,
    decimal PayosTotal,
    decimal BookingTotal,
    decimal PosTotal,
    IReadOnlyList<CashflowBreakdownRowDto> Breakdown);

public sealed record DiscountAuditRowDto(
    string SourceType,
    string Code,
    int BranchId,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal FinalAmount,
    string? DiscountReason,
    int? DiscountByUserId,
    string? DiscountByName,
    DateTime OccurredAt);

public sealed record RevenueReportDto(
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int? BranchId,
    int CompletedBookings,
    int CompletedOrders,
    decimal ServiceRevenue,
    decimal PosRevenue,
    decimal TotalRevenue,
    decimal Cogs,
    decimal GrossProfit,
    decimal TotalCommission,
    decimal TotalDiscount,
    IReadOnlyList<DiscountAuditRowDto> DiscountedBills);

public sealed record RevenueLineDto(
    DateOnly Date,
    int BranchId,
    string BranchName,
    string Source,
    string Code,
    decimal Revenue,
    decimal Cogs);

public sealed record RevenueDetailDto(
    DateOnly From,
    DateOnly To,
    int? BranchId,
    IReadOnlyList<RevenueLineDto> Lines);

public sealed record PayrollPersonDto(
    int UserId,
    string FullName,
    string Role,
    string BranchName,
    int ScheduledShifts,
    int PresentShifts,
    int AbsentShifts,
    int LeaveDays,
    int CompletedBookings,
    decimal Commission);

public sealed record PayrollShiftDto(int UserId, DateOnly Date, string ShiftName, string Status);

public sealed record PayrollCommissionDto(int UserId, DateOnly Date, string Code, decimal Revenue, decimal Commission);

public sealed record PayrollDto(
    DateOnly From,
    DateOnly To,
    DateOnly AsOf,
    int KpiTargetBookings,
    IReadOnlyList<PayrollPersonDto> People,
    IReadOnlyList<PayrollShiftDto> Shifts,
    IReadOnlyList<PayrollCommissionDto> Commissions);

public sealed record ProductivityRowDto(
    int BarberId,
    string BarberName,
    string TierLevel,
    int BranchId,
    string BranchName,
    int CompletedBookings,
    decimal ServiceRevenue,
    decimal CommissionAmount,
    int UniqueCustomers,
    int ReturningCustomers,
    decimal RetentionRate);

public sealed record ProductivityReportDto(
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int? BranchId,
    int TotalCompletedBookings,
    decimal TotalServiceRevenue,
    decimal TotalCommission,
    IReadOnlyList<ProductivityRowDto> Rows);

public sealed record ManagementLeaderboardRowDto(
    int Rank,
    int BarberId,
    string BarberName,
    string TierLevel,
    int BranchId,
    string BranchName,
    int CompletedBookings,
    decimal KpiPercent,
    bool AchievedKpi,
    decimal CommissionAmount);

public sealed record ManagementLeaderboardDto(
    string Period,
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int? BranchId,
    int KpiTargetBookings,
    IReadOnlyList<ManagementLeaderboardRowDto> Rows);

// ── RPT-02: Barber Personal Reports ─────────────────────────────────────────

public sealed record BarberCommissionItemDto(
    int BookingId,
    string BookingCode,
    DateTime StartAt,
    DateTime? CompletedAt,
    decimal FinalAmount,
    int CommissionPercentSnapshot,
    decimal CommissionAmount);

public sealed record BarberCommissionsReportDto(
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int CompletedBookings,
    decimal TotalServiceRevenue,
    decimal TotalCommission,
    IReadOnlyList<BarberCommissionItemDto> Items);

// Commission-free DTO: MUST NEVER contain CommissionAmount (SPEC REQ-008)
public sealed record BarberLeaderboardRowDto(
    int Rank,
    int BarberId,
    string BarberName,
    string TierLevel,
    int BranchId,
    string BranchName,
    int CompletedBookings,
    decimal KpiPercent,
    bool AchievedKpi,
    bool IsCurrentUser);

public sealed record BarberLeaderboardDto(
    string Period,
    DateOnly From,
    DateOnly To,
    string TimeAxis,
    int BranchId,
    int KpiTargetBookings,
    IReadOnlyList<BarberLeaderboardRowDto> Rows);
