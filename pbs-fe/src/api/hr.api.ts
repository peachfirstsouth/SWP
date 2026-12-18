import { apiClient } from './client';
import type { ApiResponse } from '../types/auth';
import type {
  LeaveRequestDto,
  ManagerAttendanceDto,
  RosterShiftDto,
  ShiftSwapDto,
  WeeklyRosterDto,
  WorkScheduleDto,
} from '../types/hr';

// API_ID: HR-01
export async function getHrShifts() {
  const { data } = await apiClient.get<ApiResponse<RosterShiftDto[]>>('/hr/rosters', { params: { view: 'shifts' } });
  return data.data ?? [];
}

// API_ID: HR-01
export async function getWeeklyRosters(params?: { branchId?: number; weekStart?: string }) {
  const { data } = await apiClient.get<ApiResponse<WeeklyRosterDto[]>>('/hr/rosters', {
    params: { view: 'weekly', ...params },
  });
  return data.data ?? [];
}

// API_ID: HR-01
export async function getWorkSchedules(params?: { branchId?: number; userId?: number; from?: string; to?: string }) {
  const { data } = await apiClient.get<ApiResponse<WorkScheduleDto[]>>('/hr/rosters', {
    params: { view: 'schedules', ...params },
  });
  return data.data ?? [];
}

// API_ID: HR-01
export async function getShiftSwaps(params?: { branchId?: number; status?: string }) {
  const { data } = await apiClient.get<ApiResponse<ShiftSwapDto[]>>('/hr/rosters', {
    params: { view: 'swaps', ...params },
  });
  return data.data ?? [];
}

// API_ID: HR-02
export async function createWeeklyRoster(payload: {
  branchId?: number;
  weekStartDate: string;
  registrationDeadline: string;
  minShiftsPerStaff: number;
  requirements?: { workDate: string; shiftId: number; requiredBarbers: number; requiredStaff: number }[];
}) {
  const { data } = await apiClient.post<ApiResponse<WeeklyRosterDto>>('/hr/rosters', payload);
  return data.data!;
}

// API_ID: HR-03
export async function patchRoster(
  rosterId: number,
  payload:
    | { action: 'REGISTER'; items: { workDate: string; shiftId: number }[] }
    | { action: 'PUBLISH'; assignments: { userId: number; workDate: string; shiftId: number }[]; confirmUnderMin?: boolean },
) {
  const { data } = await apiClient.patch<ApiResponse<Record<string, unknown>>>(`/hr/rosters/${rosterId}`, payload);
  return data.data!;
}

// API_ID: HR-09
export async function patchAttendance(scheduleId: number, present: boolean) {
  const { data } = await apiClient.patch<ApiResponse<Record<string, unknown>>>(`/hr/attendance/${scheduleId}`, { present });
  return data.data!;
}

// API_ID: HR-10
export async function getManagerAttendance(params?: { branchId?: number; date?: string }) {
  const { data } = await apiClient.get<ApiResponse<ManagerAttendanceDto[]>>('/hr/attendance/managers', { params });
  return data.data ?? [];
}

// API_ID: HR-11
export async function patchManagerAttendance(payload: { present: boolean }) {
  const { data } = await apiClient.patch<ApiResponse<Record<string, unknown>>>('/hr/attendance/managers', payload);
  return data.data!;
}

// API_ID: HR-04
export async function getLeaves(params?: { branchId?: number; status?: string }) {
  const { data } = await apiClient.get<ApiResponse<LeaveRequestDto[]>>('/hr/leaves', { params });
  return data.data ?? [];
}

// API_ID: HR-05
export async function createLeave(payload: { startDate: string; endDate: string; reason: string }) {
  const { data } = await apiClient.post<ApiResponse<LeaveRequestDto>>('/hr/leaves', payload);
  return data.data!;
}

// API_ID: HR-06
export async function patchLeave(
  leaveId: number,
  payload:
    | { action: 'WITHDRAW' }
    | { action: 'REVIEW'; decision: 'APPROVED' | 'REJECTED'; reviewNote?: string },
) {
  const { data } = await apiClient.patch<ApiResponse<Record<string, unknown>>>(`/hr/leaves/${leaveId}`, payload);
  return data.data!;
}

// API_ID: HR-07
export async function createShiftSwap(payload: {
  requesterScheduleId: number;
  targetScheduleId: number;
  reason: string;
}) {
  const { data } = await apiClient.post<ApiResponse<ShiftSwapDto>>('/hr/shift-swaps', payload);
  return data.data!;
}

// API_ID: HR-08
export async function patchShiftSwap(
  swapId: number,
  payload: {
    action: 'PEER_ACCEPT' | 'PEER_REJECT' | 'CANCEL' | 'MANAGER_APPROVE' | 'MANAGER_REJECT';
    reviewNote?: string;
  },
) {
  const { data } = await apiClient.patch<ApiResponse<Record<string, unknown>>>(`/hr/shift-swaps/${swapId}`, payload);
  return data.data!;
}
