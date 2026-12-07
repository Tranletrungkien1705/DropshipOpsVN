import React from 'react';
import Icon from './Icons';

function ToastIcon({ type }) {
  if (type === 'err') {
    return <Icon name="xCircle" size={16} />;
  }
  if (type === 'info') {
    return (
      <svg
        width={16}
        height={16}
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth={1.9}
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
        className="ops-svg"
        style={{ color: '#38bdf8' }}
      >
        <circle cx="12" cy="12" r="9" />
        <line x1="12" y1="16" x2="12" y2="12" />
        <line x1="12" y1="8" x2="12.01" y2="8" />
      </svg>
    );
  }
  return <Icon name="checkCircle" size={16} />;
}

export default function Toast({ toasts, onDismiss }) {
  if (!toasts.length) return null;

  return (
    <div className="toast-stack" role="status" aria-live="polite">
      {toasts.map((t) => {
        const toastType = t.type === 'err' ? 'err' : t.type === 'info' ? 'info' : 'ok';
        const infoStyle = toastType === 'info' ? { borderLeftColor: '#38bdf8' } : undefined;
        return (
          <div key={t.id} className={`toast-item ${toastType}`} style={infoStyle}>
            <span className="row" style={{ gap: 8, flexWrap: 'nowrap' }}>
              <ToastIcon type={toastType} />
              <span>{t.message}</span>
            </span>
            <button
              type="button"
              onClick={() => onDismiss(t.id)}
              aria-label="Đóng thông báo"
              style={{ background: 'transparent', border: 'none', color: '#cbd5e1', cursor: 'pointer', display: 'grid', placeItems: 'center' }}
            >
              <Icon name="x" size={14} />
            </button>
          </div>
        );
      })}
    </div>
  );
}
