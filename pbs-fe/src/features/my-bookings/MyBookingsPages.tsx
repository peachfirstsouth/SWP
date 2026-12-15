import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getMyBookings, patchMyBooking, queryBookingSlots } from '../../api/bookings.api';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import type { CustomerBooking } from '../../types/bookings';
import styles from './MyBookingsPages.module.css';

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

const BOOKING_STATUS_LABELS: Record<string, string> = {
  PENDING_CONFIRMATION: 'Chờ xác nhận',
  CONFIRMED: 'Đã xác nhận',
  CHECKED_IN: 'Đã nhận khách',
  IN_PROGRESS: 'Đang thực hiện',
  COMPLETED: 'Hoàn tất',
  CANCELLED: 'Đã hủy',
  NO_SHOW: 'Vắng mặt',
};

const PREORDER_STATUS_LABELS: Record<string, string> = {
  PREORDER_PENDING: 'Chờ phục vụ',
  LOUNGE_SERVED: 'Đã phục vụ',
  PAID: 'Đã thanh toán',
  CANCELLED: 'Đã hủy',
};

function toIsoDate(d: Date): string {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

export function MyBookingsListPage() {
  const [page, setPage] = useState(1);
  const bookingsQ = useQuery({
    queryKey: ['my-bookings', page],
    queryFn: () => getMyBookings({ page, pageSize: 10 }),
  });

  const items = bookingsQ.data?.items ?? [];
  const total = bookingsQ.data?.meta?.total ?? items.length;
  const totalPages = Math.max(1, Math.ceil(total / 10));

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>TÀI KHOẢN KHÁCH HÀNG</p>
          <h1>Lịch hẹn của tôi</h1>
        </div>
        <Link to="/book" className="btn btnCta btnSm">+ Đặt lịch mới</Link>
      </header>

      {bookingsQ.isLoading ? (
        <p className={styles.muted}>Đang tải lịch hẹn...</p>
      ) : items.length === 0 ? (
        <p className={styles.muted}>Bạn chưa có lịch hẹn nào.</p>
      ) : (
        <div className={styles.list}>
          {items.map((b) => (
            <article key={b.bookingId} className={styles.card}>
              <div className={styles.cardHead}>
                <div>
                  <strong>{b.bookingCode}</strong>
                  {b.groupCode && <span className={styles.meta}> · Nhóm {b.groupCode}</span>}
                </div>
                <span className={styles.status}>{BOOKING_STATUS_LABELS[b.status] ?? b.status}</span>
              </div>
              <p className={styles.meta}>
                {b.branchName} · {new Date(b.startAt).toLocaleString('vi-VN')} ({b.totalDurationMinutes} phút)
              </p>
              <p className={styles.meta}>
                Thợ: {b.barberName ?? 'Để tiệm sắp xếp'} · {b.services.map((s) => s.serviceName).join(', ')} —{' '}
                <strong>{formatVnd(b.finalAmount)}</strong>
              </p>
              {b.preOrder && (
                <p className={styles.meta}>
                  Đồ uống Lounge ({b.preOrder.orderCode}): {PREORDER_STATUS_LABELS[b.preOrder.status] ?? b.preOrder.status} — {formatVnd(b.preOrder.finalAmount)}
                </p>
              )}
              <div className={styles.actions}>
                <Link to={`/account/bookings/${b.bookingId}`} className="btn btnSm">Chi tiết / Đổi - Hủy</Link>
                <Link to={`/book?rebook=${b.bookingId}`} className="btn btnCta btnSm">Đặt lại</Link>
              </div>
            </article>
          ))}
        </div>
      )}

      {totalPages > 1 && (
        <div className={styles.actions}>
          <button type="button" className="btn btnSm" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
            Trang trước
          </button>
          <span className={styles.meta}>Trang {page} / {totalPages}</span>
          <button type="button" className="btn btnSm" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
            Trang sau
          </button>
        </div>
      )}
    </div>
  );
}

