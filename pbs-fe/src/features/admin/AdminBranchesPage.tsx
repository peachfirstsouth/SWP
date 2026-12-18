import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createBranchClosure,
  deleteBranchClosure,
  getAdminBranches,
  upsertAdminBranch,
} from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import type { AdminBranch } from '../../types/admin';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

export function AdminBranchesPage() {
  const qc = useQueryClient();
  const [activeTab, setActiveTab] = useState<'branches' | 'closures'>('branches');
  const [branchSearch, setBranchSearch] = useState('');
  const [branchStatus, setBranchStatus] = useState('');
  const { data, isLoading, error } = useQuery({
    queryKey: ['admin', 'branches'],
    queryFn: () => getAdminBranches(true),
  });

  const [branchModalOpen, setBranchModalOpen] = useState(false);
  const [editId, setEditId] = useState<number | null>(null);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [address, setAddress] = useState('');
  const [phone, setPhone] = useState('');
  const [openTime, setOpenTime] = useState('09:00');
  const [closeTime, setCloseTime] = useState('21:00');
  const [isActive, setIsActive] = useState(true);

  const [closureModalOpen, setClosureModalOpen] = useState(false);
  const [closureBranchId, setClosureBranchId] = useState<string>('');
  const [closureDate, setClosureDate] = useState('');
  const [closureEndDate, setClosureEndDate] = useState('');
  const [closureReason, setClosureReason] = useState('');

  const saveBranchMut = useMutation({
    mutationFn: upsertAdminBranch,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'branches'] });
      closeBranchModal();
    },
  });

  const addClosureMut = useMutation({
    mutationFn: createBranchClosure,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'branches'] });
      setClosureModalOpen(false);
      setClosureDate('');
      setClosureEndDate('');
      setClosureReason('');
    },
  });

  const delClosureMut = useMutation({
    mutationFn: deleteBranchClosure,
    onSuccess: () => qc.invalidateQueries({ queryKey: ['admin', 'branches'] }),
  });

  function closeBranchModal() {
    setBranchModalOpen(false);
    setEditId(null);
    setCode('');
    setName('');
    setAddress('');
    setPhone('');
    setOpenTime('09:00');
    setCloseTime('21:00');
    setIsActive(true);
  }

  function openNewBranch() {
    closeBranchModal();
    setBranchModalOpen(true);
  }

  function startEdit(b: AdminBranch) {
    setEditId(b.branchId);
    setCode(b.code);
    setName(b.name);
    setAddress(b.address);
    setPhone(b.phone);
    setOpenTime(b.openTime);
    setCloseTime(b.closeTime);
    setIsActive(b.isActive);
    setBranchModalOpen(true);
  }

  function onSubmitBranch(e: FormEvent) {
    e.preventDefault();
    saveBranchMut.mutate({ id: editId, code, name, address, phone, openTime, closeTime, isActive });
  }

  function onSubmitClosure(e: FormEvent) {
    e.preventDefault();
    addClosureMut.mutate({
      branchId: closureBranchId ? Number(closureBranchId) : null,
      closureDate,
      closureEndDate: closureEndDate || closureDate,
      reason: closureReason,
    });
  }

  const filteredBranches = useMemo(() => {
    const list = data?.branches ?? [];
    const q = branchSearch.trim().toLowerCase();
    return list.filter((b) => {
      if (q && !b.code.toLowerCase().includes(q) && !b.name.toLowerCase().includes(q) && !b.address.toLowerCase().includes(q) && !b.phone.toLowerCase().includes(q)) {
        return false;
      }
      if (branchStatus === 'OPEN' && !b.isActive) return false;
      if (branchStatus === 'CLOSED' && b.isActive) return false;
      return true;
    });
  }, [data?.branches, branchSearch, branchStatus]);

  if (isLoading) return <p>Đang tải chi nhánh...</p>;
  if (error) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  const branches = data?.branches ?? [];
  const closures = data?.closures ?? [];

  return (
    <section>
      <h1>Chi nhánh &amp; Lịch Nghỉ lễ</h1>
      <div className={styles.tabs} role="tablist">
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'branches'}
          className={activeTab === 'branches' ? `${styles.tab} ${styles.tabActive}` : styles.tab}
          onClick={() => setActiveTab('branches')}
        >
          Chi nhánh ({branches.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'closures'}
          className={activeTab === 'closures' ? `${styles.tab} ${styles.tabActive}` : styles.tab}
          onClick={() => setActiveTab('closures')}
        >
          Lịch nghỉ lễ ({closures.length})
        </button>
      </div>

      {activeTab === 'branches' && (
        <div className={styles.panel}>
          <div className={styles.panelHead}>
            <h2>Danh sách Chi nhánh ({filteredBranches.length}/{branches.length})</h2>
            <button type="button" className="btn btnCta btnSm" onClick={openNewBranch}>+ Thêm chi nhánh</button>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'minmax(220px, 2fr) minmax(160px, 1fr)', gap: 10, marginBottom: 14 }}>
            <input
              type="search"
              placeholder="Tìm mã, tên, địa chỉ, SĐT chi nhánh..."
              value={branchSearch}
              onChange={(e) => setBranchSearch(e.target.value)}
            />
            <select value={branchStatus} onChange={(e) => setBranchStatus(e.target.value)}>
              <option value="">Tất cả trạng thái</option>
              <option value="OPEN">Đang mở</option>
              <option value="CLOSED">Đã đóng</option>
            </select>
          </div>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Mã</th>
                  <th>Tên &amp; Địa chỉ</th>
                  <th>Giờ</th>
                  <th>Trạng thái</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {filteredBranches.length === 0 ? (
                  <tr><td colSpan={5}>Không tìm thấy chi nhánh phù hợp.</td></tr>
                ) : (
                  filteredBranches.map((b) => (
                    <tr key={b.branchId}>
                      <td><code>{b.code}</code></td>
                      <td><strong>{b.name}</strong><br />{b.address}</td>
                      <td className="tabular">{b.openTime}–{b.closeTime}</td>
                      <td><span className={b.isActive ? 'badge badgeOk' : 'badge badgeBad'}>{b.isActive ? 'Mở' : 'Đóng'}</span></td>
                      <td><button type="button" className="btn btnSm" onClick={() => startEdit(b)}>Sửa</button></td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {activeTab === 'closures' && (
        <div className={styles.panel}>
          <div className={styles.panelHead}>
            <h2>Danh sách Lịch Nghỉ lễ</h2>
            <button type="button" className="btn btnCta btnSm" onClick={() => setClosureModalOpen(true)}>+ Thêm ngày nghỉ</button>
          </div>
          {delClosureMut.isError && <div className="alert alertBad">{getErrorMessage(delClosureMut.error)}</div>}
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Ngày</th>
                  <th>Chi nhánh</th>
                  <th>Lý do</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {closures.map((c) => {
                  const rangeLabel = c.closureEndDate && c.closureEndDate !== c.closureDate
                    ? `${c.closureDate} → ${c.closureEndDate}`
                    : c.closureDate;
                  return (
                    <tr key={c.closureId}>
                      <td className="tabular">{rangeLabel}</td>
                      <td>{c.branchId ? branches.find((b) => b.branchId === c.branchId)?.name ?? `#${c.branchId}` : 'Toàn chuỗi'}</td>
                      <td>{c.reason}</td>
                      <td>
                        <button type="button" className="btn btnDanger btnSm" onClick={() => delClosureMut.mutate(c.closureId)}>
                          Xóa
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      <AdminModal
        open={branchModalOpen}
        title={editId ? `Sửa chi nhánh #${editId}` : 'Thêm chi nhánh mới'}
        onClose={closeBranchModal}
      >
        <form className="formStack" onSubmit={onSubmitBranch}>
          {saveBranchMut.isError && <div className="alert alertBad">{getErrorMessage(saveBranchMut.error)}</div>}
          <div className="field">
            <label htmlFor="br-code">Mã chi nhánh</label>
            <input id="br-code" value={code} onChange={(e) => setCode(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="br-name">Tên chi nhánh</label>
            <input id="br-name" value={name} onChange={(e) => setName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="br-addr">Địa chỉ</label>
            <input id="br-addr" value={address} onChange={(e) => setAddress(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="br-phone">Số điện thoại</label>
            <input id="br-phone" value={phone} onChange={(e) => setPhone(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="br-open">Giờ mở cửa</label>
            <input id="br-open" value={openTime} onChange={(e) => setOpenTime(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="br-close">Giờ đóng cửa</label>
            <input id="br-close" value={closeTime} onChange={(e) => setCloseTime(e.target.value)} required />
          </div>
          <label className={styles.checkLabel}>
            <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            Đang hoạt động
          </label>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeBranchModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={saveBranchMut.isPending}>Lưu chi nhánh</button>
          </div>
        </form>
      </AdminModal>

      <AdminModal
        open={closureModalOpen}
        title="Thêm ngày nghỉ lễ"
        onClose={() => setClosureModalOpen(false)}
      >
        <form className="formStack" onSubmit={onSubmitClosure}>
          {addClosureMut.isError && <div className="alert alertBad">{getErrorMessage(addClosureMut.error)}</div>}
          <div className="field">
            <label htmlFor="cl-br">Phạm vi</label>
            <select id="cl-br" value={closureBranchId} onChange={(e) => setClosureBranchId(e.target.value)}>
              <option value="">Toàn chuỗi</option>
              {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
            </select>
          </div>
          <div className="field">
            <label htmlFor="cl-date">Từ ngày</label>
            <input
              id="cl-date"
              type="date"
              value={closureDate}
              onChange={(e) => {
                const next = e.target.value;
                setClosureDate(next);
                if (!closureEndDate || closureEndDate < next) setClosureEndDate(next);
              }}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="cl-end-date">Đến ngày</label>
            <input
              id="cl-end-date"
              type="date"
              min={closureDate || undefined}
              value={closureEndDate}
              onChange={(e) => setClosureEndDate(e.target.value)}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="cl-reason">Lý do</label>
            <input id="cl-reason" value={closureReason} onChange={(e) => setClosureReason(e.target.value)} required />
          </div>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={() => setClosureModalOpen(false)}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={addClosureMut.isPending}>Thêm ngày nghỉ</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
