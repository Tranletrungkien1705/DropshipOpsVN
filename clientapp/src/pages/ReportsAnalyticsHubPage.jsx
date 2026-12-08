import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import ExportButton from '../components/ExportButton';
import PaginationBar from '../components/PaginationBar';
import { api, fmtMoney } from '../api/client';

const PAGE_SIZE_OPTIONS = [15, 25, 50];

function formatCompact(val) {
  const num = Number(val || 0);
  if (Math.abs(num) >= 1_000_000_000) return `${(num / 1_000_000_000).toFixed(1)}B`;
  if (Math.abs(num) >= 1_000_000) return `${(num / 1_000_000).toFixed(1)}M`;
  if (Math.abs(num) >= 1_000) return `${(num / 1_000).toFixed(0)}k`;
  return num.toLocaleString('vi-VN');
}

function formatCell(val, format) {
  if (val === null || val === undefined || val === '') return '—';
  if (format === 'money') {
    const num = Number(val);
    return (
      <span className="mono tnum" style={{ color: num < 0 ? 'var(--err)' : undefined, fontWeight: num < 0 ? 700 : 500 }}>
        {fmtMoney(num)}
      </span>
    );
  }
  if (format === 'pct') {
    const num = Number(val);
    return (
      <span className="mono tnum" style={{ color: num < 0 ? 'var(--err)' : num >= 15 ? 'var(--ok)' : undefined, fontWeight: 600 }}>
        {num.toFixed(1)}%
      </span>
    );
  }
  if (format === 'number') {
    return <span className="mono tnum">{Number(val).toLocaleString('vi-VN')}</span>;
  }
  if (format === 'badge') {
    const str = String(val);
    const low = str.toLowerCase();
    const tone = low.includes('hoàn') || low.includes('cắt lỗ') || low.includes('trễ') || low.includes('cao') || low.includes('xả tồn')
      ? 'danger'
      : low.includes('giao thành công') || low.includes('scale') || low.includes('đạt') || low.includes('an toàn') || low.includes('khớp') || low.includes('hợp lệ')
        ? 'success'
        : low.includes('chờ') || low.includes('tái đặt') || low.includes('combo')
          ? 'warning'
          : 'primary';
    return <span className={`badge ${tone}`}>{str}</span>;
  }
  return String(val);
}

function GroupedBarSvg({ title, series = [] }) {
  if (!series || series.length === 0) {
    return (
      <div className="card" style={{ marginBottom: 0 }}>
        <div className="card-header"><h3 className="card-title">{title}</h3></div>
        <div className="muted center" style={{ padding: 28 }}>Chưa có dữ liệu biểu đồ.</div>
      </div>
    );
  }

  const slice = series.slice(0, 8);
  const maxVal = Math.max(
    1,
    ...slice.flatMap((d) => [Math.abs(Number(d.primaryValue || 0)), Math.abs(Number(d.secondaryValue || 0))])
  );

  const width = 560;
  const height = 220;
  const padLeft = 48;
  const padBottom = 38;
  const padTop = 18;
  const plotW = width - padLeft - 14;
  const plotH = height - padTop - padBottom;
  const groupW = plotW / slice.length;
  const barW = Math.min(20, Math.max(8, groupW * 0.28));

  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <div className="card-header" style={{ marginBottom: 8 }}>
        <h3 className="card-title" style={{ fontSize: 13.5 }}>
          <Icon name="barChart" size={15} />
          <span>{title}</span>
        </h3>
        <div className="row" style={{ gap: 10, fontSize: 11 }}>
          <span className="row" style={{ gap: 4 }}>
            <span style={{ width: 9, height: 9, borderRadius: 2, background: '#0f766e', display: 'inline-block' }} />
            <span>Chỉ số chính</span>
          </span>
          <span className="row" style={{ gap: 4 }}>
            <span style={{ width: 9, height: 9, borderRadius: 2, background: '#14b8a6', display: 'inline-block' }} />
            <span>Đối chiếu</span>
          </span>
        </div>
      </div>

      <svg viewBox={`0 0 ${width} ${height}`} style={{ width: '100%', height: 'auto', display: 'block' }} role="img" aria-label={title}>
        {[0, 0.25, 0.5, 0.75, 1].map((t) => {
          const y = padTop + plotH * (1 - t);
          return (
            <g key={t}>
              <line x1={padLeft} y1={y} x2={width - 10} y2={y} stroke="#e2e8f0" strokeDasharray="3 3" />
              <text x={padLeft - 6} y={y + 3} textAnchor="end" fontSize="9.5" fill="#64748b" fontFamily="JetBrains Mono, monospace">
                {formatCompact(maxVal * t)}
              </text>
            </g>
          );
        })}

        {slice.map((item, idx) => {
          const cx = padLeft + groupW * idx + groupW / 2;
          const v1 = Math.max(0, Number(item.primaryValue || 0));
          const v2 = Math.max(0, Number(item.secondaryValue || 0));
          const h1 = (v1 / maxVal) * plotH;
          const h2 = (v2 / maxVal) * plotH;
          const labelShort = String(item.label || '').length > 12 ? `${String(item.label).slice(0, 11)}…` : String(item.label || '');

          return (
            <g key={item.label || idx}>
              <rect
                x={cx - barW - 2}
                y={padTop + plotH - h1}
                width={barW}
                height={Math.max(2, h1)}
                rx="3"
                fill="#0f766e"
              >
                <title>{`${item.label}: ${Number(item.primaryValue || 0).toLocaleString('vi-VN')}`}</title>
              </rect>
              <rect
                x={cx + 2}
                y={padTop + plotH - h2}
                width={barW}
                height={Math.max(2, h2)}
                rx="3"
                fill="#14b8a6"
              >
                <title>{`${item.label} (đối chiếu): ${Number(item.secondaryValue || 0).toLocaleString('vi-VN')}`}</title>
              </rect>
              <text
                x={cx}
                y={height - 18}
                textAnchor="middle"
                fontSize="9.5"
                fill="#334155"
                fontWeight="600"
              >
                {labelShort}
              </text>
              {item.pct !== undefined && item.pct !== 0 && (
                <text
                  x={cx}
                  y={height - 6}
                  textAnchor="middle"
                  fontSize="8.8"
                  fill="#0f766e"
                  fontFamily="JetBrains Mono, monospace"
                >
                  {Number(item.pct).toFixed(1)}%
                </text>
              )}
            </g>
          );
        })}
      </svg>
    </div>
  );
}

