import { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getAdminViolations, getCustomerReports, patchAdminViolation } from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import type { AdminCustomerSummary, ViolationItem } from '../../types/admin';
import { AdminModal } from './AdminModal';
import { AdminCustomerReportsTab } from './AdminCustomerReportsTab';
import adminStyles from './AdminPages.module.css';
import styles from './AdminViolationsPage.module.css';

type CustomerFilter = 'ALL' | 'BLOCKED' | 'HAS_VIOLATIONS';

const VIOLATION_LABELS: Record<string, string> = {
  LATE_CANCEL: 'Hủy muộn (< 120p)',
  ABUSE_CANCEL: 'Hủy nhiều lần',
  NO_SHOW: 'Không đến (No-Show)',
  STAFF_REPORT: 'Nhân viên báo cáo',
};

export function AdminViolationsPage() {
  const queryClient = useQueryClient();
  const [params, setParams] = useSearchParams();
  const tab = params.get('tab') === 'reports' ? 'reports' : 'customers';
  const pendingQ = useQuery({ queryKey: ['admin-customer-reports', 'PENDING'], queryFn: () => getCustomerReports('PENDING') });
  const pendingCount = pendingQ.data?.pendingCount ?? 0;
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<CustomerFilter>('ALL');
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [reason, setReason] = useState('');
  const [blockDays, setBlockDays] = useState('30');
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const q = useQuery({
    queryKey: ['admin-violations'],
    queryFn: getAdminViolations,
  });

  const mut = useMutation({
    mutationFn: patchAdminViolation,
    onSuccess: () => {
      setErr(null);
      setReason('');
      setMsg('Đã cập nhật trạng thái khách hàng.');
      void queryClient.invalidateQueries({ queryKey: ['admin-violations'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const customers = q.data?.customers ?? [];
  const violations = q.data?.violations ?? [];

  const filtered = useMemo(() => {
    const kw = search.trim().toLowerCase();
    return customers.filter((c) => {
      if (filter === 'BLOCKED' && !c.blockedUntilAt) return false;
      if (filter === 'HAS_VIOLATIONS' && c.totalViolations === 0) return false;
      if (kw) {
        const hay = `${c.customerName} ${c.customerPhone} ${c.email ?? ''}`.toLowerCase();
        if (!hay.includes(kw)) return false;
      }
      return true;
    });
  }, [customers, search, filter]);

  const selectedCustomer: AdminCustomerSummary | null = useMemo(
    () => (selectedId === null ? null : customers.find((c) => c.customerId === selectedId) ?? null),
    [customers, selectedId],
  );

  const customerViolations: ViolationItem[] = useMemo(
    () => (selectedId === null ? [] : violations.filter((v) => v.customerId === selectedId)),
    [violations, selectedId],
  );

  const blockedCount = useMemo(() => customers.filter((c) => c.blockedUntilAt).length, [customers]);
  const violatedCount = useMemo(() => customers.filter((c) => c.totalViolations > 0).length, [customers]);

  function openCustomer(customerId: number) {
    setSelectedId(customerId);
    setReason('');
    setBlockDays('30');
    setMsg(null);
    setErr(null);
  }

  function closeModal() {
    setSelectedId(null);
    setReason('');
    setMsg(null);
    setErr(null);
  }

  function handleSetBlock(blocked: boolean) {
    if (!selectedCustomer || !reason.trim()) return;
    const days = Math.max(1, Math.min(365, Number(blockDays) || 30));
    mut.mutate({
      action: 'SET_BLOCK',
      customerId: selectedCustomer.customerId,
      blocked,
      blockDays: blocked ? days : undefined,
      reason: reason.trim(),
    });
  }

  function handleExcuse(violationId: number) {
    if (!reason.trim()) return;
    mut.mutate({
      action: 'EXCUSE',
      violationId,
      reason: reason.trim(),
    });
  }

  return (
    <section>
      <h1>Khách hàng &amp; Vi phạm</h1>

      <div className={styles.filterRow} style={{ marginBottom: 16 }}>
        <button
          type="button"
          className={tab === 'customers' ? 'btn btnCta btnSm' : 'btn btnSm'}
          onClick={() => setParams({})}
        >
          Khách hàng
        </button>
        <button
          type="button"
          className={tab === 'reports' ? 'btn btnCta btnSm' : 'btn btnSm'}
          onClick={() => setParams({ tab: 'reports' })}
        >
          Báo cáo từ nhân viên{pendingCount > 0 ? ` (${pendingCount} chờ duyệt)` : ''}
        </button>
      </div>

      {tab === 'reports' ? (
        <div className={adminStyles.panel}>
          <AdminCustomerReportsTab />
        </div>
      ) : (
      <div className={adminStyles.panel}>
        <div className={adminStyles.panelHead}>
          <h2>Danh sách Khách hàng ({filtered.length}/{customers.length})</h2>
        </div>

        <div className={styles.toolbar}>
          <input
            type="search"
            placeholder="Tìm theo họ tên, SĐT, email..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
          <div className={styles.filterRow}>
            <button
              type="button"
              className={filter === 'ALL' ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setFilter('ALL')}
            >
              Tất cả ({customers.length})
            </button>
            <button
              type="button"
              className={filter === 'BLOCKED' ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setFilter('BLOCKED')}
            >
              Đang bị khóa ({blockedCount})
            </button>
            <button
              type="button"
              className={filter === 'HAS_VIOLATIONS' ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setFilter('HAS_VIOLATIONS')}
            >
              Có vi phạm ({violatedCount})
            </button>
          </div>
        </div>

        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr>
                <th>Khách hàng</th>
                <th>Loại</th>
                <th>Lịch hoàn thành</th>
                <th>Vi phạm (90d)</th>
                <th>Trạng thái</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {q.isLoading ? (
                <tr><td colSpan={6}>Đang tải danh sách khách hàng...</td></tr>
              ) : filtered.length === 0 ? (
                <tr><td colSpan={6}>Không tìm thấy khách hàng phù hợp.</td></tr>
              ) : (
                filtered.map((c) => (
                  <tr
                    key={c.customerId}
                    className={styles.clickableRow}
                    onClick={() => openCustomer(c.customerId)}
                  >
                    <td>
                      <strong>{c.customerName}</strong>
                      <span className={`${styles.subText} tabular`}>{c.customerPhone || '—'}</span>
                    </td>
                    <td>
                      <span className="badge">{c.isMember ? 'Thành viên' : 'Vãng lai'}</span>
                    </td>
                    <td className="tabular">{c.completedBookingCount}</td>
                    <td className="tabular">
                      {c.activeViolations90d > 0 ? (
                        <span className="badge badgeBad">{c.activeViolations90d} hiệu lực</span>
                      ) : (
                        <span>0</span>
                      )}
                      {c.totalViolations > c.activeViolations90d && (
                        <span className={styles.subText}>Tổng {c.totalViolations}</span>
                      )}
                    </td>
                    <td>
                      {c.blockedUntilAt ? (
                        <span className="badge badgeBad">
                          Khóa đến {new Date(c.blockedUntilAt).toLocaleDateString('vi-VN')}
                        </span>
                      ) : (
                        <span className="badge badgeOk">Hoạt động</span>
                      )}
                    </td>
                    <td>
                      <button
                        type="button"
                        className="btn btnSm"
                        onClick={(e) => {
                          e.stopPropagation();
                          openCustomer(c.customerId);
                        }}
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
      </div>
      )}

      <AdminModal
        open={selectedCustomer !== null}
        title={selectedCustomer ? `Khách hàng: ${selectedCustomer.customerName}` : 'Thông tin khách hàng'}
        onClose={closeModal}
      >
        {selectedCustomer && (
          <div>
            {err && <div className="alert alertBad">{err}</div>}
            {msg && <div className="alert alertOk">{msg}</div>}

            <div className={styles.infoGrid}>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Họ tên</span>
                <strong className={styles.infoValue}>{selectedCustomer.customerName}</strong>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Số điện thoại</span>
                <strong className={`${styles.infoValue} tabular`}>{selectedCustomer.customerPhone || '—'}</strong>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Email</span>
                <span className={styles.infoValue}>{selectedCustomer.email ?? '—'}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Loại khách</span>
                <span className={styles.infoValue}>{selectedCustomer.isMember ? 'Thành viên' : 'Vãng lai'}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Lịch đã hoàn thành</span>
                <span className={`${styles.infoValue} tabular`}>{selectedCustomer.completedBookingCount}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Ngày tạo</span>
                <span className={`${styles.infoValue} tabular`}>
                  {new Date(selectedCustomer.createdAt).toLocaleDateString('vi-VN')}
                </span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Thẻ dị ứng</span>
                <span className={styles.infoValue}>{selectedCustomer.allergyTags ?? 'Không có'}</span>
              </div>
              <div className={styles.infoItem}>
                <span className={styles.infoLabel}>Ghi chú dị ứng</span>
                <span className={styles.infoValue}>{selectedCustomer.allergyNote ?? '—'}</span>
              </div>
            </div>

            <div className="field">
              <label htmlFor="cust-action-reason">Lý do xử lý (bắt buộc cho Ân xá / Khóa / Gỡ khóa)</label>
              <input
                id="cust-action-reason"
                type="text"
                placeholder="VD: Khách báo trước qua hotline, hoặc vi phạm nội quy..."
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
            </div>

            <div className={styles.section}>
              <h3 className={styles.sectionTitle}>Trạng thái đặt lịch online</h3>
              {selectedCustomer.blockedUntilAt ? (
                <>
                  <p className={styles.muted}>
                    Đang bị khóa đến{' '}
                    <strong>{new Date(selectedCustomer.blockedUntilAt).toLocaleString('vi-VN')}</strong> (
                    {selectedCustomer.activeViolations90d} vi phạm hiệu lực / 90 ngày).
                  </p>
                  <div className={styles.actionRow}>
                    <button
                      type="button"
                      className="btn btnCta btnSm"
                      disabled={!reason.trim() || mut.isPending}
                      onClick={() => handleSetBlock(false)}
                    >
                      Gỡ khóa khách hàng
                    </button>
                  </div>
                </>
              ) : (
                <>
                  <p className={styles.muted}>
                    Đang hoạt động bình thường ({selectedCustomer.activeViolations90d} vi phạm hiệu lực / 90 ngày).
                  </p>
                  <div className={styles.actionRow}>
                    <div className={`field ${styles.daysField}`}>
                      <label htmlFor="cust-block-days">Số ngày khóa</label>
                      <input
                        id="cust-block-days"
                        type="number"
                        min={1}
                        max={365}
                        value={blockDays}
                        onChange={(e) => setBlockDays(e.target.value)}
                      />
                    </div>
                    <button
                      type="button"
                      className="btn btnDanger btnSm"
                      disabled={!reason.trim() || mut.isPending}
                      onClick={() => handleSetBlock(true)}
                    >
                      Khóa đặt lịch
                    </button>
                  </div>
                </>
              )}
            </div>

            <div className={styles.section}>
              <h3 className={styles.sectionTitle}>Lịch sử vi phạm ({customerViolations.length})</h3>
              {customerViolations.length === 0 ? (
                <p className={styles.muted}>Khách hàng này chưa có ghi nhận vi phạm nào.</p>
              ) : (
                <div className={styles.violationList}>
                  {customerViolations.map((v) => (
                    <div key={v.violationId} className={styles.violationItem}>
                      <div className={styles.violationMeta}>
                        <strong>{VIOLATION_LABELS[v.violationType] ?? v.violationType}</strong>
                        <span className={styles.subText}>
                          Mã lịch: {v.bookingCode ?? '—'} · {new Date(v.createdAt).toLocaleString('vi-VN')}
                        </span>
                        {v.isExcused && (
                          <span className="badge badgeOk">Đã ân xá: {v.excusedReason}</span>
                        )}
                      </div>
                      {!v.isExcused && (
                        <button
                          type="button"
                          className="btn btnSm"
                          disabled={!reason.trim() || mut.isPending}
                          onClick={() => handleExcuse(v.violationId)}
                        >
                          Ân xá
                        </button>
                      )}
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        )}
      </AdminModal>
    </section>
  );
}
