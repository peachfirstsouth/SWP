import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import { createBlogPost, deleteBlogPost, getManageBlogPosts, patchBlogPost, uploadImage } from '../../api/content.api';
import type { BlogManageDto } from '../../types/hr';
import styles from '../rosters/HrPages.module.css';

export function BlogWritePage() {
  const qc = useQueryClient();
  const [editingId, setEditingId] = useState<number | null>(null);
  const [title, setTitle] = useState('');
  const [summary, setSummary] = useState('');
  const [content, setContent] = useState('');
  const [thumbnailUrl, setThumbnailUrl] = useState('');
  const [msg, setMsg] = useState<{ ok?: string; err?: string }>({});

  const postsQ = useQuery({ queryKey: ['blog', 'manage', 'mine'], queryFn: () => getManageBlogPosts() });

  const resetForm = () => {
    setEditingId(null);
    setTitle('');
    setSummary('');
    setContent('');
    setThumbnailUrl('');
  };

  const loadForEdit = (p: BlogManageDto) => {
    setEditingId(p.postId);
    setTitle(p.title);
    setSummary(p.summary ?? '');
    setContent(p.content);
    setThumbnailUrl(p.thumbnailUrl ?? '');
    setMsg({});
  };

  const saveMut = useMutation({
    mutationFn: (status: 'DRAFT' | 'PENDING') =>
      editingId
        ? patchBlogPost(editingId, {
            action: 'UPDATE',
            title: title.trim(),
            summary: summary.trim(),
            content: content.trim(),
            thumbnailUrl: thumbnailUrl.trim(),
            status,
          })
        : createBlogPost({
            title: title.trim(),
            summary: summary.trim() || undefined,
            content: content.trim(),
            thumbnailUrl: thumbnailUrl.trim() || undefined,
            status,
          }),
    onSuccess: (_, status) => {
      setMsg({ ok: status === 'PENDING' ? 'Đã gửi bài viết chờ Admin duyệt.' : 'Đã lưu bản nháp.' });
      resetForm();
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

  const uploadMut = useMutation({
    mutationFn: (file: File) => uploadImage(file),
    onSuccess: (url) => {
      setThumbnailUrl(url);
      setMsg({ ok: 'Đã tải ảnh đại diện thành công.' });
    },
    onError: (e) => setMsg({ err: getErrorMessage(e) }),
  });

  return (
    <section>
      <div className={styles.header}>
        <h1>Viết bài Blog</h1>
      </div>

      {msg.ok && <div className="alert alertOk">{msg.ok}</div>}
      {msg.err && <div className="alert alertBad">{msg.err}</div>}

      <div className={styles.card}>
        <h3>{editingId ? `Chỉnh sửa bài #${editingId}` : 'Tạo bài viết mới'}</h3>
        <div className="field">
          <label htmlFor="blg-title">Tiêu đề</label>
          <input id="blg-title" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Tiêu đề bài viết..." />
        </div>
        <div className="field">
          <label htmlFor="blg-sum">Tóm tắt ngắn</label>
          <input id="blg-sum" value={summary} onChange={(e) => setSummary(e.target.value)} placeholder="Mô tả hiển thị trên danh sách..." />
        </div>
        <div className={styles.grid2}>
          <div className="field">
            <label htmlFor="blg-thumb">Ảnh đại diện</label>
            <input id="blg-thumb" value={thumbnailUrl} onChange={(e) => setThumbnailUrl(e.target.value)} placeholder="/images/..." />
          </div>
          <div className="field">
            <label htmlFor="blg-upload">Hoặc tải ảnh lên</label>
            <input
              id="blg-upload"
              type="file"
              accept="image/*"
              onChange={(e) => {
                const f = e.target.files?.[0];
                if (f) uploadMut.mutate(f);
              }}
            />
          </div>
        </div>
        <div className="field">
          <label htmlFor="blg-content">Nội dung</label>
          <textarea id="blg-content" rows={6} value={content} onChange={(e) => setContent(e.target.value)} placeholder="Nội dung bài viết..." />
        </div>
        <div className={styles.actions}>
          <button type="button" className="btn btnSm" disabled={!title.trim() || !content.trim() || saveMut.isPending} onClick={() => saveMut.mutate('DRAFT')}>
            Lưu nháp
          </button>
          <button type="button" className="btn btnCta btnSm" disabled={!title.trim() || !content.trim() || saveMut.isPending} onClick={() => saveMut.mutate('PENDING')}>
            Gửi duyệt xuất bản
          </button>
          {editingId && (
            <button type="button" className="btn btnSm" onClick={resetForm}>
              Hủy sửa
            </button>
          )}
        </div>
      </div>

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Tiêu đề</th>
              <th>Trạng thái</th>
              <th>Ghi chú duyệt</th>
              <th>Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {(postsQ.data ?? []).map((p) => (
              <tr key={p.postId}>
                <td>
                  <strong>{p.title}</strong>
                  <div className={styles.muted}>/{p.slug}</div>
                </td>
                <td><span className="badge">{p.status}</span></td>
                <td>{p.rejectReason ?? '—'}</td>
                <td className={styles.actions}>
                  {p.status !== 'PUBLISHED' && (
                    <>
                      <button type="button" className="btn btnSm" onClick={() => loadForEdit(p)}>Sửa</button>
                      <button type="button" className="btn btnDanger btnSm" onClick={() => delMut.mutate(p.postId)}>Xóa</button>
                    </>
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
