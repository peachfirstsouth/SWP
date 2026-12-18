import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle } from 'lucide-react';
import { searchConsoleBookings } from '../../api/reception.api';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import { Pagination } from '../../components/Pagination';
import styles from './ConsoleBookingPages.module.css';

const PAGE_SIZE = 10;

const STATUS_LABELS: Record<string, string> = {
  PENDING_CONFIRMATION: 'Chờ xác nhận',
  CONFIRMED: 'Đã xác nhận',
  CHECKED_IN: 'Đã check-in',
  IN_PROGRESS: 'Đang cắt',
  COMPLETED: 'Hoàn tất',
  CANCELLED: 'Đã hủy',
  NO_SHOW: 'Không đến',
};

function statusBadgeClass(status: string) {
  if (status === 'COMPLETED' || status === 'IN_PROGRESS') return 'badge badgeOk';
  if (status === 'CANCELLED' || status === 'NO_SHOW') return 'badge badgeBad';
  if (status === 'PENDING_CONFIRMATION' || status === 'CHECKED_IN') return 'badge badgeWarn';
  return 'badge';
}

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

export function ConsoleBookingsListPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'ADMIN';

  const [phone, setPhone] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [status, setStatus] = useState('');
  const [source, setSource] = useState('');
  const [branchId, setBranchId] = useState('');
  const [hangingOnly, setHangingOnly] = useState(false);
  const [page, setPage] = useState(1);

  const bootQ = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    enabled: isAdmin,
    staleTime: 60_000,
  });

  const bookingsQ = useQuery({
    queryKey: ['console-bookings-list', phone, fromDate, toDate, status, source, branchId, hangingOnly, page],
    queryFn: () =>
      searchConsoleBookings({
        branchId: isAdmin && branchId ? Number(branchId) : undefined,
        fromDate: fromDate || undefined,
        toDate: toDate || undefined,
        status: status || undefined,
        source: source || undefined,
        phone: phone.trim() || undefined,
        hangingOnly: hangingOnly || undefined,
        page,
        pageSize: PAGE_SIZE,
      }),
  });

  const items = bookingsQ.data?.items ?? [];
  const total = bookingsQ.data?.meta?.total ?? items.length;
  const hasFilter = Boolean(phone || fromDate || toDate || status || source || branchId || hangingOnly);

  const resetFilters = () => {
    setPhone('');
    setFromDate('');
    setToDate('');
    setStatus('');
    setSource('');
    setBranchId('');
    setHangingOnly(false);
    setPage(1);
  };

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>BOOKING DIRECTORY · REC-02</p>
          <h1>Danh sách Lịch hẹn ({total})</h1>
        </div>
        <div className={styles.headActions}>
          {hasFilter && (
            <button type="button" className="btn btnSm" onClick={resetFilters}>
              Xóa bộ lọc
            </button>
          )}
          <Link to="/console/reception" className="btn btnCta btnSm">
            Bảng điều phối Quầy
          </Link>
        </div>
      </header>

      <div className={styles.filterCard}>
        <div className={styles.filterGrid}>
          <div className="field">
            <label htmlFor="bk-phone">Số điện thoại khách</label>
            <input
              id="bk-phone"
              type="search"
              placeholder="Nhập SĐT khách hàng..."
              value={phone}
              onChange={(e) => { setPhone(e.target.value); setPage(1); }}
            />
          </div>
          <div className="field">
            <label htmlFor="bk-from">Từ ngày</label>
            <input
              id="bk-from"
              type="date"
              value={fromDate}
              onChange={(e) => { setFromDate(e.target.value); setPage(1); }}
            />
          </div>
          <div className="field">
            <label htmlFor="bk-to">Đến ngày</label>
            <input
              id="bk-to"
              type="date"
              value={toDate}
              onChange={(e) => { setToDate(e.target.value); setPage(1); }}
            />
          </div>
          <div className="field">
            <label htmlFor="bk-status">Trạng thái</label>
            <select
              id="bk-status"
              value={status}
              onChange={(e) => { setStatus(e.target.value); setPage(1); }}
            >
              <option value="">Tất cả trạng thái</option>
              {Object.entries(STATUS_LABELS).map(([k, label]) => (
                <option key={k} value={k}>{label}</option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="bk-source">Nguồn đặt</label>
            <select
              id="bk-source"
              value={source}
              onChange={(e) => { setSource(e.target.value); setPage(1); }}
            >
              <option value="">Tất cả nguồn</option>
              <option value="ONLINE">Đặt Online</option>
              <option value="PHONE">Qua tổng đài</option>
              <option value="WALK_IN">Khách Walk-in</option>
            </select>
          </div>
          {isAdmin && (
            <div className="field">
              <label htmlFor="bk-branch">Chi nhánh</label>
              <select
                id="bk-branch"
                value={branchId}
                onChange={(e) => { setBranchId(e.target.value); setPage(1); }}
              >
                <option value="">Toàn chuỗi</option>
                {(bootQ.data?.branches ?? []).map((b) => (
                  <option key={b.branchId} value={b.branchId}>{b.name}</option>
                ))}
              </select>
            </div>
          )}
        </div>
        <div className={styles.filterFooter}>
          <button
            type="button"
            className={hangingOnly ? `${styles.filterToggle} ${styles.filterToggleActive}` : styles.filterToggle}
            aria-pressed={hangingOnly}
            onClick={() => { setHangingOnly((v) => !v); setPage(1); }}
          >
            <span className={hangingOnly ? styles.toggleDotActive : styles.toggleDot} aria-hidden="true" />
            <span>Chỉ xem lịch treo cuối ngày (quá giờ chưa chốt)</span>
          </button>
          {hasFilter && (
            <button type="button" className={styles.inlineActionBtn} onClick={resetFilters}>
              Đặt lại bộ lọc
            </button>
          )}
        </div>
      </div>

      {bookingsQ.isError && <div className="alert alertBad">{getErrorMessage(bookingsQ.error)}</div>}

      <div className={styles.card}>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr>
                <th>Mã lịch</th>
                <th>Thời gian</th>
                <th>Khách hàng</th>
                <th>Thợ / Chi nhánh</th>
                <th>Dịch vụ</th>
                <th>Trạng thái</th>
                <th className="num">Tổng tiền</th>
              </tr>
            </thead>
            <tbody>
              {bookingsQ.isLoading ? (
                <tr><td colSpan={7}>Đang tải danh sách lịch hẹn...</td></tr>
              ) : items.length === 0 ? (
                <tr><td colSpan={7}>Không có lịch hẹn nào phù hợp bộ lọc.</td></tr>
              ) : (
                items.map((b) => {
                  const loungeTotal = b.preOrder && b.preOrder.status !== 'CANCELLED' ? b.preOrder.finalAmount : 0;
                  return (
                    <tr key={b.bookingId}>
                      <td>
                        <Link to={`/console/bookings/${b.bookingId}`} className={styles.codeLink}>
                          {b.bookingCode}
                        </Link>
                        <div className={styles.tagRow}>
                          <span className="badge">{b.bookingSource === 'WALK_IN' ? 'Walk-in' : b.bookingSource === 'PHONE' ? 'Tổng đài' : 'Online'}</span>
                          {b.chemicalSafetyAlert && (
                            <span className="badge badgeBad" title="Cảnh báo dị ứng hóa chất">
                              <AlertTriangle size={11} /> Dị ứng
                            </span>
                          )}
                        </div>
                      </td>
                      <td className="tabular">
                        <div>{new Date(b.startAt).toLocaleDateString('vi-VN')}</div>
                        <div className={styles.muted}>
                          {new Date(b.startAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} · {b.totalDurationMinutes}p
                        </div>
                      </td>
                      <td>
                        <strong>{b.customerName}</strong>
                        <div className={styles.muted}>{b.customerPhone}</div>
                      </td>
                      <td>
                        <div>{b.barberName ?? 'Chưa gán thợ'}</div>
                        <div className={styles.muted}>{b.branchName}</div>
                      </td>
                      <td>
                        <div className={styles.svcSummary}>
                          {b.services.map((s) => s.serviceName).join(', ')}
                        </div>
                        {b.preOrder && (
                          <div className={styles.tagRow}>
                            <span className="badge badgeWarn">Lounge: {b.preOrder.items.length} món</span>
                          </div>
                        )}
                      </td>
                      <td>
                        <span className={statusBadgeClass(b.status)}>
                          {STATUS_LABELS[b.status] ?? b.status}
                        </span>
                      </td>
                      <td className="num">
                        <strong className={styles.price}>{formatVnd(b.finalAmount + loungeTotal)}</strong>
                        {loungeTotal > 0 && (
                          <div className={styles.muted}>DV + Lounge</div>
                        )}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        <Pagination
          page={page}
          pageSize={PAGE_SIZE}
          totalItems={total}
          itemLabel="lịch hẹn"
          onPageChange={setPage}
        />
      </div>
    </div>
  );
}
