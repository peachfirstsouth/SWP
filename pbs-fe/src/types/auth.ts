export type UserRole = 'CUSTOMER' | 'BARBER' | 'STAFF' | 'BRANCH_MANAGER' | 'ADMIN';

export interface ApiError {
  code: string;
  message: string;
}

export interface ApiMeta {
  page: number;
  pageSize: number;
  total: number;
}

export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: ApiError;
  meta?: ApiMeta;
}

export interface UserProfile {
  userId: number;
  role: UserRole;
  branchId: number | null;
  fullName: string;
  mobilePhone: string;
  email: string | null;
  avatarUrl: string | null;
  violationCount90d?: number | null;
  blockedUntilAt?: string | null;
  isRegularCustomer?: boolean | null;
  allergyTags?: string | null;
  allergyNote?: string | null;
}

export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  expiresInSeconds: number;
  user: UserProfile;
}

export interface PolicyItem {
  policyKey: string;
  policyValue: string;
  description: string | null;
  updatedAt: string;
}
