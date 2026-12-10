import { useQuery, useQueryClient } from '@tanstack/react-query';
import { authApi } from '../api/auth.api';
import { tokenStore } from '../api/client';

export const AUTH_ME_KEY = ['auth', 'me'] as const;

export function useAuth() {
  const qc = useQueryClient();
  const hasToken = Boolean(tokenStore.getAccess());

  const query = useQuery({
    queryKey: AUTH_ME_KEY,
    queryFn: authApi.getMe,
    enabled: hasToken,
    retry: false,
    staleTime: 60_000,
  });

  const logout = async () => {
    const refresh = tokenStore.getRefresh();
    if (refresh) {
      try {
        await authApi.logout(refresh);
      } catch {
        // Always clear local session even if server token already expired
      }
    }
    tokenStore.clear();
    qc.removeQueries({ queryKey: AUTH_ME_KEY });
  };

  return {
    user: query.data ?? null,
    isLoading: hasToken && query.isLoading,
    isAuthenticated: Boolean(query.data),
    logout,
  };
}
