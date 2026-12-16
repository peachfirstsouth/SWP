import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { X } from 'lucide-react';
import { createCustomerReport } from '../../api/reception.api';
import { getErrorMessage } from '../../api/client';
import { CUSTOMER_REPORT_REASONS, type CustomerReportReason } from '../../types/reception';
import styles from './ReceptionPage.module.css';

const NOTE_MAX = 500;

interface Props {
  customerId: number;
  customerName: string;
  bookingId?: number;
  bookingCode?: string;
  onClose: () => void;
}

// REC-08: Staff/BM gửi báo cáo khách vi phạm. Chỉ tạo báo cáo chờ Admin duyệt — không ghi vi phạm, không khóa.
export function ReportCustomerModal({ customerId, customerName, bookingId, bookingCode, onClose }: Props) {
  const [reasonCode, setReasonCode] = useState<CustomerReportReason | ''>('');
  const [note, setNote] = useState('');

  const mut = useMutation({
    mutationFn: () => createCustomerReport({ customerId, bookingId, reasonCode: reasonCode as CustomerReportReason, note: note.trim() }),
  });

  const canSubmit = reasonCode !== '' && note.trim().length > 0 && !mut.isPending;

  return (
    <div className={styles.modalBackdrop} onClick={onClose}>
      <form
        className={styles.modalBox}
        onClick={(e) => e.stopPropagation()}
        onSubmit={(e) => {
          e.preventDefault();
          if (canSubmit) mut.mutate();
        }}
      >
        <div className={styles.cardTop}>
          <h3>Báo cáo khách vi phạm</h3>
          <button type="button" className="btn btnSm" aria-label="Đóng" onClick={onClose}>
            <X size={15} />
          </button>
        </div>

        {mut.isSuccess ? (
          <>
            <p className={styles.okText}>
              Đã gửi báo cáo #{mut.data.reportId}. Admin sẽ xem xét; bạn nhận kết quả qua mục Thông báo.
            </p>
            <div className={styles.modalFooter}>
              <button type="button" className="btn btnCta btnSm" onClick={onClose}>Đóng</button>
            </div>
          </>
        ) : (
          <>
            <p>
              Khách: <strong>{customerName}</strong>
              {bookingCode ? <> · Lịch <span className="mono">{bookingCode}</span></> : null}
            </p>
            <label className={styles.modalField}>
              <span>Lý do *</span>
              <select required value={reasonCode} onChange={(e) => setReasonCode(e.target.value as CustomerReportReason | '')}>
                <option value="">— Chọn lý do —</option>
                {CUSTOMER_REPORT_REASONS.map((r) => (
                  <option key={r.value} value={r.value}>{r.label}</option>
                ))}
              </select>
            </label>
            <label className={styles.modalField}>
              <span>Mô tả sự việc * ({note.length}/{NOTE_MAX})</span>
              <textarea
                required
                rows={4}
                maxLength={NOTE_MAX}
                value={note}
                placeholder="Thời gian, việc đã xảy ra, ai chứng kiến..."
                onChange={(e) => setNote(e.target.value)}
              />
            </label>
            <p className={styles.mutedNote}>Báo cáo chỉ được tính là vi phạm sau khi Admin duyệt.</p>
            {mut.isError && <p className={styles.errorText}>{getErrorMessage(mut.error)}</p>}
            <div className={styles.modalFooter}>
              <button type="button" className="btn btnSm" onClick={onClose}>Hủy</button>
              <button type="submit" className="btn btnDanger btnSm" disabled={!canSubmit}>
                {mut.isPending ? 'Đang gửi...' : 'Gửi báo cáo'}
              </button>
            </div>
          </>
        )}
      </form>
    </div>
  );
}
