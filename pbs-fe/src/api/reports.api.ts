import { apiClient } from './client';
import type { ApiResponse } from '../types/auth';
import type {
  BarberCommissionsReportDto,
  BarberLeaderboardDto,
  CashflowReportDto,
  ManagementDashboardDto,
  ManagementLeaderboardDto,
  ProductivityReportDto,
  PayrollDto, RevenueDetailDto, RevenueReportDto,
} from '../types/reports';

// API_ID: RPT-01
export async function getManagementDashboard(branchId?: number) {
  const { data } = await apiClient.get<ApiResponse<ManagementDashboardDto>>('/reports/management', {
    params: { type: 'dashboard', branchId },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getCashflowReport(params: { from?: string; to?: string; branchId?: number }) {
  const { data } = await apiClient.get<ApiResponse<CashflowReportDto>>('/reports/management', {
    params: { type: 'cashflow', ...params },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getRevenueReport(params: { from?: string; to?: string; branchId?: number }) {
  const { data } = await apiClient.get<ApiResponse<RevenueReportDto>>('/reports/management', {
    params: { type: 'revenue', ...params },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getRevenueDetail(params: { from?: string; to?: string; branchId?: number }) {
  const { data } = await apiClient.get<ApiResponse<RevenueDetailDto>>('/reports/management', {
    params: { type: 'revenue-detail', ...params },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getPayroll(params: { from: string; to: string }) {
  const { data } = await apiClient.get<ApiResponse<PayrollDto>>('/reports/management', {
    params: { type: 'payroll', ...params },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getProductivityReport(params: { from?: string; to?: string; branchId?: number }) {
  const { data } = await apiClient.get<ApiResponse<ProductivityReportDto>>('/reports/management', {
    params: { type: 'productivity', ...params },
  });
  return data.data!;
}

// API_ID: RPT-01
export async function getManagementLeaderboard(params: { period?: 'week' | 'month'; branchId?: number }) {
  const { data } = await apiClient.get<ApiResponse<ManagementLeaderboardDto>>('/reports/management', {
    params: { type: 'leaderboard', ...params },
  });
  return data.data!;
}

// API_ID: RPT-02
export async function getBarberCommissions(params: { from?: string; to?: string }) {
  const { data } = await apiClient.get<ApiResponse<BarberCommissionsReportDto>>('/reports/barber', {
    params: { type: 'commissions', ...params },
  });
  return data.data!;
}

// API_ID: RPT-02
export async function getBarberLeaderboard(period: 'week' | 'month' = 'month') {
  const { data } = await apiClient.get<ApiResponse<BarberLeaderboardDto>>('/reports/barber', {
    params: { type: 'leaderboard', period },
  });
  return data.data!;
}
