import { useEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Bell, ExternalLink, LogOut, Menu, X } from 'lucide-react';
import { getHomePathForRole, useAuth } from '../hooks/useAuth';
import { useUnreadNotifications } from '../hooks/useUnreadNotifications';
import type { UserRole } from '../types/auth';
import styles from './Layouts.module.css';

function navCls({ isActive }: { isActive: boolean }) {
  return isActive ? `${styles.navLink} ${styles.navLinkActive}` : styles.navLink;
}

function sideCls({ isActive }: { isActive: boolean }) {
  return isActive ? `${styles.sideLink} ${styles.sideLinkActive}` : styles.sideLink;
}

export function PublicLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    window.scrollTo(0, 0);
    setMenuOpen(false);
  }, [pathname]);

  return (
    <>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <button
            type="button"
            className={styles.menuBtn}
            aria-label="Mở menu"
            aria-expanded={menuOpen}
            onClick={() => setMenuOpen((o) => !o)}
          >
            {menuOpen ? <X size={18} /> : <Menu size={18} />}
            <span>Menu</span>
          </button>
          <Link to="/" className={styles.brand}>PHANTOM BARBER</Link>
          {menuOpen && <div className={styles.drawerBackdrop} onClick={() => setMenuOpen(false)} />}
          <nav className={menuOpen ? `${styles.nav} ${styles.navOpen}` : styles.nav}>
            <NavLink to="/branches" className={navCls}>Chi nhánh</NavLink>
            <NavLink to="/services" className={navCls}>Dịch vụ</NavLink>
            <NavLink to="/shop" className={navCls}>Shop &amp; Lounge</NavLink>
            <NavLink to="/styles" className={navCls}>Quét mặt AI</NavLink>
            <NavLink to="/blog" className={navCls}>Blog</NavLink>
            <NavLink to="/book" className={navCls}>Đặt lịch</NavLink>
            <NavLink to="/lookup" className={navCls}>Tra cứu</NavLink>
          </nav>
          <div className={styles.headerActions}>
            {user ? (
              <>
                <Link to={getHomePathForRole(user.role)} className={styles.navLink}>{user.fullName}</Link>
                <button
                  type="button"
                  className="btn btnSm"
                  onClick={async () => {
                    await logout();
                    navigate('/login');
                  }}
                >
                  Đăng xuất
                </button>
              </>
            ) : (
              <Link to="/login" className="btn btnCta btnSm">Đăng nhập</Link>
            )}
          </div>
        </div>
      </header>
      <main className={styles.main}>
        <Outlet />
      </main>
      <footer className={styles.footer}>
        <div className={styles.footerGrid}>
          <div className={styles.footerBrandCol}>
            <Link to="/" className={styles.brand}>PHANTOM BARBER</Link>
            <p className={styles.footerDesc}>
              Không gian cắt tóc cổ điển chuẩn quý ông Anh Quốc, lưới đặt lịch 20 phút chính xác và trải nghiệm Phantom Lounge tại Sài Gòn.
            </p>
            <p className={styles.footerHours}>Giờ phục vụ: 09:00 – 21:00 hàng ngày (UTC+7)</p>
          </div>

          <div className={styles.footerCol}>
            <h3 className={styles.footerHeading}>Khám phá</h3>
            <ul className={styles.footerLinks}>
              <li><Link to="/">Trang chủ</Link></li>
              <li><Link to="/branches">Chi nhánh &amp; Thợ cắt</Link></li>
              <li><Link to="/services">Bảng dịch vụ</Link></li>
              <li><Link to="/shop">Shop &amp; Lounge</Link></li>
              <li><Link to="/blog">Tạp chí Phantom</Link></li>
            </ul>
          </div>

          <div className={styles.footerCol}>
            <h3 className={styles.footerHeading}>Trải nghiệm</h3>
            <ul className={styles.footerLinks}>
              <li><Link to="/book">Đặt lịch hẹn</Link></li>
              <li><Link to="/styles">Quét mặt AI chọn kiểu</Link></li>
              <li><Link to="/lookup">Tra cứu lịch hẹn</Link></li>
              <li><Link to={user ? getHomePathForRole(user.role) : '/login'}>{user ? 'Tài khoản của tôi' : 'Đăng nhập / Đăng ký'}</Link></li>
            </ul>
          </div>

          <div className={styles.footerCol}>
            <h3 className={styles.footerHeading}>Liên hệ</h3>
            <ul className={styles.footerInfo}>
              <li>Hotline: <strong className="tabular">1900 6868</strong></li>
              <li>Email: concierge@phantombarber.vn</li>
              <li>Trụ sở: Quận 1, TP. Hồ Chí Minh</li>
            </ul>
            <Link to="/book" className="btn btnCta btnSm">Đặt lịch ngay</Link>
          </div>
        </div>

        <div className={styles.footerBottom}>
          <span>© 2026 Phantom Barber. Bảo lưu mọi quyền.</span>
          <span>Classic Grooming &amp; Gentlemen&apos;s Lounge</span>
        </div>
      </footer>
    </>
  );
}

