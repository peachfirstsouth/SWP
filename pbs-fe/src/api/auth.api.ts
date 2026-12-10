import { apiClient } from './client';
import type { ApiResponse, AuthResponse, MeProfile, SendOtpResponse } from '../types/auth';

export const authApi = {
  // API_ID: AUTH-01
  sendOtp: (payload: { mobilePhone: string; purpose: 'REGISTER' | 'RESET_PASSWORD'; turnstileToken?: string }) =>
    apiClient.post<ApiResponse<SendOtpResponse>>('/auth/otp/send', payload).then((r) => r.data.data),

  // API_ID: AUTH-02
  register: (payload: { fullName: string; mobilePhone: string; password: string; otpCode: string }) =>
    apiClient.post<ApiResponse<AuthResponse>>('/auth/register', payload).then((r) => r.data.data),

  // API_ID: AUTH-03
  login: (payload: { identifier: string; password: string }) =>
    apiClient.post<ApiResponse<AuthResponse>>('/auth/login', payload).then((r) => r.data.data),

  // API_ID: AUTH-04
  refresh: (refreshToken: string) =>
    apiClient.post<ApiResponse<AuthResponse>>('/auth/refresh', { refreshToken }).then((r) => r.data.data),

  // API_ID: AUTH-05
  logout: (refreshToken: string) =>
    apiClient.post<ApiResponse<{ loggedOut: boolean }>>('/auth/logout', { refreshToken }).then((r) => r.data.data),

  // API_ID: AUTH-06
  resetPassword: (payload: { mobilePhone: string; otpCode: string; newPassword: string }) =>
    apiClient.post<ApiResponse<{ reset: boolean }>>('/auth/password/reset', payload).then((r) => r.data.data),

  // API_ID: AUTH-07
  getMe: () => apiClient.get<ApiResponse<MeProfile>>('/auth/me').then((r) => r.data.data),

  // API_ID: AUTH-08
  updateMe: (payload: { fullName: string; avatarUrl?: string; currentPassword?: string; newPassword?: string }) =>
    apiClient.put<ApiResponse<MeProfile>>('/auth/me', payload).then((r) => r.data.data),
};
