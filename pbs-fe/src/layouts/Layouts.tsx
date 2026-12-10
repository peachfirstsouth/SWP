import { useEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Menu, X } from 'lucide-react';
import { useAuth } from '../hooks/useAuth';
import type { UserRole } from '../types/auth';
import styles from './Layouts.module.css';

function useScrollToTop(pathname: string) {
  useEffect(() => {
    window.scrollTo({ top: 0, behavior: 'instant' });
  }, [pathname]);
}

function BrandMark() {
  return (
    <Link to="/" className={styles.brand}>
      <svg width="16" height="24" viewBox="0 0 16 24" aria-hidden="true">
        <rect x="2" y="1" width="12" height="22" fill="#ece2cd" />
        <path d="M2 5L14 1v4L2 9zm0 7L14 8v4L2 16zm0 7L14 15v4L2 23z" fill="#a31d24" />
      </svg>
      <span>Phantom Barber</span>
    </Link>
  );
}

export function PublicLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  useScrollToTop(pathname);
  const [openPath, setOpenPath] = useState<string | null>(null);
  const menuOpen = openPath === pathname;

  const onLogout = async () => {
    setOpenPath(null);
    await logout();
    navigate('/login');
  };

  const closeMenu = () => setOpenPath(null);

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <BrandMark />
        <button
          type="button"
          className={styles.menuBtn}
          aria-expanded={menuOpen}
          aria-label={menuOpen ? 'Đóng menu' : 'Mở menu'}
          onClick={() => setOpenPath(menuOpen ? null : pathname)}
        >
          {menuOpen ? <X size={20} aria-hidden="true" /> : <Menu size={20} aria-hidden="true" />}
        </button>
        <nav className={menuOpen ? `${styles.nav} ${styles.navOpen}` : styles.nav}>
          <NavLink to="/" end onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Trang chủ
          </NavLink>
          <NavLink to="/branches" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Chi nhánh
          </NavLink>
          <NavLink to="/services" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Dịch vụ
          </NavLink>
          <NavLink to="/shop" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Sản phẩm
          </NavLink>
          <NavLink to="/styles" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Quét mặt AI
          </NavLink>
          <NavLink to="/book" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Đặt lịch
          </NavLink>
          <NavLink to="/lookup" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Tra cứu
          </NavLink>
          <NavLink to="/blog" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Blog
          </NavLink>
          {user ? (
            <>
              <NavLink
                to={user.role === 'CUSTOMER' ? '/account/profile' : '/console'}
                onClick={closeMenu}
                className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
              >
                {user.role === 'CUSTOMER' ? 'Tài khoản' : 'Console'}
              </NavLink>
              <button type="button" className={styles.btnGhost} onClick={onLogout}>
                Đăng xuất
              </button>
            </>
          ) : (
            <>
              <NavLink to="/login" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
                Đăng nhập
              </NavLink>
              <Link to="/register" onClick={closeMenu} className={styles.btnPrimary}>
                Đăng ký
              </Link>
            </>
          )}
        </nav>
      </header>
      <main className={styles.container}>
        <Outlet />
      </main>
      <footer className={styles.footer}>
        <span>Phantom Barber Shop — The Dark Room</span>
        <span className="num">08:00 – 21:00 hằng ngày · UTC+7</span>
      </footer>
    </div>
  );
}

export function AccountLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  useScrollToTop(pathname);
  const [openPath, setOpenPath] = useState<string | null>(null);
  const menuOpen = openPath === pathname;

  const onLogout = async () => {
    setOpenPath(null);
    await logout();
    navigate('/login');
  };

  const closeMenu = () => setOpenPath(null);

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <BrandMark />
        <button
          type="button"
          className={styles.menuBtnSm}
          aria-expanded={menuOpen}
          aria-label={menuOpen ? 'Đóng menu' : 'Mở menu'}
          onClick={() => setOpenPath(menuOpen ? null : pathname)}
        >
          {menuOpen ? <X size={20} aria-hidden="true" /> : <Menu size={20} aria-hidden="true" />}
        </button>
        <nav className={menuOpen ? `${styles.navSm} ${styles.navOpen}` : styles.navSm}>
          <NavLink to="/account/bookings" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Lịch hẹn của tôi
          </NavLink>
          <NavLink to="/account/profile" onClick={closeMenu} className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Hồ sơ ({user?.fullName})
          </NavLink>
          <button type="button" className={styles.btnGhost} onClick={onLogout}>
            Đăng xuất
          </button>
        </nav>
      </header>
      <main className={styles.container}>
        <Outlet />
      </main>
    </div>
  );
}

interface MenuGroup {
  label: string;
  items: Array<{ to: string; label: string; roles: UserRole[] }>;
}

