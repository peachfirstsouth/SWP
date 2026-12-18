import { apiClient } from './client';
import type { ApiMeta, ApiResponse } from '../types/auth';
import type {
  CreatePaymentRequest,
  CreatePaymentResponse,
  OrderListItem,
  PaymentItem,
  PayosOrderStatus,
} from '../types/payments';

// API_ID: PAY-01
export async function createPayment(payload: CreatePaymentRequest) {
  const { data } = await apiClient.post<ApiResponse<CreatePaymentResponse>>('/payments', payload);
  return data.data!;
}

// API_ID: PAY-03
export async function checkPayosOrderStatus(payosOrderCode: number) {
  const { data } = await apiClient.get<ApiResponse<PayosOrderStatus>>('/payments', {
    params: { payosOrderCode },
  });
  return data.data!;
}

// API_ID: PAY-03
export async function listPayments(params?: {
  branchId?: number;
  fromDate?: string;
  toDate?: string;
  method?: string;
  purpose?: string;
  page?: number;
  pageSize?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<PaymentItem[]>>('/payments', { params });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}

// API_ID: PAY-04
export async function listPosOrders(params?: {
  orderId?: number;
  branchId?: number;
  fromDate?: string;
  toDate?: string;
  page?: number;
  pageSize?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<OrderListItem[]>>('/pos/orders', { params });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}
