import React, { useEffect, useRef, useState } from 'react';
import Icon from '../Icons';
import { api, fmtDate, fmtMoney } from '../../api/client';

export default function SnapshotViewerModal({ open, token, onClose }) {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [snapshot, setSnapshot] = useState(null);
  const backdropDownRef = useRef(false);

  useEffect(() => {
    if (!open || !token) return;
    let cancelled = false;
    setLoading(true);
    setError('');
    setSnapshot(null);

    api.bi.getSnapshot(token)
      .then((res) => {
        if (!cancelled) setSnapshot(res);
      })
      .catch((err) => {
        if (!cancelled) setError(err?.message || 'Liên kết snapshot không hợp lệ hoặc đã hết hạn.');
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => { cancelled = true; };
  }, [open, token]);

  if (!open) return null;

  const kpis = Array.isArray(snapshot?.summary?.kpis) ? snapshot.summary.kpis : [];
  const columns = Array.isArray(snapshot?.payload?.columns) ? snapshot.payload.columns : [];
  const rows = Array.isArray(snapshot?.payload?.rows) ? snapshot.payload.rows : [];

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
      <div className="modal wide" role="dialog" aria-modal="true" aria-label="Xem Snapshot Báo cáo Chỉ đọc">
        <div className="modal-head">
          <div className="row" style={{ gap: 8 }}>
            <span className="login-badge-icon"><Icon name="eye" size={17} /></span>
            <div>
              <h2>{snapshot?.title || 'Ảnh chụp Báo cáo Chia sẻ (Chế độ Chỉ đọc)'}</h2>
              <div className="muted" style={{ fontSize: 11.5 }}>
                {snapshot
                  ? `Mã ${snapshot.snapshotCode} · Tạo lúc ${fmtDate(snapshot.createdAtUtc)} · Hết hạn ${fmtDate(snapshot.expiresAtUtc)} · Lượt xem ${snapshot.viewCount}`
                  : 'Đang xác thực chữ ký HMAC-SHA256 và thời hạn liên kết...'}
              </div>
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            <span className="badge info">Chỉ đọc · HMAC Verified</span>
            <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng">
              <Icon name="x" size={15} />
            </button>
          </div>
        </div>

        <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {loading ? (
            <div className="center muted" style={{ padding: 32 }}>Đang xác thực token HMAC và tải snapshot...</div>
          ) : error ? (
            <div className="login-error-alert" role="alert">
              <Icon name="alertTriangle" size={16} />
              <span>{error}</span>
            </div>
          ) : snapshot ? (
            <>
              {kpis.length > 0 && (
                <div className="kpi-grid" style={{ marginBottom: 0 }}>
                  {kpis.map((k) => (
                    <div key={k.key || k.label} className="kpi">
                      <div className="kpi-label">{k.label}</div>
                      <div className="kpi-val" style={{ fontSize: 18 }}>{k.value}</div>
                      {k.sub && <div className="kpi-sub"><span>{k.sub}</span></div>}
                    </div>
                  ))}
                </div>
              )}

              <div className="table-wrap" style={{ border: '1px solid var(--border)', borderRadius: 10 }}>
                <table className="master-table">
                  <thead>
                    <tr>
                      {columns.map((c) => (
                        <th key={c.key} className={c.format === 'money' || c.format === 'pct' || c.format === 'number' ? 'right' : ''}>
                          {c.label}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {rows.length === 0 ? (
                      <tr>
                        <td colSpan={Math.max(1, columns.length)} className="center muted" style={{ padding: 20 }}>
                          Không có dòng chi tiết trong snapshot.
                        </td>
                      </tr>
                    ) : (
                      rows.map((r, idx) => (
                        <tr key={idx}>
                          {columns.map((c) => {
                            const val = r[c.key];
                            return (
                              <td key={c.key} className={c.format === 'money' || c.format === 'pct' || c.format === 'number' ? 'right mono tnum' : ''}>
                                {c.format === 'money' ? fmtMoney(val) : c.format === 'pct' ? `${Number(val || 0).toFixed(1)}%` : String(val ?? '—')}
                              </td>
                            );
                          })}
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </>
          ) : null}
        </div>

        <div className="modal-foot">
          <button type="button" className="btn primary sm" onClick={onClose}>Đóng</button>
        </div>
      </div>
    </div>
  );
}
