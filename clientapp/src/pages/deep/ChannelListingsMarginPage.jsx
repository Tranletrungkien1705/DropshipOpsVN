import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import PaginationBar from '../../components/PaginationBar';
import { api, downloadBinaryFile, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function ChannelListingsMarginPage({ notify }) {
  const [data, setData] = useState({ summary: {}, listings: [], alerts: [] });
  const [zone, setZone] = useState('Tất cả');
  const [channel, setChannel] = useState('Tất cả');
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [shock, setShock] = useState({ cnyRateShockPct: 2.0, extraPlatformFeePct: 1.0 });

  const load = useCallback(async () => {
    try {
      const res = await api.getChannelListings({
        zone: zone === 'Tất cả' ? '' : zone,
        channel: channel === 'Tất cả' ? '' : channel,
        q
      });
      setData(res || { summary: {}, listings: [], alerts: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được Niêm yết Đa sàn.', 'err');
    }
  }, [zone, channel, q, notify]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => { setPage(1); }, [zone, channel, q, pageSize]);

  const listings = data.listings || [];
  const pagedListings = useMemo(() => {
    const start = (page - 1) * pageSize;
    return listings.slice(start, start + pageSize);
  }, [listings, page, pageSize]);

  async function handleRecalc() {
    try {
      const res = await api.recalculateMarginGuard({
        cnyRateShockPct: Number(shock.cnyRateShockPct) || 0,
        extraPlatformFeePct: Number(shock.extraPlatformFeePct) || 0
      });
      notify?.(`Đã tính lại ${res.recalculated} listings: ${res.yellowCount} Vàng, ${res.redCount} Đỏ.`, res.redCount > 0 ? 'err' : 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleAlertAction(alertId, actionType) {
    try {
      await api.applyMarginGuardAction(alertId, { actionType });
      notify?.(`Đã áp dụng hành động "${actionType}" cứu biên lợi nhuận!`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'Niêm yết Đa sàn & Margin Guard',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('listings'), 'DropshipOpsVN-MarginGuard-Listings.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('listings'), 'DropshipOpsVN-MarginGuard-Listings.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Niêm yết Đa sàn &amp; Động cơ Bảo vệ Biên Real-Time (Margin Guard)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              1 Master SKU → TikTok / Shopee / Lazada / B2B kèm bộ đệm tồn kho (Stock Buffer). Tự động báo Vàng (5–15%) &amp; Đỏ (&lt;5%) với 1-click Áp Combo B2B hoặc Tạm dừng Ads.
            </p>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>

        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Tổng Listing Đa sàn" value={s.totalListings ?? 0} sub="Đang đồng bộ tồn đệm" />
          <KpiCard label="Vùng Xanh (>= 15%)" value={s.greenCount ?? 0} sub="An toàn scale ngân sách" tone="success" />
          <KpiCard label="Vùng Vàng (5–15%)" value={s.yellowCount ?? 0} sub="Cần tối ưu giá/voucher" tone="warning" />
          <KpiCard label="Vùng Đỏ (< 5%)" value={s.redCount ?? 0} sub={`${s.comboAppliedCount ?? 0} Combo B2B · ${s.adsPausedCount ?? 0} Tạm Ads`} tone="danger" />
        </div>
      </div>

      {/* Margin Guard Simulator & Open Alerts */}
      <div className="card">
        <div className="card-head" style={{ flexWrap: 'wrap', gap: 10 }}>
          <h3 style={{ margin: 0, fontSize: 15 }}>Cảnh báo Margin Guard Vàng / Đỏ &amp; Xử lý 1-Click</h3>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <label className="row" style={{ gap: 4, fontSize: 12 }}>
              <span>Biến động CNY %:</span>
              <input type="number" step="0.5" className="input" style={{ width: 70 }} value={shock.cnyRateShockPct} onChange={(e) => setShock({ ...shock, cnyRateShockPct: e.target.value })} />
            </label>
            <label className="row" style={{ gap: 4, fontSize: 12 }}>
              <span>Tăng phí sàn %:</span>
              <input type="number" step="0.5" className="input" style={{ width: 70 }} value={shock.extraPlatformFeePct} onChange={(e) => setShock({ ...shock, extraPlatformFeePct: e.target.value })} />
            </label>
            <button type="button" className="btn primary sm" onClick={handleRecalc}>
              <Icon name="zap" size={14} /> Quét lại Margin Guard
            </button>
          </div>
        </div>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(300px, 1fr))', gap: 10, marginTop: 10 }}>
          {(data.alerts || []).filter((a) => a.status === 'OPEN').map((a) => (
            <div key={a.id} style={{ border: `1px solid ${a.severity === 'RED' ? '#fecaca' : '#fde68a'}`, background: a.severity === 'RED' ? '#fef2f2' : '#fffbeb', borderRadius: 10, padding: 12 }}>
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong>{a.skuCode} · {a.channelName}</strong>
                <span className={`badge ${a.severity === 'RED' ? 'danger' : 'warning'}`}>{a.severity} ({a.currentMarginPct}%)</span>
              </div>
              <div className="muted" style={{ fontSize: 12, margin: '6px 0' }}>{a.triggerReason}</div>
              <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                <button type="button" className="btn primary xs" onClick={() => handleAlertAction(a.id, 'COMBO_B2B')}>Áp Combo B2B cứu Bẫy Đỏ</button>
                <button type="button" className="btn ghost xs" onClick={() => handleAlertAction(a.id, 'PAUSE_ADS')}>Tạm dừng Ads</button>
                <button type="button" className="btn ghost xs" onClick={() => handleAlertAction(a.id, 'RAISE_PRICE')}>Tăng giá +8%</button>
              </div>
            </div>
          ))}
          {(data.alerts || []).filter((a) => a.status === 'OPEN').length === 0 && (
            <div className="muted" style={{ fontSize: 13 }}>Không còn cảnh báo Margin Guard nào đang mở.</div>
          )}
        </div>
      </div>

      {/* Listings Table */}
      <div className="card">
        <div className="row" style={{ gap: 8, marginBottom: 12, flexWrap: 'wrap' }}>
          <input className="input" style={{ width: 240 }} placeholder="Tìm SKU, tên listing..." value={q} onChange={(e) => setQ(e.target.value)} />
          <select className="input" style={{ width: 160 }} value={channel} onChange={(e) => setChannel(e.target.value)}>
            <option>Tất cả</option><option>TikTok Shop</option><option>Shopee</option><option>Lazada</option><option>B2B</option>
          </select>
          <select className="input" style={{ width: 150 }} value={zone} onChange={(e) => setZone(e.target.value)}>
            <option value="Tất cả">Tất cả vùng</option>
            <option value="GREEN">GREEN (&gt;=15%)</option>
            <option value="YELLOW">YELLOW (5-15%)</option>
            <option value="RED">RED (&lt;5%)</option>
          </select>
        </div>

        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>Listing &amp; SKU</th>
                <th>Sàn &amp; Gian hàng</th>
                <th>Tồn kho / Đệm / Đẩy sàn</th>
                <th>Giá bán / Vốn</th>
                <th>Phí sàn / CPA</th>
                <th>Lãi &amp; Biên ròng</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pagedListings.map((l) => (
                <tr key={l.id}>
                  <td><strong>{l.listingCode}</strong><div className="muted" style={{ fontSize: 12 }}>{l.skuCode} · {l.channelTitle}</div></td>
                  <td><div>{l.channelName}</div><div className="muted" style={{ fontSize: 12 }}>{l.storeName}</div></td>
                  <td className="tnum">{l.availableStock} - {l.stockBufferQty} = <strong>{l.pushableStock}</strong></td>
                  <td className="tnum"><div>{fmtMoney(l.salePriceVnd)}</div><div className="muted" style={{ fontSize: 12 }}>Vốn: {fmtMoney(l.landedCostVnd)}</div></td>
                  <td className="tnum"><div>{l.platformFeePct}%</div><div className="muted" style={{ fontSize: 12 }}>CPA: {fmtMoney(l.adsCpaVnd)}</div></td>
                  <td className="tnum"><strong>{fmtMoney(l.projectedNetProfitVnd)}</strong><div>{l.projectedNetMarginPct}%</div></td>
                  <td>
                    <span className={`badge ${l.guardZone === 'GREEN' ? 'success' : (l.guardZone === 'YELLOW' ? 'warning' : 'danger')}`}>
                      {l.guardZone}
                    </span>
                    {l.comboApplied && <div className="badge info" style={{ marginTop: 3 }}>Combo B2B</div>}
                    {l.adsPaused && <div className="badge warning" style={{ marginTop: 3 }}>Ads Paused</div>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <PaginationBar
          page={page}
          pageSize={pageSize}
          totalItems={listings.length}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
          pageSizeOptions={[10, 15, 25, 50]}
          itemLabel="listing"
        />
      </div>
    </div>
  );
}
