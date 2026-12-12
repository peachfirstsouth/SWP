import { apiClient } from './client';
import type { ApiResponse, PolicyItem } from '../types/auth';
import type {
  AdminBranch,
  AdminCategory,
  AdminClosure,
  AdminProduct,
  AdminService,
  AdminUser,
  ShiftItem,
} from '../types/admin';
import type { PublicCancelReason } from '../types/catalog';

// API_ID: ADM-01
export async function getAdminBranches(includeClosures = false) {
  const { data } = await apiClient.get<ApiResponse<{ branches: AdminBranch[]; closures?: AdminClosure[] }>>(
    '/admin/branches',
    { params: includeClosures ? { includeClosures: true } : undefined },
  );
  return data.data!;
}

// API_ID: ADM-02
export async function upsertAdminBranch(payload: {
  id?: number | null;
  code: string;
  name: string;
  address: string;
  phone: string;
  openTime: string;
  closeTime: string;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<AdminBranch>>('/admin/branches', payload);
  return data.data!;
}

// API_ID: ADM-03
export async function createBranchClosure(payload: {
  branchId: number | null;
  closureDate: string;
  closureEndDate?: string | null;
  reason: string;
}) {
  const { data } = await apiClient.post<ApiResponse<AdminClosure>>('/admin/branch-closures', payload);
  return data.data!;
}

// API_ID: ADM-04
export async function deleteBranchClosure(closureId: number) {
  await apiClient.delete(`/admin/branch-closures/${closureId}`);
}

// API_ID: ADM-05
export async function getAdminCategories() {
  const { data } = await apiClient.get<ApiResponse<AdminCategory[]>>('/admin/categories');
  return data.data!;
}

// API_ID: ADM-06
export async function upsertAdminCategory(payload: {
  id?: number | null;
  type: 'SERVICE' | 'PRODUCT';
  name: string;
  displayOrder: number;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<AdminCategory>>('/admin/categories', payload);
  return data.data!;
}

// API_ID: ADM-07
export async function getAdminServices() {
  const { data } = await apiClient.get<ApiResponse<AdminService[]>>('/admin/services');
  return data.data!;
}

// API_ID: ADM-08
export async function upsertAdminService(payload: {
  id?: number | null;
  categoryId: number;
  name: string;
  description?: string | null;
  imageUrl?: string | null;
  durationMinutes: number;
  price: number;
  hasChemical: boolean;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<AdminService>>('/admin/services', payload);
  return data.data!;
}

// API_ID: ADM-09
export async function getAdminProducts() {
  const { data } = await apiClient.get<ApiResponse<AdminProduct[]>>('/admin/products');
  return data.data!;
}

// API_ID: ADM-10
export async function upsertAdminProduct(payload: {
  id?: number | null;
  categoryId: number;
  sku: string;
  name: string;
  description?: string | null;
  imageUrl?: string | null;
  unitPrice: number;
  costPrice: number;
  requiresAge18: boolean;
  isPreorderable: boolean;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<AdminProduct>>('/admin/products', payload);
  return data.data!;
}

// API_ID: HR-01
export async function getShifts() {
  const { data } = await apiClient.get<ApiResponse<ShiftItem[]>>('/hr/rosters', { params: { view: 'shifts' } });
  return data.data!;
}

// API_ID: ADM-11
export async function upsertAdminShift(payload: {
  id?: number | null;
  name: string;
  startTime: string;
  endTime: string;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<ShiftItem>>('/admin/shifts', payload);
  return data.data!;
}

// API_ID: ADM-12
export async function getAdminUsers(params?: { branchId?: number; role?: string }) {
  const { data } = await apiClient.get<ApiResponse<AdminUser[]>>('/admin/users', { params });
  return data.data!;
}

// API_ID: ADM-13
export async function upsertAdminUser(payload: {
  id?: number | null;
  role: 'STAFF' | 'BARBER' | 'BRANCH_MANAGER' | 'ADMIN';
  branchId: number | null;
  fullName: string;
  mobilePhone: string;
  email?: string | null;
  password?: string | null;
  avatarUrl?: string | null;
  isActive: boolean;
  tierLevel?: 'JUNIOR' | 'SENIOR' | 'MASTER' | null;
  bio?: string | null;
  isWorking?: boolean | null;
  serviceIds?: number[] | null;
}) {
  const { data } = await apiClient.put<ApiResponse<AdminUser>>('/admin/users', payload);
  return data.data!;
}

// API_ID: ADM-14
export async function upsertAdminCancelReason(payload: {
  id?: number | null;
  code: string;
  label: string;
  applicableTo: 'CUSTOMER' | 'SHOP' | 'BOTH';
  hasViolation: boolean;
  isActive: boolean;
}) {
  const { data } = await apiClient.put<ApiResponse<PublicCancelReason>>('/admin/cancel-reasons', payload);
  return data.data!;
}

// API_ID: ADM-15
export async function getAdminPolicies() {
  const { data } = await apiClient.get<ApiResponse<PolicyItem[]>>('/admin/policies');
  return data.data!;
}

// API_ID: ADM-16
export async function updateAdminPolicies(policies: { policyKey: string; policyValue: string }[]) {
  const { data } = await apiClient.put<ApiResponse<PolicyItem[]>>('/admin/policies', { policies });
  return data.data!;
}

// API_ID: ADM-17
export async function getAdminViolations() {
  const { data } = await apiClient.get<ApiResponse<import('../types/admin').AdminViolationsResponse>>('/admin/violations');
  return data.data!;
}

// API_ID: ADM-18
export async function patchAdminViolation(payload: {
  action: 'EXCUSE' | 'SET_BLOCK';
  violationId?: number;
  customerId?: number;
  blocked?: boolean;
  blockDays?: number;
  reason: string;
}) {
  const { data } = await apiClient.patch<ApiResponse<unknown>>('/admin/violations', payload);
  return data.data;
}

// API_ID: ADM-19
export async function getCustomerReports(status: import('../types/admin').CustomerReportStatus | 'ALL' = 'PENDING') {
  const { data } = await apiClient.get<ApiResponse<import('../types/admin').CustomerReportsResponse>>('/admin/customer-reports', {
    params: { status },
  });
  return data.data!;
}

// API_ID: ADM-20
export async function reviewCustomerReport(reportId: number, payload: import('../types/admin').ReviewCustomerReportRequest) {
  const { data } = await apiClient.patch<ApiResponse<import('../types/admin').CustomerReport>>(`/admin/customer-reports/${reportId}`, payload);
  return data.data!;
}
