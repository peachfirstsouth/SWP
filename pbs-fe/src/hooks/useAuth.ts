import { useQuery, useQueryClient } from '@tanstack/react-query';
import { getMe, revokeToken } from '../api/auth.api';
import { tokenStorage } from '../api/client';
import type { UserProfile, UserRole } from '../types/auth';

export const AUTH_ME_KEY = ['auth', 'me'] as const;

export function getHomePathForRole(role: UserRole): string {
  if (role === 'CUSTOMER') return '/account/profile';
  if (role === 'ADMIN' || role === 'BRANCH_MANAGER') return '/console/dashboard';
  if (role === 'BARBER') return '/console/barber/today';
  return '/console/reception';
}

export function useAuth() {
  const queryClient = useQueryClient();
  const hasToken = Boolean(tokenStorage.getAccess());

  const query = useQuery<UserProfile>({
    queryKey: AUTH_ME_KEY,
    queryFn: getMe,
    enabled: hasToken,
    retry: false,
    staleTime: 60_000,
  });

  async function logout() {
    const refresh = tokenStorage.getRefresh();
    try {
      if (refresh) await revokeToken(refresh);
    } catch {
      // ignore network errors on logout
    } finally {
      tokenStorage.clear();
      queryClient.removeQueries({ queryKey: AUTH_ME_KEY });
    }
  }

  return {
    user: hasToken ? query.data ?? null : null,
    isLoading: hasToken && query.isLoading,
    logout,
  };
}
