import { FormEvent, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { loginWithPassword, registerAccount, resetPassword, sendOtp } from '../../api/auth.api';
import { getErrorMessage, tokenStorage } from '../../api/client';
import { TURNSTILE_ENABLED, TurnstileWidget } from '../../components/TurnstileWidget';
import { AUTH_ME_KEY, getHomePathForRole } from '../../hooks/useAuth';
import styles from './AuthPages.module.css';

export function LoginPage() {
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const navigate = useNavigate();
  const qc = useQueryClient();

  const mut = useMutation({
    mutationFn: loginWithPassword,
    onSuccess: (res) => {
      tokenStorage.set(res.accessToken, res.refreshToken);
      qc.setQueryData(AUTH_ME_KEY, res.user);
      navigate(getHomePathForRole(res.user.role));
    },
  });

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    mut.mutate({ identifier, password });
  }

  return (
    <section className={styles.authBox}>
      <h1>Đăng nhập</h1>
      <p className={styles.authSub}>Sử dụng số điện thoại hoặc email đã đăng ký tại Phantom Barber.</p>
      <form className="formStack" onSubmit={onSubmit}>
        {mut.isError && <div className="alert alertBad">{getErrorMessage(mut.error)}</div>}
        <div className="field">
          <label htmlFor="login-id">Số điện thoại / Email</label>
          <input id="login-id" value={identifier} onChange={(e) => setIdentifier(e.target.value)} required />
        </div>
        <div className="field">
          <label htmlFor="login-pw">Mật khẩu</label>
          <input id="login-pw" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </div>
        <button type="submit" className="btn btnCta" disabled={mut.isPending}>
          {mut.isPending ? 'Đang xử lý...' : 'Đăng nhập'}
        </button>
      </form>
      <div className={styles.authLinks}>
        <Link to="/register">Tạo tài khoản mới</Link>
        <Link to="/reset-password">Quên mật khẩu?</Link>
      </div>
    </section>
  );
}

export function RegisterPage() {
  const [fullName, setFullName] = useState('');
  const [mobilePhone, setMobilePhone] = useState('');
  const [password, setPassword] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [devOtpHint, setDevOtpHint] = useState<string | null>(null);
  const [turnstileToken, setTurnstileToken] = useState<string | null>(null);
  const [turnstileResetKey, setTurnstileResetKey] = useState(0);
  const navigate = useNavigate();
  const qc = useQueryClient();

  const otpMut = useMutation({
    mutationFn: () => sendOtp({ mobilePhone, purpose: 'REGISTER', turnstileToken: turnstileToken ?? undefined }),
    onSuccess: (res) => {
      setDevOtpHint(res.devOtp ? `Mã OTP (dev): ${res.devOtp}` : res.message);
      setTurnstileResetKey((k) => k + 1);
    },
    onError: () => setTurnstileResetKey((k) => k + 1),
  });

  const regMut = useMutation({
    mutationFn: registerAccount,
    onSuccess: (res) => {
      tokenStorage.set(res.accessToken, res.refreshToken);
      qc.setQueryData(AUTH_ME_KEY, res.user);
      navigate('/account/profile');
    },
  });

  return (
    <section className={styles.authBox}>
      <h1>Đăng ký tài khoản</h1>
      <p className={styles.authSub}>Nếu SĐT đã từng đặt lịch tại tiệm, lịch sử cắt sẽ được gộp tự động.</p>
      <form
        className="formStack"
        onSubmit={(e) => {
          e.preventDefault();
          regMut.mutate({ fullName, mobilePhone, password, otpCode });
        }}
      >
        {(otpMut.isError || regMut.isError) && (
          <div className="alert alertBad">{getErrorMessage(otpMut.error ?? regMut.error)}</div>
        )}
        {devOtpHint && <div className="alert alertOk">{devOtpHint}</div>}
        <div className="field">
          <label htmlFor="reg-name">Họ và tên</label>
          <input id="reg-name" value={fullName} onChange={(e) => setFullName(e.target.value)} required />
        </div>
        <div className={styles.otpRow}>
          <div className="field">
            <label htmlFor="reg-phone">Số điện thoại</label>
            <input id="reg-phone" value={mobilePhone} onChange={(e) => setMobilePhone(e.target.value)} required />
          </div>
          <button
            type="button"
            className="btn"
            disabled={!mobilePhone || otpMut.isPending || (TURNSTILE_ENABLED && !turnstileToken)}
            onClick={() => otpMut.mutate()}
          >
            Gửi OTP
          </button>
        </div>
        <TurnstileWidget onToken={setTurnstileToken} resetKey={turnstileResetKey} />
        <div className="field">
          <label htmlFor="reg-otp">Mã OTP (6 chữ số)</label>
          <input id="reg-otp" value={otpCode} onChange={(e) => setOtpCode(e.target.value)} required />
        </div>
        <div className="field">
          <label htmlFor="reg-pw">Mật khẩu (tối thiểu 6 ký tự)</label>
          <input id="reg-pw" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </div>
        <button type="submit" className="btn btnCta" disabled={regMut.isPending}>
          {regMut.isPending ? 'Đang đăng ký...' : 'Hoàn tất đăng ký'}
        </button>
      </form>
      <div className={styles.authLinks}>
        <Link to="/login">Đã có tài khoản? Đăng nhập</Link>
      </div>
    </section>
  );
}