function HorizontalBreakdownCard({ title, series = [] }) {
  const slice = (series || []).slice(0, 7);
  const maxVal = Math.max(1, ...slice.map((s) => Math.abs(Number(s.primaryValue || 0))));

  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <div className="card-header" style={{ marginBottom: 10 }}>
        <h3 className="card-title" style={{ fontSize: 13.5 }}>
          <Icon name="trendingUp" size={15} />
          <span>{title}</span>
        </h3>
      </div>

      {slice.length === 0 ? (
        <div className="muted center" style={{ padding: 24 }}>Chưa có dữ liệu phân bổ.</div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 9 }}>
          {slice.map((pt, i) => {
            const val = Math.abs(Number(pt.primaryValue || 0));
            const widthPct = Math.max(4, Math.min(100, (val / maxVal) * 100));
            return (
              <div key={pt.label || i} style={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
                <div className="row" style={{ justifyContent: 'space-between', fontSize: 12 }}>
                  <span style={{ fontWeight: 600, color: 'var(--text)' }}>{pt.label}</span>
                  <span className="mono tnum" style={{ fontWeight: 700, color: 'var(--brand)' }}>
                    {Number(pt.primaryValue || 0).toLocaleString('vi-VN')}
                    {pt.pct ? ` (${Number(pt.pct).toFixed(1)}%)` : ''}
                  </span>
                </div>
                <div className="match-bar-track" style={{ height: 8 }}>
                  <div className="match-bar-fill" style={{ width: `${widthPct}%` }} />
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}

export default function ReportsAnalyticsHubPage({ initialReportKey = 'revenue-pnl', notify }) {
  const [catalog, setCatalog] = useState([]);
  const [selectedKey, setSelectedKey] = useState(initialReportKey || 'revenue-pnl');
  const [channel, setChannel] = useState('Tất cả');
  const [category, setCategory] = useState('Tất cả');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  useEffect(() => {
    if (initialReportKey) {
      setSelectedKey(initialReportKey);
      setPage(1);
    }
  }, [initialReportKey]);

  useEffect(() => {
    const t = setTimeout(() => {
      setDebouncedQuery(searchInput.trim());
      setPage(1);
    }, 220);
    return () => clearTimeout(t);
  }, [searchInput]);

  useEffect(() => {
    api.getReportsCatalog()
      .then((res) => {
        if (Array.isArray(res?.items) && res.items.length > 0) {
          setCatalog(res.items);
        }
      })
      .catch(() => {});
  }, []);

  const loadReport = useCallback(async ({ key, ch, cat, q, pg, size, manual = false } = {}) => {
    setLoading(true);
    setError('');
    try {
      const res = await api.getBiReport(key, {
        channel: ch && ch !== 'Tất cả' ? ch : '',
        category: cat && cat !== 'Tất cả' ? cat : '',
        q: q || '',
        page: pg,
        pageSize: size
      });
      setReport(res);
      setLoading(false);
      if (manual) {
        notifyRef.current?.(`Đã cập nhật số liệu ${res?.title || key}.`, 'ok');
      }
    } catch (err) {
      setLoading(false);
      const msg = err?.message || 'Không tải được dữ liệu báo cáo.';
      setError(msg);
      if (manual) notifyRef.current?.(msg, 'err');
    }
  }, []);

  useEffect(() => {
    loadReport({
      key: selectedKey,
      ch: channel,
      cat: category,
      q: debouncedQuery,
      pg: page,
      size: pageSize
    });
  }, [selectedKey, channel, category, debouncedQuery, page, pageSize, loadReport]);

  const exportFilterParams = useMemo(() => ({
    channel: channel && channel !== 'Tất cả' ? channel : '',
    category: category && category !== 'Tất cả' ? category : '',
    q: debouncedQuery || ''
  }), [channel, category, debouncedQuery]);

  const kpis = Array.isArray(report?.kpis) ? report.kpis : [];
  const columns = Array.isArray(report?.columns) ? report.columns : [];
  const rows = Array.isArray(report?.rows) ? report.rows : [];
  const totalItems = report?.totalItems ?? 0;
  const totalPages = report?.totalPages ?? 1;
  const currentPage = report?.page ?? page;
  const channels = Array.isArray(report?.availableChannels) ? report.availableChannels : [];
  const categories = Array.isArray(report?.availableCategories) ? report.availableCategories : [];

  return (
    <div className="hub-workspace">
      {/* Left Sidebar: 8 BI Reports */}
      <aside className="hub-sidebar" aria-label="Danh sách 8 Báo cáo Doanh thu & BI">
        <div className="hub-sidebar-title">
          <span>8 Báo cáo BI &amp; P&amp;L</span>
          <span className="badge primary mono">{catalog.length || 8}</span>
        </div>

        <div className="hub-nav-list">
          {catalog.map((item) => (
            <button
              key={item.key}
              type="button"
              data-report-key={item.key}
              className={`hub-nav-btn ${selectedKey === item.key ? 'active' : ''}`}
              onClick={() => {
                setSelectedKey(item.key);
                setPage(1);
              }}
              title={item.title}
            >
              <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                {String(item.order).padStart(2, '0')}. {item.shortTitle}
              </span>
              <span className="hub-nav-count">{item.categoryGroup}</span>
            </button>
          ))}
        </div>
      </aside>

      {/* Main BI Report Workspace */}
      <div className="hub-main">
        <div className="view-header" style={{ marginBottom: 0 }}>
          <div>
            <h1 className="view-title">
              <Icon name="barChart" size={20} />
              <span>{report?.title || 'Báo cáo Doanh thu & Vận hành BI'}</span>
            </h1>
            <p className="view-subtitle">
              {report?.subtitle || 'Số liệu tổng hợp trực tiếp từ đơn hàng đa kênh, sổ cái lô hàng, kho và KOC.'}
            </p>
          </div>

          <div className="row" style={{ gap: 7, flexWrap: 'wrap' }}>
            <ExportButton
              label="Xuất Excel (.xlsx)"
              iconName="fileSpreadsheet"
              className="btn sm"
              url={() => api.export.reportXlsxUrl(selectedKey, exportFilterParams)}
              fallbackName={`DropshipOpsVN-BaoCao-${selectedKey}.xlsx`}
              notify={notify}
            />

            <ExportButton
              label="In / Tải PDF"
              iconName="printer"
              className="btn ghost sm"
              url={() => api.export.reportPdfUrl(selectedKey, exportFilterParams)}
              fallbackName={`DropshipOpsVN-BaoCao-${selectedKey}.pdf`}
              notify={notify}
            />

            <button
              type="button"
              className="btn gray sm"
              onClick={() => loadReport({ key: selectedKey, ch: channel, cat: category, q: debouncedQuery, pg: currentPage, size: pageSize, manual: true })}
              disabled={loading}
            >
              <Icon name="refresh" size={14} />
              <span>Làm mới</span>
            </button>
          </div>
        </div>

        {/* Multi-Filter Bar */}
        <div className="filter-bar" style={{ marginBottom: 0 }}>
          <div className="f-item" style={{ flex: '1 1 180px' }}>
            <label htmlFor="rep-channel-select">Kênh bán</label>
            <select
              id="rep-channel-select"
              value={channel}
              onChange={(e) => {
                setChannel(e.target.value);
                setPage(1);
              }}
            >
              <option value="Tất cả">Tất cả kênh</option>
              {channels.map((c) => (
                <option key={c} value={c}>{c}</option>
              ))}
            </select>
          </div>

          <div className="f-item" style={{ flex: '1 1 200px' }}>
            <label htmlFor="rep-category-select">Ngành hàng</label>
            <select
              id="rep-category-select"
              value={category}
              onChange={(e) => {
                setCategory(e.target.value);
                setPage(1);
              }}
            >
              <option value="Tất cả">Tất cả ngành hàng</option>
              {categories.map((c) => (
                <option key={c} value={c}>{c}</option>
              ))}
            </select>
          </div>

          <div className="f-item" style={{ flex: '2 1 220px' }}>
            <label htmlFor="rep-search-input">Tìm từ khóa / Mã SKU / Lô / Đơn</label>
            <div className="input-icon-wrap">
              <Icon name="search" size={14} className="input-icon-left" />
              <input
                id="rep-search-input"
                type="text"
                placeholder="Lọc nhanh dòng dữ liệu..."
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                style={{ paddingLeft: 30 }}
              />
            </div>
          </div>

          <div className="f-item" style={{ flex: '0 0 140px', minWidth: 130 }}>
            <label htmlFor="rep-pagesize-select">Hiển thị</label>
            <select
              id="rep-pagesize-select"
              value={pageSize}
              onChange={(e) => {
                setPageSize(Number(e.target.value));
                setPage(1);
              }}
            >
              {PAGE_SIZE_OPTIONS.map((opt) => (
                <option key={opt} value={opt}>{opt} dòng / trang</option>
              ))}
            </select>
          </div>
        </div>

        {error && (
          <div className="login-error-alert" role="alert">
            <Icon name="alertTriangle" size={16} />
            <span>{error}</span>
          </div>
        )}

        {/* KPI Grid */}
        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          {kpis.map((kpi) => {
            const toneClass = kpi.tone === 'ok'
              ? 'tone-ok'
              : kpi.tone === 'warn' || kpi.tone === 'danger'
                ? 'tone-warn'
                : kpi.tone === 'info'
                  ? 'tone-info'
                  : '';
            return (
              <div key={kpi.key} className="kpi">
                <div className="kpi-top">
                  <span className="kpi-label">{kpi.label}</span>
                  <span className={`kpi-icon ${toneClass}`}>
                    <Icon name={kpi.tone === 'danger' ? 'alertTriangle' : 'trendingUp'} size={16} />
                  </span>
                </div>
                <div className="kpi-val" style={{ color: kpi.tone === 'danger' ? 'var(--err)' : undefined }}>
                  {kpi.value}
                </div>
                <div className="kpi-sub">
                  <span>{kpi.sub}</span>
                </div>
              </div>
            );
          })}
        </div>

        {/* SVG Charts */}
        <div className="hub-chart-grid">
          <GroupedBarSvg
            title={report?.primaryChartTitle || 'Biểu đồ Doanh thu vs Lãi ròng'}
            series={report?.chartSeries || []}
          />
          <HorizontalBreakdownCard
            title={report?.secondaryChartTitle || 'Phân bổ tỷ trọng'}
            series={report?.secondarySeries || []}
          />
        </div>

        {/* Drill-down Paginated Detail Table */}
        <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
          <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
            <h3 className="card-title" style={{ fontSize: 14 }}>
              <span>Bảng chi tiết dữ liệu báo cáo</span>
            </h3>
            <span className="badge info tnum">
              Trang {currentPage} / {totalPages} · Tổng {totalItems.toLocaleString('vi-VN')} bản ghi
            </span>
          </div>

          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table>
              <thead>
                <tr>
                  <th style={{ width: 42 }} className="center">#</th>
                  {columns.map((col) => (
                    <th
                      key={col.key}
                      className={col.format === 'money' || col.format === 'pct' || col.format === 'number' ? 'right' : ''}
                    >
                      {col.label}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan={Math.max(2, columns.length + 1)} className="center muted" style={{ padding: 28 }}>
                      Đang tổng hợp số liệu báo cáo...
                    </td>
                  </tr>
                ) : rows.length === 0 ? (
                  <tr>
                    <td colSpan={Math.max(2, columns.length + 1)} className="center muted" style={{ padding: 28 }}>
                      Không có dữ liệu khớp với bộ lọc hiện tại.
                    </td>
                  </tr>
                ) : (
                  rows.map((row, idx) => (
                    <tr key={idx}>
                      <td className="center mono muted">{(currentPage - 1) * pageSize + idx + 1}</td>
                      {columns.map((col) => (
                        <td
                          key={col.key}
                          className={col.format === 'money' || col.format === 'pct' || col.format === 'number' ? 'right' : ''}
                        >
                          {formatCell(row[col.key], col.format)}
                        </td>
                      ))}
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>

          <PaginationBar
            page={currentPage}
            pageSize={pageSize}
            totalItems={totalItems}
            onPageChange={(next) => setPage(next)}
            onPageSizeChange={(nextSize) => {
              setPageSize(nextSize);
              setPage(1);
            }}
            pageSizeOptions={PAGE_SIZE_OPTIONS}
            itemLabel="dòng dữ liệu"
          />
        </div>
      </div>
    </div>
  );
}
