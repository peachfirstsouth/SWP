import { createBrowserRouter } from 'react-router-dom';
import { AccountLayout, ConsoleLayout, PublicLayout } from './layouts/Layouts';
import { GuestOnlyRoute, RequireRole } from './components/RouteGuards';
import { HomePage } from './features/home/HomePage';
import { LoginPage, RegisterPage, ResetPasswordPage } from './features/auth/AuthPages';
import { ProfilePage } from './features/profile/ProfilePage';
import { BranchesPage, ServicesPage } from './features/catalog/CatalogPages';
import { ShopDetailPage, ShopListPage } from './features/shop/ShopPages';
import { BlogDetailPage, BlogListPage } from './features/blog-public/BlogPublicPages';
import { StylesAiPage } from './features/styles-ai/StylesAiPage';
import { BookingPage } from './features/booking/BookingPage';
import { LookupPage } from './features/booking-lookup/LookupPage';
import { MyBookingDetailPage, MyBookingsListPage } from './features/my-bookings/MyBookingsPages';
import { AdminPoliciesPage } from './features/admin/AdminPoliciesPage';
import { AdminBranchesPage } from './features/admin/AdminBranchesPage';
import { AdminCategoriesPage } from './features/admin/AdminCategoriesPage';
import { AdminCatalogPage } from './features/admin/AdminCatalogPage';
import { AdminTeamPage } from './features/admin/AdminTeamPage';
import { AdminShiftsPage } from './features/admin/AdminShiftsPage';
import { AdminCancelReasonsPage } from './features/admin/AdminCancelReasonsPage';
import { AdminViolationsPage } from './features/admin/AdminViolationsPage';
import { ReceptionPage } from './features/reception/ReceptionPage';
import { CustomersPage } from './features/reception/CustomersPage';
import { HandoverPage } from './features/reception/HandoverPage';
import { ConsoleBookingDetailPage } from './features/console-booking/ConsoleBookingDetailPage';
import { ConsoleBookingsListPage } from './features/console-booking/ConsoleBookingsListPage';
import { BarberCalendarPage, BarberTodayPage } from './features/barber/BarberSchedulePages';
import { PaymentsPage } from './features/payments/PaymentsPage';
import { PosPage } from './features/pos/PosPage';
import { OrdersPage } from './features/pos/OrdersPage';
import { InventoryPage } from './features/inventory/InventoryPage';
import { MyShiftsPage } from './features/rosters/MyShiftsPage';
import { AttendancePage } from './features/attendance/AttendancePage';
import { RosterManagePage } from './features/rosters/RosterManagePage';
import { MyLeavesPage } from './features/leaves/MyLeavesPage';
import { LeaveApprovalPage } from './features/leaves/LeaveApprovalPage';
import { BlogWritePage } from './features/blog-console/BlogWritePage';
import { BlogApprovalPage } from './features/blog-console/BlogApprovalPage';
import { NotificationsPage } from './features/notifications/NotificationsPage';
import { DashboardPage } from './features/reports/DashboardPage';
import { CashflowReportPage, ProductivityReportPage, RevenueReportPage } from './features/reports/ReportsPages';
import { BarberCommissionsPage, LeaderboardPage } from './features/reports/LeaderboardAndCommissionsPages';

