import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import { getLeaves, patchLeave } from '../../api/hr.api';
import styles from '../rosters/HrPages.module.css';

export function LeaveApprovalPage() {
  const qc = useQueryClient();
  const [statusFilter, setStatusFilter] = useState('PENDING');
  const [notes, setNotes] = useState<Record<number, string>>({});
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const leavesQ = useQuery({
    queryKey: ['hr', 'leaves', 'approval', statusFilter],
    queryFn: () => getLeaves({ status: statusFilter || undefined }),
  });

  const reviewMut = useMutation({
    mutationFn: (p: { id: number; decision: 'APPROVED' | 'REJECTED'; note?: string }) =>
      patchLeave(p.id, { action: 'REVIEW', decision: p.decision, reviewNote: p.note }),
    onSuccess: () => {
      setMsg({ ok: 'Đã xử lý đơn nghỉ phép.' });
      qc.invalidateQueries({ queryKey: ['hr', 'leaves'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  return (
    <section>
      <div className={styles.header}>
        <h1>Duyệt đơn nghỉ phép</h1>
        <div className={styles.actions}>
          {['PENDING', 'APPROVED', 'REJECTED', ''].map((st) => (
            <button
              key={st || 'ALL'}
              type="button"
              className={statusFilter === st ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setStatusFilter(st)}
            >
              {st || 'Tất cả'}
            </button>
          ))}
        </div>
      </div>

      {msg.ok && <div className="alert alertOk">{msg.ok}</div>}
      {msg.err && <div className="alert alertBad">{msg.err}</div>}

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Nhân sự</th>
              <th>Chi nhánh</th>
              <th>Thời gian</th>
              <th>Lý do</th>
              <th>Trạng thái</th>
              <th>Phê duyệt</th>
            </tr>
          </thead>
          <tbody>
            {(leavesQ.data ?? []).map((lv) => (
              <tr key={lv.leaveRequestId}>
                <td>{lv.fullName} <span className="badge">{lv.role}</span></td>
                <td>{lv.branchName}</td>
                <td>{lv.startDate} → {lv.endDate}</td>
                <td>{lv.reason}</td>
                <td><span className="badge">{lv.status}</span></td>
                <td>
                  {lv.status === 'PENDING' ? (
                    <div className={styles.actions}>
                      <button
                        type="button"
                        className="btn btnCta btnSm"
                        onClick={() => reviewMut.mutate({ id: lv.leaveRequestId, decision: 'APPROVED', note: notes[lv.leaveRequestId] })}
                      >
                        Duyệt
                      </button>
                      <input
                        placeholder="Ghi chú / Lý do từ chối..."
                        value={notes[lv.leaveRequestId] ?? ''}
                        onChange={(e) => setNotes((p) => ({ ...p, [lv.leaveRequestId]: e.target.value }))}
                      />
                      <button
                        type="button"
                        className="btn btnDanger btnSm"
                        onClick={() => reviewMut.mutate({ id: lv.leaveRequestId, decision: 'REJECTED', note: notes[lv.leaveRequestId] })}
                      >
                        Từ chối
                      </button>
                    </div>
                  ) : (
                    <span>{lv.reviewNote ?? '—'}</span>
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
