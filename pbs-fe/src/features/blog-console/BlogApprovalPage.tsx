import { FormEvent, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import { deleteBlogPost, getManageBlogPosts, patchBlogPost } from '../../api/content.api';
import { AdminModal } from '../admin/AdminModal';
import styles from '../rosters/HrPages.module.css';

export function BlogApprovalPage() {
  const qc = useQueryClient();
  const [statusFilter, setStatusFilter] = useState('PENDING');
  const [rejectTarget, setRejectTarget] = useState<{ postId: number; title: string } | null>(null);
  const [rejectReason, setRejectReason] = useState('');
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const postsQ = useQuery({
    queryKey: ['blog', 'manage', 'approval', statusFilter],
    queryFn: () => getManageBlogPosts(statusFilter || undefined),
  });

  const reviewMut = useMutation({
    mutationFn: (p: { postId: number; decision: 'PUBLISHED' | 'REJECTED'; reason?: string }) =>
      patchBlogPost(p.postId, { action: 'REVIEW', decision: p.decision, rejectReason: p.reason }),
    onSuccess: (_, vars) => {
      setMsg({ ok: vars.decision === 'PUBLISHED' ? 'Đã duyệt xuất bản và làm mới cache Blog.' : 'Đã trả lại bài viết kèm lý do.' });
      setRejectTarget(null);
      setRejectReason('');
      qc.invalidateQueries({ queryKey: ['blog', 'manage'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const delMut = useMutation({
    mutationFn: (postId: number) => deleteBlogPost(postId),
    onSuccess: () => {
      setMsg({ ok: 'Đã xóa bài viết.' });
      qc.invalidateQueries({ queryKey: ['blog', 'manage'] });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  const onConfirmReject = (e: FormEvent) => {
    e.preventDefault();
    if (!rejectTarget) return;
    reviewMut.mutate({
      postId: rejectTarget.postId,
      decision: 'REJECTED',
      reason: rejectReason.trim(),
    });
  };

  return (
    <section>
      <div className={styles.header}>
        <h1>Duyệt bài Blog</h1>
        <div className={styles.actions}>
          {['PENDING', 'PUBLISHED', 'REJECTED', 'DRAFT', ''].map((st) => (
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

      {msg.ok && <div className="alert alertOk" style={{ marginBottom: 14 }}>{msg.ok}</div>}
      {msg.err && <div className="alert alertBad" style={{ marginBottom: 14 }}>{msg.err}</div>}

      <div className={styles.card}>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr>
                <th>Bài viết</th>
                <th>Tác giả</th>
                <th>Trạng thái</th>
                <th>Hành động</th>
              </tr>
            </thead>
            <tbody>
              {(postsQ.data ?? []).length === 0 ? (
                <tr><td colSpan={4}>Không có bài viết nào ở trạng thái này.</td></tr>
              ) : (
                (postsQ.data ?? []).map((p) => (
                  <tr key={p.postId}>
                    <td>
                      <strong>{p.title}</strong>
                      <div className={styles.muted}>{p.summary ?? p.content.slice(0, 120)}</div>
                    </td>
                    <td>{p.authorName}</td>
                    <td><span className="badge">{p.status}</span></td>
                    <td>
                      <div className={styles.actions}>
                        {p.status === 'PENDING' && (
                          <>
                            <button
                              type="button"
                              className="btn btnCta btnSm"
                              disabled={reviewMut.isPending}
                              onClick={() => reviewMut.mutate({ postId: p.postId, decision: 'PUBLISHED' })}
                            >
                              Xuất bản
                            </button>
                            <button
                              type="button"
                              className="btn btnSm"
                              disabled={reviewMut.isPending}
                              onClick={() => {
                                setRejectReason('');
                                setRejectTarget({ postId: p.postId, title: p.title });
                              }}
                            >
                              Từ chối
                            </button>
                          </>
                        )}
                        <button
                          type="button"
                          className="btn btnDanger btnSm"
                          disabled={delMut.isPending}
                          onClick={() => delMut.mutate(p.postId)}
                        >
                          Xóa
                        </button>
                      </div>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      <AdminModal
        open={Boolean(rejectTarget)}
        title="Từ chối bài viết"
        onClose={() => {
          setRejectTarget(null);
          setRejectReason('');
        }}
      >
        <form className="formStack" onSubmit={onConfirmReject}>
          {rejectTarget && (
            <p style={{ margin: 0, color: 'var(--ink2)' }}>
              Bài viết: <strong style={{ color: 'var(--ink)' }}>{rejectTarget.title}</strong>
            </p>
          )}
          <div className="field">
            <label htmlFor="blog-reject-reason">Lý do từ chối *</label>
            <textarea
              id="blog-reject-reason"
              required
              maxLength={300}
              placeholder="Nhập lý do để tác giả chỉnh sửa lại..."
              value={rejectReason}
              onChange={(e) => setRejectReason(e.target.value)}
            />
          </div>
          <div className={styles.actions} style={{ justifyContent: 'flex-end' }}>
            <button
              type="button"
              className="btn btnSm"
              onClick={() => {
                setRejectTarget(null);
                setRejectReason('');
              }}
            >
              Hủy
            </button>
            <button
              type="submit"
              className="btn btnDanger btnSm"
              disabled={reviewMut.isPending || !rejectReason.trim()}
            >
              {reviewMut.isPending ? 'Đang gửi...' : 'Xác nhận từ chối'}
            </button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