export function ResetPasswordPage() {
  const [mobilePhone, setMobilePhone] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [hint, setHint] = useState<string | null>(null);
  const [turnstileToken, setTurnstileToken] = useState<string | null>(null);
  const [turnstileResetKey, setTurnstileResetKey] = useState(0);
  const navigate = useNavigate();

  const otpMut = useMutation({
    mutationFn: () => sendOtp({ mobilePhone, purpose: 'RESET_PASSWORD', turnstileToken: turnstileToken ?? undefined }),
    onSuccess: (res) => {
      setHint(res.devOtp ? `Mã OTP (dev): ${res.devOtp}` : res.message);
      setTurnstileResetKey((k) => k + 1);
    },
    onError: () => setTurnstileResetKey((k) => k + 1),
  });

  const resetMut = useMutation({
    mutationFn: resetPassword,
    onSuccess: () => navigate('/login'),
  });

  return (
    <section className={styles.authBox}>
      <h1>Đặt lại mật khẩu</h1>
      <form
        className="formStack"
        onSubmit={(e) => {
          e.preventDefault();
          resetMut.mutate({ mobilePhone, otpCode, newPassword });
        }}
      >
        {(otpMut.isError || resetMut.isError) && (
          <div className="alert alertBad">{getErrorMessage(otpMut.error ?? resetMut.error)}</div>
        )}
        {hint && <div className="alert alertOk">{hint}</div>}
        <div className={styles.otpRow}>
          <div className="field">
            <label htmlFor="rst-phone">Số điện thoại</label>
            <input id="rst-phone" value={mobilePhone} onChange={(e) => setMobilePhone(e.target.value)} required />
          </div>
          <button
            type="button"
            className="btn"
            disabled={!mobilePhone || otpMut.isPending || (TURNSTILE_ENABLED && !turnstileToken)}
            onClick={() => otpMut.mutate()}
          >
            Gửi OTP
          </button>
        </div>
        <TurnstileWidget onToken={setTurnstileToken} resetKey={turnstileResetKey} />
        <div className="field">
          <label htmlFor="rst-otp">Mã OTP</label>
          <input id="rst-otp" value={otpCode} onChange={(e) => setOtpCode(e.target.value)} required />
        </div>
        <div className="field">
          <label htmlFor="rst-pw">Mật khẩu mới</label>
          <input id="rst-pw" type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
        </div>
        <button type="submit" className="btn btnCta" disabled={resetMut.isPending}>Cập nhật mật khẩu</button>
      </form>
    </section>
  );
}
