import React, { useCallback, useEffect, useState } from 'react';
import DetailDrawer from '../DetailDrawer';
import Icon from '../Icons';
import PaginationBar from '../PaginationBar';
import { api, fmtMoney } from '../../api/client';

function formatDrillCell(val, format) {
  if (val === null || val === undefined || val === '') return '—';
  if (format === 'money') return <span className="mono tnum">{fmtMoney(val)}</span>;
  if (format === 'pct') return <span className="mono tnum">{Number(val).toFixed(1)}%</span>;
  if (format === 'number') return <span className="mono tnum">{Number(val).toLocaleString('vi-VN')}</span>;
  if (format === 'badge') return <span className="badge primary">{String(val)}</span>;
  return String(val);
}

const SUMMARY_LABELS = {
  totalOrders: 'Số đơn hàng',
  totalValueVnd: 'Tổng doanh thu',
  totalNetProfitVnd: 'Lãi ròng',
  codReturnRatePct: 'Tỷ lệ hoàn COD',
  totalSkus: 'Số SKU',
  winnersCount: 'SKU Nên làm',
  avgMarginPct: 'Biên lãi TB',
  totalRevenueVnd: 'Doanh thu đơn',
  totalBatches: 'Số lô hàng',
  totalStockAvailable: 'Tồn kho khả dụng',
  totalNetProfitAfterTaxVnd: 'Lãi ròng sau thuế',
  totalCampaigns: 'Số chiến dịch KOC',
  totalGmvVnd: 'Tổng GMV KOC'
};

export default function DrilldownDrawer({
  open,
  onClose,
  query,
  onApplyCrossFilter,
  notify
}) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (open) setPage(1);
  }, [open, query?.metric, query?.dimension, query?.value]);

  const loadDrilldown = useCallback(async () => {
    if (!open || !query) return;
    setLoading(true);
    try {
      const res = await api.bi.drilldown({
        metric: query.metric || 'revenue',
        dimension: query.dimension || 'channel',
        value: query.value || '',
        channel: query.channel || '',
        category: query.category || '',
        q: query.q || '',
        page,
        pageSize
      });
      setData(res);
    } catch (err) {
      notify?.(err?.message || 'Không thể tải dữ liệu drill-down.', 'err');
    } finally {
      setLoading(false);
    }
  }, [open, query, page, pageSize, notify]);

  useEffect(() => {
    loadDrilldown();
  }, [loadDrilldown]);

  const columns = Array.isArray(data?.columns) ? data.columns : [];
  const rows = Array.isArray(data?.rows) ? data.rows : [];
  const summaryEntries = data?.summary ? Object.entries(data.summary) : [];

  async function handleExportExcel() {
    if (!columns.length) return;
    try {
      await api.export.tableXlsx(
        {
          title: data?.title || 'Dữ liệu Drill-down BI',
          fileName: `DropshipOpsVN-Drilldown-${query?.dimension || 'data'}`,
          columns: columns.map((c) => c.label),
          rows: rows.map((r) => columns.map((c) => String(r[c.key] ?? '')))
        },
        `DropshipOpsVN-Drilldown-${query?.dimension || 'data'}.xlsx`
      );
      notify?.('Đã xuất Excel dữ liệu drill-down.', 'ok');
    } catch (err) {
      notify?.(err?.message || 'Không xuất được Excel.', 'err');
    }
  }

  return (
    <DetailDrawer
      open={open}
      onClose={onClose}
      size="xl"
      eyebrow="PHÂN TÍCH CHUYÊN SÂU (CROSS DRILL-DOWN)"
      title={data?.title || `Drill-down: ${query?.value || query?.dimension || 'Dữ liệu gốc'}`}
      subtitle={data?.subtitle || 'Bấm vào cột biểu đồ hoặc thẻ KPI để soi chi tiết bản ghi gốc trong DB.'}
      badge={query?.value ? <span className="badge primary">{query.dimension}: {query.value}</span> : null}
      footer={(
        <div className="row" style={{ justifyContent: 'space-between', width: '100%', flexWrap: 'wrap', gap: 8 }}>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn ghost sm" onClick={handleExportExcel} disabled={rows.length === 0}>
              <Icon name="fileSpreadsheet" size={14} />
              <span>Xuất Excel (.xlsx)</span>
            </button>
            {onApplyCrossFilter && query?.value && (
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => {
                  onApplyCrossFilter({
                    dimension: query.dimension || 'channel',
                    value: query.value,
                    label: `${query.dimension}: ${query.value}`
                  });
                  onClose?.();
                }}
              >
                <Icon name="target" size={14} />
                <span>Ghim làm Cross-Filter</span>
              </button>
            )}
          </div>
          <button type="button" className="btn primary sm" onClick={onClose}>Đóng</button>
        </div>
      )}
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        {summaryEntries.length > 0 && (
          <div className="kpi-grid" style={{ marginBottom: 0 }}>
            {summaryEntries.map(([k, v]) => {
              const isMoney = k.toLowerCase().includes('vnd');
              const isPct = k.toLowerCase().includes('pct');
              return (
                <div key={k} className="kpi">
                  <div className="kpi-label">{SUMMARY_LABELS[k] || k}</div>
                  <div className="kpi-val" style={{ fontSize: 18 }}>
                    {isMoney ? fmtMoney(v) : isPct ? `${Number(v || 0).toFixed(1)}%` : Number(v || 0).toLocaleString('vi-VN')}
                  </div>
                </div>
              );
            })}
          </div>
        )}

        <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table className="master-table">
              <thead>
                <tr>
                  <th className="center" style={{ width: 42 }}>#</th>
                  {columns.map((c) => (
                    <th key={c.key} className={c.format === 'money' || c.format === 'pct' || c.format === 'number' ? 'right' : ''}>
                      {c.label}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan={Math.max(2, columns.length + 1)} className="center muted" style={{ padding: 28 }}>
                      Đang truy xuất dữ liệu drill-down...
                    </td>
                  </tr>
                ) : rows.length === 0 ? (
                  <tr>
                    <td colSpan={Math.max(2, columns.length + 1)} className="center muted" style={{ padding: 28 }}>
                      Không tìm thấy bản ghi chi tiết cho điều kiện lọc này.
                    </td>
                  </tr>
                ) : (
                  rows.map((r, idx) => (
                    <tr key={idx}>
                      <td className="center mono muted">{((data?.page || 1) - 1) * pageSize + idx + 1}</td>
                      {columns.map((c) => (
                        <td key={c.key} className={c.format === 'money' || c.format === 'pct' || c.format === 'number' ? 'right' : ''}>
                          {formatDrillCell(r[c.key], c.format)}
                        </td>
                      ))}
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>

          <PaginationBar
            page={data?.page ?? page}
            pageSize={data?.pageSize ?? pageSize}
            totalItems={data?.totalItems ?? 0}
            onPageChange={(next) => setPage(next)}
            onPageSizeChange={(sz) => { setPageSize(sz); setPage(1); }}
            itemLabel="bản ghi drill-down"
          />
        </div>
      </div>
    </DetailDrawer>
  );
}
