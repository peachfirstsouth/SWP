import { apiClient } from './client';
import type { ApiMeta, ApiResponse } from '../types/auth';
import type {
  BranchOpsRequest,
  BranchOpsResponse,
  ConsoleBoardResponse,
  ConsoleBookingCard,
  ConsoleBookingDetail,
  ConsoleCustomerItem,
  CreateCustomerReportRequest,
  CreateCustomerReportResponse,
  PatchConsoleBookingRequest,
  PatchConsoleBookingResponse,
  WalkInBookingRequest,
} from '../types/reception';

// API_ID: REC-01
export async function getConsoleBoard(params?: {
  date?: string;
  fromDate?: string;
  toDate?: string;
  branchId?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<ConsoleBoardResponse>>('/console/board', { params });
  return data.data!;
}

// API_ID: REC-02
export async function searchConsoleBookings(params?: {
  branchId?: number;
  fromDate?: string;
  toDate?: string;
  status?: string;
  source?: string;
  phone?: string;
  barberId?: number;
  hangingOnly?: boolean;
  page?: number;
  pageSize?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<ConsoleBookingCard[]>>('/console/bookings', { params });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}

// API_ID: REC-03
export async function getConsoleBookingDetail(bookingId: number) {
  const { data } = await apiClient.get<ApiResponse<ConsoleBookingDetail>>(`/console/bookings/${bookingId}`);
  return data.data!;
}

// API_ID: REC-04
export async function createWalkInBooking(payload: WalkInBookingRequest) {
  const { data } = await apiClient.post<ApiResponse<ConsoleBookingCard>>('/console/bookings', payload);
  return data.data!;
}

// API_ID: REC-05
export async function patchConsoleBooking(bookingId: number, payload: PatchConsoleBookingRequest) {
  const { data } = await apiClient.patch<ApiResponse<PatchConsoleBookingResponse>>(
    `/console/bookings/${bookingId}`,
    payload,
  );
  return data.data!;
}

// API_ID: REC-06
export async function searchConsoleCustomers(q?: string) {
  const { data } = await apiClient.get<ApiResponse<ConsoleCustomerItem[]>>('/console/customers', {
    params: q ? { q } : undefined,
  });
  return data.data ?? [];
}

// API_ID: REC-07
export async function patchBranchOps(payload: BranchOpsRequest) {
  const { data } = await apiClient.patch<ApiResponse<BranchOpsResponse>>('/console/branch-ops', payload);
  return data.data!;
}

// API_ID: REC-08
export async function createCustomerReport(payload: CreateCustomerReportRequest) {
  const { data } = await apiClient.post<ApiResponse<CreateCustomerReportResponse>>('/console/customer-reports', payload);
  return data.data!;
}
