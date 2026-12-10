import { apiClient } from './client';
import type { ApiResponse } from '../types/auth';
import type {
  ApiMeta,
  BookingConfig,
  CancelReason,
  PagedResult,
  PublicBarber,
  PublicBlogPostDetail,
  PublicBlogPostListItem,
  PublicBranch,
  PublicProduct,
  PublicServiceCategory,
} from '../types/catalog';

interface PagedApiResponse<T> extends ApiResponse<T> {
  meta?: ApiMeta;
}

export const catalogApi = {
  // API_ID: CAT-01
  getBookingConfig: () =>
    apiClient.get<ApiResponse<BookingConfig>>('/public/booking-config').then((r) => r.data.data),

  // API_ID: CAT-02
  getBranches: () =>
    apiClient.get<ApiResponse<PublicBranch[]>>('/public/branches').then((r) => r.data.data),

  // API_ID: CAT-03
  getServices: () =>
    apiClient.get<ApiResponse<PublicServiceCategory[]>>('/public/services').then((r) => r.data.data),

  // API_ID: CAT-04
  getBranchBarbers: (branchId: number) =>
    apiClient.get<ApiResponse<PublicBarber[]>>(`/public/branches/${branchId}/barbers`).then((r) => r.data.data),

  // API_ID: CAT-05
  getProducts: (params?: { categoryId?: number; branchId?: number; q?: string; page?: number; pageSize?: number }): Promise<PagedResult<PublicProduct>> =>
    apiClient.get<PagedApiResponse<PublicProduct[]>>('/public/products', { params }).then((r) => ({
      items: r.data.data,
      meta: r.data.meta ?? { page: 1, pageSize: 20, total: r.data.data.length },
    })),

  // API_ID: CAT-06
  getProductDetail: (productId: number) =>
    apiClient.get<ApiResponse<PublicProduct>>(`/public/products/${productId}`).then((r) => r.data.data),

  // API_ID: CAT-07
  getPosts: (params?: { page?: number; pageSize?: number }): Promise<PagedResult<PublicBlogPostListItem>> =>
    apiClient.get<PagedApiResponse<PublicBlogPostListItem[]>>('/public/posts', { params }).then((r) => ({
      items: r.data.data,
      meta: r.data.meta ?? { page: 1, pageSize: 10, total: r.data.data.length },
    })),

  // API_ID: CAT-08
  getPostBySlug: (slug: string) =>
    apiClient.get<ApiResponse<PublicBlogPostDetail>>(`/public/posts/${slug}`).then((r) => r.data.data),

  // API_ID: CAT-09
  getCancelReasons: (params?: { applicableTo?: string; includeInactive?: boolean }) =>
    apiClient.get<ApiResponse<CancelReason[]>>('/cancel-reasons', { params }).then((r) => r.data.data),
};
