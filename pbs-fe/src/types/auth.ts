export interface ApiError {
  code: string;
  message: string;
}

export interface ApiResponse<T> {
  success: boolean;
  data: T;
  error?: ApiError;
}

export type UserRole = 'ADMIN' | 'BRANCH_MANAGER' | 'STAFF' | 'BARBER' | 'CUSTOMER';

export interface UserSummary {
  userId: number;
  role: UserRole;
  branchId: number | null;
  fullName: string;
  mobilePhone: string;
  email: string | null;
  avatarUrl: string | null;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  user: UserSummary;
}

export interface MeProfile extends UserSummary {
  violationCount90d: number | null;
  blockedUntilAt: string | null;
  isRegularCustomer: boolean | null;
}

export interface SendOtpResponse {
  message: string;
  cooldownSeconds: number;
  devOtp?: string | null;
}

export interface PolicyItem {
  policyKey: string;
  policyValue: string;
  description: string | null;
  updatedAt: string;
}
