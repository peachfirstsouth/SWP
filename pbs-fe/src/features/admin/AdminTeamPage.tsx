import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  getAdminBranches,
  getAdminServices,
  getAdminUsers,
  upsertAdminUser,
} from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import type { AdminUser } from '../../types/admin';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

const VN_PHONE_RE = /^(0|\+?84)[35789]\d{8}$/;

function normalizePhone(raw: string) {
  return raw.trim().replace(/[\s-]/g, '');
}

export function AdminTeamPage() {
  const qc = useQueryClient();
  const usersQ = useQuery({ queryKey: ['admin', 'users'], queryFn: () => getAdminUsers() });
  const branchesQ = useQuery({ queryKey: ['admin', 'branches'], queryFn: () => getAdminBranches(false) });
  const servicesQ = useQuery({ queryKey: ['admin', 'services'], queryFn: getAdminServices });

  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState('');
  const [branchFilter, setBranchFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');

  const [modalOpen, setModalOpen] = useState(false);
  const [id, setId] = useState<number | null>(null);
  const [role, setRole] = useState<'STAFF' | 'BARBER' | 'BRANCH_MANAGER' | 'ADMIN'>('BARBER');
  const [branchId, setBranchId] = useState<string>('1');
  const [fullName, setFullName] = useState('');
  const [mobilePhone, setMobilePhone] = useState('');
  const [phoneError, setPhoneError] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [tierLevel, setTierLevel] = useState<'JUNIOR' | 'SENIOR' | 'MASTER'>('SENIOR');
  const [bio, setBio] = useState('');
  const [isWorking, setIsWorking] = useState(true);
  const [serviceIds, setServiceIds] = useState<number[]>([]);

  const mut = useMutation({
    mutationFn: upsertAdminUser,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'users'] });
      closeModal();
    },
  });

  const users = usersQ.data ?? [];
  const branches = branchesQ.data?.branches ?? [];
  const services = servicesQ.data ?? [];

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return users.filter((u) => {
      if (q && !u.fullName.toLowerCase().includes(q) && !u.mobilePhone.toLowerCase().includes(q) && !(u.email ?? '').toLowerCase().includes(q)) {
        return false;
      }
      if (roleFilter && u.role !== roleFilter) return false;
      if (branchFilter === 'NONE' && u.branchId !== null) return false;
      if (branchFilter && branchFilter !== 'NONE' && String(u.branchId ?? '') !== branchFilter) return false;
      if (statusFilter === 'ACTIVE' && !u.isActive) return false;
      if (statusFilter === 'LOCKED' && u.isActive) return false;
      return true;
    });
  }, [users, search, roleFilter, branchFilter, statusFilter]);

  function closeModal() {
    setModalOpen(false);
    setId(null);
    setRole('BARBER');
    setBranchId(String(branches[0]?.branchId ?? '1'));
    setFullName('');
    setMobilePhone('');
    setPhoneError('');
    setEmail('');
    setPassword('');
    setIsActive(true);
    setTierLevel('SENIOR');
    setBio('');
    setIsWorking(true);
    setServiceIds([]);
  }

  function openNew() {
    closeModal();
    setModalOpen(true);
  }

  function startEdit(u: AdminUser) {
    setId(u.userId);
    setRole(u.role);
    setBranchId(u.branchId ? String(u.branchId) : '');
    setFullName(u.fullName);
    setMobilePhone(u.mobilePhone);
    setPhoneError('');
    setEmail(u.email ?? '');
    setPassword('');
    setIsActive(u.isActive);
    setTierLevel(u.tierLevel ?? 'SENIOR');
    setBio(u.bio ?? '');
    setIsWorking(u.isWorking ?? true);
    setServiceIds(u.serviceIds ?? []);
    setModalOpen(true);
  }

  function toggleSvc(sid: number) {
    setServiceIds((prev) => (prev.includes(sid) ? prev.filter((x) => x !== sid) : [...prev, sid]));
  }

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    const phone = normalizePhone(mobilePhone);
    if (!VN_PHONE_RE.test(phone)) {
      setPhoneError('Số điện thoại không hợp lệ (VD: 0901234567 hoặc +84901234567).');
      return;
    }
    setPhoneError('');
    mut.mutate({
      id,
      role,
      branchId: role === 'ADMIN' ? null : Number(branchId || branches[0]?.branchId),
      fullName,
      mobilePhone: phone,
      email: email || null,
      password: password || null,
      isActive,
      tierLevel: role === 'BARBER' ? tierLevel : null,
      bio: role === 'BARBER' ? bio : null,
      isWorking: role === 'BARBER' ? isWorking : null,
      serviceIds: role === 'BARBER' ? serviceIds : null,
    });
  }

  return (
    <section>
      <h1>Nhân sự</h1>
      <div className={styles.panel}>
        <div className={styles.panelHead}>
          <h2>Danh sách Nhân sự ({filtered.length}/{users.length})</h2>
          <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm nhân sự</button>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10, marginBottom: 14 }}>
          <input
            type="search"
            placeholder="Tìm tên, SĐT, email..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
          <select value={roleFilter} onChange={(e) => setRoleFilter(e.target.value)}>
            <option value="">Tất cả vai trò</option>
            <option value="BARBER">BARBER</option>
            <option value="STAFF">STAFF</option>
            <option value="BRANCH_MANAGER">BRANCH_MANAGER</option>
            <option value="ADMIN">ADMIN</option>
          </select>
          <select value={branchFilter} onChange={(e) => setBranchFilter(e.target.value)}>
            <option value="">Tất cả chi nhánh</option>
            <option value="NONE">Toàn chuỗi</option>
            {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
          </select>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả trạng thái</option>
            <option value="ACTIVE">Đang mở</option>
            <option value="LOCKED">Đã khóa</option>
          </select>
        </div>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr><th>Họ tên</th><th>Vai trò</th><th>Chi nhánh</th><th>Trạng thái</th><th></th></tr>
            </thead>
            <tbody>
              {filtered.length === 0 ? (
                <tr><td colSpan={5}>Không tìm thấy nhân sự phù hợp.</td></tr>
              ) : (
                filtered.map((u) => (
                  <tr key={u.userId}>
                    <td><strong>{u.fullName}</strong><br /><span className="tabular">{u.mobilePhone}</span></td>
                    <td><span className="badge">{u.role}</span> {u.tierLevel && <span className="badge">{u.tierLevel}</span>}</td>
                    <td>{u.branchId ? branches.find((b) => b.branchId === u.branchId)?.code ?? `#${u.branchId}` : 'Toàn chuỗi'}</td>
                    <td><span className={u.isActive ? 'badge badgeOk' : 'badge badgeBad'}>{u.isActive ? 'Mở' : 'Khóa'}</span></td>
                    <td><button type="button" className="btn btnSm" onClick={() => startEdit(u)}>Sửa</button></td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      <AdminModal
        open={modalOpen}
        title={id ? `Sửa nhân sự #${id}` : 'Thêm nhân sự mới'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSubmit}>
          {mut.isError && <div className="alert alertBad">{getErrorMessage(mut.error)}</div>}
          <div className="field">
            <label htmlFor="u-role">Vai trò</label>
            <select
              id="u-role"
              value={role}
              disabled={role === 'ADMIN'}
              onChange={(e) => setRole(e.target.value as AdminUser['role'])}
            >
              <option value="BARBER">BARBER</option>
              <option value="STAFF">STAFF</option>
              <option value="BRANCH_MANAGER">BRANCH_MANAGER</option>
              {id !== null && role === 'ADMIN' && <option value="ADMIN">ADMIN</option>}
            </select>
          </div>
          {role !== 'ADMIN' && (
            <div className="field">
              <label htmlFor="u-br">Chi nhánh</label>
              <select id="u-br" value={branchId} onChange={(e) => setBranchId(e.target.value)}>
                {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
              </select>
            </div>
          )}
          <div className="field">
            <label htmlFor="u-name">Họ và tên</label>
            <input id="u-name" value={fullName} onChange={(e) => setFullName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="u-phone">Số điện thoại</label>
            <input
              id="u-phone"
              type="tel"
              inputMode="tel"
              maxLength={15}
              placeholder="0901234567"
              value={mobilePhone}
              onChange={(e) => {
                setMobilePhone(e.target.value);
                if (phoneError) setPhoneError('');
              }}
              aria-invalid={Boolean(phoneError)}
              required
            />
            {phoneError && <div className="alert alertBad">{phoneError}</div>}
          </div>
          <div className="field">
            <label htmlFor="u-email">Email</label>
            <input id="u-email" value={email} onChange={(e) => setEmail(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="u-pw">{id ? 'Mật khẩu mới (để trống nếu giữ nguyên)' : 'Mật khẩu khởi tạo'}</label>
            <input id="u-pw" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required={!id} />
          </div>
          {role === 'BARBER' && (
            <>
              <div className="field">
                <label htmlFor="u-tier">Bậc thợ</label>
                <select id="u-tier" value={tierLevel} onChange={(e) => setTierLevel(e.target.value as 'JUNIOR' | 'SENIOR' | 'MASTER')}>
                  <option value="JUNIOR">JUNIOR</option>
                  <option value="SENIOR">SENIOR</option>
                  <option value="MASTER">MASTER</option>
                </select>
              </div>
              <div className="field">
                <label htmlFor="u-bio">Giới thiệu</label>
                <textarea id="u-bio" value={bio} onChange={(e) => setBio(e.target.value)} />
              </div>
              <label className={styles.checkLabel}>
                <input type="checkbox" checked={isWorking} onChange={(e) => setIsWorking(e.target.checked)} />
                Đang nhận lịch
              </label>
              <div>
                <p>Dịch vụ đảm nhận:</p>
                <div className={styles.checkRow}>
                  {services.map((s) => (
                    <label key={s.serviceId} className={styles.checkLabel}>
                      <input type="checkbox" checked={serviceIds.includes(s.serviceId)} onChange={() => toggleSvc(s.serviceId)} />
                      {s.name}
                    </label>
                  ))}
                </div>
              </div>
            </>
          )}
          <label className={styles.checkLabel}>
            <input
              type="checkbox"
              checked={isActive}
              disabled={role === 'ADMIN'}
              onChange={(e) => setIsActive(e.target.checked)}
            />
            Tài khoản hoạt động
          </label>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={mut.isPending}>Lưu nhân sự</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
