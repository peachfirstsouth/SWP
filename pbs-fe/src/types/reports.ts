export interface DashboardPeriodKpiDto {
  completedBookings: number;
  serviceRevenue: number;
  posRevenue: number;
  totalRevenue: number;
  cashflowTotal: number;
}

export interface BranchDashboardRowDto {
  branchId: number;
  branchCode: string;
  branchName: string;
  todayBookings: number;
  todayRevenue: number;
  monthBookings: number;
  monthRevenue: number;
  pendingConfirmations: number;
}

export interface ManagementDashboardDto {
  branchId: number | null;
  asOfDate: string;
  pendingConfirmations: number;
  today: DashboardPeriodKpiDto;
  week: DashboardPeriodKpiDto;
  month: DashboardPeriodKpiDto;
  branches: BranchDashboardRowDto[];
}

export interface CashflowBreakdownRowDto {
  method: string;
  purpose: string;
  transactionCount: number;
  totalAmount: number;
}

export interface CashflowReportDto {
  from: string;
  to: string;
  timeAxis: string;
  branchId: number | null;
  totalAmount: number;
  cashTotal: number;
  payosTotal: number;
  bookingTotal: number;
  posTotal: number;
  breakdown: CashflowBreakdownRowDto[];
}

export interface DiscountAuditRowDto {
  sourceType: string;
  code: string;
  branchId: number;
  subtotal: number;
  discountAmount: number;
  finalAmount: number;
  discountReason: string | null;
  discountByUserId: number | null;
  discountByName: string | null;
  occurredAt: string;
}

export interface RevenueReportDto {
  from: string;
  to: string;
  timeAxis: string;
  branchId: number | null;
  completedBookings: number;
  completedOrders: number;
  serviceRevenue: number;
  posRevenue: number;
  totalRevenue: number;
  cogs: number;
  grossProfit: number;
  totalCommission: number;
  totalDiscount: number;
  discountedBills: DiscountAuditRowDto[];
}

export interface RevenueLineDto {
  date: string;
  branchId: number;
  branchName: string;
  source: 'SERVICE' | 'POS';
  code: string;
  revenue: number;
  cogs: number;
}

export interface RevenueDetailDto {
  from: string;
  to: string;
  branchId: number | null;
  lines: RevenueLineDto[];
}

export interface PayrollPersonDto {
  userId: number;
  fullName: string;
  role: 'BARBER' | 'STAFF';
  branchName: string;
  scheduledShifts: number;
  presentShifts: number;
  absentShifts: number;
  leaveDays: number;
  completedBookings: number;
  commission: number;
}

export interface PayrollDto {
  from: string;
  to: string;
  asOf: string;
  kpiTargetBookings: number;
  people: PayrollPersonDto[];
  shifts: { userId: number; date: string; shiftName: string; status: 'PRESENT' | 'ABSENT' | 'UPCOMING' }[];
  commissions: { userId: number; date: string; code: string; revenue: number; commission: number }[];
}

export interface ProductivityRowDto {
  barberId: number;
  barberName: string;
  tierLevel: string;
  branchId: number;
  branchName: string;
  completedBookings: number;
  serviceRevenue: number;
  commissionAmount: number;
  uniqueCustomers: number;
  returningCustomers: number;
  retentionRate: number;
}

export interface ProductivityReportDto {
  from: string;
  to: string;
  timeAxis: string;
  branchId: number | null;
  totalCompletedBookings: number;
  totalServiceRevenue: number;
  totalCommission: number;
  rows: ProductivityRowDto[];
}

export interface ManagementLeaderboardRowDto {
  rank: number;
  barberId: number;
  barberName: string;
  tierLevel: string;
  branchId: number;
  branchName: string;
  completedBookings: number;
  kpiPercent: number;
  achievedKpi: boolean;
  commissionAmount: number;
}

export interface ManagementLeaderboardDto {
  period: string;
  from: string;
  to: string;
  timeAxis: string;
  branchId: number | null;
  kpiTargetBookings: number;
  rows: ManagementLeaderboardRowDto[];
}

export interface BarberCommissionItemDto {
  bookingId: number;
  bookingCode: string;
  startAt: string;
  completedAt: string | null;
  finalAmount: number;
  commissionPercentSnapshot: number;
  commissionAmount: number;
}

export interface BarberCommissionsReportDto {
  from: string;
  to: string;
  timeAxis: string;
  completedBookings: number;
  totalServiceRevenue: number;
  totalCommission: number;
  items: BarberCommissionItemDto[];
}

export interface BarberLeaderboardRowDto {
  rank: number;
  barberId: number;
  barberName: string;
  tierLevel: string;
  branchId: number;
  branchName: string;
  completedBookings: number;
  kpiPercent: number;
  achievedKpi: boolean;
  isCurrentUser: boolean;
}

export interface BarberLeaderboardDto {
  period: string;
  from: string;
  to: string;
  timeAxis: string;
  branchId: number;
  kpiTargetBookings: number;
  rows: BarberLeaderboardRowDto[];
}
