import React, { useEffect, useRef, useState } from 'react';
import { useVinaI18n } from '../i18n/VinaI18nProvider.jsx';

const LayoutGridIcon = () => (
  <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <rect width="7" height="7" x="3" y="3" rx="1" />
    <rect width="7" height="7" x="14" y="3" rx="1" />
    <rect width="7" height="7" x="14" y="14" rx="1" />
    <rect width="7" height="7" x="3" y="14" rx="1" />
  </svg>
);

const BellIcon = () => (
  <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
    <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
  </svg>
);

const ArrowUpRightIcon = () => (
  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="M7 7h10v10" />
    <path d="M7 17 17 7" />
  </svg>
);

const SearchIcon = () => (
  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <circle cx="11" cy="11" r="8" />
    <path d="m21 21-4.3-4.3" />
  </svg>
);

const MINIGATE_ORIGIN = 'https://minigate-iskv.onrender.com';

function resolveSsoOrigin(explicitOrigin = '') {
  if (explicitOrigin) return String(explicitOrigin).replace(/\/+$/, '');
  if (typeof window === 'undefined') return '';
  if (window.__VINACORE_CONFIG__?.ssoBaseUrl) return String(window.__VINACORE_CONFIG__.ssoBaseUrl).replace(/\/+$/, '');
  const h = window.location.hostname;
  const isLocalSso = (h === '127.0.0.1' || h === 'localhost') && window.location.port === '5099';
  if (h.includes('minisso') || isLocalSso) return '';
  return (typeof import.meta !== 'undefined' && import.meta.env?.VITE_SSO_ORIGIN) || '';
}

function isAdminRoleList(roles) {
  if (!Array.isArray(roles)) return false;
  return roles.some((r) => /^(admin|superadmin|super_admin|system_admin|root|owner)$/i.test(String(r || '').trim()));
}

function ensureTopbarHubStyles() {
  if (typeof document === 'undefined' || document.getElementById('vc-topbar-hub-css')) return;
  const style = document.createElement('style');
  style.id = 'vc-topbar-hub-css';
  style.textContent = `
.vc-tb-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  height: 36px;
  padding: 0 11px;
  border-radius: 9px;
  border: 1px solid #cbd5e1;
  background: #ffffff;
  color: #0f172a;
  font-size: 12.5px;
  font-weight: 600;
  cursor: pointer;
  transition: background .15s ease, border-color .15s ease, color .15s ease, box-shadow .15s ease;
  position: relative;
  white-space: nowrap;
}
.vc-tb-btn:hover,
.vc-tb-btn.is-open {
  background: #f0fdf4;
  border-color: #00703c;
  color: #00703c;
}
.vc-tb-icon {
  width: 36px;
  padding: 0;
}
.vc-tb-badge {
  position: absolute;
  top: -4px;
  right: -4px;
  min-width: 17px;
  height: 17px;
  padding: 0 4px;
  border-radius: 999px;
  background: #dc2626;
  color: #ffffff;
  font-size: 10px;
  font-weight: 700;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border: 2px solid #ffffff;
}
.vc-pop {
  position: absolute;
  top: calc(100% + 8px);
  width: min(440px, 92vw);
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 14px;
  box-shadow: 0 20px 48px rgba(15, 23, 42, 0.18), 0 4px 12px rgba(15, 23, 42, 0.08);
  z-index: 1250;
  overflow: hidden;
  color: #0f172a;
}
.vc-pop-left { left: 0; }
.vc-pop-right { right: 0; width: min(380px, 92vw); }
.vc-pop-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 12px 14px;
  background: #f8fafc;
  border-bottom: 1px solid #e2e8f0;
  font-size: 13px;
}
.vc-pop-link {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  font-size: 12px;
  font-weight: 600;
  color: #00703c;
  text-decoration: none;
  background: transparent;
  border: none;
  cursor: pointer;
  padding: 0;
}
.vc-pop-link:hover { text-decoration: underline; }
.vc-pop-search {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  border-bottom: 1px solid #e2e8f0;
  background: #ffffff;
  color: #64748b;
}
.vc-pop-search input {
  flex: 1;
  border: none;
  outline: none;
  font-size: 13px;
  color: #0f172a;
  background: transparent;
}
.vc-pop-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
  padding: 12px;
  max-height: 360px;
  overflow-y: auto;
  background: #f8fafc;
}
.vc-pop-app {
  display: flex;
  flex-direction: column;
  gap: 3px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid #e2e8f0;
  background: #ffffff;
  text-decoration: none;
  color: #0f172a;
  transition: border-color .15s ease, box-shadow .15s ease, transform .12s ease;
}
.vc-pop-app:hover {
  border-color: #00703c;
  box-shadow: 0 4px 12px rgba(0, 112, 60, 0.12);
  transform: translateY(-1px);
}
.vc-pop-app-name {
  font-size: 13px;
  font-weight: 700;
  color: #0f172a;
  line-height: 1.3;
}
.vc-pop-app-cat {
  font-size: 11px;
  color: #64748b;
  line-height: 1.25;
}
.vc-pop-tabs {
  display: flex;
  gap: 4px;
  padding: 8px 12px;
  background: #f8fafc;
  border-bottom: 1px solid #e2e8f0;
}
.vc-pop-tab {
  flex: 1;
  border: 1px solid transparent;
  background: transparent;
  border-radius: 8px;
  padding: 6px 10px;
  font-size: 12px;
  font-weight: 600;
  color: #475569;
  cursor: pointer;
}
.vc-pop-tab.is-active {
  background: #ffffff;
  border-color: #cbd5e1;
  color: #00703c;
}
.vc-pop-list {
  display: flex;
  flex-direction: column;
  max-height: 320px;
  overflow-y: auto;
}
.vc-pop-notif {
  display: block;
  padding: 10px 14px;
  border-bottom: 1px solid #f1f5f9;
  text-decoration: none;
  color: #0f172a;
}
.vc-pop-notif:hover { background: #f8fafc; }
.vc-pop-notif.unread { background: #f0fdf4; }
.vc-pop-notif-title { font-size: 12.5px; font-weight: 600; color: #0f172a; }
.vc-pop-notif-desc { font-size: 11.5px; color: #64748b; margin-top: 2px; }
.vc-pop-empty {
  grid-column: 1 / -1;
  padding: 20px 12px;
  text-align: center;
  font-size: 12.5px;
  color: #64748b;
}
`;
  document.head.appendChild(style);
}

