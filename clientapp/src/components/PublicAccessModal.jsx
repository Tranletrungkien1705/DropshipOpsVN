import React, { useCallback, useEffect, useRef, useState } from 'react';
import Icon from './Icons';
import ConsentCheckbox from './ConsentCheckbox';
import { api, fmtDate } from '../api/client';

const IDENTITY_STORAGE_KEY = 'dropshipopsvn.consent.identity.v1';

function readStoredIdentity() {
  try {
    const raw = localStorage.getItem(IDENTITY_STORAGE_KEY);
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

export default function PublicAccessModal({ open, onClose, notify, onSaved }) {
  const stored = readStoredIdentity();
  const [tab, setTab] = useState('setup');
  const [form, setForm] = useState({
    shopName: stored?.shopName || 'DropshipOps VN Store',
    ownerFullName: stored?.fullName || '',
    ownerEmail: stored?.email || '',
    ownerPhone: stored?.phone || '',
    role: stored?.role || 'OWNER',
    entityType: 'Công ty TNHH',
    taxRegime2026: 'CORP_SMALL_17',
    activeChannelsCsv: 'TikTok Shop,Shopee,Lazada',
    consentProfileAndLogin: Boolean(stored?.consentTier1),
    consentPreferencesAndAiHistory: Boolean(stored?.consentTier2)
  });
  const [showConsentErr, setShowConsentErr] = useState(false);
  const [saving, setSaving] = useState(false);
  const [consentStatus, setConsentStatus] = useState(null);
  const [loadingStatus, setLoadingStatus] = useState(false);
  const backdropDownRef = useRef(false);

  const loadConsentStatus = useCallback(async (emailVal) => {
    const targetEmail = (emailVal || '').trim();
    if (!targetEmail) {
      setConsentStatus(null);
      return;
    }
    setLoadingStatus(true);
    try {
      const res = await api.consent.me({ email: targetEmail });
      setConsentStatus(res);
    } catch {
      setConsentStatus(null);
    } finally {
      setLoadingStatus(false);
    }
  }, []);

  useEffect(() => {
    if (!open) return;
    setShowConsentErr(false);
    if (form.ownerEmail) {
      loadConsentStatus(form.ownerEmail);
    }
  }, [open, form.ownerEmail, loadConsentStatus]);

  if (!open) return null;

  async function handleSubmit(e) {
    e.preventDefault();
    if (!form.consentProfileAndLogin) {
      setShowConsentErr(true);
      notify?.('Vui lòng tích đồng ý Mức 1 (NĐ 13/2023/NĐ-CP) trước khi đăng ký Workspace.', 'err');
      return;
    }
    setSaving(true);
    try {
      const res = await api.saveWorkspaceOnboarding({
        shopName: form.shopName,
        entityType: form.entityType,
        taxRegime2026: form.taxRegime2026,
        activeChannelsCsv: form.activeChannelsCsv,
        ownerFullName: form.ownerFullName,
        ownerEmail: form.ownerEmail,
        ownerPhone: form.ownerPhone,
        role: form.role,
        consentProfileAndLogin: form.consentProfileAndLogin,
        consentPreferencesAndAiHistory: form.consentPreferencesAndAiHistory
      });
      const identity = {
        shopName: form.shopName,
        fullName: form.ownerFullName,
        email: form.ownerEmail,
        phone: form.ownerPhone,
        role: form.role,
        consentTier1: form.consentProfileAndLogin,
        consentTier2: form.consentPreferencesAndAiHistory
      };
      try {
        localStorage.setItem(IDENTITY_STORAGE_KEY, JSON.stringify(identity));
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
      await loadConsentStatus(form.ownerEmail);
      notify?.('Đã đăng ký Workspace Public & lưu đồng thuận NĐ 13/2023 thành công.', 'ok');
      onSaved?.(res, identity);
      setTab('privacy');
    } catch (err) {
      notify?.(err?.message || 'Không thể khởi tạo Workspace.', 'err');
    } finally {
      setSaving(false);
    }
  }

  async function handleRevoke(tier2Only) {
    const email = (form.ownerEmail || '').trim();
    if (!email) {
      notify?.('Vui lòng nhập Email đã đăng ký để tra cứu / thu hồi đồng thuận.', 'err');
      return;
    }
    try {
      await api.consent.revoke({ email, revokeTier2Only: tier2Only });
      notify?.(tier2Only ? 'Đã tắt đồng thuận Mức 2 (tùy chỉnh & AI).' : 'Đã thu hồi toàn bộ đồng thuận dữ liệu cá nhân.', 'ok');
      setForm((prev) => ({
        ...prev,
        consentProfileAndLogin: tier2Only ? prev.consentProfileAndLogin : false,
        consentPreferencesAndAiHistory: false
      }));
      await loadConsentStatus(email);
    } catch (err) {
      notify?.(err?.message || 'Thu hồi đồng thuận thất bại.', 'err');
    }
  }

  return (
    <div
      className="modal-bg"
      role="dialog"
      aria-modal="true"
      aria-label="Đăng ký Workspace Public & Quyền riêng tư NĐ 13/2023"
      onMouseDown={(e) => { backdropDownRef.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (backdropDownRef.current && e.target === e.currentTarget) onClose?.();
        backdropDownRef.current = false;
      }}
    >
      <div className="modal">
        <div className="modal-head">
          <div className="row" style={{ gap: 10 }}>
            <div className="login-badge-icon">
              <Icon name="shieldCheck" size={18} />
            </div>
            <div>
              <h2>Đăng ký Shop Public &amp; Đồng thuận NĐ 13/2023</h2>
              <div className="muted" style={{ fontSize: 12 }}>
                Cô lập tự trị 100% Public · Tuân thủ Nghị định 13/2023/NĐ-CP
              </div>
            </div>
          </div>
          <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng">
            <Icon name="x" size={14} />
          </button>
        </div>

        <div className="modal-body" style={{ display: 'grid', gap: 14 }}>
          <div className="pill-tabs" style={{ marginBottom: 0 }}>
            <button
              type="button"
              className={`pill-tab ${tab === 'setup' ? 'active' : ''}`}
              onClick={() => setTab('setup')}
            >
              <Icon name="users" size={13} />
              <span>Đăng ký &amp; Setup 3 phút</span>
            </button>
            <button
              type="button"
              className={`pill-tab ${tab === 'privacy' ? 'active' : ''}`}
              onClick={() => setTab('privacy')}
            >
              <Icon name="shieldCheck" size={13} />
              <span>Quyền Riêng tư &amp; Thu hồi</span>
            </button>
          </div>

          {tab === 'setup' ? (
            <form onSubmit={handleSubmit} style={{ display: 'grid', gap: 12 }}>
              <div className="form-grid">
                <div>
                  <label htmlFor="pub-shop">Tên Shop / Doanh nghiệp *</label>
                  <input
                    id="pub-shop"
                    required
                    value={form.shopName}
                    onChange={(e) => setForm({ ...form, shopName: e.target.value })}
                  />
                </div>
                <div>
                  <label htmlFor="pub-fullname">Họ và tên người vận hành *</label>
                  <input
                    id="pub-fullname"
                    required
                    placeholder="Nguyễn Văn A"
                    value={form.ownerFullName}
                    onChange={(e) => setForm({ ...form, ownerFullName: e.target.value })}
                  />
                </div>
                <div>
                  <label htmlFor="pub-email">Email liên hệ *</label>
                  <input
                    id="pub-email"
                    type="email"
                    required
                    placeholder="shop@example.vn"
                    value={form.ownerEmail}
                    onChange={(e) => setForm({ ...form, ownerEmail: e.target.value })}
                  />
                </div>
                <div>
                  <label htmlFor="pub-phone">Số điện thoại</label>
                  <input
                    id="pub-phone"
                    placeholder="09xx xxx xxx"
                    value={form.ownerPhone}
                    onChange={(e) => setForm({ ...form, ownerPhone: e.target.value })}
                  />
                </div>
                <div>
                  <label htmlFor="pub-entity">Loại hình pháp nhân</label>
                  <select
                    id="pub-entity"
                    value={form.entityType}
                    onChange={(e) => setForm({ ...form, entityType: e.target.value })}
                  >
                    <option value="Cá nhân">Cá nhân (&lt; 1 tỷ/năm)</option>
                    <option value="HKD">Hộ kinh doanh (HKD)</option>
                    <option value="Công ty TNHH">Công ty TNHH / CP</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="pub-tax">Chế độ thuế 2026</label>
                  <select
                    id="pub-tax"
                    value={form.taxRegime2026}
                    onChange={(e) => setForm({ ...form, taxRegime2026: e.target.value })}
                  >
                    <option value="PERSONAL_UNDER_1B">Cá nhân miễn thuế &lt; 1 tỷ</option>
                    <option value="HKD_REVENUE_1_3B">HKD 1.5% doanh thu</option>
                    <option value="CORP_MICRO_15">DN siêu nhỏ 15%</option>
                    <option value="CORP_SMALL_17">DN nhỏ TNDN 17%</option>
                    <option value="CORP_STD_20">DN chuẩn TNDN 20%</option>
                  </select>
                </div>
              </div>

              <ConsentCheckbox
                consentProfileAndLogin={form.consentProfileAndLogin}
                consentPreferencesAndAiHistory={form.consentPreferencesAndAiHistory}
                showError={showConsentErr}
                onChangeTier1={(checked) => {
                  setForm((prev) => ({ ...prev, consentProfileAndLogin: checked }));
                  if (checked) setShowConsentErr(false);
                }}
                onChangeTier2={(checked) => setForm((prev) => ({ ...prev, consentPreferencesAndAiHistory: checked }))}
              />

              <div className="row" style={{ justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
                <button type="submit" className="btn sm" disabled={saving || !form.consentProfileAndLogin}>
                  <Icon name="checkCircle" size={14} />
                  <span>{saving ? 'Đang lưu...' : 'Đăng ký & Lưu Workspace'}</span>
                </button>
              </div>
            </form>
          ) : (
            <div style={{ display: 'grid', gap: 12 }}>
              <div className="row" style={{ gap: 8 }}>
                <input
                  type="email"
                  placeholder="Nhập email để tra cứu trạng thái đồng thuận..."
                  value={form.ownerEmail}
                  onChange={(e) => setForm({ ...form, ownerEmail: e.target.value })}
                  style={{ flex: '1 1 220px' }}
                />
                <button type="button" className="btn ghost sm" onClick={() => loadConsentStatus(form.ownerEmail)} disabled={loadingStatus}>
                  <Icon name="search" size={14} />
                  <span>{loadingStatus ? 'Đang tải...' : 'Kiểm tra'}</span>
                </button>
              </div>

              <div className="card" style={{ marginBottom: 0, padding: 14, background: 'var(--surface-subtle)' }}>
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                  <strong>Trạng thái Hồ sơ Đồng thuận (NĐ 13/2023)</strong>
                  <span className="badge info mono">v{consentStatus?.policyVersion || '2026.1'}</span>
                </div>
                <div style={{ display: 'grid', gap: 6, fontSize: 13 }}>
                  <div>
                    Mức 1 (Hồ sơ &amp; Vận hành bắt buộc):{' '}
                    <span className={`badge ${consentStatus?.hasAcceptedTier1 ? 'success' : 'secondary'}`}>
                      {consentStatus?.hasAcceptedTier1 ? 'Đã đồng ý' : consentStatus?.isRevoked ? 'Đã thu hồi' : 'Chưa xác nhận'}
                    </span>
                  </div>
                  <div>
                    Mức 2 (Ghi nhớ UI &amp; Trợ lý):{' '}
                    <span className={`badge ${consentStatus?.hasAcceptedTier2 ? 'success' : 'secondary'}`}>
                      {consentStatus?.hasAcceptedTier2 ? 'Đang bật' : 'Đã tắt / Chưa bật'}
                    </span>
                  </div>
                  {consentStatus?.latestRecord && (
                    <div className="muted" style={{ fontSize: 12 }}>
                      Cập nhật gần nhất: <strong>{consentStatus.latestRecord.fullName}</strong> ({consentStatus.latestRecord.email}) ·{' '}
                      {fmtDate(consentStatus.latestRecord.acceptedAtUtc)}
                    </div>
                  )}
                </div>
              </div>

              <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                {form.ownerEmail && (
                  <a
                    href={api.consent.exportUrl({ email: form.ownerEmail })}
                    className="btn ghost sm"
                    download
                  >
                    <Icon name="download" size={14} />
                    <span>Tải bản sao JSON</span>
                  </a>
                )}
                <button type="button" className="btn ghost sm" onClick={() => handleRevoke(true)}>
                  Tắt Mức 2 (Giữ vận hành)
                </button>
                <button type="button" className="btn danger-ghost sm" onClick={() => handleRevoke(false)}>
                  Thu hồi Toàn bộ Đồng thuận
                </button>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
