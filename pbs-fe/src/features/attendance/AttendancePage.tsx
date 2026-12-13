import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import {
  getHrShifts,
  getManagerAttendance,
  getWorkSchedules,
  patchAttendance,
  patchManagerAttendance,
} from '../../api/hr.api';
import { useAuth } from '../../hooks/useAuth';
import styles from '../rosters/HrPages.module.css';

function isoToday() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function timeOf(iso: string) {
  return new Date(iso).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
}

// BM: chọn ngày → chọn ca → điểm danh từng người (chỉ ghi được trong ngày hôm nay).
// Admin: chỉ xem ngày → ca → trạng thái từng người, không có nút điểm danh.
export function AttendancePage() {
  const { user } = useAuth();
  const qc = useQueryClient();
  const isBm = user?.role === 'BRANCH_MANAGER';
  const isAdmin = user?.role === 'ADMIN';

  const today = useMemo(isoToday, []);
  const [date, setDate] = useState(today);
  const [branchId, setBranchId] = useState('');
  const [shiftId, setShiftId] = useState<number | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const canMark = isBm && date === today;
  const branchParam = isAdmin && branchId ? Number(branchId) : undefined;

  const bootQ = useQuery({ queryKey: ['public', 'bootstrap'], queryFn: () => getPublicBootstrap(), enabled: isAdmin });
  const shiftsQ = useQuery({ queryKey: ['hr', 'shifts'], queryFn: getHrShifts });
  const schedulesQ = useQuery({
    queryKey: ['hr', 'schedules', 'attendance', date, branchParam ?? 'all'],
    queryFn: () => getWorkSchedules({ from: date, to: date, branchId: branchParam }),
  });
  const managersQ = useQuery({
    queryKey: ['hr', 'attendance', 'managers', date, branchParam ?? 'all'],
    queryFn: () => getManagerAttendance({ date, branchId: branchParam }),
  });

  const shifts = useMemo(() => (shiftsQ.data ?? []).filter((s) => s.isActive), [shiftsQ.data]);
  const schedules = useMemo(() => schedulesQ.data ?? [], [schedulesQ.data]);

  // Mặc định chọn ca đang diễn ra (hoặc ca đầu tiên).
  useEffect(() => {
    if (shiftId !== null && shifts.some((s) => s.shiftId === shiftId)) return;
    if (shifts.length === 0) return;
    const now = new Date();
    const hhmm = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
    const current = shifts.find((s) => s.startTime <= hhmm && hhmm < s.endTime);
    setShiftId((current ?? shifts[0]).shiftId);
  }, [shifts, shiftId]);

  const markMut = useMutation({
    mutationFn: (v: { id: number; present: boolean }) => patchAttendance(v.id, v.present),
    onSuccess: () => {
      setErr(null);
      void qc.invalidateQueries({ queryKey: ['hr', 'schedules'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });
  const selfMut = useMutation({
    mutationFn: (present: boolean) => patchManagerAttendance({ present }),
    onSuccess: () => {
      setErr(null);
      void qc.invalidateQueries({ queryKey: ['hr', 'attendance', 'managers'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const inShift = useMemo(
    () => schedules.filter((x) => x.shiftId === shiftId),
    [schedules, shiftId],
  );
  const countFor = (sid: number) => {
    const rows = schedules.filter((x) => x.shiftId === sid);
    return `${rows.filter((x) => x.attendedAt).length}/${rows.length}`;
  };

  return (
    <section>
      <div className={styles.header}>
        <h1>{isAdmin ? 'Chi tiết điểm danh' : 'Điểm danh'}</h1>
      </div>

      {err && <div className="alert alertBad">{err}</div>}

      <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', marginBottom: 14 }}>
        <div className="field">
          <label htmlFor="att-date">Ngày</label>
          <input id="att-date" type="date" value={date} max={isBm ? today : undefined} onChange={(e) => setDate(e.target.value || today)} />
        </div>
        {isAdmin && (
          <div className="field">
            <label htmlFor="att-branch">Chi nhánh</label>
            <select id="att-branch" value={branchId} onChange={(e) => setBranchId(e.target.value)}>
              <option value="">Tất cả chi nhánh</option>
              {(bootQ.data?.branches ?? []).map((b) => (
                <option key={b.branchId} value={b.branchId}>{b.name}</option>
              ))}
            </select>
          </div>
        )}
      </div>

      {isBm && date !== today && (
        <div className="alert">Đang xem ngày đã qua, chỉ điểm danh được cho hôm nay.</div>
      )}

      <div className={styles.tabs}>
        {shifts.map((s) => (
          <button
            key={s.shiftId}
            type="button"
            className={shiftId === s.shiftId ? 'btn btnCta btnSm' : 'btn btnSm'}
            onClick={() => setShiftId(s.shiftId)}
          >
            {s.name} · {s.startTime}–{s.endTime} ({countFor(s.shiftId)})
          </button>
        ))}
      </div>

      <div className="tableWrap" style={{ marginBottom: 18 }}>
        <table className="table">
          <thead>
            <tr>
              <th>Nhân sự</th>
              <th>Vai trò</th>
              {isAdmin && <th>Chi nhánh</th>}
              <th>Trạng thái điểm danh</th>
              {canMark && <th />}
            </tr>
          </thead>
          <tbody>
            {schedulesQ.isLoading ? (
              <tr><td colSpan={5}>Đang tải...</td></tr>
            ) : inShift.length === 0 ? (
              <tr><td colSpan={5}>Không có ai làm ca này trong ngày.</td></tr>
            ) : (
              inShift.map((x) => (
                <tr key={x.scheduleId}>
                  <td><strong>{x.fullName}</strong></td>
                  <td>{x.role === 'BARBER' ? 'Thợ cắt' : 'Nhân viên'}</td>
                  {isAdmin && (
                    <td>{(bootQ.data?.branches ?? []).find((b) => b.branchId === x.branchId)?.name ?? `CN${x.branchId}`}</td>
                  )}
                  <td>
                    {x.attendedAt ? (
                      <span className="badge badgeOk">
                        Đã có mặt · {timeOf(x.attendedAt)}{x.attendedByName ? ` (bởi ${x.attendedByName})` : ''}
                      </span>
                    ) : (
                      <span className="badge">Chưa có mặt</span>
                    )}
                  </td>
                  {canMark && (
                    <td>
                      <button
                        type="button"
                        className={x.attendedAt ? 'btn btnSm' : 'btn btnCta btnSm'}
                        disabled={markMut.isPending}
                        onClick={() => markMut.mutate({ id: x.scheduleId, present: !x.attendedAt })}
                      >
                        {x.attendedAt ? 'Gỡ' : 'Có mặt'}
                      </button>
                    </td>
                  )}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <h3>Quản lý chi nhánh</h3>
      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Quản lý</th>
              <th>Chi nhánh</th>
              <th>Trạng thái</th>
              {isBm && <th />}
            </tr>
          </thead>
          <tbody>
            {(managersQ.data ?? []).length === 0 ? (
              <tr><td colSpan={4}>Chưa có Quản lý chi nhánh.</td></tr>
            ) : (
              (managersQ.data ?? []).map((m) => (
                <tr key={m.userId}>
                  <td><strong>{m.fullName}</strong></td>
                  <td>{m.branchName}</td>
                  <td>
                    {m.attendedAt ? (
                      <span className="badge badgeOk">Đã có mặt · {timeOf(m.attendedAt)}</span>
                    ) : (
                      <span className="badge">Chưa có mặt</span>
                    )}
                  </td>
                  {isBm && (
                    <td>
                      {m.userId === user?.userId && date === today && (
                        <button
                          type="button"
                          className={m.attendedAt ? 'btn btnSm' : 'btn btnCta btnSm'}
                          disabled={selfMut.isPending}
                          onClick={() => selfMut.mutate(!m.attendedAt)}
                        >
                          {m.attendedAt ? 'Gỡ' : 'Tôi có mặt'}
                        </button>
                      )}
                    </td>
                  )}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </section>
  );
}
