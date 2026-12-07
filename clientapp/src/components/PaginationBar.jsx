import React from 'react';

function buildPageTokens(current, total) {
  if (total <= 7) {
    return Array.from({ length: total }, (_, i) => i + 1);
  }
  const pages = new Set([1, total, current - 1, current, current + 1]);
  const sorted = [...pages].filter((p) => p >= 1 && p <= total).sort((a, b) => a - b);
  const tokens = [];
  for (let i = 0; i < sorted.length; i += 1) {
    if (i > 0 && sorted[i] - sorted[i - 1] > 1) {
      tokens.push(`ellipsis-${sorted[i - 1]}`);
    }
    tokens.push(sorted[i]);
  }
  return tokens;
}

export default function PaginationBar({
  page = 1,
  pageSize = 15,
  totalItems = 0,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = [10, 15, 25, 50],
  itemLabel = 'mục'
}) {
  const total = Math.max(0, Number(totalItems) || 0);
  if (total === 0) return null;

  const size = Math.max(1, Number(pageSize) || 15);
  const totalPages = Math.max(1, Math.ceil(total / size));
  const safePage = Math.min(Math.max(1, Number(page) || 1), totalPages);
  const startItem = (safePage - 1) * size + 1;
  const endItem = Math.min(total, safePage * size);
  const tokens = buildPageTokens(safePage, totalPages);

  return (
    <div className="pagination-bar" role="navigation" aria-label={`Phân trang ${itemLabel}`}>
      <div className="pagination-info tnum">
        Hiển thị <strong>{startItem.toLocaleString('vi-VN')}–{endItem.toLocaleString('vi-VN')}</strong> /{' '}
        <strong>{total.toLocaleString('vi-VN')}</strong> {itemLabel}
      </div>

      <div className="pagination-controls">
        {typeof onPageSizeChange === 'function' && (
          <label className="pagination-size">
            <span>Hiển thị</span>
            <select
              value={size}
              onChange={(e) => onPageSizeChange(Number(e.target.value))}
              aria-label={`Số ${itemLabel} mỗi trang`}
            >
              {pageSizeOptions.map((opt) => (
                <option key={opt} value={opt}>
                  {opt} / trang
                </option>
              ))}
            </select>
          </label>
        )}

        <div className="pagination-pages">
          <button
            type="button"
            className="pagination-btn"
            disabled={safePage <= 1}
            onClick={() => onPageChange?.(safePage - 1)}
            aria-label="Trang trước"
          >
            ‹ Trước
          </button>

          {tokens.map((tok) =>
            typeof tok === 'string' ? (
              <span key={tok} className="pagination-ellipsis" aria-hidden="true">
                …
              </span>
            ) : (
              <button
                key={tok}
                type="button"
                className={`pagination-btn tnum ${tok === safePage ? 'active' : ''}`}
                onClick={() => onPageChange?.(tok)}
                aria-label={`Trang ${tok}`}
                aria-current={tok === safePage ? 'page' : undefined}
              >
                {tok}
              </button>
            )
          )}

          <button
            type="button"
            className="pagination-btn"
            disabled={safePage >= totalPages}
            onClick={() => onPageChange?.(safePage + 1)}
            aria-label="Trang sau"
          >
            Sau ›
          </button>
        </div>
      </div>
    </div>
  );
}
