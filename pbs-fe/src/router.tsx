import { createBrowserRouter, Navigate } from 'react-router-dom';
import type { ReactElement } from 'react';
import { useAuth } from './hooks/useAuth';
import type { UserRole } from './types/auth';
import { AccountLayout, ConsoleLayout, PublicLayout } from './layouts/Layouts';
import { HomePage } from './features/home/HomePage';
import { LoginPage, RegisterPage, ResetPasswordPage } from './features/auth/AuthPages';
import { BranchesPage, ServicesPage } from './features/catalog/CatalogPages';
import { StylesAiPage } from './features/styles-ai/StylesAiPage';

function RequireRole({ roles, children }: { roles: UserRole[]; children: ReactElement }) {
  const { user, isLoading } = useAuth();
  if (isLoading) return <p>Đang kiểm tra phiên đăng nhập...</p>;
  if (!user) return <Navigate to="/login" replace />;
  if (!roles.includes(user.role)) {
    return <Navigate to={user.role === 'CUSTOMER' ? '/account' : '/console'} replace />;
  }
  return children;
}

function PlaceholderPage({ title }: { title: string }) {
  return (
    <section>
      <h1>{title}</h1>
      <p>Module này sẽ được bổ sung ở nhánh tính năng tương ứng.</p>
    </section>
  );
}

export const router = createBrowserRouter([
  {
    element: <PublicLayout />,
    children: [
      { path: '/', element: <HomePage /> },
      { path: '/branches', element: <BranchesPage /> },
      { path: '/services', element: <ServicesPage /> },
      { path: '/styles', element: <StylesAiPage /> },
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
      { path: '/reset-password', element: <ResetPasswordPage /> },
    ],
  },
  {
    path: '/account',
    element: (
      <RequireRole roles={['CUSTOMER']}>
        <AccountLayout />
      </RequireRole>
    ),
    children: [
      { index: true, element: <PlaceholderPage title="Tài khoản khách hàng" /> },
      { path: '*', element: <PlaceholderPage title="Tài khoản khách hàng" /> },
    ],
  },
  {
    path: '/console',
    element: (
      <RequireRole roles={['BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN']}>
        <ConsoleLayout />
      </RequireRole>
    ),
    children: [
      { index: true, element: <PlaceholderPage title="Console vận hành" /> },
      { path: '*', element: <PlaceholderPage title="Console vận hành" /> },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
]);