export const router = createBrowserRouter([
  {
    element: <PublicLayout />,
    children: [
      { path: '/', element: <HomePage /> },
      {
        element: <GuestOnlyRoute />,
        children: [
          { path: '/login', element: <LoginPage /> },
          { path: '/register', element: <RegisterPage /> },
          { path: '/reset-password', element: <ResetPasswordPage /> },
        ],
      },
      { path: '/branches', element: <BranchesPage /> },
      { path: '/services', element: <ServicesPage /> },
      { path: '/shop', element: <ShopListPage /> },
      { path: '/shop/:id', element: <ShopDetailPage /> },
      { path: '/styles', element: <StylesAiPage /> },
      { path: '/blog', element: <BlogListPage /> },
      { path: '/blog/:slug', element: <BlogDetailPage /> },
      { path: '/book', element: <BookingPage /> },
      { path: '/lookup', element: <LookupPage /> },
      {
        element: <RequireRole roles={['CUSTOMER']} />,
        children: [
          {
            path: '/account',
            element: <AccountLayout />,
            children: [
              { path: 'profile', element: <ProfilePage /> },
              { path: 'bookings', element: <MyBookingsListPage /> },
              { path: 'bookings/:id', element: <MyBookingDetailPage /> },
            ],
          },
        ],
      },
    ],
  },
  {
    element: <RequireRole roles={['BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN']} />,
    children: [
      {
        path: '/console',
        element: <ConsoleLayout />,
        children: [
          { path: 'reception', element: <ReceptionPage /> },
          { path: 'handover', element: <HandoverPage /> },
          { path: 'pos', element: <PosPage /> },
          { path: 'orders', element: <OrdersPage /> },
          { path: 'payments', element: <PaymentsPage /> },
          { path: 'inventory', element: <InventoryPage /> },
          { path: 'bookings/:id', element: <ConsoleBookingDetailPage /> },
          {
            element: <RequireRole roles={['STAFF', 'BRANCH_MANAGER']} />,
            children: [
              { path: 'bookings', element: <ConsoleBookingsListPage /> },
              { path: 'customers', element: <CustomersPage /> },
            ],
          },
          { path: 'notifications', element: <NotificationsPage /> },
          { path: 'profile', element: <ProfilePage /> },
          {
            element: <RequireRole roles={['BARBER', 'STAFF']} />,
            children: [
              { path: 'my-shifts', element: <MyShiftsPage /> },
              { path: 'my-leaves', element: <MyLeavesPage /> },
            ],
          },
          {
            element: <RequireRole roles={['BARBER']} />,
            children: [
              { path: 'barber/today', element: <BarberTodayPage /> },
              { path: 'barber/calendar', element: <BarberCalendarPage /> },
              { path: 'barber/commissions', element: <BarberCommissionsPage /> },
            ],
          },
          {
            element: <RequireRole roles={['BARBER', 'BRANCH_MANAGER', 'ADMIN']} />,
            children: [{ path: 'leaderboard', element: <LeaderboardPage /> }],
          },
          {
            element: <RequireRole roles={['BRANCH_MANAGER', 'ADMIN']} />,
            children: [
              { path: 'dashboard', element: <DashboardPage /> },
              { path: 'reports/cashflow', element: <CashflowReportPage /> },
              { path: 'reports/revenue', element: <RevenueReportPage /> },
              { path: 'reports/productivity', element: <ProductivityReportPage /> },
              { path: 'rosters', element: <RosterManagePage /> },
              { path: 'attendance', element: <AttendancePage /> },
              { path: 'leaves', element: <LeaveApprovalPage /> },
            ],
          },
          {
            element: <RequireRole roles={['BARBER', 'STAFF', 'ADMIN']} />,
            children: [{ path: 'blog/write', element: <BlogWritePage /> }],
          },
          {
            element: <RequireRole roles={['ADMIN']} />,
            children: [
              { path: 'blog/approval', element: <BlogApprovalPage /> },
              { path: 'admin/policies', element: <AdminPoliciesPage /> },
              { path: 'admin/branches', element: <AdminBranchesPage /> },
              { path: 'admin/categories', element: <AdminCategoriesPage /> },
              { path: 'admin/catalog', element: <AdminCatalogPage /> },
              { path: 'admin/products', element: <AdminCatalogPage initialTab="products" /> },
              { path: 'admin/team', element: <AdminTeamPage /> },
              { path: 'admin/shifts', element: <AdminShiftsPage /> },
              { path: 'admin/cancel-reasons', element: <AdminCancelReasonsPage /> },
              { path: 'admin/violations', element: <AdminViolationsPage /> },
            ],
          },
        ],
      },
    ],
  },
]);
