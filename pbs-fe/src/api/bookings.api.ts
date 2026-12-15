import { apiClient } from './client';
import type { ApiMeta, ApiResponse } from '../types/auth';
import type {
  CreateBookingRequest,
  CreateBookingResponse,
  CustomerBooking,
  GuestLookupRequest,
  PatchMyBookingRequest,
  SlotQueryRequest,
  SlotQueryResponse,
} from '../types/bookings';

const FP_KEY = 'pbs_device_fp';

function getDeviceFingerprint(): string {
  let fp = localStorage.getItem(FP_KEY);
  if (!fp) {
    fp = `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
    localStorage.setItem(FP_KEY, fp);
  }
  return fp;
}

// API_ID: BOOK-01
export async function queryBookingSlots(payload: SlotQueryRequest) {
  const { data } = await apiClient.post<ApiResponse<SlotQueryResponse>>('/bookings/slots', payload);
  return data.data!;
}

// API_ID: BOOK-02
export async function createBooking(payload: CreateBookingRequest) {
  const { data } = await apiClient.post<ApiResponse<CreateBookingResponse>>('/bookings', payload, {
    headers: { 'X-Device-Fingerprint': getDeviceFingerprint() },
  });
  return data.data!;
}

// API_ID: BOOK-03
export async function getMyBookings(params?: { bookingId?: number; page?: number; pageSize?: number }) {
  const { data } = await apiClient.get<ApiResponse<CustomerBooking[]>>('/bookings/me', { params });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}

// API_ID: BOOK-04
export async function lookupGuestBooking(payload: GuestLookupRequest) {
  const { data } = await apiClient.post<ApiResponse<CustomerBooking[]>>('/bookings/lookup', payload);
  return data.data ?? [];
}

// API_ID: BOOK-05
export async function patchMyBooking(bookingId: number, payload: PatchMyBookingRequest) {
  const { data } = await apiClient.patch<ApiResponse<CustomerBooking>>(`/bookings/me/${bookingId}`, payload);
  return data.data!;
}

