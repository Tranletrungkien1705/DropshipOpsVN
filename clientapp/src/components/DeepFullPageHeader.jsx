import React, { useMemo } from 'react';
import Icon from './Icons';

export function isInteractiveClick(e) {
  return Boolean(e?.target?.closest?.('button, a, input, select, textarea, label'));
}

export function DeepFullPageHeader({
  moduleLabel,
  documentLabel,
  title,
  subtitle,
  badges = null,
  onBack,
  actions = null
}) {
  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <div
        className="row"
        style={{
          justifyContent: 'space-between',
          alignItems: 'center',
          gap: 10,
          paddingBottom: 10,
          marginBottom: 12,
          borderBottom: '1px solid #f1f5f9',
          flexWrap: 'wrap'
        }}
      >
        <div className="row" style={{ gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
          <button type="button" className="btn ghost sm" onClick={onBack}>
            <Icon name="chevronLeft" size={14} />
            <span>Quay lại danh sách</span>
          </button>
          <div className="breadcrumb" style={{ fontSize: 12.5 }}>
            <span>DropshipOpsVN</span>
            <span>/</span>
            <span>{moduleLabel}</span>
            <span>/</span>
            <strong style={{ fontSize: 13 }}>{documentLabel}</strong>
          </div>
        </div>
        {actions && (
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            {actions}
          </div>
        )}
      </div>

      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 12, flexWrap: 'wrap' }}>
        <div style={{ minWidth: 0, flex: '1 1 320px' }}>
          {badges && (
            <div className="row" style={{ gap: 6, flexWrap: 'wrap', marginBottom: 6 }}>
              {badges}
            </div>
          )}
          <h2 style={{ margin: 0, fontSize: 19, fontWeight: 800, color: '#0f172a', lineHeight: 1.3 }}>
            {title}
          </h2>
          {subtitle && (
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              {subtitle}
            </p>
          )}
        </div>
      </div>
    </div>
  );
}

function buildDeterministicQrCells(value) {
  const size = 25;
  const grid = Array.from({ length: size }, () => Array(size).fill(false));

  const drawFinder = (r0, c0) => {
    for (let r = 0; r < 7; r += 1) {
      for (let c = 0; c < 7; c += 1) {
        const border = r === 0 || r === 6 || c === 0 || c === 6;
        const center = r >= 2 && r <= 4 && c >= 2 && c <= 4;
        grid[r0 + r][c0 + c] = border || center;
      }
    }
  };
  drawFinder(0, 0);
  drawFinder(0, size - 7);
  drawFinder(size - 7, 0);

  for (let r = 16; r <= 20; r += 1) {
    for (let c = 16; c <= 20; c += 1) {
      const border = r === 16 || r === 20 || c === 16 || c === 20;
      grid[r][c] = border || (r === 18 && c === 18);
    }
  }

  for (let i = 8; i < size - 8; i += 1) {
    grid[6][i] = i % 2 === 0;
    grid[i][6] = i % 2 === 0;
  }

  const isReserved = (r, c) => {
    if (r < 8 && c < 8) return true;
    if (r < 8 && c >= size - 8) return true;
    if (r >= size - 8 && c < 8) return true;
    if (r === 6 || c === 6) return true;
    if (r >= 16 && r <= 20 && c >= 16 && c <= 20) return true;
    return false;
  };

  let hash = 2166136261;
  const text = String(value || 'DROPSHIPOPSVN');
  for (let i = 0; i < text.length; i += 1) {
    hash ^= text.charCodeAt(i);
    hash = Math.imul(hash, 16777619);
  }
  let state = hash >>> 0;
  for (let r = 0; r < size; r += 1) {
    for (let c = 0; c < size; c += 1) {
      if (isReserved(r, c)) continue;
      state ^= state << 13;
      state ^= state >>> 17;
      state ^= state << 5;
      grid[r][c] = ((state >>> 0) & 1) === 1;
    }
  }
  return { size, grid };
}

export function DeepQrZoomCard({ code, title, subtitle, sizePx = 128 }) {
  const { size, grid } = useMemo(() => buildDeterministicQrCells(`${code}|${subtitle || ''}`), [code, subtitle]);
  const cell = 6;
  const pad = 12;
  const dim = size * cell + pad * 2;

  const rects = [];
  for (let r = 0; r < size; r += 1) {
    for (let c = 0; c < size; c += 1) {
      if (grid[r][c]) {
        rects.push(<rect key={`${r}-${c}`} x={pad + c * cell} y={pad + r * cell} width={cell} height={cell} fill="#0f172a" />);
      }
    }
  }

  return (
    <div
      className="qr-svg-box"
      style={{
        display: 'inline-flex',
        flexDirection: 'column',
        alignItems: 'center',
        gap: 6,
        padding: 12,
        borderRadius: 12,
        background: '#ffffff',
        border: '1.5px solid #cbd5e1',
        boxShadow: '0 4px 12px rgba(15, 23, 42, 0.05)'
      }}
    >
      <svg
        width={sizePx}
        height={sizePx}
        viewBox={`0 0 ${dim} ${dim}`}
        role="img"
        aria-label={title || `Mã QR ${code}`}
        data-zoomable="1"
        data-zoom-title={title || `Tem QR — ${code}`}
        data-zoom-subtitle={subtitle || code}
        style={{ display: 'block', borderRadius: 6, background: '#ffffff', cursor: 'zoom-in' }}
      >
        <rect x="0" y="0" width={dim} height={dim} fill="#ffffff" />
        {rects}
      </svg>
      <div className="mono" style={{ fontSize: 11.5, fontWeight: 700, color: '#0f172a' }}>{code}</div>
      <div className="muted" style={{ fontSize: 10.5 }}>Nhấn vào mã QR để phóng to</div>
    </div>
  );
}