export function AccountLayout() {
  return (
    <div className={styles.accountGrid}>
      <aside className={styles.accountMenu}>
        <div className={styles.sideGroupTitle}>Tài khoản</div>
        <NavLink to="/account/profile" className={sideCls}>Hồ sơ &amp; Dị ứng</NavLink>
        <NavLink to="/account/bookings" className={sideCls}>Lịch hẹn của tôi</NavLink>
      </aside>
      <section>
        <Outlet />
      </section>
    </div>
  );
}

type MenuGroup = { group: string; items: { to: string; label: string }[] };

const ROLE_LABELS: Record<Exclude<UserRole, 'CUSTOMER'>, string> = {
  ADMIN: 'Quản trị viên',
  BRANCH_MANAGER: 'Quản lý chi nhánh',
  STAFF: 'Nhân viên',
  BARBER: 'Thợ cắt',
};

// Nhóm theo câu hỏi người xem cần trả lời: kinh doanh, tiền đã thu, hiệu suất thợ.
const REPORT_GROUPS: MenuGroup[] = [
  { group: 'Tổng quan', items: [{ to: '/console/dashboard', label: 'Tổng quan' }] },
  {
    group: 'Tài chính',
    items: [
      { to: '/console/reports/revenue', label: 'Doanh thu & lãi gộp' },
      { to: '/console/reports/cashflow', label: 'Đối soát két & PayOS' },
    ],
  },
  {
    group: 'Hiệu suất thợ',
    items: [
      { to: '/console/reports/productivity', label: 'Năng suất' },
      { to: '/console/leaderboard', label: 'Xếp hạng thợ' },
    ],
  },
];

const CONSOLE_MENU: Record<Exclude<UserRole, 'CUSTOMER'>, MenuGroup[]> = {
  ADMIN: [
    ...REPORT_GROUPS,
    {
      group: 'Vận hành',
      items: [
        { to: '/console/inventory', label: 'Kho hàng' },
        { to: '/console/attendance', label: 'Xem điểm danh' },
        { to: '/console/blog/write', label: 'Viết blog' },
        { to: '/console/blog/approval', label: 'Duyệt blog' },
        { to: '/console/admin/violations', label: 'Khách & Vi phạm' },
      ],
    },
    {
      group: 'Cấu hình',
      items: [
        { to: '/console/admin/branches', label: 'Chi nhánh' },
        { to: '/console/admin/team', label: 'Nhân sự' },
        { to: '/console/admin/catalog', label: 'Dịch vụ & Sản phẩm' },
        { to: '/console/admin/categories', label: 'Danh mục' },
        { to: '/console/admin/shifts', label: 'Ca làm' },
        { to: '/console/admin/cancel-reasons', label: 'Lý do hủy' },
        { to: '/console/admin/policies', label: 'Chính sách' },
      ],
    },
    { group: 'Cá nhân', items: [{ to: '/console/profile', label: 'Hồ sơ' }] },
  ],
  BRANCH_MANAGER: [
    ...REPORT_GROUPS,
    {
      group: 'Quầy (chỉ xem)',
      items: [
        { to: '/console/reception', label: 'Điều phối' },
        { to: '/console/bookings', label: 'Lịch hẹn' },
        { to: '/console/customers', label: 'Khách hàng' },
        { to: '/console/pos', label: 'Bán lẻ' },
        { to: '/console/orders', label: 'Đơn hàng' },
        { to: '/console/payments', label: 'Giao dịch' },
        { to: '/console/handover', label: 'Ghi chú ca' },
      ],
    },
    { group: 'Kho', items: [{ to: '/console/inventory', label: 'Kho hàng' }] },
    {
      group: 'Nhân sự',
      items: [
        { to: '/console/rosters', label: 'Phân ca' },
        { to: '/console/attendance', label: 'Điểm danh' },
        { to: '/console/leaves', label: 'Duyệt nghỉ phép' },
      ],
    },
    {
      group: 'Cá nhân',
      items: [
        { to: '/console/profile', label: 'Hồ sơ' },
      ],
    },
  ],
  STAFF: [
    {
      group: 'Quầy',
      items: [
        { to: '/console/reception', label: 'Điều phối' },
        { to: '/console/bookings', label: 'Lịch hẹn' },
        { to: '/console/customers', label: 'Khách hàng' },
        { to: '/console/pos', label: 'Bán lẻ' },
        { to: '/console/orders', label: 'Đơn hàng' },
        { to: '/console/payments', label: 'Giao dịch' },
        { to: '/console/inventory', label: 'Tồn kho' },
        { to: '/console/handover', label: 'Ghi chú ca' },
      ],
    },
    {
      group: 'Cá nhân',
      items: [
        { to: '/console/my-shifts', label: 'Ca làm' },
        { to: '/console/my-leaves', label: 'Nghỉ phép' },
        { to: '/console/blog/write', label: 'Viết blog' },
        { to: '/console/profile', label: 'Hồ sơ' },
      ],
    },
  ],
  BARBER: [
    {
      group: 'Công việc',
      items: [
        { to: '/console/barber/today', label: 'Lịch hôm nay' },
        { to: '/console/barber/calendar', label: 'Lịch tuần' },
        { to: '/console/barber/commissions', label: 'Hoa hồng' },
        { to: '/console/leaderboard', label: 'Xếp hạng' },
      ],
    },
    {
      group: 'Cá nhân',
      items: [
        { to: '/console/my-shifts', label: 'Ca làm' },
        { to: '/console/my-leaves', label: 'Nghỉ phép' },
        { to: '/console/blog/write', label: 'Viết blog' },
        { to: '/console/profile', label: 'Hồ sơ' },
      ],
    },
  ],
};