/**
 * Nút chuyển ứng dụng dạng lưới (⊞ Ứng dụng) đặt trên Topbar.
 * ẨN HOÀN TOÀN với người dùng Public / chưa đăng nhập hoặc chỉ được phép truy cập <= 1 ứng dụng (MiniGate fail-closed).
 */
export function VinaAppSwitcherButton() {
  const { t } = useVinaI18n();
  const [open, setOpen] = useState(false);
  const [visible, setVisible] = useState(false);
  const [apps, setApps] = useState([]);
  const [ssoOrigin, setSsoOrigin] = useState('');
  const [q, setQ] = useState('');
  const wrapRef = useRef(null);

  useEffect(() => {
    ensureTopbarHubStyles();
  }, []);

  useEffect(() => {
    ensureTopbarHubStyles();
    const onDown = (e) => {
      if (wrapRef.current && !wrapRef.current.contains(e.target)) setOpen(false);
    };
    document.addEventListener('mousedown', onDown);
    return () => document.removeEventListener('mousedown', onDown);
  }, []);

  useEffect(() => {
    let alive = true;
    (async () => {
      try {
        const sessRes = await fetch('/api/auth/session', { credentials: 'include' });
        if (!alive || !sessRes.ok) return;
        const session = await sessRes.json().catch(() => null);
        if (!alive || !session || session.authenticated !== true) {
          setVisible(false);
          setApps([]);
          return;
        }

        const email = String(session.email || '').trim();
        const roles = Array.isArray(session.roles)
          ? session.roles
          : (session.role ? [session.role] : []);
        const resolvedSso = resolveSsoOrigin(session.ssoOrigin || '');
        if (alive && resolvedSso) setSsoOrigin(resolvedSso);

        const qs = new URLSearchParams({
          email,
          roles: roles.join(','),
          currentApp: 'dropshipopsvn'
        });

        try {
          const gateRes = await fetch(`${MINIGATE_ORIGIN}/api/v1/app-access/allowed-apps?${qs.toString()}`, {
            credentials: 'omit'
          });
          if (!alive) return;
          if (gateRes.ok) {
            const gateData = await gateRes.json().catch(() => null);
            const rawList = Array.isArray(gateData)
              ? gateData
              : (Array.isArray(gateData?.apps) ? gateData.apps : (Array.isArray(gateData?.allowedApps) ? gateData.allowedApps : []));
            const allowFlag = gateData && typeof gateData.allowSwitcher === 'boolean'
              ? gateData.allowSwitcher
              : rawList.length > 1;
            if (allowFlag && rawList.length > 1) {
              setApps(rawList);
              setVisible(true);
            } else {
              setApps([]);
              setVisible(false);
            }
            return;
          }
        } catch {
          // MiniGate unreachable -> fail-closed cho user thường; chỉ fallback khi là Admin/SuperAdmin
        }

        if (!isAdminRoleList(roles) || !resolvedSso) {
          if (alive) {
            setApps([]);
            setVisible(false);
          }
          return;
        }

        try {
          const fallbackRes = await fetch(`${resolvedSso}/api/v1/portal/apps`, { credentials: 'omit' });
          if (!alive || !fallbackRes.ok) return;
          const list = await fallbackRes.json().catch(() => []);
          if (alive && Array.isArray(list) && list.length > 1) {
            setApps(list);
            setVisible(true);
          }
        } catch {
          if (alive) {
            setApps([]);
            setVisible(false);
          }
        }
      } catch {
        if (alive) {
          setApps([]);
          setVisible(false);
        }
      }
    })();
    return () => { alive = false; };
  }, []);

  if (!visible || apps.length <= 1) return null;

  const filtered = q.trim()
    ? apps.filter((a) => `${a.name || ''} ${a.catLabel || a.category || ''} ${a.slug || ''}`.toLowerCase().includes(q.trim().toLowerCase()))
    : apps;

  return (
    <div ref={wrapRef} style={{ position: 'relative', display: 'inline-flex' }}>
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        title={t('portal.title', 'Cổng Ứng dụng VinaCore')}
        className={`vc-tb-btn vc-tb-apps${open ? ' is-open' : ''}`}
      >
        <LayoutGridIcon />
        <span className="vc-tb-btn-label">{t('common.apps', 'Ứng dụng')}</span>
      </button>

      {open && (
        <div
          role="dialog"
          aria-label={t('topbar.switch_app', 'Chuyển ứng dụng')}
          className="vc-pop vc-pop-left"
        >
          <div className="vc-pop-head">
            <strong>{t('topbar.ecosystem', 'Hệ sinh thái VinaCore')} ({apps.length})</strong>
            {ssoOrigin && (
              <a className="vc-pop-link" href={`${ssoOrigin}/portal`} onClick={() => setOpen(false)}>
                {t('topbar.view_all', 'Xem tất cả')} <ArrowUpRightIcon />
              </a>
            )}
          </div>
          <div className="vc-pop-search">
            <SearchIcon />
            <input
              type="text"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              placeholder={t('topbar.search_apps', 'Tìm nhanh ứng dụng...')}
              aria-label={t('topbar.search_apps', 'Tìm nhanh ứng dụng...')}
            />
          </div>
          <div className="vc-pop-grid">
            {filtered.map((a) => (
              <a
                key={a.id || a.slug || a.code}
                href={a.url && /^https?:\/\//i.test(a.url) ? a.url : '#'}
                target="_blank"
                rel="noopener noreferrer"
                onClick={() => setOpen(false)}
                className="vc-pop-app"
              >
                <span className="vc-pop-app-name">{a.name || a.title}</span>
                <span className="vc-pop-app-cat">{a.catLabel || a.category || 'Ứng dụng'}</span>
              </a>
            ))}
            {filtered.length === 0 && (
              <div className="vc-pop-empty">
                {t('portal.no_match', 'Không tìm thấy ứng dụng phù hợp.')}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * Mở hộp thoại Xem trước & In PDF chuẩn A4 toàn cục (qua VinaRowDetailHost).
 * Chấp nhận Blob hoặc URL (blob:/http:/relative). Tự động fallback tải trực tiếp nếu host chưa mount.
 */
export function openVinaPdfPreview(blobOrUrl, title = 'Xem trước tài liệu PDF', fileName = 'document.pdf', extra = {}) {
  if (typeof window === 'undefined' || !blobOrUrl) return false;
  const isBlob = typeof Blob !== 'undefined' && blobOrUrl instanceof Blob;
  const url = isBlob ? URL.createObjectURL(blobOrUrl) : String(blobOrUrl);
  const safeName = fileName || 'document.pdf';
  const safeTitle = title || safeName;
  const revokeOnClose = extra.revokeOnClose ?? isBlob;

  if (typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
    window.__VINACORE_OPEN_PDF_PREVIEW__({
      url,
      title: safeTitle,
      fileName: safeName,
      onDownload: extra.onDownload,
      revokeOnClose
    });
    return true;
  }

  const a = document.createElement('a');
  a.href = url;
  a.download = safeName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  if (revokeOnClose) {
    window.setTimeout(() => URL.revokeObjectURL(url), 1500);
  }
  return false;
}

/**
 * Chuông thông báo gọn trên Topbar.
 * Mặc định hiển thị thông báo thuộc riêng hệ thống hiện tại (/api/v1/notifications/feed same-origin);
 * cho phép chuyển tab sang "Toàn hệ sinh thái" (MiniSSO) theo nhu cầu.
 */
export function VinaNotifBell() {
  const { t } = useVinaI18n();
  const [open, setOpen] = useState(false);
  const [tab, setTab] = useState('app');
  const [appItems, setAppItems] = useState([]);
  const [ecoItems, setEcoItems] = useState([]);
  const [ecoLoaded, setEcoLoaded] = useState(false);
  const [ecoLoading, setEcoLoading] = useState(false);
  const [readIds, setReadIds] = useState(() => {
    try {
      const raw = window.localStorage.getItem('vc_rail_read_notifs');
      return new Set(raw ? JSON.parse(raw) : []);
    } catch { return new Set(); }
  });
  const wrapRef = useRef(null);
  const hostScope = typeof window !== 'undefined' ? window.location.host : 'local';

  useEffect(() => {
    ensureTopbarHubStyles();
    const onDown = (e) => {
      if (wrapRef.current && !wrapRef.current.contains(e.target)) setOpen(false);
    };
    document.addEventListener('mousedown', onDown);
    return () => document.removeEventListener('mousedown', onDown);
  }, []);

  // Tải thông báo nội bộ của đúng ứng dụng hiện tại (same-origin, không rò rỉ thông báo MiniSSO)
  useEffect(() => {
    let alive = true;
    fetch('/api/v1/notifications/feed', { credentials: 'include' })
      .then((r) => (r.ok ? r.json() : null))
      .then((d) => {
        if (!alive || !d) return;
        const list = Array.isArray(d) ? d : (Array.isArray(d.items) ? d.items : []);
        setAppItems(list);
      })
      .catch(() => {});
    return () => { alive = false; };
  }, []);

  // Chỉ tải thông báo toàn hệ sinh thái (MiniSSO) khi người dùng chủ động chuyển sang tab Toàn hệ sinh thái
  useEffect(() => {
    if (!open || tab !== 'ecosystem' || ecoLoaded) return;
    let alive = true;
    setEcoLoading(true);
    const base = resolveSsoOrigin();
    fetch(`${base}/api/v1/notifications/feed`, { credentials: base ? 'omit' : 'include' })
      .then((r) => (r.ok ? r.json() : null))
      .then((d) => {
        if (!alive) return;
        const list = d ? (Array.isArray(d) ? d : (Array.isArray(d.items) ? d.items : [])) : [];
        setEcoItems(list);
        setEcoLoaded(true);
      })
      .catch(() => {
        if (alive) setEcoLoaded(true);
      })
      .finally(() => {
        if (alive) setEcoLoading(false);
      });
    return () => { alive = false; };
  }, [open, tab, ecoLoaded]);

  const scopeKey = (scope, id) => (scope === 'app' ? `app:${hostScope}:${id}` : `eco:${id}`);
  const activeItems = tab === 'app' ? appItems : ecoItems;
  const appUnread = appItems.filter((n) => !readIds.has(scopeKey('app', n.id)) && !readIds.has(n.id)).length;
  const activeUnread = activeItems.filter((n) => !readIds.has(scopeKey(tab, n.id)) && !readIds.has(n.id)).length;

  const markAllRead = () => {
    const next = new Set(readIds);
    activeItems.forEach((n) => next.add(scopeKey(tab, n.id)));
    setReadIds(next);
    try { window.localStorage.setItem('vc_rail_read_notifs', JSON.stringify(Array.from(next).slice(-150))); } catch {}
  };

  return (
    <div ref={wrapRef} style={{ position: 'relative', display: 'inline-flex' }}>
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-label={t('topbar.notifications', 'Thông báo')}
        aria-expanded={open}
        className={`vc-tb-btn vc-tb-icon${open ? ' is-open' : ''}`}
      >
        <BellIcon />
        {appUnread > 0 && (
          <span className="vc-tb-badge">{appUnread > 9 ? '9+' : appUnread}</span>
        )}
      </button>

      {open && (
        <div
          role="dialog"
          aria-label={t('topbar.notifications_title', 'Thông báo hệ thống')}
          className="vc-pop vc-pop-right"
        >
          <div className="vc-pop-head">
            <strong>{t('topbar.notifications', 'Thông báo')} ({activeItems.length})</strong>
            {activeUnread > 0 && (
              <button type="button" className="vc-pop-link" onClick={markAllRead}>
                {t('topbar.mark_read', 'Đánh dấu đã đọc')}
              </button>
            )}
          </div>
          <div className="vc-pop-tabs" role="tablist" aria-label={t('topbar.notifications_title', 'Thông báo hệ thống')}>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'app'}
              onClick={() => setTab('app')}
              className={`vc-pop-tab${tab === 'app' ? ' is-active' : ''}`}
            >
              {t('topbar.notif_this_app', 'Hệ thống này')}
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'ecosystem'}
              onClick={() => setTab('ecosystem')}
              className={`vc-pop-tab${tab === 'ecosystem' ? ' is-active' : ''}`}
            >
              {t('topbar.notif_ecosystem', 'Toàn hệ sinh thái')}
            </button>
          </div>
          <div className="vc-pop-list">
            {tab === 'ecosystem' && ecoLoading ? (
              <div className="vc-pop-empty">Đang tải thông báo...</div>
            ) : activeItems.length === 0 ? (
              <div className="vc-pop-empty">
                {tab === 'app'
                  ? t('topbar.no_app_notifications', 'Chưa có thông báo mới trong hệ thống này.')
                  : t('topbar.no_notifications', 'Chưa có thông báo mới.')}
              </div>
            ) : activeItems.map((n) => {
              const isRead = readIds.has(scopeKey(tab, n.id)) || readIds.has(n.id);
              return (
                <a
                  key={`${tab}-${n.id}`}
                  href={n.href || '#'}
                  onClick={() => setOpen(false)}
                  className={`vc-pop-notif${isRead ? '' : ' unread'}`}
                >
                  <div className="vc-pop-notif-title">{n.title}</div>
                  {n.desc && <div className="vc-pop-notif-desc">{n.desc}</div>}
                </a>
              );
            })}
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * Mở hộp thoại Phóng to ảnh / QR / Barcode / Con dấu / Sơ đồ SVG toàn cục (qua VinaRowDetailHost).
 */
export function openVinaMediaZoom(opts) {
  if (typeof window === 'undefined' || !opts) return false;
  const payload = typeof opts === 'string' ? { src: opts } : opts;
  if (!payload.src) return false;
  if (typeof window.__VINACORE_OPEN_MEDIA_ZOOM__ === 'function') {
    window.__VINACORE_OPEN_MEDIA_ZOOM__(payload);
    return true;
  }
  return false;
}

function installSilentRefreshFetchOnce() {
  if (typeof window === 'undefined' || typeof window.fetch !== 'function') return;
  if (window.__VINACORE_SILENT_REFRESH_FETCH__) return;
  const nativeFetch = window.fetch.bind(window);
  let inFlightRefresh = null;

  const isSameOriginApi = (input) => {
    try {
      const rawUrl = typeof input === 'string' ? input : (input && typeof input.url === 'string' ? input.url : '');
      if (!rawUrl) return false;
      const u = new URL(rawUrl, window.location.origin);
      if (u.origin !== window.location.origin) return false;
      if (!u.pathname.startsWith('/api/')) return false;
      if (u.pathname.startsWith('/api/auth/')) return false;
      return true;
    } catch {
      return false;
    }
  };

  window.fetch = async (input, init) => {
    const resp = await nativeFetch(input, init);
    if (resp.status !== 401 || !isSameOriginApi(input)) return resp;
    if (init && init._vcRefreshRetried) return resp;
    if (typeof Request !== 'undefined' && input instanceof Request && input.bodyUsed) return resp;

    try {
      if (!inFlightRefresh) {
        inFlightRefresh = nativeFetch('/api/auth/refresh', {
          method: 'POST',
          credentials: 'include'
        })
          .then((r) => (r.ok ? r.json().catch(() => ({ refreshed: true })) : { refreshed: false }))
          .catch(() => ({ refreshed: false }))
          .finally(() => { inFlightRefresh = null; });
      }
      const refreshResult = await inFlightRefresh;
      if (!refreshResult || !refreshResult.refreshed) return resp;

      const retryInit = init ? { ...init, _vcRefreshRetried: true } : { _vcRefreshRetried: true };
      return await nativeFetch(input, retryInit);
    } catch {
      return resp;
    }
  };
  window.__VINACORE_SILENT_REFRESH_FETCH__ = true;
}

function serializeSvgToDataUrl(svgEl) {
  try {
    const clone = svgEl.cloneNode(true);
    if (!clone.getAttribute('xmlns')) clone.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
    const rect = svgEl.getBoundingClientRect();
    if (!clone.getAttribute('viewBox') && rect.width > 0 && rect.height > 0) {
      clone.setAttribute('viewBox', `0 0 ${Math.round(rect.width)} ${Math.round(rect.height)}`);
    }
    if (!clone.getAttribute('width') && rect.width > 0) clone.setAttribute('width', String(Math.round(rect.width)));
    if (!clone.getAttribute('height') && rect.height > 0) clone.setAttribute('height', String(Math.round(rect.height)));
    const markup = new XMLSerializer().serializeToString(clone);
    return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(markup)}`;
  } catch {
    return null;
  }
}

/**
 * Fallback double-click chi tiết dòng bảng toàn cục + Universal PDF Print Preview Modal (A4)
 * + Universal Click-to-Zoom Lightbox (QR / Barcode / Ảnh / Con dấu / Sơ đồ SVG)
 * + Silent Refresh Token 401 Interceptor.
 */
export function VinaRowDetailHost() {
  const { t } = useVinaI18n();
  const [rowDetail, setRowDetail] = useState(null);
  const [pdfPreview, setPdfPreview] = useState(null);
  const [pdfReady, setPdfReady] = useState(false);
  const [mediaZoom, setMediaZoom] = useState(null);
  const [zoomScale, setZoomScale] = useState(1);
  const [zoomRotate, setZoomRotate] = useState(0);
  const iframeRef = useRef(null);
  const activePdfRef = useRef(null);

  useEffect(() => {
    installSilentRefreshFetchOnce();
    if (typeof document !== 'undefined' && !document.getElementById('vc-universal-zoom-css')) {
      const style = document.createElement('style');
      style.id = 'vc-universal-zoom-css';
      style.textContent = [
        '[data-zoomable="1"], [data-zoomable="true"], [data-zoomable],',
        'img[src*="qr" i]:not([data-no-zoom="1"]), img[alt*="qr" i]:not([data-no-zoom="1"]),',
        'img[alt*="barcode" i]:not([data-no-zoom="1"]), img[alt*="mã vạch" i]:not([data-no-zoom="1"]),',
        'img.qr-thumb:not([data-no-zoom="1"]), .qr-svg-box svg:not([data-no-zoom="1"]),',
        'table img:not([data-no-zoom="1"]):not(.vc-no-zoom) { cursor: zoom-in; }'
      ].join('\n');
      document.head.appendChild(style);
    }
  }, []);

  const closeMediaZoom = () => {
    setMediaZoom(null);
    setZoomScale(1);
    setZoomRotate(0);
  };

  useEffect(() => {
    const openZoomHandler = (opts) => {
      if (!opts || !opts.src) return;
      setZoomScale(1);
      setZoomRotate(0);
      setMediaZoom({
        src: String(opts.src),
        title: opts.title || 'Xem phóng to',
        subtitle: opts.subtitle || '',
        kind: opts.kind || 'image', // 'qr' | 'barcode' | 'diagram' | 'seal' | 'image'
        downloadName: opts.downloadName || (opts.kind === 'diagram' ? 'diagram.svg' : 'vinacore-media.png')
      });
    };
    window.__VINACORE_OPEN_MEDIA_ZOOM__ = openZoomHandler;
    return () => {
      if (window.__VINACORE_OPEN_MEDIA_ZOOM__ === openZoomHandler) {
        delete window.__VINACORE_OPEN_MEDIA_ZOOM__;
      }
    };
  }, []);

  useEffect(() => {
    if (!mediaZoom) return undefined;
    const onKeyDown = (e) => {
      if (e.key === 'Escape') closeMediaZoom();
      else if (e.key === '+' || e.key === '=') setZoomScale((s) => Math.min(2.5, Number((s + 0.25).toFixed(2))));
      else if (e.key === '-') setZoomScale((s) => Math.max(0.5, Number((s - 0.25).toFixed(2))));
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [mediaZoom]);

  useEffect(() => {
    const countDialogs = () =>
      document.querySelectorAll('[role="dialog"], .modal, .modal-backdrop, .vc-lightbox, .qr-zoom-backdrop').length;
    const openIfNoCustomModal = (beforeDialogs, payload) => {
      window.setTimeout(() => {
        if (countDialogs() > beforeDialogs) return;
        setZoomScale(1);
        setZoomRotate(0);
        setMediaZoom(payload);
      }, 45);
    };

    const onGlobalClick = (e) => {
      if (e.defaultPrevented || e.button !== 0) return;
      const target = e.target;
      if (!target || typeof target.closest !== 'function') return;
      if (target.closest('[data-no-zoom="1"], [data-custom-zoom="1"], [data-vc-lightbox="1"], .qr-zoom-trigger')) return;

      const beforeDialogs = countDialogs();
      const img = target.closest('img');
      if (img) {
        if (img.classList.contains('vc-no-zoom') || img.closest('.vc-tb-avatar, .vc-brand-logo, .vc-sidebar-logo')) return;
        const src = img.currentSrc || img.getAttribute('src') || '';
        if (!src) return;
        const rect = img.getBoundingClientRect();
        const explicitZoom = img.hasAttribute('data-zoomable') || Boolean(img.closest('[data-zoomable]'));
        const metaText = `${src} ${img.alt || ''} ${img.title || ''} ${img.className || ''}`;
        const isQr = /\b(qr|qrcode|vietqr|totp)\b|\/qr\b|qr[_-]|tem qr|mã qr/i.test(metaText) || Boolean(img.closest('.qr-box, .qr-card, .qr-thumb-wrap, .qr-svg-box'));
        const isBarcode = /\b(barcode|code128|ean13)\b|mã vạch/i.test(metaText);
        const isSeal = /\b(seal|cert|signature|stamp)\b|con dấu|chữ ký|chứng thư/i.test(metaText);
        const insideInteractive = Boolean(img.closest('button, a'));
        if (insideInteractive && !explicitZoom && !isQr && !isBarcode) return;
        const maxDim = Math.max(rect.width, rect.height, img.naturalWidth || 0, img.naturalHeight || 0);
        if (!explicitZoom && !isQr && !isBarcode && maxDim < 40) return;

        const kind = isQr ? 'qr' : (isBarcode ? 'barcode' : (isSeal ? 'seal' : 'image'));
        const title = img.getAttribute('data-zoom-title') || img.title || img.alt || (
          kind === 'qr' ? 'Mã QR (Phóng to sẵn sàng quét)' :
          kind === 'barcode' ? 'Mã vạch (Phóng to sẵn sàng quét)' :
          kind === 'seal' ? 'Con dấu / Chữ ký số' : 'Ảnh phóng to'
        );
        const subtitle = img.getAttribute('data-zoom-subtitle') || '';
        openIfNoCustomModal(beforeDialogs, {
          src,
          title,
          subtitle,
          kind,
          downloadName: `${kind}-${Date.now()}.png`
        });
        return;
      }

      const svg = target.closest('svg');
      if (svg) {
        if (svg.closest('.recharts-wrapper') && !svg.hasAttribute('data-zoomable')) return;
        const explicitZoom = svg.hasAttribute('data-zoomable') || Boolean(svg.closest('[data-zoomable]'));
        const isQrBox = Boolean(svg.closest('.qr-svg-box, .qr-code, .qr-box, .barcode-box'));
        const isRoleImg = svg.getAttribute('role') === 'img';
        const rect = svg.getBoundingClientRect();
        const isLargeContentSvg = rect.width >= 88 && rect.height >= 88;
        if (!explicitZoom && !isQrBox && !(isRoleImg && isLargeContentSvg)) return;
        if (svg.closest('button, a') && !explicitZoom && !isQrBox) return;

        const dataUrl = serializeSvgToDataUrl(svg);
        if (!dataUrl) return;
        const kind = isQrBox ? 'qr' : 'diagram';
        const title = svg.getAttribute('data-zoom-title') || svg.getAttribute('aria-label') || (kind === 'qr' ? 'Mã QR (Phóng to)' : 'Sơ đồ / Biểu đồ phóng to');
        openIfNoCustomModal(beforeDialogs, {
          src: dataUrl,
          title,
          subtitle: svg.getAttribute('data-zoom-subtitle') || '',
          kind,
          downloadName: `${kind}-${Date.now()}.svg`
        });
      }
    };
    document.addEventListener('click', onGlobalClick);
    return () => document.removeEventListener('click', onGlobalClick);
  }, []);

  const closePdfPreview = () => {
    const current = activePdfRef.current;
    activePdfRef.current = null;
    setPdfReady(false);
    setPdfPreview(null);
    if (current?.revokeOnClose && current?.url && String(current.url).startsWith('blob:')) {
      window.setTimeout(() => {
        try { URL.revokeObjectURL(current.url); } catch {}
      }, 300);
    }
  };

  useEffect(() => {
    const openHandler = (opts) => {
      if (!opts || !opts.url) return;
      const prev = activePdfRef.current;
      if (prev?.revokeOnClose && prev?.url && prev.url !== opts.url && String(prev.url).startsWith('blob:')) {
        try { URL.revokeObjectURL(prev.url); } catch {}
      }
      const next = {
        url: String(opts.url),
        title: opts.title || opts.fileName || 'Xem trước tài liệu PDF',
        fileName: opts.fileName || 'document.pdf',
        onDownload: typeof opts.onDownload === 'function' ? opts.onDownload : null,
        revokeOnClose: Boolean(opts.revokeOnClose)
      };
      activePdfRef.current = next;
      setPdfReady(false);
      setPdfPreview(next);
    };
    window.__VINACORE_OPEN_PDF_PREVIEW__ = openHandler;
    return () => {
      if (window.__VINACORE_OPEN_PDF_PREVIEW__ === openHandler) {
        delete window.__VINACORE_OPEN_PDF_PREVIEW__;
      }
      const current = activePdfRef.current;
      if (current?.revokeOnClose && current?.url && String(current.url).startsWith('blob:')) {
        try { URL.revokeObjectURL(current.url); } catch {}
      }
    };
  }, []);

  useEffect(() => {
    if (!pdfPreview) return undefined;
    const onKeyDown = (e) => {
      if (e.key === 'Escape') closePdfPreview();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [pdfPreview]);

  useEffect(() => {
    const countDialogs = () =>
      document.querySelectorAll('[role="dialog"], .modal, .modal-backdrop, .drawer, .vc-drawer, .vc-modal').length;
    const onDblClick = (e) => {
      const target = e.target;
      if (!target || typeof target.closest !== 'function') return;
      if (target.closest('button, a, input, select, textarea, [role="dialog"], .modal, .drawer')) return;
      const tr = target.closest('tbody tr');
      if (!tr || !tr.isConnected || tr.closest('[data-no-row-detail="true"]')) return;
      const tds = Array.from(tr.querySelectorAll('td'));
      if (tds.length === 0 || (tds.length === 1 && tds[0].hasAttribute('colspan'))) return;
      const beforeDialogs = countDialogs();
      const beforeUrl = window.location.href;
      const table = tr.closest('table');
      const headers = table ? Array.from(table.querySelectorAll('thead th')).map((th, i) => (th.innerText || '').trim() || `Cột ${i + 1}`) : [];
      const fields = tds.map((td, idx) => {
        const label = headers[idx] || `Thông tin ${idx + 1}`;
        if (/^(#|stt|thao tác|hành động|actions?)$/i.test(label)) return null;
        const val = (td.innerText || '').trim();
        return (!val || val === '—' || val === '-') ? null : { label, value: val };
      }).filter(Boolean);
      if (fields.length === 0) return;
      window.setTimeout(() => {
        if (!tr.isConnected || tr.closest('[data-no-row-detail="true"]')) return;
        if (window.location.href !== beforeUrl || countDialogs() > beforeDialogs) return;
        setRowDetail({ title: fields[0]?.value || 'Chi tiết bản ghi', fields });
      }, 120);
    };
    document.addEventListener('dblclick', onDblClick);
    return () => document.removeEventListener('dblclick', onDblClick);
  }, []);

  const handlePrintPdf = () => {
    if (!pdfPreview) return;
    try {
      const win = iframeRef.current?.contentWindow;
      if (win && typeof win.print === 'function') {
        win.focus();
        win.print();
        return;
      }
    } catch {}
    window.open(pdfPreview.url, '_blank', 'noopener,noreferrer');
  };

  const handleDownloadPdf = () => {
    if (!pdfPreview) return;
    if (pdfPreview.onDownload) {
      pdfPreview.onDownload();
      return;
    }
    const a = document.createElement('a');
    a.href = pdfPreview.url;
    a.download = pdfPreview.fileName || 'document.pdf';
    document.body.appendChild(a);
    a.click();
    a.remove();
  };

  const handleDownloadMedia = () => {
    if (!mediaZoom?.src) return;
    const a = document.createElement('a');
    a.href = mediaZoom.src;
    a.download = mediaZoom.downloadName || 'vinacore-media.png';
    document.body.appendChild(a);
    a.click();
    a.remove();
  };

  if (!rowDetail && !pdfPreview && !mediaZoom) return null;

  return (
    <>
      {mediaZoom && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label={mediaZoom.title}
          data-vc-lightbox="1"
          onClick={closeMediaZoom}
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 1500,
            background: 'rgba(15, 23, 42, 0.84)',
            backdropFilter: 'blur(4px)',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: 'center',
            padding: 16
          }}
        >
          <div
            onClick={(e) => e.stopPropagation()}
            style={{
              width: 'min(960px, 95vw)',
              maxHeight: '92vh',
              background: '#ffffff',
              borderRadius: 16,
              overflow: 'hidden',
              boxShadow: '0 24px 64px rgba(0, 0, 0, 0.45)',
              display: 'flex',
              flexDirection: 'column'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, padding: '12px 16px', borderBottom: '1px solid #e2e8f0', background: '#f8fafc', flexWrap: 'wrap' }}>
              <div style={{ minWidth: 0, flex: '1 1 200px' }}>
                <div style={{ fontSize: 15, fontWeight: 700, color: '#0f172a', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                  {mediaZoom.title}
                </div>
                <div style={{ fontSize: 12, color: '#64748b', marginTop: 2 }}>
                  {mediaZoom.subtitle || (
                    mediaZoom.kind === 'qr' ? 'Khung tương phản cao — Sẵn sàng quét bằng camera điện thoại' :
                    mediaZoom.kind === 'barcode' ? 'Mã vạch sắc nét — Sẵn sàng đọc bằng máy quét hoặc điện thoại' :
                    mediaZoom.kind === 'diagram' ? 'Sơ đồ / Biểu đồ độ nét cao — Dùng +/- để phóng to chi tiết' :
                    'Chế độ xem phóng to toàn màn hình (ESC để đóng)'
                  )}
                </div>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                <button
                  type="button"
                  onClick={() => setZoomScale((s) => Math.max(0.5, Number((s - 0.25).toFixed(2))))}
                  style={{ border: '1px solid #cbd5e1', background: '#fff', color: '#0f172a', borderRadius: 8, padding: '5px 10px', fontSize: 12.5, fontWeight: 700, cursor: 'pointer' }}
                >
                  −
                </button>
                <span style={{ minWidth: 48, textAlign: 'center', fontSize: 12.5, fontWeight: 700, color: '#00703c' }}>
                  {Math.round(zoomScale * 100)}%
                </span>
                <button
                  type="button"
                  onClick={() => setZoomScale((s) => Math.min(2.5, Number((s + 0.25).toFixed(2))))}
                  style={{ border: '1px solid #cbd5e1', background: '#fff', color: '#0f172a', borderRadius: 8, padding: '5px 10px', fontSize: 12.5, fontWeight: 700, cursor: 'pointer' }}
                >
                  +
                </button>
                <button
                  type="button"
                  onClick={() => { setZoomScale(1); setZoomRotate(0); }}
                  style={{ border: '1px solid #cbd5e1', background: '#fff', color: '#334155', borderRadius: 8, padding: '5px 10px', fontSize: 12, fontWeight: 600, cursor: 'pointer' }}
                >
                  100%
                </button>
                {mediaZoom.kind !== 'qr' && (
                  <button
                    type="button"
                    onClick={() => setZoomRotate((r) => (r + 90) % 360)}
                    style={{ border: '1px solid #cbd5e1', background: '#fff', color: '#334155', borderRadius: 8, padding: '5px 10px', fontSize: 12, fontWeight: 600, cursor: 'pointer' }}
                  >
                    Xoay 90°
                  </button>
                )}
                <button
                  type="button"
                  onClick={handleDownloadMedia}
                  style={{ border: '1px solid #00703c', background: '#ecfdf5', color: '#00703c', borderRadius: 8, padding: '5px 12px', fontSize: 12.5, fontWeight: 700, cursor: 'pointer' }}
                >
                  Tải xuống
                </button>
                <button
                  type="button"
                  onClick={closeMediaZoom}
                  style={{ border: '1px solid #cbd5e1', background: '#f1f5f9', color: '#0f172a', borderRadius: 8, padding: '5px 12px', fontSize: 12.5, fontWeight: 600, cursor: 'pointer' }}
                >
                  Đóng (ESC)
                </button>
              </div>
            </div>
            <div
              style={{
                flex: 1,
                minHeight: 360,
                maxHeight: '76vh',
                overflow: 'auto',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                padding: 24,
                background: (mediaZoom.kind === 'qr' || mediaZoom.kind === 'barcode' || mediaZoom.kind === 'seal' || mediaZoom.kind === 'diagram')
                  ? '#f1f5f9'
                  : '#0f172a'
              }}
            >
              <div
                style={{
                  background: (mediaZoom.kind === 'qr' || mediaZoom.kind === 'barcode' || mediaZoom.kind === 'seal' || mediaZoom.kind === 'diagram')
                    ? '#ffffff'
                    : 'transparent',
                  padding: mediaZoom.kind === 'qr' ? 22 : (mediaZoom.kind === 'barcode' ? '20px 28px' : (mediaZoom.kind === 'seal' || mediaZoom.kind === 'diagram' ? 16 : 0)),
                  borderRadius: 14,
                  border: mediaZoom.kind === 'qr' ? '2px solid #00703c' : (mediaZoom.kind === 'barcode' ? '1.5px solid #cbd5e1' : 'none'),
                  boxShadow: (mediaZoom.kind === 'qr' || mediaZoom.kind === 'barcode') ? '0 10px 30px rgba(15,23,42,0.12)' : 'none',
                  display: 'inline-flex',
                  alignItems: 'center',
                  justifyContent: 'center'
                }}
              >
                <img
                  src={mediaZoom.src}
                  alt={mediaZoom.title}
                  data-no-zoom="1"
                  style={{
                    display: 'block',
                    width: mediaZoom.kind === 'qr' ? Math.round(340 * zoomScale) : 'auto',
                    height: mediaZoom.kind === 'qr' ? Math.round(340 * zoomScale) : 'auto',
                    maxWidth: mediaZoom.kind === 'qr' ? 'none' : `${Math.round(860 * zoomScale)}px`,
                    maxHeight: mediaZoom.kind === 'qr' ? 'none' : `${Math.round(620 * zoomScale)}px`,
                    minWidth: mediaZoom.kind === 'barcode' ? `${Math.round(420 * zoomScale)}px` : undefined,
                    transform: zoomRotate ? `rotate(${zoomRotate}deg)` : undefined,
                    transition: 'transform 0.16s ease, width 0.16s ease',
                    imageRendering: (mediaZoom.kind === 'qr' || mediaZoom.kind === 'barcode') ? 'pixelated' : 'auto',
                    objectFit: 'contain'
                  }}
                />
              </div>
            </div>
          </div>
        </div>
      )}
      {rowDetail && (
        <div
          role="dialog"
          aria-modal="true"
          onClick={() => setRowDetail(null)}
          style={{ position: 'fixed', inset: 0, zIndex: 1400, background: 'rgba(15,23,42,0.45)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 16 }}
        >
          <div onClick={(e) => e.stopPropagation()} style={{ width: 'min(540px, 100%)', background: '#fff', borderRadius: 12, padding: 18, boxShadow: '0 20px 50px rgba(15,23,42,0.22)' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 }}>
              <strong style={{ fontSize: 15, color: '#0f172a' }}>{rowDetail.title}</strong>
              <button type="button" onClick={() => setRowDetail(null)} style={{ border: '1px solid #cbd5e1', background: '#f8fafc', borderRadius: 8, padding: '4px 10px', cursor: 'pointer' }}>Đóng</button>
            </div>
            <div style={{ display: 'grid', gap: 8, maxHeight: '60vh', overflowY: 'auto' }}>
              {rowDetail.fields.map((f, i) => (
                <div key={i} style={{ display: 'flex', justifyContent: 'space-between', gap: 12, paddingBottom: 6, borderBottom: '1px solid #f1f5f9', fontSize: 13 }}>
                  <span style={{ color: '#64748b', fontWeight: 600 }}>{f.label}</span>
                  <span style={{ color: '#0f172a', textAlign: 'right', wordBreak: 'break-word' }}>{f.value}</span>
                </div>
              ))}
            </div>
          </div>
        </div>
      )}

      {pdfPreview && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label={pdfPreview.title}
          onClick={closePdfPreview}
          style={{ position: 'fixed', inset: 0, zIndex: 1450, background: 'rgba(15,23,42,0.6)', backdropFilter: 'blur(3px)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 14 }}
        >
          <div
            onClick={(e) => e.stopPropagation()}
            style={{ width: 'min(1040px, 96vw)', maxHeight: '92vh', background: '#ffffff', borderRadius: 14, overflow: 'hidden', boxShadow: '0 24px 60px rgba(15,23,42,0.35)', display: 'flex', flexDirection: 'column' }}
          >
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, padding: '12px 16px', borderBottom: '1px solid #e2e8f0', background: '#f8fafc', flexWrap: 'wrap' }}>
              <div style={{ minWidth: 0, flex: '1 1 220px' }}>
                <div style={{ fontSize: 14.5, fontWeight: 700, color: '#0f172a', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                  {pdfPreview.title}
                </div>
                {pdfPreview.fileName && pdfPreview.fileName !== pdfPreview.title && (
                  <div style={{ fontSize: 11.5, color: '#64748b', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                    {pdfPreview.fileName}
                  </div>
                )}
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <span style={{ fontSize: 12, fontWeight: 600, color: pdfReady ? '#047857' : '#b45309', padding: '4px 8px', borderRadius: 6, background: pdfReady ? '#ecfdf5' : '#fffbeb', border: `1px solid ${pdfReady ? '#a7f3d0' : '#fde68a'}` }}>
                  {pdfReady ? '✓ Đã hiển thị bản xem trước' : '⏳ Đang hiển thị bản xem trước...'}
                </span>
                <button
                  type="button"
                  disabled={!pdfReady}
                  onClick={handlePrintPdf}
                  title={pdfReady ? 'In tài liệu PDF' : 'Vui lòng chờ PDF hiển thị xong trước khi in'}
                  style={{ border: '1px solid #047857', background: pdfReady ? '#047857' : '#94a3b8', color: '#ffffff', borderRadius: 8, padding: '6px 12px', fontSize: 12.5, fontWeight: 600, cursor: pdfReady ? 'pointer' : 'not-allowed' }}
                >
                  {t('topbar.pdf_print', 'In ngay')}
                </button>
                <button
                  type="button"
                  disabled={!pdfReady}
                  onClick={handleDownloadPdf}
                  title={pdfReady ? 'Tải tệp PDF về máy' : 'Phải xem trước PDF hoàn tất mới được tải về'}
                  style={{ border: '1px solid #047857', background: pdfReady ? '#ecfdf5' : '#f1f5f9', color: pdfReady ? '#047857' : '#94a3b8', borderRadius: 8, padding: '6px 12px', fontSize: 12.5, fontWeight: 700, cursor: pdfReady ? 'pointer' : 'not-allowed' }}
                >
                  {pdfReady ? t('topbar.pdf_download_ready', '✓ Tải .pdf') : t('topbar.pdf_wait_preview', 'Chờ xem trước...')}
                </button>
                <button
                  type="button"
                  onClick={closePdfPreview}
                  style={{ border: '1px solid #cbd5e1', background: '#f1f5f9', color: '#334155', borderRadius: 8, padding: '6px 12px', fontSize: 12.5, fontWeight: 600, cursor: 'pointer' }}
                >
                  {t('topbar.pdf_close', 'Đóng')}
                </button>
              </div>
            </div>
            <div style={{ flex: 1, minHeight: 0, background: '#525659', position: 'relative' }}>
              {React.createElement('iframe', {
                ref: iframeRef,
                src: pdfPreview.url,
                title: pdfPreview.title || 'Xem trước tài liệu PDF',
                onLoad: () => setPdfReady(true),
                style: { width: '100%', height: '76vh', border: 'none', background: '#525659', display: 'block' }
              })}
            </div>
          </div>
        </div>
      )}
    </>
  );
}
