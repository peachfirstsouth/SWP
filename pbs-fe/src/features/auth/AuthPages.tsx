import { FormEvent, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { authApi } from '../../api/auth.api';
import { getApiErrorMessage, tokenStore } from '../../api/client';
import { AUTH_ME_KEY } from '../../hooks/useAuth';
import ui from '../../layouts/Layouts.module.css';
import styles from './AuthPages.module.css';

export function LoginPage() {
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const navigate = useNavigate();
  const qc = useQueryClient();

  const loginMut = useMutation({
    mutationFn: authApi.login,
    onSuccess: async (data) => {
      tokenStore.set(data.accessToken, data.refreshToken);
      await qc.invalidateQueries({ queryKey: AUTH_ME_KEY });
      navigate(data.user.role === 'CUSTOMER' ? '/account/profile' : '/console');
    },
  });

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    loginMut.mutate({ identifier, password });
  };

  return (
    <section className={styles.wrap}>
      <h1 className={styles.heading}>Đăng nhập</h1>
      <p className={styles.sub}>Sử dụng số điện thoại hoặc email đã đăng ký tại Phantom Barber.</p>
      <div className={ui.card}>
        {loginMut.isError && <div className={ui.noticeErr}>{getApiErrorMessage(loginMut.error)}</div>}
        <form onSubmit={onSubmit}>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="login-id">Số điện thoại hoặc Email</label>
            <input id="login-id" className={ui.input} value={identifier} onChange={(e) => setIdentifier(e.target.value)} required />
          </div>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="login-pw">Mật khẩu</label>
            <input id="login-pw" type="password" className={ui.input} value={password} onChange={(e) => setPassword(e.target.value)} required />
          </div>
          <div className={styles.actions}>
            <button type="submit" className={ui.btnPrimary} disabled={loginMut.isPending}>
              {loginMut.isPending ? 'Đang xử lý...' : 'Đăng nhập'}
            </button>
            <Link to="/reset-password" className={ui.btnGhost}>Quên mật khẩu?</Link>
          </div>
        </form>
      </div>
    </section>
  );
}

export function RegisterPage() {
  const [fullName, setFullName] = useState('');
  const [mobilePhone, setMobilePhone] = useState('');
  const [password, setPassword] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const navigate = useNavigate();
  const qc = useQueryClient();

  const otpMut = useMutation({ mutationFn: authApi.sendOtp });
  const regMut = useMutation({
    mutationFn: authApi.register,
    onSuccess: async (data) => {
      tokenStore.set(data.accessToken, data.refreshToken);
      await qc.invalidateQueries({ queryKey: AUTH_ME_KEY });
      navigate('/account/profile');
    },
  });

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    regMut.mutate({ fullName, mobilePhone, password, otpCode });
  };

  return (
    <section className={styles.wrap}>
      <h1 className={styles.heading}>Đăng ký</h1>
      <p className={styles.sub}>Tài khoản mới tự động gộp lịch sử cắt nếu SĐT từng đặt lịch tại tiệm.</p>
      <div className={ui.card}>
        {otpMut.isSuccess && (
          <div className={ui.noticeOk}>
            {otpMut.data.message}
            {otpMut.data.devOtp ? ` (Mã dev: ${otpMut.data.devOtp})` : ''}
          </div>
        )}
        {otpMut.isError && <div className={ui.noticeErr}>{getApiErrorMessage(otpMut.error)}</div>}
        {regMut.isError && <div className={ui.noticeErr}>{getApiErrorMessage(regMut.error)}</div>}
        <form onSubmit={onSubmit}>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="reg-name">Họ và tên</label>
            <input id="reg-name" className={ui.input} value={fullName} onChange={(e) => setFullName(e.target.value)} required />
          </div>
          <div className={styles.row}>
            <div className={ui.field}>
              <label className={ui.label} htmlFor="reg-phone">Số điện thoại</label>
              <input id="reg-phone" className={ui.input} value={mobilePhone} onChange={(e) => setMobilePhone(e.target.value)} required />
            </div>
            <div className={ui.field}>
              <button
                type="button"
                className={ui.btnSecondary}
                disabled={otpMut.isPending || mobilePhone.length < 9}
                onClick={() => otpMut.mutate({ mobilePhone, purpose: 'REGISTER' })}
              >
                Gửi OTP
              </button>
            </div>
          </div>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="reg-otp">Mã OTP (6 số)</label>
            <input id="reg-otp" className={`${ui.input} num`} maxLength={6} value={otpCode} onChange={(e) => setOtpCode(e.target.value)} required />
          </div>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="reg-pw">Mật khẩu (tối thiểu 6 ký tự)</label>
            <input id="reg-pw" type="password" className={ui.input} minLength={6} value={password} onChange={(e) => setPassword(e.target.value)} required />
          </div>
          <div className={styles.actions}>
            <button type="submit" className={ui.btnPrimary} disabled={regMut.isPending}>
              {regMut.isPending ? 'Đang tạo...' : 'Tạo tài khoản'}
            </button>
            <Link to="/login" className={ui.btnGhost}>Đã có tài khoản?</Link>
          </div>
        </form>
      </div>
    </section>
  );
}

