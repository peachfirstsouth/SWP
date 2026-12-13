import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import {
  createWeeklyRoster,
  getHrShifts,
  getShiftSwaps,
  getWeeklyRosters,
  patchRoster,
  patchShiftSwap,
} from '../../api/hr.api';
import { useAuth } from '../../hooks/useAuth';
import type { WeeklyRosterDto } from '../../types/hr';
import styles from './HrPages.module.css';

const DAY_NAMES = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];

function nextMondayIso() {
  const dt = new Date();
  dt.setDate(dt.getDate() + ((8 - dt.getDay()) % 7 || 7));
  return `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
}

function addDaysIso(iso: string, offset: number) {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d + offset);
  return `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
}

function formatViDay(iso: string) {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d);
  return `${DAY_NAMES[dt.getDay()]}, ${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`;
}

function regKey(userId: number, workDate: string, shiftId: number) {
  return `${userId}|${workDate}|${shiftId}`;
}

export function RosterManagePage() {
  const { user } = useAuth();
  const qc = useQueryClient();
  const [tab, setTab] = useState<'rosters' | 'swaps'>('rosters');
  const [branchId, setBranchId] = useState('');
  const [weekStart, setWeekStart] = useState(nextMondayIso);
  const [deadline, setDeadline] = useState(() => `${addDaysIso(nextMondayIso(), -1)}T18:00`);
  const [minShifts, setMinShifts] = useState('3');
  const [inspectRosterId, setInspectRosterId] = useState<number | null>(null);
  const [excludedKeys, setExcludedKeys] = useState<Record<string, boolean>>({});
  const [rejectNotes, setRejectNotes] = useState<Record<number, string>>({});
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const bootQ = useQuery({ queryKey: ['public', 'bootstrap'], queryFn: () => getPublicBootstrap() });
  const shiftsQ = useQuery({ queryKey: ['hr', 'shifts'], queryFn: getHrShifts });
  const rostersQ = useQuery({ queryKey: ['hr', 'rosters', 'manage'], queryFn: () => getWeeklyRosters() });
  const swapsQ = useQuery({ queryKey: ['hr', 'swaps', 'manage'], queryFn: () => getShiftSwaps() });
  const shifts = shiftsQ.data ?? [];
  const rosters = rostersQ.data ?? [];
  const inspected = useMemo(
    () => rosters.find((r) => r.rosterId === inspectRosterId) ?? null,
    [rosters, inspectRosterId],
  );

  const selectedAssignments = useMemo(() => {
    if (!inspected) return [];
    return inspected.registrations
      .filter((r) => !excludedKeys[regKey(r.userId, r.workDate, r.shiftId)])
      .map((r) => ({ userId: r.userId, workDate: r.workDate, shiftId: r.shiftId }));
  }, [inspected, excludedKeys]);

  const staffSummary = useMemo(() => {
    if (!inspected) return [];
    const map = new Map<number, { fullName: string; role: string; count: number }>();
    for (const r of inspected.registrations) {
      const cur = map.get(r.userId) ?? { fullName: r.fullName, role: r.role, count: 0 };
      if (!excludedKeys[regKey(r.userId, r.workDate, r.shiftId)]) cur.count += 1;
      map.set(r.userId, cur);
    }
    return Array.from(map.entries()).map(([uid, info]) => ({ userId: uid, ...info }));
  }, [inspected, excludedKeys]);

  const createMut = useMutation({
    mutationFn: () =>
      createWeeklyRoster({
        branchId: user?.role === 'ADMIN' ? Number(branchId) : undefined,
        weekStartDate: weekStart,
        registrationDeadline: deadline,
        minShiftsPerStaff: Number(minShifts) || 0,
      }),
    onSuccess: (created) => {
      setMsg({ ok: 'Đã mở đợt đăng ký ca tuần mới.' });
      setInspectRosterId(created.rosterId);
      setExcludedKeys({});
      qc.invalidateQueries({ queryKey: ['hr', 'rosters'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const publishMut = useMutation({
    mutationFn: (p: { roster: WeeklyRosterDto; assignments: { userId: number; workDate: string; shiftId: number }[]; confirmUnderMin: boolean }) =>
      patchRoster(p.roster.rosterId, {
        action: 'PUBLISH',
        assignments: p.assignments,
        confirmUnderMin: p.confirmUnderMin,
      }),
    onSuccess: () => {
      setMsg({ ok: 'Đã chốt lịch phân ca và gửi thông báo tới nhân sự.' });
      qc.invalidateQueries({ queryKey: ['hr', 'rosters'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const swapMut = useMutation({
    mutationFn: (p: { id: number; action: 'MANAGER_APPROVE' | 'MANAGER_REJECT'; note?: string }) =>
      patchShiftSwap(p.id, { action: p.action, reviewNote: p.note }),
    onSuccess: () => {
      setMsg({ ok: 'Đã xử lý yêu cầu đổi ca.' });
      qc.invalidateQueries({ queryKey: ['hr', 'swaps'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  function openInspect(rosterId: number) {
    setInspectRosterId((prev) => (prev === rosterId ? null : rosterId));
    setExcludedKeys({});
    setMsg({});
  }

  return (
    <section>
      <div className={styles.header}>
        <h1>Quản lý Phân ca &amp; Duyệt Đổi ca</h1>
      </div>

      <div className={styles.tabs}>
        <button type="button" className={tab === 'rosters' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setTab('rosters')}>
          Bảng phân ca tuần ({rosters.length})
        </button>
        <button type="button" className={tab === 'swaps' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setTab('swaps')}>
          Duyệt đổi ca ({(swapsQ.data ?? []).filter((s) => s.status === 'PENDING_MANAGER').length} chờ)
        </button>
      </div>

      {msg.ok && <div className="alert alertOk">{msg.ok}</div>}
      {msg.err && <div className="alert alertBad">{msg.err}</div>}

      {tab === 'rosters' && (
        <>
          <div className={styles.card}>
            <h3>Mở đợt đăng ký ca tuần mới</h3>
            <div className={styles.grid2}>
              {user?.role === 'ADMIN' && (
                <div className="field">
                  <label htmlFor="rost-br">Chi nhánh</label>
                  <select id="rost-br" value={branchId} onChange={(e) => setBranchId(e.target.value)}>
                    <option value="">-- Chọn chi nhánh --</option>
                    {(bootQ.data?.branches ?? []).map((b) => (
                      <option key={b.branchId} value={b.branchId}>{b.name}</option>
                    ))}
                  </select>
                </div>
              )}
              <div className="field">
                <label htmlFor="rost-mon">Thứ Hai đầu tuần</label>
                <input
                  id="rost-mon"
                  type="date"
                  value={weekStart}
                  onChange={(e) => {
                    const nextStart = e.target.value;
                    setWeekStart(nextStart);
                    if (nextStart && deadline >= `${nextStart}T00:00`) {
                      setDeadline(`${addDaysIso(nextStart, -1)}T18:00`);
                    }
                  }}
                />
              </div>
              <div className="field">
                <label htmlFor="rost-dl">Hạn đăng ký</label>
                <input
                  id="rost-dl"
                  type="datetime-local"
                  value={deadline}
                  max={weekStart ? `${addDaysIso(weekStart, -1)}T23:59` : undefined}
                  onChange={(e) => setDeadline(e.target.value)}
                />
              </div>
              <div className="field">
                <label htmlFor="rost-min">Ca tối thiểu / nhân sự</label>
                <input id="rost-min" type="number" min={0} value={minShifts} onChange={(e) => setMinShifts(e.target.value)} />
              </div>
            </div>
            <button
              type="button"
              className="btn btnCta btnSm"
              disabled={createMut.isPending || (user?.role === 'ADMIN' && !branchId)}
              onClick={() => createMut.mutate()}
            >
              Mở đợt đăng ký
            </button>
          </div>

          <div className="tableWrap" style={{ marginBottom: 18 }}>
            <table className="table">
              <thead>
                <tr>
                  <th>Chi nhánh</th>
                  <th>Tuần</th>
                  <th>Hạn đăng ký</th>
                  <th>Lượt đăng ký</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rosters.map((r) => (
                  <tr key={r.rosterId}>
                    <td>{r.branchName}</td>
                    <td>{formatViDay(r.weekStartDate)} – {formatViDay(addDaysIso(r.weekStartDate, 6))}</td>
                    <td className="tabular">{new Date(r.registrationDeadline).toLocaleString('vi-VN')}</td>
                    <td className="tabular">{r.registrations.length}</td>
                    <td><span className={r.status === 'PUBLISHED' ? 'badge badgeOk' : 'badge badgeWarn'}>{r.status === 'PUBLISHED' ? 'Đã chốt' : 'Đang mở'}</span></td>
                    <td className={styles.actions}>
                      <button type="button" className={inspectRosterId === r.rosterId ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => openInspect(r.rosterId)}>
                        {inspectRosterId === r.rosterId ? 'Ẩn chi tiết' : 'Xem & Duyệt chi tiết'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {inspected && (
            <div className={styles.card}>
              <div className={styles.header}>
                <div>
                  <h3>
                    Chi tiết đăng ký — {inspected.branchName} ({formatViDay(inspected.weekStartDate)} – {formatViDay(addDaysIso(inspected.weekStartDate, 6))})
                  </h3>
                  <p className={styles.muted}>
                    Ca tối thiểu: {inspected.minShiftsPerStaff} ca/người · Đang chọn chốt: <strong>{selectedAssignments.length}/{inspected.registrations.length}</strong> lượt
                  </p>
                </div>
                {inspected.status === 'OPEN' && (
                  <div className={styles.actions}>
                    <button
                      type="button"
                      className="btn btnCta btnSm"
                      disabled={publishMut.isPending}
                      onClick={() => publishMut.mutate({ roster: inspected, assignments: selectedAssignments, confirmUnderMin: false })}
                    >
                      Chốt lịch ({selectedAssignments.length} ca)
                    </button>
                    <button
                      type="button"
                      className="btn btnSm"
                      disabled={publishMut.isPending}
                      onClick={() => publishMut.mutate({ roster: inspected, assignments: selectedAssignments, confirmUnderMin: true })}
                    >
                      Chốt bỏ qua thiếu ca
                    </button>
                  </div>
                )}
              </div>

              {staffSummary.length > 0 && (
                <div className={styles.actions} style={{ marginBottom: 14 }}>
                  {staffSummary.map((st) => (
                    <span
                      key={st.userId}
                      className={st.count < inspected.minShiftsPerStaff ? 'badge badgeWarn' : 'badge badgeOk'}
                    >
                      {st.fullName} ({st.role}): {st.count}/{inspected.minShiftsPerStaff} ca
                    </span>
                  ))}
                </div>
              )}

              <div className="tableWrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Ngày</th>
                      {shifts.map((sh) => (
                        <th key={sh.shiftId}>{sh.name} ({sh.startTime}–{sh.endTime})</th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {Array.from({ length: 7 }, (_, i) => addDaysIso(inspected.weekStartDate, i)).map((date) => (
                      <tr key={date}>
                        <td><strong>{formatViDay(date)}</strong></td>
                        {shifts.map((sh) => {
                          const cellRegs = inspected.registrations.filter((r) => r.workDate === date && r.shiftId === sh.shiftId);
                          return (
                            <td key={sh.shiftId}>
                              {cellRegs.length === 0 ? (
                                <span className={styles.muted}>—</span>
                              ) : (
                                <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                                  {cellRegs.map((reg) => {
                                    const k = regKey(reg.userId, reg.workDate, reg.shiftId);
                                    const checked = !excludedKeys[k];
                                    return inspected.status === 'OPEN' ? (
                                      <label key={k} style={{ display: 'inline-flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
                                        <input
                                          type="checkbox"
                                          checked={checked}
                                          onChange={() => setExcludedKeys((prev) => ({ ...prev, [k]: checked }))}
                                        />
                                        <span>{reg.fullName}</span>
                                        <span className="badge">{reg.role}</span>
                                      </label>
                                    ) : (
                                      <div key={k} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                                        <span>{reg.fullName}</span>
                                        <span className="badge">{reg.role}</span>
                                      </div>
                                    );
                                  })}
                                </div>
                              )}
                            </td>
                          );
                        })}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}

      {tab === 'swaps' && (
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr>
                <th>Nhân sự gửi</th>
                <th>Ca nguồn</th>
                <th>Đồng nghiệp</th>
                <th>Ca đích</th>
                <th>Lý do</th>
                <th>Trạng thái</th>
                <th>Phê duyệt</th>
              </tr>
            </thead>
            <tbody>
              {(swapsQ.data ?? []).map((sw) => (
                <tr key={sw.swapId}>
                  <td>{sw.requesterName}</td>
                  <td>{formatViDay(sw.fromDate)} · {sw.fromShiftName}</td>
                  <td>{sw.targetName}</td>
                  <td>{formatViDay(sw.toDate)} · {sw.toShiftName}</td>
                  <td>{sw.reason}</td>
                  <td><span className="badge">{sw.status}</span></td>
                  <td>
                    {sw.status === 'PENDING_MANAGER' && (
                      <div className={styles.actions}>
                        <button type="button" className="btn btnCta btnSm" onClick={() => swapMut.mutate({ id: sw.swapId, action: 'MANAGER_APPROVE' })}>
                          Duyệt đổi ca
                        </button>
                        <input
                          placeholder="Lý do từ chối..."
                          value={rejectNotes[sw.swapId] ?? ''}
                          onChange={(e) => setRejectNotes((p) => ({ ...p, [sw.swapId]: e.target.value }))}
                        />
                        <button
                          type="button"
                          className="btn btnDanger btnSm"
                          onClick={() => swapMut.mutate({ id: sw.swapId, action: 'MANAGER_REJECT', note: rejectNotes[sw.swapId] })}
                        >
                          Từ chối
                        </button>
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
