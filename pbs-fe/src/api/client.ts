import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import type { ApiResponse, AuthResponse } from '../types/auth';

const ACCESS_KEY = 'pbs_access_token';
const REFRESH_KEY = 'pbs_refresh_token';

export const tokenStore = {
  getAccess: () => localStorage.getItem(ACCESS_KEY),
  getRefresh: () => localStorage.getItem(REFRESH_KEY),
  set: (access: string, refresh: string) => {
    localStorage.setItem(ACCESS_KEY, access);
    localStorage.setItem(REFRESH_KEY, refresh);
  },
  clear: () => {
    localStorage.removeItem(ACCESS_KEY);
    localStorage.removeItem(REFRESH_KEY);
  },
};

export const apiClient = axios.create({
  baseURL: '/api/v1',
  withCredentials: true, // required for Guest HttpOnly Signed Cookie (pbs_guest_token)
});

apiClient.interceptors.request.use((config) => {
  const token = tokenStore.getAccess();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

let refreshPromise: Promise<string> | null = null;

// Single-flight 401 refresh prevents concurrent requests from rotating each other's refresh token
apiClient.interceptors.response.use(
  (res) => res,
  async (err: AxiosError<ApiResponse<unknown>>) => {
    const original = err.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;
    const isAuthUrl = original?.url?.includes('/auth/login') || original?.url?.includes('/auth/refresh');
    const refreshToken = tokenStore.getRefresh();

    if (err.response?.status === 401 && original && !original._retry && !isAuthUrl && refreshToken) {
      original._retry = true;
      try {
        if (!refreshPromise) {
          refreshPromise = axios
            .post<ApiResponse<AuthResponse>>('/api/v1/auth/refresh', { refreshToken }, { withCredentials: true })
            .then((r) => {
              tokenStore.set(r.data.data.accessToken, r.data.data.refreshToken);
              return r.data.data.accessToken;
            })
            .finally(() => {
              refreshPromise = null;
            });
        }
        const newAccess = await refreshPromise;
        original.headers.Authorization = `Bearer ${newAccess}`;
        return apiClient(original);
      } catch {
        tokenStore.clear();
        window.location.href = '/login';
      }
    }
    return Promise.reject(err);
  }
);

export function getApiErrorMessage(err: unknown, fallback = 'Đã xảy ra lỗi, vui lòng thử lại.'): string {
  if (axios.isAxiosError<ApiResponse<unknown>>(err)) {
    return err.response?.data?.error?.message ?? fallback;
  }
  return fallback;
}
