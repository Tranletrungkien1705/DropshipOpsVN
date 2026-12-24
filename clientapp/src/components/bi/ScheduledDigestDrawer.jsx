import React from 'react';
import DetailDrawer from '../DetailDrawer';
import Icon from '../Icons';
import { fmtDate } from '../../api/client';

export default function ScheduledDigestDrawer({
  open,
  onClose,
  digest,
  onResend,
  resending = false
}) {
  const kpis = Array.isArray(digest?.kpis) ? digest.kpis : [];
  const topRows = Array.isArray(digest?.topRows) ? digest.topRows : [];

  return (
    <DetailDrawer
      open={open}
      onClose={onClose}
      size="lg"
      eyebrow="BẢN TIN PULSE BI ĐỊNH KỲ"
      title={digest?.name || 'Bản tin tổng hợp số liệu'}
      subtitle={digest ? `${digest.reportTitle || digest.reportKey} · Kênh gửi: ${digest.deliveryChannel} -> ${digest.recipientTarget}` : ''}
      badge={digest && (
        <span className="badge secondary">
          <Icon name="checkCircle" size={12} />
          <span>Bản xem thử, chưa gửi</span>
        </span>
      )}
      footer={(
        <div className="row" style={{ justifyContent: 'space-between', width: '100%' }}>
          <span className="muted" style={{ fontSize: 12 }}>
            Thời điểm tổng hợp: {fmtDate(digest?.sentAtUtc)}
          </span>
          <div className="row" style={{ gap: 8 }}>
            {onResend && digest?.subscriptionId && (
              <button
                type="button"
                className="btn ghost sm"
                disabled={resending}
                onClick={() => onResend(digest.subscriptionId)}
              >
                <Icon name="send" size={14} />
                <span>{resending ? 'Đang tổng hợp...' : 'Tổng hợp lại'}</span>
              </button>
            )}
            <button type="button" className="btn primary sm" onClick={onClose}>Đóng</button>
          </div>
        </div>
      )}
    >
      {!digest ? (
        <div className="muted center" style={{ padding: 28 }}>Chưa có nội dung bản tin Pulse.</div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div
            style={{
              background: 'var(--brand-soft)',
              border: '1px solid var(--brand-border)',
              borderRadius: 10,
              padding: '12px 14px',
              color: 'var(--brand-hover)',
              fontSize: 13,
              lineHeight: 1.5
            }}
          >
            <strong>Tóm tắt dành cho {digest.recipientTarget}:</strong>
            <div style={{ marginTop: 4 }}>{digest.summary}</div>
          </div>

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

          <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
            <div className="card-header" style={{ padding: '10px 14px', marginBottom: 0 }}>
              <h3 className="card-title" style={{ fontSize: 13.5 }}>Top dòng dữ liệu nổi bật trong Digest</h3>
              <span className="badge info tnum">{topRows.length} dòng</span>
            </div>
            {topRows.length === 0 ? (
              <div className="muted center" style={{ padding: 20 }}>Không có dòng chi tiết đính kèm.</div>
            ) : (
              <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
                <table>
                  <thead>
                    <tr>
                      {Object.keys(topRows[0]).slice(0, 5).map((col) => (
                        <th key={col}>{col}</th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {topRows.map((row, idx) => (
                      <tr key={idx}>
                        {Object.keys(topRows[0]).slice(0, 5).map((col) => (
                          <td key={col}>{String(row[col] ?? '—')}</td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}
    </DetailDrawer>
  );
}
