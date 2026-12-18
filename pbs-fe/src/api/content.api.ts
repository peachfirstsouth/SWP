import { apiClient } from './client';
import type { ApiResponse } from '../types/auth';
import type { BlogManageDto, NotificationsListResponse } from '../types/hr';

// API_ID: CNT-01
export async function getManageBlogPosts(status?: string) {
  const { data } = await apiClient.get<ApiResponse<BlogManageDto[]>>('/blog/manage', {
    params: status ? { status } : undefined,
  });
  return data.data ?? [];
}

// API_ID: CNT-02
export async function createBlogPost(payload: {
  title: string;
  slug?: string;
  summary?: string;
  content: string;
  thumbnailUrl?: string;
  status: 'DRAFT' | 'PENDING';
}) {
  const { data } = await apiClient.post<ApiResponse<BlogManageDto>>('/blog/manage', payload);
  return data.data!;
}

// API_ID: CNT-03
export async function patchBlogPost(
  postId: number,
  payload:
    | {
        action: 'UPDATE';
        title?: string;
        slug?: string;
        summary?: string;
        content?: string;
        thumbnailUrl?: string;
        status?: 'DRAFT' | 'PENDING' | 'PUBLISHED';
      }
    | { action: 'REVIEW'; decision: 'PUBLISHED' | 'REJECTED'; rejectReason?: string },
) {
  const { data } = await apiClient.patch<ApiResponse<BlogManageDto>>(`/blog/manage/${postId}`, payload);
  return data.data!;
}

// API_ID: CNT-04
export async function deleteBlogPost(postId: number) {
  const { data } = await apiClient.delete<ApiResponse<{ deleted: boolean }>>(`/blog/manage/${postId}`);
  return data.data!;
}

// API_ID: CNT-05
export async function uploadImage(file: File) {
  const form = new FormData();
  form.append('file', file);
  const { data } = await apiClient.post<ApiResponse<{ url: string }>>('/uploads/images', form, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
  return data.data!.url;
}

// API_ID: CNT-06
export async function getNotifications(limit = 50) {
  const { data } = await apiClient.get<ApiResponse<NotificationsListResponse>>('/notifications', {
    params: { limit },
  });
  return data.data ?? { items: [], unreadCount: 0 };
}

// API_ID: CNT-07
export async function markNotificationsRead(payload: { notificationId?: number; all?: boolean }) {
  const { data } = await apiClient.patch<ApiResponse<{ updatedCount: number }>>('/notifications/read', payload);
  return data.data!;
}