const CONSOLE_MENU: MenuGroup[] = [
  {
    label: 'Tài khoản',
    items: [
      { to: '/console/profile', label: 'Hồ sơ cá nhân', roles: ['BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/notifications', label: 'Thông báo', roles: ['BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
    ],
  },
  {
    label: 'Vận hành',
    items: [
      { to: '/console/reception', label: 'Điều phối quầy', roles: ['STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/barber/today', label: 'Lịch cắt hôm nay', roles: ['BARBER'] },
      { to: '/console/barber/calendar', label: 'Lịch cắt cá nhân', roles: ['BARBER'] },
      { to: '/console/barber/commissions', label: 'Hoa hồng cá nhân', roles: ['BARBER'] },
      { to: '/console/pos', label: 'Bán lẻ POS', roles: ['STAFF', 'BRANCH_MANAGER'] },
      { to: '/console/orders', label: 'Đơn hàng POS', roles: ['STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/payments', label: 'Giao dịch thu tiền', roles: ['STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/inventory', label: 'Kho chi nhánh', roles: ['STAFF', 'BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/inventory/stock-in', label: 'Nhập hàng (StockIn)', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/my-shifts', label: 'Đăng ký ca của tôi', roles: ['BARBER', 'STAFF'] },
      { to: '/console/rosters', label: 'Quản lý lịch ca', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/my-leaves', label: 'Đơn nghỉ phép của tôi', roles: ['BARBER', 'STAFF'] },
      { to: '/console/leaves', label: 'Duyệt nghỉ phép', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/blog/write', label: 'Viết bài Blog', roles: ['BARBER', 'STAFF', 'ADMIN'] },
      { to: '/console/blog/approval', label: 'Duyệt bài Blog', roles: ['ADMIN'] },
      { to: '/console/leaderboard', label: 'Bảng xếp hạng thợ', roles: ['BARBER', 'BRANCH_MANAGER', 'ADMIN'] },
    ],
  },
  {
    label: 'Báo cáo & KPI',
    items: [
      { to: '/console/dashboard', label: 'Dashboard tổng quan', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/reports/cashflow', label: 'Báo cáo dòng tiền', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/reports/revenue', label: 'Doanh thu & Lợi nhuận', roles: ['BRANCH_MANAGER', 'ADMIN'] },
      { to: '/console/reports/productivity', label: 'Năng suất thợ', roles: ['BRANCH_MANAGER', 'ADMIN'] },
    ],
  },
  {
    label: 'Quản trị chuỗi',
    items: [
      { to: '/console/admin/branches', label: 'Chi nhánh', roles: ['ADMIN'] },
      { to: '/console/admin/closures', label: 'Lịch nghỉ lễ', roles: ['ADMIN'] },
      { to: '/console/admin/categories', label: 'Danh mục', roles: ['ADMIN'] },
      { to: '/console/admin/services', label: 'Dịch vụ (20p)', roles: ['ADMIN'] },
      { to: '/console/admin/products', label: 'Sản phẩm & Giá vốn', roles: ['ADMIN'] },
      { to: '/console/admin/shifts', label: 'Khung ca làm', roles: ['ADMIN'] },
      { to: '/console/admin/users', label: 'Nhân sự & Thợ', roles: ['ADMIN'] },
      { to: '/console/admin/cancel-reasons', label: 'Lý do hủy lịch', roles: ['ADMIN'] },
      { to: '/console/admin/policies', label: '24 Chính sách hệ thống', roles: ['ADMIN'] },
      { to: '/console/admin/violations', label: 'Vi phạm & Khóa online', roles: ['ADMIN'] },
    ],
  },
];

export function ConsoleLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  useScrollToTop(pathname);
  const [openPath, setOpenPath] = useState<string | null>(null);
  const drawerOpen = openPath === pathname;

  const onLogout = async () => {
    setOpenPath(null);
    await logout();
    navigate('/login');
  };

  const closeDrawer = () => setOpenPath(null);

  return (
    <div className={styles.consoleWrap}>
      {drawerOpen && <div className={styles.drawerBackdrop} onClick={closeDrawer} aria-hidden="true" />}
      <aside className={drawerOpen ? `${styles.sidebar} ${styles.sidebarOpen}` : styles.sidebar}>
        <div className={styles.sidebarBrand}>
          <BrandMark />
          <button
            type="button"
            className={styles.consoleMenuBtn}
            aria-label="Đóng menu"
            onClick={closeDrawer}
          >
            <X size={20} aria-hidden="true" />
          </button>
        </div>
        {CONSOLE_MENU.map((group) => {
          const visible = group.items.filter((i) => user && i.roles.includes(user.role));
          if (visible.length === 0) return null;
          return (
            <div key={group.label} className={styles.sidebarGroup}>
              <div className={styles.sidebarGroupLabel}>{group.label}</div>
              {visible.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.to === '/console'}
                  onClick={closeDrawer}
                  className={({ isActive }) => (isActive ? `${styles.sidebarLink} ${styles.sidebarLinkActive}` : styles.sidebarLink)}
                >
                  {item.label}
                </NavLink>
              ))}
            </div>
          );
        })}
      </aside>
      <div className={styles.consoleMain}>
        <header className={styles.consoleTopbar}>
          <div className={styles.topbarLeft}>
            <button
              type="button"
              className={styles.consoleMenuBtn}
              aria-expanded={drawerOpen}
              aria-label={drawerOpen ? 'Đóng menu' : 'Mở menu'}
              onClick={() => setOpenPath(drawerOpen ? null : pathname)}
            >
              <Menu size={20} aria-hidden="true" />
            </button>
            <span className={styles.badge}>
              {user?.role} {user?.branchId ? `· Chi nhánh #${user.branchId}` : '· Toàn chuỗi'}
            </span>
          </div>
          <div className={styles.topbarRight}>
            <span className={styles.topbarUser}>{user?.fullName}</span>
            <button type="button" className={styles.btnGhost} onClick={onLogout}>
              Đăng xuất
            </button>
          </div>
        </header>
        <main className={styles.consoleBody}>
          <Outlet />
        </main>
      </div>
    </div>
  );
}
