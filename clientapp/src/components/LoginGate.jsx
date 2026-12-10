import React, { useState } from 'react';
import ConsentCheckbox, { CONSENT_POLICY_VERSION } from './ConsentCheckbox';
import { api } from '../api/client';

/** Màn hình Đăng nhập / Đăng ký MiniSSO hiển thị khi chưa có phiên (SSO-first). */
export default function LoginGate({ onAuthenticated }) {
  const [mode, setMode] = useState('login');
  const [f, setF] = useState({ fullName: '', email: '', phone: '', password: '', t1: false, t2: false });
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState('');
  const [info, setInfo] = useState('');
  const [showConsentErr, setShowConsentErr] = useState(false);
  const set = (k) => (e) => setF((p) => ({ ...p, [k]: e.target.value }));

  async function submit(e) {
    e.preventDefault();
    setErr(''); setInfo('');
    if (mode === 'register' && !f.t1) { setShowConsentErr(true); return; }
    setBusy(true);
    try {
      if (mode === 'login') {
        await api.auth.login({ email: f.email, password: f.password });
        onAuthenticated();
      } else {
        await api.auth.register({
          fullName: f.fullName, email: f.email, phone: f.phone || null, password: f.password,
          tenant: 'VinaCore', role: 'User',
          consentProfileAndLogin: f.t1, consentPreferencesAndAiHistory: f.t2, policyVersion: CONSENT_POLICY_VERSION
        });
        setInfo('Đăng ký thành công. Vui lòng đăng nhập.');
        setMode('login');
      }
    } catch (ex) {
      setErr(ex.message || 'Có lỗi xảy ra.');
    } finally {
      setBusy(false);
    }
  }

  const reg = mode === 'register';
  return (
    <div style={{ minHeight: '100vh', display: 'grid', placeItems: 'center', background: '#f1f5f9', padding: 16 }}>
      <form onSubmit={submit} style={{ background: '#fff', borderRadius: 12, padding: 24, width: 'min(440px,100%)', display: 'grid', gap: 10, boxShadow: '0 8px 30px rgba(0,0,0,.08)' }}>
        <h2 style={{ margin: 0 }}>DropshipOpsVN · {reg ? 'Đăng ký MiniSSO' : 'Đăng nhập MiniSSO'}</h2>
        {reg && <input required placeholder="Họ và tên" value={f.fullName} onChange={set('fullName')} />}
        <input required type="email" placeholder="Email" autoComplete="username" value={f.email} onChange={set('email')} />
        {reg && <input placeholder="Số điện thoại (tùy chọn)" value={f.phone} onChange={set('phone')} />}
        <input required type="password" minLength={reg ? 6 : undefined} placeholder="Mật khẩu" autoComplete={reg ? 'new-password' : 'current-password'} value={f.password} onChange={set('password')} />
        {reg && (
          <ConsentCheckbox
            consentProfileAndLogin={f.t1}
            consentPreferencesAndAiHistory={f.t2}
            onChangeTier1={(v) => setF((p) => ({ ...p, t1: v }))}
            onChangeTier2={(v) => setF((p) => ({ ...p, t2: v }))}
            showError={showConsentErr}
          />
        )}
        {err && <div role="alert" style={{ color: '#b91c1c', fontSize: 13 }}>{err}</div>}
        {info && <div style={{ color: '#15803d', fontSize: 13 }}>{info}</div>}
        <button type="submit" className="btn" disabled={busy}>{busy ? 'Đang xử lý…' : reg ? 'Đăng ký' : 'Đăng nhập'}</button>
        <button type="button" className="btn gray xs" onClick={() => { setMode(reg ? 'login' : 'register'); setErr(''); setInfo(''); }}>
          {reg ? 'Đã có tài khoản? Đăng nhập' : 'Chưa có tài khoản? Đăng ký'}
        </button>
      </form>
    </div>
  );
}
