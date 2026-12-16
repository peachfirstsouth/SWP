import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getConsoleBoard, patchBranchOps } from '../../api/reception.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import styles from './ReceptionPage.module.css';

export function HandoverPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const canWrite = user?.role === 'STAFF' || user?.role === 'BRANCH_MANAGER';

  const [handoverInput, setHandoverInput] = useState('');
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const boardQ = useQuery({
    queryKey: ['console-board', 'handover'],
    queryFn: () => getConsoleBoard(),
  });

  const opsMut = useMutation({
    mutationFn: patchBranchOps,
    onSuccess: (_, vars) => {
      setErr(null);
      if (vars.action === 'SAVE_HANDOVER') {
        setHandoverInput('');
        setMsg('Đã lưu ghi chú ca hôm nay.');
      } else {
        setMsg('Đã xác nhận đọc ghi chú ca.');
      }
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const board = boardQ.data?.reception;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>SHIFT NOTE · REC-07</p>
          <h1>Ghi chú ca — {board?.branchName ?? '...'}</h1>
        </div>
      </header>

      <section className={styles.handoverBar}>
        <h3>Ghi chú ca hôm nay</h3>
        {boardQ.isLoading ? (
          <p className={styles.meta}>Đang tải...</p>
        ) : board?.handoverNote ? (
          <div className={styles.handoverNoteBox}>
            <p className={styles.handoverText}>{board.handoverNote.note}</p>
            <p className={styles.meta}>
              Ghi bởi: <strong>{board.handoverNote.handoverByName ?? '—'}</strong> ·{' '}
              {board.handoverNote.isAcknowledged
                ? `Đã xác nhận bởi ${board.handoverNote.handoverAckByName}`
                : 'Chờ ca sau xác nhận'}
            </p>
          </div>
        ) : (
          <p className={styles.meta}>Hôm nay chưa có ghi chú ca.</p>
        )}

        {err && <p className={styles.errorText}>{err}</p>}
        {msg && <p className={styles.okText}>{msg}</p>}

        {canWrite && (
          <>
            <textarea
              className={styles.textarea}
              maxLength={500}
              placeholder="Nhập ghi chú ca (tình trạng khách chờ, vật tư, lưu ý đặc biệt)..."
              value={handoverInput}
              onChange={(e) => setHandoverInput(e.target.value)}
            />
            <div className={styles.actionRow}>
              <button
                type="button"
                className="btn btnCta btnSm"
                disabled={!handoverInput.trim() || opsMut.isPending}
                onClick={() => opsMut.mutate({ action: 'SAVE_HANDOVER', handoverNote: handoverInput })}
              >
                Lưu ghi chú ca
              </button>
              {board?.handoverNote && !board.handoverNote.isAcknowledged && board.handoverNote.handoverByUserId !== user?.userId && (
                <button
                  type="button"
                  className="btn btnSm"
                  disabled={opsMut.isPending}
                  onClick={() => opsMut.mutate({ action: 'ACK_HANDOVER' })}
                >
                  Xác nhận đã đọc
                </button>
              )}
            </div>
          </>
        )}
      </section>
    </div>
  );
}
