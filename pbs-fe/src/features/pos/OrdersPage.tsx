import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { listPosOrders } from '../../api/payments.api';
import type { OrderListItem } from '../../types/payments';
import { AdminModal } from '../admin/AdminModal';
import styles from '../reception/ReceptionPage.module.css';

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

function statusBadgeClass(status: string) {
  if (status === 'COMPLETED') return 'badge badgeOk';
  if (status === 'CANCELLED') return 'badge badgeBad';
  return 'badge badgeWarn';
}

function statusLabel(status: string) {
  switch (status) {
    case 'COMPLETED':
      return 'Hoàn tất';
    case 'PREORDER_PENDING':
      return 'Chờ pha chế';
    case 'LOUNGE_SERVED':
      return 'Đã phục vụ Lounge';
    case 'CANCELLED':
      return 'Đã hủy';
    default:
      return status;
  }
}

export function OrdersPage() {
  const [searchParams] = useSearchParams();
  const initialOrderCode = searchParams.get('orderCode') ?? '';
  const [search, setSearch] = useState(initialOrderCode);
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [sourceFilter, setSourceFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [selectedOrder, setSelectedOrder] = useState<OrderListItem | null>(null);
  const [autoOpened, setAutoOpened] = useState(false);

  const q = useQuery({
    queryKey: ['console-pos-orders', fromDate, toDate],
    queryFn: () =>
      listPosOrders({
        fromDate: fromDate || undefined,
        toDate: toDate || undefined,
        page: 1,
        pageSize: 50,
      }),
  });

  const rawOrders = useMemo(() => q.data?.items ?? [], [q.data]);

  useEffect(() => {
    if (!initialOrderCode || autoOpened || rawOrders.length === 0) return;
    const match = rawOrders.find((o) => o.orderCode.toLowerCase() === initialOrderCode.toLowerCase());
    if (match) {
      setSelectedOrder(match);
      setAutoOpened(true);
    }
  }, [initialOrderCode, autoOpened, rawOrders]);
  const orders = useMemo(() => {
    const term = search.trim().toLowerCase();
    return rawOrders.filter((o) => {
      if (term) {
        const hitCode = o.orderCode.toLowerCase().includes(term);
        const hitStaff = (o.staffName ?? '').toLowerCase().includes(term);
        const hitItem = o.items.some((it) => it.productName.toLowerCase().includes(term));
        if (!hitCode && !hitStaff && !hitItem) return false;
      }
      if (sourceFilter === 'POS' && o.bookingId !== null) return false;
      if (sourceFilter === 'LOUNGE' && o.bookingId === null) return false;
      if (statusFilter && o.status !== statusFilter) return false;
      return true;
    });
  }, [rawOrders, search, sourceFilter, statusFilter]);

  const hasFilter = Boolean(search || fromDate || toDate || sourceFilter || statusFilter);

  function resetFilters() {
    setSearch('');
    setFromDate('');
    setToDate('');
    setSourceFilter('');
    setStatusFilter('');
  }

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>POS &amp; LOUNGE ORDERS · PAY-04</p>
          <h1>Danh sách Đơn hàng ({orders.length}/{q.data?.meta?.total ?? rawOrders.length})</h1>
        </div>
        {hasFilter && (
          <button type="button" className="btn btnSm" onClick={resetFilters}>
            Xóa bộ lọc
          </button>
        )}
      </header>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(160px, 1fr))', gap: 10 }}>
        <div className="field">
          <label htmlFor="ord-q">Tìm kiếm</label>
          <input
            id="ord-q"
            type="search"
            placeholder="Mã đơn, sản phẩm, nhân viên..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        <div className="field">
          <label htmlFor="ord-from">Từ ngày</label>
          <input id="ord-from" type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
        </div>
        <div className="field">
          <label htmlFor="ord-to">Đến ngày</label>
          <input id="ord-to" type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
        </div>
        <div className="field">
          <label htmlFor="ord-src">Nguồn đơn</label>
          <select id="ord-src" value={sourceFilter} onChange={(e) => setSourceFilter(e.target.value)}>
            <option value="">Tất cả nguồn</option>
            <option value="POS">POS tại quầy</option>
            <option value="LOUNGE">Pre-order Lounge</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="ord-st">Trạng thái</label>
          <select id="ord-st" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả trạng thái</option>
            <option value="COMPLETED">Hoàn tất</option>
            <option value="PREORDER_PENDING">Chờ pha chế</option>
            <option value="LOUNGE_SERVED">Đã phục vụ Lounge</option>
            <option value="CANCELLED">Đã hủy</option>
          </select>
        </div>
      </div>

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Mã đơn</th>
              <th>Thời gian</th>
              <th>Nhân viên / Chi nhánh</th>
              <th>Chi tiết món</th>
              <th>Trạng thái</th>
              <th className="num">Thành tiền</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {orders.length === 0 ? (
              <tr><td colSpan={7}>Không có đơn hàng nào phù hợp.</td></tr>
            ) : (
              orders.map((o) => (
                <tr key={o.orderId}>
                  <td>
                    <code>{o.orderCode}</code>
                    <div style={{ marginTop: 4 }}>
                      {o.bookingId ? (
                        <Link to={`/console/bookings/${o.bookingId}`} className="badge badgeWarn">
                          Lounge · Lịch #{o.bookingId}
                        </Link>
                      ) : (
                        <span className="badge">POS</span>
                      )}
                    </div>
                  </td>
                  <td className="tabular">{new Date(o.createdAt).toLocaleString('vi-VN')}</td>
                  <td>
                    <strong>{o.staffName ?? 'Pre-order Online'}</strong>
                    <div className={styles.meta}>{o.branchName}</div>
                  </td>
                  <td>
                    {o.items.map((it, idx) => (
                      <div key={`${o.orderId}-${it.productId}-${idx}`}>
                        {it.productName} <span className="tabular">×{it.quantity}</span>{' '}
                        <span className={styles.meta}>({formatVnd(it.unitPrice * it.quantity)})</span>
                      </div>
                    ))}
                  </td>
                  <td><span className={statusBadgeClass(o.status)}>{statusLabel(o.status)}</span></td>
                  <td className="num">
                    <strong>{formatVnd(o.finalAmount)}</strong>
                    {o.discountAmount > 0 && (
                      <div className={styles.meta}>−{formatVnd(o.discountAmount)}</div>
                    )}
                  </td>
                  <td>
                    <button
                      type="button"
                      className="btn btnSm"
                      onClick={() => setSelectedOrder(o)}
                    >
                      Chi tiết
                    </button>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <AdminModal
        open={Boolean(selectedOrder)}
        title={selectedOrder ? `Chi tiết đơn ${selectedOrder.orderCode}` : 'Chi tiết đơn hàng'}
        onClose={() => setSelectedOrder(null)}
      >
        {selectedOrder && (
          <div className="formStack">
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 10, fontSize: 14 }}>
              <div>
                <span className={styles.meta}>Trạng thái</span>
                <div style={{ marginTop: 4 }}>
                  <span className={statusBadgeClass(selectedOrder.status)}>{statusLabel(selectedOrder.status)}</span>
                </div>
              </div>
              <div>
                <span className={styles.meta}>Thời gian</span>
                <div className="tabular" style={{ marginTop: 4 }}>
                  {new Date(selectedOrder.createdAt).toLocaleString('vi-VN')}
                </div>
              </div>
              <div>
                <span className={styles.meta}>Chi nhánh</span>
                <div style={{ marginTop: 4 }}><strong>{selectedOrder.branchName}</strong></div>
              </div>
              <div>
                <span className={styles.meta}>Nhân viên / Nguồn</span>
                <div style={{ marginTop: 4 }}>
                  <strong>{selectedOrder.staffName ?? 'Pre-order Online'}</strong>
                </div>
              </div>
            </div>

            {selectedOrder.bookingId && (
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, padding: '10px 12px', background: 'var(--bg)', border: '1px solid var(--line)', borderRadius: 'var(--radius-sm)' }}>
                <span>Gắn với lịch hẹn <strong>#{selectedOrder.bookingId}</strong></span>
                <Link
                  to={`/console/bookings/${selectedOrder.bookingId}`}
                  className="btn btnCta btnSm"
                  onClick={() => setSelectedOrder(null)}
                >
                  Xem lịch hẹn →
                </Link>
              </div>
            )}

            {selectedOrder.age18Confirmed && (
              <div className="alert alertWarn">Khách đã xác nhận đủ 18 tuổi cho đồ uống có cồn.</div>
            )}

            <div className="tableWrap">
              <table className="table" style={{ minWidth: 0 }}>
                <thead>
                  <tr>
                    <th>Sản phẩm / Đồ uống</th>
                    <th className="num">SL</th>
                    <th className="num">Đơn giá</th>
                    <th className="num">Thành tiền</th>
                  </tr>
                </thead>
                <tbody>
                  {selectedOrder.items.map((it, idx) => (
                    <tr key={`${selectedOrder.orderId}-${it.productId}-${idx}`}>
                      <td>
                        <strong>{it.productName}</strong>
                        {it.prepNote && <div className={styles.meta}>Ghi chú: {it.prepNote}</div>}
                      </td>
                      <td className="num">{it.quantity}</td>
                      <td className="num">{formatVnd(it.unitPrice)}</td>
                      <td className="num"><strong>{formatVnd(it.unitPrice * it.quantity)}</strong></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: 6, borderTop: '1px solid var(--line)', paddingTop: 12, fontSize: 14 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                <span className={styles.meta}>Tạm tính</span>
                <span className="tabular">{formatVnd(selectedOrder.subtotal)}</span>
              </div>
              {selectedOrder.discountAmount > 0 && (
                <div style={{ display: 'flex', justifyContent: 'space-between', color: 'var(--warn)' }}>
                  <span>Giảm giá{selectedOrder.discountReason ? ` (${selectedOrder.discountReason})` : ''}</span>
                  <span className="tabular">−{formatVnd(selectedOrder.discountAmount)}</span>
                </div>
              )}
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 16, paddingTop: 6, borderTop: '1px dashed var(--line2)' }}>
                <strong>Tổng cộng</strong>
                <strong className="tabular" style={{ color: 'var(--gold)' }}>{formatVnd(selectedOrder.finalAmount)}</strong>
              </div>
            </div>
          </div>
        )}
      </AdminModal>
    </div>
  );
}
