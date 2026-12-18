import React, { useEffect, useRef, useState } from 'react';
import Icon from '../Icons';
import { api, fmtDate } from '../../api/client';

export default function ShareSnapshotModal({
  open,
  onClose,
  reportKey = 'revenue-pnl',
  defaultTitle = 'Ảnh chụp Báo cáo BI DropshipOpsVN',
  channel = 'Tất cả',
  category = 'Tất cả',
  query = '',
  onPreviewSnapshot,
  notify
}) {
  const [title, setTitle] = useState(defaultTitle);
  const [expiresInHours, setExpiresInHours] = useState(72);
  const [creating, setCreating] = useState(false);
  const [created, setCreated] = useState(null);
  const [error, setError] = useState('');
  const backdropDownRef = useRef(false);

  useEffect(() => {
    if (!open) return;
    setTitle(defaultTitle);
    setExpiresInHours(72);
    setCreated(null);
    setError('');
  }, [open, defaultTitle]);

  if (!open) return null;

  const fullShareUrl = created && typeof window !== 'undefined'
    ? `${window.location.origin}${created.sharePath}`
    : '';

  async function handleCreate(e) {
    e.preventDefault();
    setCreating(true);
    setError('');
    try {
      const res = await api.bi.createSnapshot({
        title: title.trim() || defaultTitle,
        reportKey,
        channel: channel === 'Tất cả' ? '' : channel,
        category: category === 'Tất cả' ? '' : category,
        query: query || '',
        expiresInHours: Number(expiresInHours) || 72,
        createdBy: 'Chủ Shop Public'
      });
      setCreated(res);
      notify?.(`Đã tạo liên kết Snapshot ký HMAC (${res.snapshotCode}).`, 'ok');
    } catch (err) {
      const msg = err?.message || 'Không thể tạo ảnh chụp báo cáo chia sẻ.';
      setError(msg);
      notify?.(msg, 'err');
    } finally {
      setCreating(false);
    }
  }

  async function handleCopy() {
    if (!fullShareUrl) return;
    try {
      await navigator.clipboard.writeText(fullShareUrl);
      notify?.('Đã sao chép liên kết Snapshot chỉ đọc vào Clipboard.', 'ok');
    } catch {
      notify?.('Không thể tự sao chép; vui lòng chọn và copy đường dẫn bên dưới.', 'err');
    }
  }

  return (
    <div
      className="modal-bg"
      role="presentation"
      onMouseDown={(e) => { backdropDownRef.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (backdropDownRef.current && e.target === e.currentTarget) onClose?.();
        backdropDownRef.current = false;
      }}
    >
      <div className="modal" role="dialog" aria-modal="true" aria-label="Chia sẻ Snapshot Báo cáo Chỉ đọc">
        <div className="modal-head">
          <div className="row" style={{ gap: 8 }}>
            <span className="login-badge-icon"><Icon name="lock" size={17} /></span>
            <div>
              <h2>Chia sẻ Ảnh chụp Báo cáo Chỉ đọc (HMAC-SHA256)</h2>
              <div className="muted" style={{ fontSize: 11.5 }}>
                Tạo liên kết công khai có chữ ký HMAC-SHA256 và tự động hết hạn, không cho phép chỉnh sửa dữ liệu
              </div>
            </div>
          </div>
          <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng">
            <Icon name="x" size={15} />
          </button>
        </div>

        <form onSubmit={handleCreate}>
          <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {error && (
              <div className="login-error-alert" role="alert">
                <Icon name="alertTriangle" size={15} />
                <span>{error}</span>
              </div>
            )}

            <div className="form-grid">
              <div className="f-item span-2-desktop" style={{ gridColumn: '1 / -1' }}>
                <label htmlFor="snap-title">Tiêu đề Snapshot chia sẻ</label>
                <input
                  id="snap-title"
                  type="text"
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                  required
                />
              </div>

              <div className="f-item">
                <label htmlFor="snap-ttl">Thời hạn liên kết</label>
                <select
                  id="snap-ttl"
                  value={expiresInHours}
                  onChange={(e) => setExpiresInHours(Number(e.target.value))}
                >
                  <option value={24}>24 giờ (1 ngày)</option>
                  <option value={72}>72 giờ (3 ngày)</option>
                  <option value={168}>7 ngày</option>
                  <option value={720}>30 ngày</option>
                </select>
              </div>

              <div className="f-item">
                <label>Bộ lọc đính kèm</label>
                <div className="code-box">
                  {`Báo cáo: ${reportKey} · Kênh: ${channel || 'Tất cả'} · Ngành: ${category || 'Tất cả'}`}
                </div>
              </div>
            </div>

            {created && (
              <div
                style={{
                  background: 'var(--ok-bg)',
                  border: '1px solid var(--ok-border)',
                  borderRadius: 10,
                  padding: '12px 14px',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8
                }}
              >
                <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 6 }}>
                  <strong style={{ color: 'var(--ok)', fontSize: 13 }}>
                    <Icon name="shieldCheck" size={14} /> Liên kết chỉ đọc đã ký HMAC sẵn sàng
                  </strong>
                  <span className="muted tnum" style={{ fontSize: 11.5 }}>
                    Hết hạn: {fmtDate(created.expiresAtUtc)}
                  </span>
                </div>

                <div className="code-box" title={fullShareUrl}>{fullShareUrl}</div>

                <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                  <button type="button" className="btn ghost xs" onClick={handleCopy}>
                    <Icon name="copy" size={13} />
                    <span>Sao chép Link</span>
                  </button>
                  {onPreviewSnapshot && (
                    <button
                      type="button"
                      className="btn primary xs"
                      onClick={() => {
                        onClose?.();
                        onPreviewSnapshot(created.token);
                      }}
                    >
                      <Icon name="eye" size={13} />
                      <span>Mở xem thử Chế độ Chỉ đọc</span>
                    </button>
                  )}
                </div>
              </div>
            )}
          </div>

          <div className="modal-foot">
            <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
            <button type="submit" className="btn primary sm" disabled={creating}>
              <Icon name="shieldCheck" size={14} />
              <span>{creating ? 'Đang ký HMAC...' : (created ? 'Tạo liên kết mới' : 'Tạo Link Snapshot')}</span>
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