export function MyBookingDetailPage() {
  const { id } = useParams();
  const bookingId = Number(id ?? 0);
  const queryClient = useQueryClient();

  const detailQ = useQuery({
    queryKey: ['my-booking-detail', bookingId],
    queryFn: () => getMyBookings({ bookingId }),
    enabled: bookingId > 0,
  });

  const booking: CustomerBooking | undefined = detailQ.data?.items?.[0];
  const [rescheduleOpen, setRescheduleOpen] = useState(false);
  const [newDate, setNewDate] = useState(() => toIsoDate(new Date()));
  const [newStartAt, setNewStartAt] = useState<string | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);
  const [cancelReasonId, setCancelReasonId] = useState<number | null>(null);

  // Lý do hủy phía khách (CUSTOMER/BOTH) chỉ để thống kê; hủy muộn vẫn tính vi phạm theo thời gian
  const bootQ = useQuery({ queryKey: ['public', 'bootstrap'], queryFn: () => getPublicBootstrap() });
  const customerCancelReasons = (bootQ.data?.cancelReasons ?? []).filter((r) => r.isActive && r.applicableTo !== 'SHOP');

  const slotsQ = useQuery({
    queryKey: ['reschedule-slots', booking?.branchId, newDate, booking?.bookingId],
    queryFn: () =>
      queryBookingSlots({
        branchId: booking!.branchId,
        date: newDate,
        seats: [{ serviceIds: booking!.services.map((s) => s.serviceId), barberId: booking!.barberId }],
      }),
    enabled: rescheduleOpen && !!booking,
  });

  const patchMut = useMutation({
    mutationFn: (payload: { action: 'CANCEL' | 'RESCHEDULE'; startAt?: string | null; cancelReasonId?: number | null }) =>
      patchMyBooking(bookingId, payload),
    onSuccess: (updated) => {
      setErr(null);
      setRescheduleOpen(false);
      setMsg(updated.status === 'CANCELLED' ? 'Đã hủy lịch hẹn thành công.' : 'Đã dời lịch hẹn thành công.');
      void queryClient.invalidateQueries({ queryKey: ['my-booking-detail', bookingId] });
      void queryClient.invalidateQueries({ queryKey: ['my-bookings'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  if (detailQ.isLoading) return <p className={styles.muted}>Đang tải chi tiết lịch hẹn...</p>;
  if (!booking) return <p className={styles.errorText}>Không tìm thấy lịch hẹn.</p>;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>CHI TIẾT LỊCH HẸN</p>
          <h1>{booking.bookingCode}</h1>
        </div>
        <Link to="/account/bookings" className="btn btnSm">← Quay lại danh sách</Link>
      </header>

      {err && <p className={styles.errorText}>{err}</p>}
      {msg && <p className={styles.okText}>{msg}</p>}

      <article className={styles.card}>
        <div className={styles.cardHead}>
          <strong>{booking.branchName}</strong>
          <span className={styles.status}>{booking.status}</span>
        </div>
        <p className={styles.meta}>
          Thời gian: <strong>{new Date(booking.startAt).toLocaleString('vi-VN')}</strong> ({booking.totalDurationMinutes} phút)
        </p>
        <p className={styles.meta}>Thợ phục vụ: {booking.barberName ?? 'Để tiệm sắp xếp'}</p>
        <p className={styles.meta}>Số lần đã dời lịch: {booking.rescheduleCount} / 2</p>
        {booking.customerNote && <p className={styles.meta}>Ghi chú của bạn: {booking.customerNote}</p>}

        <div>
          <strong>Dịch vụ đã chọn:</strong>
          <ul className={styles.ul}>
            {booking.services.map((s) => (
              <li key={s.serviceId}>
                {s.serviceName} ({s.durationMinutes}p) — {formatVnd(s.unitPrice)}
              </li>
            ))}
          </ul>
          <p className={styles.meta}>Thành tiền dịch vụ: <strong>{formatVnd(booking.finalAmount)}</strong></p>
        </div>

        {booking.preOrder && (
          <div className={styles.preOrder}>
            <strong>Đồ uống Lounge ({booking.preOrder.orderCode}) — {PREORDER_STATUS_LABELS[booking.preOrder.status] ?? booking.preOrder.status}</strong>
            <ul className={styles.ul}>
              {booking.preOrder.items.map((it) => (
                <li key={it.productId}>
                  {it.productName} × {it.quantity} ({formatVnd(it.unitPrice * it.quantity)})
                  {it.prepNote ? ` — ${it.prepNote}` : ''}
                </li>
              ))}
            </ul>
            <p className={styles.meta}>Tổng Lounge: <strong>{formatVnd(booking.preOrder.finalAmount)}</strong></p>
          </div>
        )}

        <div className={styles.actions}>
          <Link to={`/book?rebook=${booking.bookingId}`} className="btn btnCta btnSm">Đặt lại (Re-book)</Link>
          {booking.canReschedule && (
            <button type="button" className="btn btnSm" onClick={() => setRescheduleOpen((v) => !v)}>
              {rescheduleOpen ? 'Đóng chọn giờ mới' : 'Dời lịch hẹn'}
            </button>
          )}
        </div>

        {rescheduleOpen && (
          <div className={styles.rescheduleBox}>
            <label className={styles.field}>
              <span>Chọn ngày mới</span>
              <input type="date" min={toIsoDate(new Date())} value={newDate} onChange={(e) => { setNewDate(e.target.value); setNewStartAt(null); }} />
            </label>
            {slotsQ.isLoading ? (
              <p className={styles.muted}>Đang tải khung giờ...</p>
            ) : (
              <div className={styles.slotGrid}>
                {(slotsQ.data?.slots ?? []).map((slot) => (
                  <button
                    key={slot.startAt}
                    type="button"
                    disabled={!slot.available}
                    className={newStartAt === slot.startAt ? `${styles.slotBtn} ${styles.slotBtnActive}` : styles.slotBtn}
                    onClick={() => setNewStartAt(slot.startAt)}
                  >
                    {slot.time}
                  </button>
                ))}
              </div>
            )}
            <button
              type="button"
              className="btn btnCta btnSm"
              disabled={!newStartAt || patchMut.isPending}
              onClick={() => patchMut.mutate({ action: 'RESCHEDULE', startAt: newStartAt })}
            >
              Xác nhận dời lịch
            </button>
          </div>
        )}

        {booking.canCancel && (
          <div className={styles.cancelSection}>
            {booking.isLateCancelWarning && (
              <p className={styles.warnText}>
                Cảnh báo: Hủy lịch trong vòng 120 phút trước giờ hẹn sẽ được ghi nhận hủy muộn. Nếu cần đổi giờ, vui lòng liên hệ chi nhánh để được hỗ trợ.
              </p>
            )}
            <div className={styles.cancelBar}>
              <select
                className="input"
                aria-label="Lý do hủy"
                value={cancelReasonId ?? ''}
                onChange={(e) => setCancelReasonId(e.target.value ? Number(e.target.value) : null)}
              >
                <option value="">— Chọn lý do hủy —</option>
                {customerCancelReasons.map((r) => (
                  <option key={r.cancelReasonId} value={r.cancelReasonId}>{r.label}</option>
                ))}
              </select>
              <button
                type="button"
                className="btn btnDanger btnSm"
                disabled={patchMut.isPending || !cancelReasonId}
                onClick={() => patchMut.mutate({ action: 'CANCEL', cancelReasonId })}
              >
                Xác nhận hủy lịch
              </button>
            </div>
          </div>
        )}
      </article>
    </div>
  );
}
