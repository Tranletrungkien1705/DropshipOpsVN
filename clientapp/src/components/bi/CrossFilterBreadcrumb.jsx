import React from 'react';
import Icon from '../Icons';

export default function CrossFilterBreadcrumb({
  filters = [],
  onRemove,
  onClearAll
}) {
  if (!Array.isArray(filters) || filters.length === 0) return null;

  return (
    <div
      className="card"
      style={{
        padding: '8px 12px',
        marginBottom: 0,
        background: '#f0fdf4',
        borderColor: 'var(--brand-border)',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'space-between',
        flexWrap: 'wrap',
        gap: 8
      }}
      aria-label="Bộ lọc chéo đang áp dụng"
    >
      <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
        <span className="row" style={{ gap: 5, fontSize: 12, fontWeight: 700, color: 'var(--brand)' }}>
          <Icon name="target" size={14} />
          <span>Cross-Filter đang bật:</span>
        </span>

        {filters.map((f, idx) => (
          <span
            key={`${f.dimension}-${f.value}-${idx}`}
            className="badge primary"
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
              padding: '4px 8px',
              fontSize: 12
            }}
          >
            <span>{f.label || `${f.dimension}: ${f.value}`}</span>
            {onRemove && (
              <button
                type="button"
                onClick={() => onRemove(f)}
                aria-label={`Bỏ lọc ${f.label || f.value}`}
                style={{
                  border: 'none',
                  background: 'transparent',
                  padding: 0,
                  cursor: 'pointer',
                  color: 'inherit',
                  display: 'inline-flex',
                  alignItems: 'center'
                }}
              >
                <Icon name="x" size={12} />
              </button>
            )}
          </span>
        ))}
      </div>

      {onClearAll && (
        <button type="button" className="btn ghost xs" onClick={onClearAll}>
          <Icon name="xCircle" size={12} />
          <span>Xóa toàn bộ bộ lọc</span>
        </button>
      )}
    </div>
  );
}