export function ConsoleLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const [drawerOpen, setDrawerOpen] = useState(false);
  const role = user && user.role !== 'CUSTOMER' ? user.role : 'STAFF';
  const groups = CONSOLE_MENU[role];
  const unread = useUnreadNotifications(Boolean(user));

  useEffect(() => {
    window.scrollTo(0, 0);
    setDrawerOpen(false);
  }, [pathname]);

  return (
    <div className={styles.consoleShell}>
      <div className={styles.mobileBar}>
        <button
          type="button"
          className={styles.menuBtn}
          aria-label="Mở menu quản trị"
          aria-expanded={drawerOpen}
          onClick={() => setDrawerOpen((o) => !o)}
        >
          {drawerOpen ? <X size={18} /> : <Menu size={18} />}
          <span>Menu</span>
        </button>
        <Link to="/" className={styles.brand}>PHANTOM BARBER</Link>
      </div>
      {drawerOpen && <div className={styles.drawerBackdrop} onClick={() => setDrawerOpen(false)} />}
      <aside className={drawerOpen ? `${styles.sidebar} ${styles.sidebarOpen}` : styles.sidebar}>
        <div className={styles.sidebarHead}>
          <Link to="/" className={styles.sidebarBrandLink}>PHANTOM BARBER</Link>
          <div className={styles.sidebarUser}>
            <div className={styles.sidebarUserMeta}>
              <strong className={styles.sidebarUserName}>{user?.fullName ?? 'Nội bộ'}</strong>
              <span className={styles.sidebarRolePill}>{ROLE_LABELS[role]}</span>
            </div>
          </div>
        </div>

        <nav className={styles.sideNav} aria-label="Điều hướng quản trị">
          <div className={styles.sideGroup}>
            <NavLink
              to="/console/notifications"
              className={(a) => `${sideCls(a)} ${styles.notifLink}`}
              aria-label={`Thông báo, ${unread} chưa đọc`}
            >
              <Bell size={15} />
              <span>Thông báo</span>
              {unread > 0 && <span className={styles.notifCount}>{unread > 99 ? '99+' : unread}</span>}
            </NavLink>
          </div>
          {groups.map((g) => (
            <div key={g.group} className={styles.sideGroup}>
              <div className={styles.sideGroupTitle}>{g.group}</div>
              {g.items.map((item) => (
                <NavLink key={item.to} to={item.to} className={sideCls}>{item.label}</NavLink>
              ))}
            </div>
          ))}
        </nav>

        <div className={styles.sideFooter}>
          <Link to="/" className="btn btnSm">
            <ExternalLink size={14} />
            <span>Trang công khai</span>
          </Link>
          <button
            type="button"
            className="btn btnDanger btnSm"
            onClick={async () => {
              await logout();
              navigate('/login');
            }}
          >
            <LogOut size={14} />
            <span>Đăng xuất</span>
          </button>
        </div>
      </aside>
      <main className={styles.consoleMain}>
        <Outlet />
      </main>
    </div>
  );
}
