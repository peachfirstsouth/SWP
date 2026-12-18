import { apiClient } from './client';
import type { ApiResponse, AuthTokenResponse, UserProfile } from '../types/auth';

// API_ID: AUTH-01
export async function sendOtp(payload: { mobilePhone: string; purpose: 'REGISTER' | 'RESET_PASSWORD'; turnstileToken?: string }) {
  const { data } = await apiClient.post<ApiResponse<{ message: string; expiresInSeconds: number; devOtp?: string }>>('/auth/otp', payload);
  return data.data!;
}

// API_ID: AUTH-02
export async function registerAccount(payload: { fullName: string; mobilePhone: string; password: string; otpCode: string }) {
  const { data } = await apiClient.post<ApiResponse<AuthTokenResponse>>('/auth/register', payload);
  return data.data!;
}

// API_ID: AUTH-03
export async function loginWithPassword(payload: { identifier: string; password: string }) {
  const { data } = await apiClient.post<ApiResponse<AuthTokenResponse>>('/auth/token', {
    grantType: 'PASSWORD',
    ...payload,
  });
  return data.data!;
}

// API_ID: AUTH-04
export async function revokeToken(refreshToken: string) {
  await apiClient.delete('/auth/token', { data: { refreshToken } });
}

// API_ID: AUTH-05
export async function resetPassword(payload: { mobilePhone: string; otpCode: string; newPassword: string }) {
  await apiClient.post('/auth/password-reset', payload);
}

// API_ID: AUTH-06
export async function getMe() {
  const { data } = await apiClient.get<ApiResponse<UserProfile>>('/auth/me');
  return data.data!;
}

// API_ID: AUTH-07
export async function updateMe(payload: {
  fullName?: string;
  avatarUrl?: string;
  currentPassword?: string;
  newPassword?: string;
  allergyTags?: string;
  allergyNote?: string;
}) {
  const { data } = await apiClient.patch<ApiResponse<UserProfile>>('/auth/me', payload);
  return data.data!;
}
