import { FormEvent, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getShifts, upsertAdminShift } from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import type { ShiftItem } from '../../types/admin';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

export function AdminShiftsPage() {
  const qc = useQueryClient();
  const shiftsQ = useQuery({ queryKey: ['hr', 'shifts'], queryFn: getShifts });

  const [modalOpen, setModalOpen] = useState(false);
  const [shiftId, setShiftId] = useState<number | null>(null);
  const [shiftName, setShiftName] = useState('');
  const [startTime, setStartTime] = useState('09:00');
  const [endTime, setEndTime] = useState('13:00');
  const [shiftActive, setShiftActive] = useState(true);

  const shiftMut = useMutation({
    mutationFn: upsertAdminShift,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['hr', 'shifts'] });
      closeModal();
    },
  });

  function closeModal() {
    setModalOpen(false);
    setShiftId(null);
    setShiftName('');
    setStartTime('09:00');
    setEndTime('13:00');
    setShiftActive(true);
  }

  function openNew() {
    closeModal();
    setModalOpen(true);
  }

  function editShift(s: ShiftItem) {
    setShiftId(s.shiftId);
    setShiftName(s.name);
    setStartTime(s.startTime);
    setEndTime(s.endTime);
    setShiftActive(s.isActive);
    setModalOpen(true);
  }

  function onSaveShift(e: FormEvent) {
    e.preventDefault();
    shiftMut.mutate({ id: shiftId, name: shiftName, startTime, endTime, isActive: shiftActive });
  }

  const shifts = shiftsQ.data ?? [];

  return (
    <section>
      <h1>Quản lý Ca làm việc</h1>
      <div className={styles.panel}>
        <div className={styles.panelHead}>
          <h2>Danh sách Khung ca ({shifts.length})</h2>
          <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm khung ca</button>
        </div>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr><th>Tên ca</th><th>Khung giờ</th><th>Trạng thái</th><th></th></tr>
            </thead>
            <tbody>
              {shifts.map((s) => (
                <tr key={s.shiftId}>
                  <td>{s.name}</td>
                  <td className="tabular">{s.startTime} – {s.endTime}</td>
                  <td><span className={s.isActive ? 'badge badgeOk' : 'badge badgeBad'}>{s.isActive ? 'Mở' : 'Ẩn'}</span></td>
                  <td><button type="button" className="btn btnSm" onClick={() => editShift(s)}>Sửa</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <AdminModal
        open={modalOpen}
        title={shiftId ? `Sửa ca #${shiftId}` : 'Thêm khung ca'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSaveShift}>
          {shiftMut.isError && <div className="alert alertBad">{getErrorMessage(shiftMut.error)}</div>}
          <div className="field">
            <label htmlFor="sh-name">Tên ca</label>
            <input id="sh-name" value={shiftName} onChange={(e) => setShiftName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="sh-start">Giờ bắt đầu</label>
            <input id="sh-start" value={startTime} onChange={(e) => setStartTime(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="sh-end">Giờ kết thúc</label>
            <input id="sh-end" value={endTime} onChange={(e) => setEndTime(e.target.value)} required />
          </div>
          <label className={styles.checkLabel}>
            <input type="checkbox" checked={shiftActive} onChange={(e) => setShiftActive(e.target.checked)} />
            Đang áp dụng
          </label>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={shiftMut.isPending}>Lưu khung ca</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
