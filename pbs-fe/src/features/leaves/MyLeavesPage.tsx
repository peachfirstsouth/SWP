import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import { createLeave, getLeaves, patchLeave } from '../../api/hr.api';
import styles from '../rosters/HrPages.module.css';

function todayLocalIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function MyLeavesPage() {
  const qc = useQueryClient();
  const today = todayLocalIso();
  const [startDate, setStartDate] = useState(today);
  const [endDate, setEndDate] = useState(today);
  const [reason, setReason] = useState('');
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const leavesQ = useQuery({ queryKey: ['hr', 'leaves', 'mine'], queryFn: () => getLeaves() });

  const createMut = useMutation({
    mutationFn: () => createLeave({ startDate, endDate, reason: reason.trim() }),
    onSuccess: () => {
      setMsg({ ok: 'Đã gửi đơn xin nghỉ phép.' });
      setReason('');
      qc.invalidateQueries({ queryKey: ['hr', 'leaves'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const withdrawMut = useMutation({
    mutationFn: (id: number) => patchLeave(id, { action: 'WITHDRAW' }),
    onSuccess: () => {
      setMsg({ ok: 'Đã rút đơn nghỉ phép.' });
      qc.invalidateQueries({ queryKey: ['hr', 'leaves'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  return (
    <section>
      <div className={styles.header}>
        <h1>Đơn nghỉ phép của tôi</h1>
      </div>

      {msg.ok && <div className="alert alertOk">{msg.ok}</div>}
      {msg.err && <div className="alert alertBad">{msg.err}</div>}

      <div className={styles.card}>
        <h3>Gửi đơn xin nghỉ</h3>
        <div className={styles.grid2}>
          <div className="field">
            <label htmlFor="lv-start">Từ ngày</label>
            <input
              id="lv-start"
              type="date"
              min={today}
              value={startDate}
              onChange={(e) => {
                const next = e.target.value;
                setStartDate(next);
                if (next && endDate < next) setEndDate(next);
              }}
            />
          </div>
          <div className="field">
            <label htmlFor="lv-end">Đến ngày</label>
            <input
              id="lv-end"
              type="date"
              min={startDate || today}
              value={endDate}
              onChange={(e) => setEndDate(e.target.value)}
            />
          </div>
        </div>
        <div className="field">
          <label htmlFor="lv-reason">Lý do nghỉ phép</label>
          <input id="lv-reason" value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Nhập lý do..." />
        </div>
        <button
          type="button"
          className="btn btnCta btnSm"
          disabled={!reason.trim() || createMut.isPending}
          onClick={() => createMut.mutate()}
        >
          Gửi đơn nghỉ
        </button>
      </div>

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Từ ngày</th>
              <th>Đến ngày</th>
              <th>Lý do</th>
              <th>Trạng thái</th>
              <th>Ghi chú duyệt</th>
              <th>Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {(leavesQ.data ?? []).map((lv) => (
              <tr key={lv.leaveRequestId}>
                <td>{lv.startDate}</td>
                <td>{lv.endDate}</td>
                <td>{lv.reason}</td>
                <td><span className="badge">{lv.status}</span></td>
                <td>{lv.reviewNote ?? '—'}</td>
                <td>
                  {lv.status === 'PENDING' && (
                    <button type="button" className="btn btnDanger btnSm" onClick={() => withdrawMut.mutate(lv.leaveRequestId)}>
                      Rút đơn
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
