import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getCustomerReports, reviewCustomerReport } from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import { CUSTOMER_REPORT_REASONS } from '../../types/reception';
import type { CustomerReport, CustomerReportStatus } from '../../types/admin';
import { AdminModal } from './AdminModal';
import styles from './AdminViolationsPage.module.css';

const STATUS_TABS: { value: CustomerReportStatus; label: string }[] = [
  { value: 'PENDING', label: 'Chờ duyệt' },
  { value: 'APPROVED', label: 'Đã duyệt' },
  { value: 'REJECTED', label: 'Đã từ chối' },
];

const reasonLabel = (code: string) => CUSTOMER_REPORT_REASONS.find((r) => r.value === code)?.label ?? code;
const fmt = (iso: string) => new Date(iso).toLocaleString('vi-VN');

// Trang cha dùng cùng key ['admin-customer-reports', 'PENDING'] để lấy số chờ duyệt (chung cache)
const customerReportsKey = (status: CustomerReportStatus) => ['admin-customer-reports', status] as const;

// ADM-19 / ADM-20: Admin xem báo cáo của Staff/BM, duyệt (ghi 1 vi phạm, tùy chọn khóa) hoặc từ chối (bắt buộc lý do).
export function AdminCustomerReportsTab() {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<CustomerReportStatus>('PENDING');
  const [selected, setSelected] = useState<CustomerReport | null>(null);
  const [note, setNote] = useState('');
  const [withBlock, setWithBlock] = useState(false);
  const [blockDays, setBlockDays] = useState('30');
  const [err, setErr] = useState<string | null>(null);

  const q = useQuery({ queryKey: customerReportsKey(status), queryFn: () => getCustomerReports(status) });
  const items = q.data?.items ?? [];

  const mut = useMutation({
    mutationFn: (decision: 'APPROVE' | 'REJECT') =>
      reviewCustomerReport(selected!.reportId, {
        decision,
        reviewNote: note.trim() || undefined,
        blockDays: decision === 'APPROVE' && withBlock ? Math.max(1, Math.min(365, Number(blockDays) || 30)) : undefined,
      }),
    onSuccess: () => {
      setSelected(null);
      void queryClient.invalidateQueries({ queryKey: ['admin-customer-reports'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-violations'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  function open(r: CustomerReport) {
    setSelected(r);
    setNote('');
    setWithBlock(false);
    setBlockDays('30');
    setErr(null);
  }

  return (
    <>
      <div className={styles.toolbar}>
        <p className={styles.muted}>
          Báo cáo do nhân viên quầy gửi. Chỉ khi Admin <strong>duyệt</strong> mới tính 1 vi phạm; khóa đặt online là tùy chọn.
        </p>
        <div className={styles.filterRow}>
          {STATUS_TABS.map((t) => (
            <button
              key={t.value}
              type="button"
              className={status === t.value ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setStatus(t.value)}
            >
              {t.label}
              {t.value === 'PENDING' && q.data ? ` (${q.data.pendingCount})` : ''}
            </button>
          ))}
        </div>
      </div>

      {q.isError && <div className="alert alertBad">{getErrorMessage(q.error)}</div>}

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Thời gian</th>
              <th>Khách hàng</th>
              <th>Lý do</th>
              <th>Người báo cáo</th>
              <th>Hiện trạng khách</th>
              <th>{status === 'PENDING' ? '' : 'Kết quả'}</th>
            </tr>
          </thead>
          <tbody>
            {q.isLoading ? (
              <tr><td colSpan={6}>Đang tải báo cáo...</td></tr>
            ) : items.length === 0 ? (
              <tr><td colSpan={6}>Không có báo cáo nào.</td></tr>
            ) : (
              items.map((r) => (
                <tr key={r.reportId}>
                  <td className="tabular">{fmt(r.createdAt)}</td>
                  <td>
                    <strong>{r.customerName}</strong>
                    <span className={`${styles.subText} tabular`}>{r.customerPhone || '—'}</span>
                  </td>
                  <td>
                    {reasonLabel(r.reasonCode)}
                    <span className={styles.subText}>{r.note}</span>
                    {r.bookingCode && <span className={`${styles.subText} mono`}>Lịch {r.bookingCode}</span>}
                  </td>
                  <td>
                    {r.reportedByName}
                    <span className={styles.subText}>{r.branchName}</span>
                  </td>
                  <td>
                    {r.blockedUntilAt ? (
                      <span className="badge badgeBad">Khóa đến {new Date(r.blockedUntilAt).toLocaleDateString('vi-VN')}</span>
                    ) : r.activeViolations90d > 0 ? (
                      <span className="badge badgeBad">{r.activeViolations90d} vi phạm / 90 ngày</span>
                    ) : (
                      <span className="badge badgeOk">Chưa vi phạm</span>
                    )}
                  </td>
                  <td>
                    {r.status === 'PENDING' ? (
                      <button type="button" className="btn btnCta btnSm" onClick={() => open(r)}>Xem xét</button>
                    ) : (
                      <>
                        <span className={r.status === 'APPROVED' ? 'badge badgeBad' : 'badge'}>
                          {r.status === 'APPROVED' ? 'Đã duyệt' : 'Từ chối'}
                        </span>
                        <span className={styles.subText}>
                          {r.reviewedByName} · {r.reviewedAt ? fmt(r.reviewedAt) : ''}
                        </span>
                        {r.reviewNote && <span className={styles.subText}>{r.reviewNote}</span>}
                      </>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <AdminModal open={selected !== null} title={selected ? `Báo cáo #${selected.reportId}` : 'Báo cáo'} onClose={() => setSelected(null)}>
        {selected && (
          <div>
            {err && <div className="alert alertBad">{err}</div>}
            <div className={styles.infoGrid}>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Khách hàng</span>
                <strong className={styles.infoValue}>{selected.customerName}</strong>
                <span className={`${styles.subText} tabular`}>{selected.customerPhone}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Vi phạm hiệu lực (90 ngày)</span>
                <strong className={`${styles.infoValue} tabular`}>{selected.activeViolations90d}</strong>
                {selected.blockedUntilAt && (
                  <span className={styles.subText}>Đang khóa đến {fmt(selected.blockedUntilAt)}</span>
                )}
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Người báo cáo</span>
                <span className={styles.infoValue}>{selected.reportedByName} · {selected.branchName}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Lý do</span>
                <span className={styles.infoValue}>
                  {reasonLabel(selected.reasonCode)}
                  {selected.bookingCode ? ` · Lịch ${selected.bookingCode}` : ''}
                </span>
              </div>
            </div>
            <p><strong>Mô tả:</strong> {selected.note}</p>

            <div className="field">
              <label htmlFor="report-review-note">Ghi chú của Admin (bắt buộc khi từ chối)</label>
              <input
                id="report-review-note"
                type="text"
                maxLength={300}
                value={note}
                placeholder="VD: Đã xem camera, xác nhận đúng / Không đủ căn cứ..."
                onChange={(e) => setNote(e.target.value)}
              />
            </div>

            <div className={styles.actionRow}>
              <label className={styles.muted}>
                <input type="checkbox" checked={withBlock} onChange={(e) => setWithBlock(e.target.checked)} /> Đồng thời khóa đặt online
              </label>
              {withBlock && (
                <div className={`field ${styles.daysField}`}>
                  <label htmlFor="report-block-days">Số ngày</label>
                  <input
                    id="report-block-days"
                    type="number"
                    min={1}
                    max={365}
                    value={blockDays}
                    onChange={(e) => setBlockDays(e.target.value)}
                  />
                </div>
              )}
            </div>

            <div className={styles.actionRow}>
              <button type="button" className="btn btnSm" disabled={!note.trim() || mut.isPending} onClick={() => mut.mutate('REJECT')}>
                Từ chối
              </button>
              <button type="button" className="btn btnDanger btnSm" disabled={mut.isPending} onClick={() => mut.mutate('APPROVE')}>
                {withBlock ? 'Duyệt & khóa' : 'Duyệt (ghi 1 vi phạm)'}
              </button>
            </div>
          </div>
        )}
      </AdminModal>
    </>
  );
}
