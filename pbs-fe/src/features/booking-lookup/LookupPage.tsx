import { FormEvent, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { getMyBookings, lookupGuestBooking, patchMyBooking } from '../../api/bookings.api';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { TURNSTILE_ENABLED, TurnstileWidget } from '../../components/TurnstileWidget';
import type { CustomerBooking } from '../../types/bookings';
import styles from '../my-bookings/MyBookingsPages.module.css';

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

export function LookupPage() {
  const [mobilePhone, setMobilePhone] = useState('');
  const [code, setCode] = useState('');
  const [results, setResults] = useState<CustomerBooking[] | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);
  const [turnstileToken, setTurnstileToken] = useState<string | null>(null);
  const [turnstileResetKey, setTurnstileResetKey] = useState(0);

  // Auto-load GuestCookie bookings on F5 (BOOK-03)
  const cookieBookingsQ = useQuery({
    queryKey: ['guest-active-bookings'],
    queryFn: () => getMyBookings({ page: 1, pageSize: 10 }),
  });

  const lookupMut = useMutation({
    mutationFn: () => lookupGuestBooking({
      mobilePhone: mobilePhone.trim(),
      code: code.trim(),
      turnstileToken: turnstileToken ?? null,
    }),
    onSuccess: (items) => {
      setErr(null);
      setMsg(null);
      setResults(items);
      setTurnstileResetKey((k) => k + 1);
    },
    onError: (e) => {
      setErr(getErrorMessage(e));
      setTurnstileResetKey((k) => k + 1);
    },
  });

  // Lý do hủy phía khách (CUSTOMER/BOTH), chọn riêng cho từng lịch
  const bootQ = useQuery({ queryKey: ['public', 'bootstrap'], queryFn: () => getPublicBootstrap() });
  const customerCancelReasons = (bootQ.data?.cancelReasons ?? []).filter((r) => r.isActive && r.applicableTo !== 'SHOP');
  const [cancelReasonByBooking, setCancelReasonByBooking] = useState<Record<number, number | null>>({});

  const cancelMut = useMutation({
    mutationFn: (bookingId: number) =>
      patchMyBooking(bookingId, { action: 'CANCEL', cancelReasonId: cancelReasonByBooking[bookingId] ?? null }),
    onSuccess: (updated) => {
      setErr(null);
      setMsg(`Đã hủy lịch ${updated.bookingCode}.`);
      setResults((prev) => prev?.map((b) => (b.bookingId === updated.bookingId ? updated : b)) ?? null);
      void cookieBookingsQ.refetch();
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const shown = results ?? cookieBookingsQ.data?.items ?? [];

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    lookupMut.mutate();
  };

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>GUEST LOOKUP</p>
          <h1>Tra cứu &amp; Hủy lịch hẹn</h1>
        </div>
      </header>

      <form className={styles.lookupForm} onSubmit={handleSubmit}>
        <label className={styles.field}>
          <span>Số điện thoại</span>
          <input
            type="tel"
            required
            placeholder="0901234567"
            value={mobilePhone}
            onChange={(e) => setMobilePhone(e.target.value)}
          />
        </label>
        <label className={styles.field}>
          <span>Mã lịch (BK-... hoặc GRP-...)</span>
          <input
            type="text"
            required
            placeholder="BK-20261213-XXXXXX"
            value={code}
            onChange={(e) => setCode(e.target.value)}
          />
        </label>
        <TurnstileWidget onToken={setTurnstileToken} resetKey={turnstileResetKey} />
        <button
          type="submit"
          className="btn btnCta"
          disabled={lookupMut.isPending || (TURNSTILE_ENABLED && !turnstileToken)}
        >
          {lookupMut.isPending ? 'Đang tra cứu...' : 'Tra cứu lịch'}
        </button>
      </form>

      {err && <p className={styles.errorText}>{err}</p>}
      {msg && <p className={styles.okText}>{msg}</p>}

      {shown.length === 0 ? (
        <p className={styles.muted}>Nhập SĐT và mã lịch hẹn để tra cứu.</p>
      ) : (
        <div className={styles.list}>
          {shown.map((b) => (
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
              <p className={styles.meta}>Thợ: {b.barberName ?? 'Để tiệm sắp xếp'}</p>
              <p className={styles.meta}>
                Dịch vụ: {b.services.map((s) => s.serviceName).join(', ')} — <strong>{formatVnd(b.finalAmount)}</strong>
              </p>

              {b.preOrder && (
                <div className={styles.preOrder}>
                  <strong>Đồ uống Lounge ({b.preOrder.orderCode}) — {PREORDER_STATUS_LABELS[b.preOrder.status] ?? b.preOrder.status}</strong>
                  <ul>
                    {b.preOrder.items.map((it) => (
                      <li key={it.productId}>
                        {it.productName} × {it.quantity} ({formatVnd(it.unitPrice * it.quantity)})
                        {it.prepNote ? ` — ${it.prepNote}` : ''}
                      </li>
                    ))}
                  </ul>
                </div>
              )}

              {b.canCancel && (
                <div className={styles.cancelBar}>
                  <select
                    className="input"
                    aria-label="Lý do hủy"
                    value={cancelReasonByBooking[b.bookingId] ?? ''}
                    onChange={(e) => ((v: number | null) => setCancelReasonByBooking((prev) => ({ ...prev, [b.bookingId]: v })))(e.target.value ? Number(e.target.value) : null)}
                  >
                    <option value="">— Chọn lý do hủy —</option>
                    {customerCancelReasons.map((r) => (
                      <option key={r.cancelReasonId} value={r.cancelReasonId}>{r.label}</option>
                    ))}
                  </select>
                  <button
                    type="button"
                    className="btn btnDanger btnSm"
                    disabled={cancelMut.isPending || !cancelReasonByBooking[b.bookingId]}
                    onClick={() => cancelMut.mutate(b.bookingId)}
                  >
                    Hủy lịch này
                  </button>
                </div>
              )}
            </article>
          ))}
        </div>
      )}
    </div>
  );
}