export function ResetPasswordPage() {
  const [mobilePhone, setMobilePhone] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [newPassword, setNewPassword] = useState('');

  const otpMut = useMutation({ mutationFn: authApi.sendOtp });
  const resetMut = useMutation({ mutationFn: authApi.resetPassword });

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    resetMut.mutate({ mobilePhone, otpCode, newPassword });
  };

  return (
    <section className={styles.wrap}>
      <h1 className={styles.heading}>Đặt lại mật khẩu</h1>
      <p className={styles.sub}>Xác thực OTP qua số điện thoại để đặt mật khẩu mới.</p>
      <div className={ui.card}>
        {otpMut.isSuccess && (
          <div className={ui.noticeOk}>
            {otpMut.data.message}
            {otpMut.data.devOtp ? ` (Mã dev: ${otpMut.data.devOtp})` : ''}
          </div>
        )}
        {otpMut.isError && <div className={ui.noticeErr}>{getApiErrorMessage(otpMut.error)}</div>}
        {resetMut.isError && <div className={ui.noticeErr}>{getApiErrorMessage(resetMut.error)}</div>}
        {resetMut.isSuccess && <div className={ui.noticeOk}>Đặt lại mật khẩu thành công. Bạn có thể đăng nhập lại.</div>}
        <form onSubmit={onSubmit}>
          <div className={styles.row}>
            <div className={ui.field}>
              <label className={ui.label} htmlFor="rst-phone">Số điện thoại</label>
              <input id="rst-phone" className={ui.input} value={mobilePhone} onChange={(e) => setMobilePhone(e.target.value)} required />
            </div>
            <div className={ui.field}>
              <button
                type="button"
                className={ui.btnSecondary}
                disabled={otpMut.isPending || mobilePhone.length < 9}
                onClick={() => otpMut.mutate({ mobilePhone, purpose: 'RESET_PASSWORD' })}
              >
                Gửi OTP
              </button>
            </div>
          </div>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="rst-otp">Mã OTP (6 số)</label>
            <input id="rst-otp" className={`${ui.input} num`} maxLength={6} value={otpCode} onChange={(e) => setOtpCode(e.target.value)} required />
          </div>
          <div className={ui.field}>
            <label className={ui.label} htmlFor="rst-pw">Mật khẩu mới</label>
            <input id="rst-pw" type="password" className={ui.input} minLength={6} value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
          </div>
          <div className={styles.actions}>
            <button type="submit" className={ui.btnPrimary} disabled={resetMut.isPending}>
              Cập nhật mật khẩu
            </button>
            <Link to="/login" className={ui.btnGhost}>Quay lại đăng nhập</Link>
          </div>
        </form>
      </div>
    </section>
  );
}
