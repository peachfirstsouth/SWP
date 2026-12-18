import { apiClient } from './client';
import type { ApiMeta, ApiResponse } from '../types/auth';
import type {
  InventoryStockItem,
  InventoryTransactionItem,
  InventoryTransactionsResponse,
} from '../types/payments';

// API_ID: INV-01
export async function getInventoryStocks(branchId?: number) {
  const { data } = await apiClient.get<ApiResponse<InventoryStockItem[]>>('/inventory/stocks', {
    params: branchId ? { branchId } : undefined,
  });
  return data.data ?? [];
}

// API_ID: INV-02
export async function getInventoryTransactions(params?: {
  branchId?: number;
  productId?: number;
  type?: string;
  referenceCode?: string;
  fromDate?: string;
  toDate?: string;
  page?: number;
  pageSize?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<InventoryTransactionsResponse>>('/inventory/transactions', { params });
  return { data: data.data!, meta: data.meta as ApiMeta | undefined };
}

// API_ID: INV-03
export async function createInventoryTransactions(payload: {
  type: 'STOCK_IN' | 'INTERNAL_USE' | 'DAMAGED' | 'ADJUSTMENT' | 'TRANSFER_OUT' | 'TRANSFER_IN';
  branchId?: number | null;
  referenceCode?: string | null;
  note: string;
  items: { productId: number; quantityDelta: number }[];
}) {
  const { data } = await apiClient.post<ApiResponse<InventoryTransactionItem[]>>('/inventory/transactions', payload);
  return data.data ?? [];
}
