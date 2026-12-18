import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import {
  createShiftSwap,
  getHrShifts,
  getShiftSwaps,
  getWeeklyRosters,
  getWorkSchedules,
  patchRoster,
  patchShiftSwap,
} from '../../api/hr.api';
import { useAuth } from '../../hooks/useAuth';
import styles from './HrPages.module.css';

const DAY_NAMES = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];

function addDaysIso(iso: string, offset: number) {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d + offset);
  return `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
}

function parseDateParts(iso: string) {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d);
  return {
    weekday: DAY_NAMES[dt.getDay()],
    shortDate: `${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`,
    fullDate: `${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}/${y}`,
  };
}

function formatViDate(iso: string) {
  if (!iso || !iso.includes('-')) return iso;
  const p = parseDateParts(iso);
  return `${p.weekday}, ${p.fullDate}`;
}

export function MyShiftsPage() {
  const { user } = useAuth();
  const qc = useQueryClient();
  const [tab, setTab] = useState<'register' | 'schedules' | 'swaps'>('register');
  const [selected, setSelected] = useState<Record<string, boolean>>({});
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');
  const [swapReason, setSwapReason] = useState('');
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const shiftsQ = useQuery({ queryKey: ['hr', 'shifts'], queryFn: getHrShifts });
  const rostersQ = useQuery({ queryKey: ['hr', 'rosters'], queryFn: () => getWeeklyRosters() });
  const todayIso = new Date().toISOString().slice(0, 10);
  const schedulesQ = useQuery({
    queryKey: ['hr', 'schedules', todayIso],
    queryFn: () => getWorkSchedules({ from: todayIso }),
  });
  const swapsQ = useQuery({ queryKey: ['hr', 'swaps'], queryFn: () => getShiftSwaps() });

  const openRoster = useMemo(() => (rostersQ.data ?? []).find((r) => r.status === 'OPEN') ?? null, [rostersQ.data]);

  useEffect(() => {
    if (!openRoster || !user) return;
    const init: Record<string, boolean> = {};
    for (const r of openRoster.registrations) {
      if (r.userId === user.userId) init[`${r.workDate}|${r.shiftId}`] = true;
    }
    setSelected(init);
  }, [openRoster, user]);

  const mySchedules = useMemo(
    () => (schedulesQ.data ?? []).filter((s) => s.userId === user?.userId),
    [schedulesQ.data, user?.userId],
  );
  const peerSchedules = useMemo(
    () => (schedulesQ.data ?? []).filter((s) => s.userId !== user?.userId && s.role === user?.role),
    [schedulesQ.data, user?.userId, user?.role],
  );
  const selectedCount = Object.values(selected).filter(Boolean).length;

  const regMut = useMutation({
    mutationFn: () => {
      if (!openRoster) throw new Error('Không có tuần mở đăng ký.');
      const items = Object.entries(selected)
        .filter(([, v]) => v)
        .map(([k]) => {
          const [workDate, shiftId] = k.split('|');
          return { workDate, shiftId: Number(shiftId) };
        });
      return patchRoster(openRoster.rosterId, { action: 'REGISTER', items });
    },
    onSuccess: () => {
      setMsg({ ok: 'Đã lưu đăng ký ca làm việc.' });
      qc.invalidateQueries({ queryKey: ['hr', 'rosters'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const createSwapMut = useMutation({
    mutationFn: () =>
      createShiftSwap({
        requesterScheduleId: Number(fromId),
        targetScheduleId: Number(toId),
        reason: swapReason.trim(),
      }),
    onSuccess: () => {
      setMsg({ ok: 'Đã gửi yêu cầu đổi ca tới đồng nghiệp.' });
      setFromId('');
      setToId('');
      setSwapReason('');
      qc.invalidateQueries({ queryKey: ['hr', 'swaps'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const actSwapMut = useMutation({
    mutationFn: (p: { id: number; action: 'PEER_ACCEPT' | 'PEER_REJECT' | 'CANCEL' }) =>
      patchShiftSwap(p.id, { action: p.action }),
    onSuccess: () => {
      setMsg({ ok: 'Đã cập nhật yêu cầu đổi ca.' });
      qc.invalidateQueries({ queryKey: ['hr', 'swaps'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  return (
    <section>
      <div className={styles.header}>
        <h1>Ca làm việc &amp; Đổi ca</h1>
      </div>

      <div className={styles.tabs}>
        <button type="button" className={tab === 'register' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setTab('register')}>
          Đăng ký ca tuần
        </button>
        <button type="button" className={tab === 'schedules' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setTab('schedules')}>
          Lịch chính thức ({mySchedules.length})
        </button>
        <button type="button" className={tab === 'swaps' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setTab('swaps')}>
          Đổi ca chéo ({swapsQ.data?.length ?? 0})
        </button>
      </div>

      {msg.ok && <div className="alert alertOk">{msg.ok}</div>}
      {msg.err && <div className="alert alertBad">{msg.err}</div>}

      {tab === 'register' && (
        <div className={styles.card}>
          {!openRoster ? (
            <p className={styles.muted}>Hiện chưa có bảng phân ca nào đang mở đăng ký.</p>
          ) : (
            <>
              <div className={styles.header}>
                <div>
                  <h3>
                    Tuần {parseDateParts(openRoster.weekStartDate).shortDate} – {parseDateParts(addDaysIso(openRoster.weekStartDate, 6)).fullDate}
                  </h3>
                  <p className={styles.muted}>
                    Hạn đăng ký: {new Date(openRoster.registrationDeadline).toLocaleString('vi-VN')} · Tối thiểu {openRoster.minShiftsPerStaff} ca/tuần · Đã chọn: <strong>{selectedCount}</strong> ca
                  </p>
                </div>
                <button type="button" className="btn btnCta btnSm" disabled={regMut.isPending} onClick={() => regMut.mutate()}>
                  Lưu đăng ký ({selectedCount} ca)
                </button>
              </div>
              <div className={styles.dayList}>
                {Array.from({ length: 7 }, (_, i) => addDaysIso(openRoster.weekStartDate, i)).map((date) => {
                  const p = parseDateParts(date);
                  return (
                    <div key={date} className={styles.dayRow}>
                      <div className={styles.dayLabel}>
                        <span className={styles.dayName}>{p.weekday}</span>
                        <span className={styles.dayDate}>{p.fullDate}</span>
                      </div>
                      <div className={styles.shiftBtns}>
                        {(shiftsQ.data ?? []).map((sh) => {
                          const key = `${date}|${sh.shiftId}`;
                          const checked = !!selected[key];
                          return (
                            <button
                              key={key}
                              type="button"
                              className={checked ? `${styles.shiftToggle} ${styles.shiftToggleOn}` : styles.shiftToggle}
                              onClick={() => setSelected((prev) => ({ ...prev, [key]: !prev[key] }))}
                            >
                              <span>{checked ? '✓' : '+'}</span>
                              <span><strong>{sh.name}</strong> {sh.startTime}–{sh.endTime}</span>
                            </button>
                          );
                        })}
                      </div>
                    </div>
                  );
                })}
              </div>
            </>
          )}
        </div>
      )}

      {tab === 'schedules' && (
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr>
                <th>Ngày làm việc</th>
                <th>Ca</th>
                <th>Khung giờ</th>
                <th>Điểm danh</th>
              </tr>
            </thead>
            <tbody>
              {mySchedules.length === 0 ? (
                <tr><td colSpan={4}>Chưa có lịch làm việc chính thức.</td></tr>
              ) : (
                mySchedules.map((s) => (
                  <tr key={s.scheduleId}>
                    <td><strong>{formatViDate(s.workDate)}</strong></td>
                    <td>{s.shiftName}</td>
                    <td className="tabular">{s.startTime} – {s.endTime}</td>
                    <td>{s.attendedAt ? <span className="badge badgeOk">Đã có mặt</span> : '—'}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'swaps' && (
        <>
          <div className={styles.card}>
            <h3>Tạo yêu cầu đổi ca cùng vai trò</h3>
            <div className={styles.grid2}>
              <div className="field">
                <label htmlFor="swap-from">Ca của tôi</label>
                <select id="swap-from" value={fromId} onChange={(e) => setFromId(e.target.value)}>
                  <option value="">-- Chọn ca của bạn --</option>
                  {mySchedules.map((s) => (
                    <option key={s.scheduleId} value={s.scheduleId}>{formatViDate(s.workDate)} · {s.shiftName}</option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label htmlFor="swap-to">Ca của đồng nghiệp</label>
                <select id="swap-to" value={toId} onChange={(e) => setToId(e.target.value)}>
                  <option value="">-- Chọn ca đồng nghiệp --</option>
                  {peerSchedules.map((s) => (
                    <option key={s.scheduleId} value={s.scheduleId}>{s.fullName} · {formatViDate(s.workDate)} · {s.shiftName}</option>
                  ))}
                </select>
              </div>
            </div>
            <div className="field">
              <label htmlFor="swap-reason">Lý do đổi ca</label>
              <input id="swap-reason" value={swapReason} onChange={(e) => setSwapReason(e.target.value)} placeholder="Nhập lý do..." />
            </div>
            <button
              type="button"
              className="btn btnCta btnSm"
              disabled={!fromId || !toId || !swapReason.trim() || createSwapMut.isPending}
              onClick={() => createSwapMut.mutate()}
            >
              Gửi yêu cầu đổi ca
            </button>
          </div>

          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Người gửi</th>
                  <th>Ca nguồn</th>
                  <th>Đồng nghiệp</th>
                  <th>Ca đích</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {(swapsQ.data ?? []).map((sw) => (
                  <tr key={sw.swapId}>
                    <td>{sw.requesterName}</td>
                    <td>{formatViDate(sw.fromDate)} · {sw.fromShiftName}</td>
                    <td>{sw.targetName}</td>
                    <td>{formatViDate(sw.toDate)} · {sw.toShiftName}</td>
                    <td><span className="badge">{sw.status}</span></td>
                    <td className={styles.actions}>
                      {sw.status === 'PENDING_PEER' && sw.targetUserId === user?.userId && (
                        <>
                          <button type="button" className="btn btnCta btnSm" onClick={() => actSwapMut.mutate({ id: sw.swapId, action: 'PEER_ACCEPT' })}>
                            Đồng ý
                          </button>
                          <button type="button" className="btn btnDanger btnSm" onClick={() => actSwapMut.mutate({ id: sw.swapId, action: 'PEER_REJECT' })}>
                            Từ chối
                          </button>
                        </>
                      )}
                      {(sw.status === 'PENDING_PEER' || sw.status === 'PENDING_MANAGER') && sw.requesterUserId === user?.userId && (
                        <button type="button" className="btn btnSm" onClick={() => actSwapMut.mutate({ id: sw.swapId, action: 'CANCEL' })}>
                          Hủy
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </section>
  );
}
