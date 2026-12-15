import { FormEvent, useEffect, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { updateMe } from '../../api/auth.api';
import { uploadImage } from '../../api/content.api';
import { getErrorMessage } from '../../api/client';
import { AUTH_ME_KEY, useAuth } from '../../hooks/useAuth';
import styles from './ProfilePage.module.css';

export function ProfilePage() {
  const { user } = useAuth();
  const qc = useQueryClient();

  const [fullName, setFullName] = useState('');
  const [avatarUrl, setAvatarUrl] = useState('');
  const [allergyTags, setAllergyTags] = useState('');
  const [allergyNote, setAllergyNote] = useState('');
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');

  useEffect(() => {
    if (user) {
      setFullName(user.fullName);
      setAvatarUrl(user.avatarUrl ?? '');
      setAllergyTags(user.allergyTags ?? '');
      setAllergyNote(user.allergyNote ?? '');
    }
  }, [user]);

  const mut = useMutation({
    mutationFn: updateMe,
    onSuccess: (updated) => {
      qc.setQueryData(AUTH_ME_KEY, updated);
      setCurrentPassword('');
      setNewPassword('');
    },
  });

  const uploadMut = useMutation({
    mutationFn: uploadImage,
    onSuccess: (url) => setAvatarUrl(url),
  });

  if (!user) return null;

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    mut.mutate({
      fullName,
      avatarUrl,
      ...(user?.role === 'CUSTOMER' ? { allergyTags, allergyNote } : {}),
      ...(newPassword ? { currentPassword, newPassword } : {}),
    });
  }

  return (
    <section className={styles.panel}>
      <h1>Hồ sơ cá nhân</h1>
      <div className={styles.metaRow}>
        <span className="badge">{user.role}</span>
        <span className="tabular">{user.mobilePhone}</span>
        {user.role === 'CUSTOMER' && (
          <>
            <span className="badge badgeOk">{user.isRegularCustomer ? 'Khách uy tín' : 'Khách mới'}</span>
            <span className="badge">Vi phạm 90 ngày: <strong className="tabular">{user.violationCount90d ?? 0}</strong></span>
          </>
        )}
      </div>

      <form className="formStack" onSubmit={onSubmit}>
        {(mut.isError || uploadMut.isError) && (
          <div className="alert alertBad">{getErrorMessage(mut.error ?? uploadMut.error)}</div>
        )}
        {mut.isSuccess && <div className="alert alertOk">Đã lưu thay đổi hồ sơ.</div>}

        <div className="field">
          <label htmlFor="pf-name">Họ và tên</label>
          <input id="pf-name" value={fullName} onChange={(e) => setFullName(e.target.value)} required />
        </div>
        <div className="field">
          <label htmlFor="pf-avatar-file">Ảnh đại diện (tải từ máy)</label>
          <div className={styles.uploadRow}>
            {avatarUrl && (
              <img src={avatarUrl} alt={fullName || 'Ảnh đại diện'} className={styles.avatarPreview} />
            )}
            <div className={styles.uploadControls}>
              <input
                id="pf-avatar-file"
                type="file"
                accept="image/jpeg,image/png,image/webp"
                disabled={uploadMut.isPending}
                onChange={(e) => {
                  const f = e.target.files?.[0];
                  if (f) uploadMut.mutate(f);
                  e.target.value = '';
                }}
              />
              {uploadMut.isPending && <span className={styles.uploadHint}>Đang tải ảnh lên...</span>}
              {avatarUrl && (
                <button type="button" className="btn btnDanger btnSm" onClick={() => setAvatarUrl('')}>
                  Xóa ảnh
                </button>
              )}
            </div>
          </div>
        </div>

        {user.role === 'CUSTOMER' && (
          <>
            <div className="field">
              <label htmlFor="pf-allergy-tags">Thẻ dị ứng hóa chất (tối đa 200 ký tự, phân tách bằng dấu phẩy)</label>
              <input
                id="pf-allergy-tags"
                maxLength={200}
                placeholder="VD: PPD, Thuốc tẩy, Amoniac"
                value={allergyTags}
                onChange={(e) => setAllergyTags(e.target.value)}
              />
            </div>
            <div className="field">
              <label htmlFor="pf-allergy-note">Ghi chú dị ứng cho thợ (tối đa 300 ký tự)</label>
              <textarea
                id="pf-allergy-note"
                maxLength={300}
                value={allergyNote}
                onChange={(e) => setAllergyNote(e.target.value)}
              />
            </div>
          </>
        )}

        <div className="field">
          <label htmlFor="pf-curpw">Mật khẩu hiện tại (nếu muốn đổi mật khẩu)</label>
          <input id="pf-curpw" type="password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
        </div>
        <div className="field">
          <label htmlFor="pf-newpw">Mật khẩu mới</label>
          <input id="pf-newpw" type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
        </div>

        <button type="submit" className="btn btnCta" disabled={mut.isPending}>
          {mut.isPending ? 'Đang lưu...' : 'Lưu hồ sơ'}
        </button>
      </form>
    </section>
  );
}
