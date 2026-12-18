import { Navigate, Outlet } from 'react-router-dom';
import { getHomePathForRole, useAuth } from '../hooks/useAuth';
import type { UserRole } from '../types/auth';

export function GuestOnlyRoute() {
  const { user, isLoading } = useAuth();
  if (isLoading) return <p>Đang xác thực phiên làm việc...</p>;
  if (user) return <Navigate to={getHomePathForRole(user.role)} replace />;
  return <Outlet />;
}

export function RequireRole({ roles }: { roles: UserRole[] }) {
  const { user, isLoading } = useAuth();
  if (isLoading) return <p>Đang xác thực phiên làm việc...</p>;
  if (!user) return <Navigate to="/login" replace />;
  if (!roles.includes(user.role)) return <Navigate to={getHomePathForRole(user.role)} replace />;
  return <Outlet />;
}

export function PlaceholderPage({ title }: { title: string }) {
  return (
    <section>
      <h1>{title}</h1>
      <p>Màn hình này sẽ được mở khóa ở giai đoạn tiếp theo.</p>
    </section>
  );
}
