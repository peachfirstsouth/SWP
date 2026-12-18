import { FormEvent, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { upsertAdminCancelReason } from '../../api/admin.api';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import type { PublicCancelReason } from '../../types/catalog';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

export function AdminCancelReasonsPage() {
  const qc = useQueryClient();
  const bootQ = useQuery({
    queryKey: ['admin', 'cancel-reasons'],
    queryFn: () => getPublicBootstrap(true),
  });

  const [modalOpen, setModalOpen] = useState(false);
  const [crId, setCrId] = useState<number | null>(null);
  const [crCode, setCrCode] = useState('');
  const [crLabel, setCrLabel] = useState('');
  const [crApplicable, setCrApplicable] = useState<'CUSTOMER' | 'SHOP' | 'BOTH'>('BOTH');
  const [crViolation, setCrViolation] = useState(false);
  const [crActive, setCrActive] = useState(true);

  const crMut = useMutation({
    mutationFn: upsertAdminCancelReason,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'cancel-reasons'] });
      closeModal();
    },
  });

  function closeModal() {
    setModalOpen(false);
    setCrId(null);
    setCrCode('');
    setCrLabel('');
    setCrApplicable('BOTH');
    setCrViolation(false);
    setCrActive(true);
  }

  function openNew() {
    closeModal();
    setModalOpen(true);
  }

  function editReason(r: PublicCancelReason) {
    setCrId(r.cancelReasonId);
    setCrCode(r.code);
    setCrLabel(r.label);
    setCrApplicable(r.applicableTo);
    setCrViolation(r.hasViolation);
    setCrActive(r.isActive);
    setModalOpen(true);
  }

  function onSaveReason(e: FormEvent) {
    e.preventDefault();
    crMut.mutate({ id: crId, code: crCode, label: crLabel, applicableTo: crApplicable, hasViolation: crViolation, isActive: crActive });
  }

  const reasons = bootQ.data?.cancelReasons ?? [];

  return (
    <section>
      <h1>Quản lý Lý do Hủy lịch</h1>
      <div className={styles.panel}>
        <div className={styles.panelHead}>
          <h2>Danh mục Lý do Hủy ({reasons.length})</h2>
          <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm lý do hủy</button>
        </div>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr><th>Mã</th><th>Nhãn</th><th>Đối tượng</th><th>Phạt</th><th></th></tr>
            </thead>
            <tbody>
              {reasons.map((r) => (
                <tr key={r.cancelReasonId}>
                  <td><code>{r.code}</code></td>
                  <td>{r.label}</td>
                  <td><span className="badge">{r.applicableTo}</span></td>
                  <td><span className={r.hasViolation ? 'badge badgeBad' : 'badge badgeOk'}>{r.hasViolation ? 'Có' : 'Không'}</span></td>
                  <td><button type="button" className="btn btnSm" onClick={() => editReason(r)}>Sửa</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <AdminModal
        open={modalOpen}
        title={crId ? `Sửa lý do #${crId}` : 'Thêm lý do hủy'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSaveReason}>
          {crMut.isError && <div className="alert alertBad">{getErrorMessage(crMut.error)}</div>}
          <div className="field">
            <label htmlFor="cr-code">Mã lý do</label>
            <input id="cr-code" value={crCode} onChange={(e) => setCrCode(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="cr-label">Nhãn hiển thị</label>
            <input id="cr-label" value={crLabel} onChange={(e) => setCrLabel(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="cr-app">Áp dụng cho</label>
            <select id="cr-app" value={crApplicable} onChange={(e) => setCrApplicable(e.target.value as PublicCancelReason['applicableTo'])}>
              <option value="CUSTOMER">CUSTOMER</option>
              <option value="SHOP">SHOP</option>
              <option value="BOTH">BOTH</option>
            </select>
          </div>
          <div className={styles.checkRow}>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={crViolation} onChange={(e) => setCrViolation(e.target.checked)} />
              Tính vi phạm
            </label>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={crActive} onChange={(e) => setCrActive(e.target.checked)} />
              Đang áp dụng
            </label>
          </div>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={crMut.isPending}>Lưu lý do hủy</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
