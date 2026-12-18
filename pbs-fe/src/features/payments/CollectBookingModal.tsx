import { useEffect, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { X } from 'lucide-react';
import { checkPayosOrderStatus, createPayment } from '../../api/payments.api';
import { getErrorMessage } from '../../api/client';
import type { ConsoleBookingCard } from '../../types/reception';
import type { CreatePaymentResponse } from '../../types/payments';
import styles from '../reception/ReceptionPage.module.css';

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

interface CollectBookingModalProps {
  booking: ConsoleBookingCard | null;
  onClose: () => void;
  onCompleted: (msg: string) => void;
}

export function CollectBookingModal({ booking, onClose, onCompleted }: CollectBookingModalProps) {
  const qc = useQueryClient();
  const [payosPending, setPayosPending] = useState<CreatePaymentResponse | null>(null);
  const [err, setErr] = useState<string | null>(null);

  useEffect(() => {
    if (!booking) return;
    setPayosPending(null);
    setErr(null);
  }, [booking]);

  useEffect(() => {
    if (!booking) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [booking, onClose]);

  const payMut = useMutation({
    mutationFn: (method: 'CASH' | 'PAYOS') =>
      createPayment({
        purpose: 'BOOKING',
        method,
        bookingId: booking!.bookingId,
      }),
    onSuccess: (res) => {
      setErr(null);
      if (res.method === 'CASH') {
        void qc.invalidateQueries({ queryKey: ['console-board'] });
        onCompleted(`Đã thu tiền mặt ${formatVnd(res.amount)} và hoàn tất lịch ${booking!.bookingCode}.`);
        onClose();
      } else {
        setPayosPending(res);
      }
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const pollMut = useMutation({
    mutationFn: (orderCode: number) => checkPayosOrderStatus(orderCode),
    onSuccess: (st) => {
      if (st.status === 'PAID') {
        void qc.invalidateQueries({ queryKey: ['console-board'] });
        onCompleted(`PayOS đã xác nhận thanh toán cho lịch ${booking!.bookingCode}.`);
        onClose();
      } else {
        setErr(`Trạng thái PayOS hiện tại: ${st.status}.`);
      }
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  if (!booking) return null;

  const activePreOrder =
    booking.preOrder && (booking.preOrder.status === 'PREORDER_PENDING' || booking.preOrder.status === 'LOUNGE_SERVED')
      ? booking.preOrder
      : null;
  const loungeTotal = activePreOrder?.finalAmount ?? 0;
  const grandTotal = booking.finalAmount + loungeTotal;

  return (
    <div className={styles.modalBackdrop} onClick={onClose}>
      <div className={styles.modalBox} onClick={(e) => e.stopPropagation()}>
        <div className={styles.cardTop}>
          <h3>Thu tiền &amp; Hoàn tất — {booking.bookingCode}</h3>
          <button type="button" className="btn btnSm" aria-label="Đóng" onClick={onClose}>
            <X size={15} />
          </button>
        </div>

        <div className={styles.loungeBox}>
          <p><strong>Khách:</strong> {booking.customerName} ({booking.customerPhone}) · Thợ: {booking.barberName}</p>
          <p><strong>Dịch vụ:</strong> {formatVnd(booking.finalAmount)}</p>
          {activePreOrder && (
            <p>
              <strong>Pre-order Lounge ({activePreOrder.orderCode}):</strong> {formatVnd(loungeTotal)} (chốt gộp &amp; trừ kho cùng lúc)
            </p>
          )}
          <p><strong>Tổng thu thực tế: {formatVnd(grandTotal)}</strong></p>
        </div>

        {!payosPending ? (
          <>
            {err && <p className={styles.errorText}>{err}</p>}

            <div className={styles.modalFooter}>
              <button type="button" className="btn btnSm" onClick={onClose}>Hủy</button>
              <button
                type="button"
                className="btn btnSm"
                disabled={payMut.isPending || grandTotal <= 0}
                onClick={() => payMut.mutate('PAYOS')}
              >
                Tạo mã QR PayOS
              </button>
              <button
                type="button"
                className="btn btnCta btnSm"
                disabled={payMut.isPending}
                onClick={() => payMut.mutate('CASH')}
              >
                {payMut.isPending ? 'Đang xử lý...' : `Thu tiền mặt (${formatVnd(grandTotal)})`}
              </button>
            </div>
          </>
        ) : (
          <>
            <div className={styles.loungeBox}>
              <p><strong>Mã đơn PayOS:</strong> <code>{payosPending.payosOrderCode}</code></p>
              <p><strong>Số tiền:</strong> {formatVnd(payosPending.amount)}</p>
              {payosPending.checkoutUrl && (
                <p>
                  <a href={payosPending.checkoutUrl} target="_blank" rel="noreferrer">Mở trang thanh toán PayOS</a>
                </p>
              )}
              <p className={styles.meta}>Mã VietQR: <code>{payosPending.qrCode?.slice(0, 48)}...</code></p>
            </div>
            {err && <p className={styles.errorText}>{err}</p>}
            <div className={styles.modalFooter}>
              <button type="button" className="btn btnSm" onClick={() => setPayosPending(null)}>Quay lại</button>
              <button
                type="button"
                className="btn btnCta btnSm"
                disabled={pollMut.isPending || !payosPending.payosOrderCode}
                onClick={() => pollMut.mutate(payosPending.payosOrderCode!)}
              >
                Kiểm tra trạng thái PayOS
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
