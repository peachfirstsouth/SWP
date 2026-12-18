import { apiClient } from './client';
import type { ApiMeta, ApiResponse } from '../types/auth';
import type {
  PublicBarber,
  PublicBootstrap,
  PublicPostDetail,
  PublicPostSummary,
  PublicProduct,
} from '../types/catalog';

// API_ID: CAT-01
export async function getPublicBootstrap(includeInactiveCancelReasons = false) {
  const { data } = await apiClient.get<ApiResponse<PublicBootstrap>>('/public/bootstrap', {
    params: includeInactiveCancelReasons ? { includeInactiveCancelReasons: true } : undefined,
  });
  return data.data!;
}

// API_ID: CAT-02
export async function getBranchBarbers(branchId: number) {
  const { data } = await apiClient.get<ApiResponse<PublicBarber[]>>(`/public/branches/${branchId}/barbers`);
  return data.data!;
}

export type ProductSort = '' | 'bestseller' | 'price_asc' | 'price_desc';

// API_ID: CAT-03
export async function getPublicProducts(params?: {
  categoryId?: number;
  branchId?: number;
  q?: string;
  preorderable?: boolean;
  sort?: ProductSort;
  page?: number;
  pageSize?: number;
}) {
  const { data } = await apiClient.get<ApiResponse<PublicProduct[]>>('/public/products', { params });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}

// API_ID: CAT-04
export async function getPublicProductDetail(productId: number) {
  const { data } = await apiClient.get<ApiResponse<PublicProduct>>(`/public/products/${productId}`);
  return data.data!;
}

// API_ID: CAT-05
export async function getPublicPosts(page = 1, pageSize = 10) {
  const { data } = await apiClient.get<ApiResponse<PublicPostSummary[]>>('/public/posts', {
    params: { page, pageSize },
  });
  return { items: data.data ?? [], meta: data.meta as ApiMeta | undefined };
}

// API_ID: CAT-06
export async function getPublicPostBySlug(slug: string) {
  const { data } = await apiClient.get<ApiResponse<PublicPostDetail>>(`/public/posts/${slug}`);
  return data.data!;
}
