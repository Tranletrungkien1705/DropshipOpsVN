import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import PaginationBar from '../../components/PaginationBar';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function ProcurementPoPage({ notify }) {
  const [data, setData] = useState({ summary: {}, ropSuggestions: [], purchaseOrders: [], rmbLedger: [], consolidationParcels: [] });
  const [loading, setLoading] = useState(true);
  const [ropPage, setRopPage] = useState(1);
  const [ropSize, setRopSize] = useState(10);
  const [parcelForm, setParcelForm] = useState({
    poCode: 'PO-2612-001',
    cnWaybillCodes: 'SF148900112, ZTO77129011',
    warehouseHub: 'Đông Hưng',
    actualWeightKg: 65,
    lengthCm: 80,
    widthCm: 60,
    heightCm: 70,
    hasCoFormE: true,
    allocationMethod: 'BY_CHARGEABLE_WEIGHT'
  });

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api.getProcurementDeep();
      setData(res || { summary: {}, ropSuggestions: [], purchaseOrders: [], rmbLedger: [], consolidationParcels: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được dữ liệu Thu mua PO.', 'err');
    } finally {
      setLoading(false);
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  const rops = data.ropSuggestions || [];
  const pagedRops = useMemo(() => {
    const start = (ropPage - 1) * ropSize;
    return rops.slice(start, start + ropSize);
  }, [rops, ropPage, ropSize]);

  async function handleCreatePoFromRop(item) {
    try {
      await api.createPurchaseOrder({
        skuCode: item.skuCode,
        productName: item.productName,
        supplierName: item.supplierName,
        quantityOrdered: item.suggestedPoQty > 0 ? item.suggestedPoQty : 100,
        unitPriceCny: item.factoryPriceCny,
        spotRateVnd: 3550,
        lockedRateVnd: 3595
      });
      notify?.(`Đã tạo PO đặt xưởng cho ${item.skuCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleAdvancePo(po) {
    try {
      await api.advancePurchaseOrder(po.id, { lockedRateVnd: po.lockedRateVnd });
      notify?.(`Đã cập nhật bước tiếp theo cho ${po.poCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleCreateParcel(e) {
    e.preventDefault();
    try {
      const created = await api.createConsolidationParcel({
        ...parcelForm,
        actualWeightKg: Number(parcelForm.actualWeightKg),
        lengthCm: Number(parcelForm.lengthCm),
        widthCm: Number(parcelForm.widthCm),
        heightCm: Number(parcelForm.heightCm)
      });
      notify?.(
        created.hasVarianceAlert
          ? `Đã gom kiện ${created.parcelCode} — CẢNH BÁO lệch vốn ${created.variancePct}% (>5%)!`
          : `Đã gom kiện ${created.parcelCode} (${created.chargeableWeightKg}kg tính cước).`,
        created.hasVarianceAlert ? 'err' : 'ok'
      );
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'Thu mua PO 1688 & Gom kiện TQ-VN',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('procurement'), 'DropshipOpsVN-Procurement-PO.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('procurement'), 'DropshipOpsVN-Procurement-PO.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Thu mua PO 1688, Khóa tỷ giá RMB &amp; Gom kiện TQ-VN</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Quét điểm đặt lại ROP (Stock + InTransit &lt; SafetyStock), phê duyệt PO, sổ chênh lệch tỷ giá Alipay/RMB &amp; phân bổ Landed Cost theo L*W*H/6000 + C/O Form E.
            </p>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>
        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="SKU chạm ngưỡng ROP" value={s.ropAlertCount ?? 0} sub="Cần lên PO bù hàng" tone="warning" />
          <KpiCard label="Tổng PO đang chạy" value={s.totalPos ?? 0} sub={`${Number(s.totalPoCny || 0).toLocaleString('vi-VN')} ¥`} />
          <KpiCard label="Chênh lệch tỷ giá RMB" value={fmtMoney(s.totalFxVarianceVnd || 0)} sub="Locked vs Spot" tone="info" />
          <KpiCard label="Kiện lệch vốn > 5%" value={s.varianceAlertParcels ?? 0} sub="Đẩy cảnh báo Margin Guard" tone="danger" />
        </div>
      </div>

      {/* Purchase Orders */}
      <div className="card">
        <div className="card-head">
          <h3 style={{ margin: 0, fontSize: 15 }}>Đơn đặt xưởng (PO) &amp; Khóa tỷ giá RMB</h3>
          <button type="button" className="btn ghost xs" onClick={load}><Icon name="refresh" size={13} /> Làm mới</button>
        </div>
        <div className="table-wrap" style={{ marginTop: 10 }}>
          <table className="ops-table">
            <thead>
              <tr>
                <th>Mã PO</th>
                <th>SKU &amp; Xưởng 1688</th>
                <th>SL × Giá ¥</th>
                <th>Tỷ giá Spot / Khóa</th>
                <th>Dự toán vốn</th>
                <th>Mã đơn 1688</th>
                <th>Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {(data.purchaseOrders || []).map((po) => (
                <tr key={po.id}>
                  <td><strong>{po.poCode}</strong></td>
                  <td><div>{po.skuCode}</div><div className="muted" style={{ fontSize: 12 }}>{po.supplierName}</div></td>
                  <td className="tnum">{po.quantityOrdered} × {po.unitPriceCny}¥ = <strong>{po.totalCny}¥</strong></td>
                  <td className="tnum">{po.spotRateVnd}đ → <strong>{po.lockedRateVnd}đ</strong></td>
                  <td className="tnum">{fmtMoney(po.forecastLandedCostVnd)}/sp</td>
                  <td>{po.order1688Ref || '—'}</td>
                  <td><span className={`badge ${po.Status === 'Completed' || po.status === 'Completed' ? 'success' : 'info'}`}>{po.status}</span></td>
                  <td>
                    <button type="button" className="btn primary xs" onClick={() => handleAdvancePo(po)}>Chuyển bước tiếp</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Consolidation Parcel Builder & Tracker */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Gom kiện TQ-VN (Cân thực vs L×W×H/6000, C/O Form E &amp; Phân bổ Landed Cost)</h3>
        <form onSubmit={handleCreateParcel} className="form-grid" style={{ marginBottom: 12 }}>
          <label className="field"><span>Mã PO</span>
            <select className="input" value={parcelForm.poCode} onChange={(e) => setParcelForm({ ...parcelForm, poCode: e.target.value })}>
              {(data.purchaseOrders || []).map((p) => <option key={p.poCode} value={p.poCode}>{p.poCode} ({p.skuCode})</option>)}
            </select>
          </label>
          <label className="field"><span>Vận đơn nội địa TQ</span><input className="input" value={parcelForm.cnWaybillCodes} onChange={(e) => setParcelForm({ ...parcelForm, cnWaybillCodes: e.target.value })} /></label>
          <label className="field"><span>Kho gom TQ</span><input className="input" value={parcelForm.warehouseHub} onChange={(e) => setParcelForm({ ...parcelForm, warehouseHub: e.target.value })} /></label>
          <label className="field"><span>Kg thực</span><input type="number" step="0.1" className="input" value={parcelForm.actualWeightKg} onChange={(e) => setParcelForm({ ...parcelForm, actualWeightKg: e.target.value })} /></label>
          <label className="field"><span>Dài × Rộng × Cao (cm)</span>
            <div className="row" style={{ gap: 4 }}>
              <input type="number" className="input" value={parcelForm.lengthCm} onChange={(e) => setParcelForm({ ...parcelForm, lengthCm: e.target.value })} />
              <input type="number" className="input" value={parcelForm.widthCm} onChange={(e) => setParcelForm({ ...parcelForm, widthCm: e.target.value })} />
              <input type="number" className="input" value={parcelForm.heightCm} onChange={(e) => setParcelForm({ ...parcelForm, heightCm: e.target.value })} />
            </div>
          </label>
          <label className="field"><span>Phân bổ Landed Cost</span>
            <select className="input" value={parcelForm.allocationMethod} onChange={(e) => setParcelForm({ ...parcelForm, allocationMethod: e.target.value })}>
              <option value="BY_CHARGEABLE_WEIGHT">BY_CHARGEABLE_WEIGHT</option>
              <option value="BY_VOLUME_CBM">BY_VOLUME_CBM</option>
              <option value="BY_FOB_VALUE">BY_FOB_VALUE</option>
            </select>
          </label>
          <div className="row" style={{ alignItems: 'flex-end' }}>
            <button type="submit" className="btn primary sm">Gom kiện &amp; Tính phân bổ</button>
          </div>
        </form>

        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>Mã kiện</th>
                <th>PO &amp; Vận đơn TQ</th>
                <th>Thực / Quy đổi (/6000) / Tính cước</th>
                <th>C/O Form E</th>
                <th>Vốn phân bổ vs Dự toán</th>
                <th>Sai lệch %</th>
              </tr>
            </thead>
            <tbody>
              {(data.consolidationParcels || []).map((c) => (
                <tr key={c.id}>
                  <td><strong>{c.parcelCode}</strong><div className="muted" style={{ fontSize: 11 }}>{c.warehouseHub}</div></td>
                  <td><div>{c.poCode}</div><div className="muted" style={{ fontSize: 11 }}>{c.cnWaybillCodes}</div></td>
                  <td className="tnum">{c.actualWeightKg}kg / {c.volumetricWeightKg}kg → <strong>{c.chargeableWeightKg}kg</strong></td>
                  <td><span className={`badge ${c.hasCoFormE ? 'success' : 'warning'}`}>{c.hasCoFormE ? 'C/O Form E (0%)' : 'Tiểu ngạch'}</span></td>
                  <td className="tnum">{fmtMoney(c.allocatedUnitLandedCostVnd)} / {fmtMoney(c.forecastUnitLandedCostVnd)}</td>
                  <td>
                    <span className={`badge ${c.hasVarianceAlert ? 'danger' : 'success'}`}>
                      {c.variancePct > 0 ? `+${c.variancePct}%` : `${c.variancePct}%`} {c.hasVarianceAlert ? '(>5% Alert)' : ''}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* ROP Suggestions Table with Pagination */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Bộ quét Reorder Point (ROP) — Đề xuất đặt bù hàng tự động</h3>
        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>SKU</th>
                <th>Sản phẩm &amp; Xưởng</th>
                <th>Tồn kho</th>
                <th>Đang về</th>
                <th>Safety Stock</th>
                <th>Đề xuất PO</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={7} className="muted">Đang quét ROP...</td></tr>}
              {pagedRops.map((r) => (
                <tr key={r.skuCode}>
                  <td><strong>{r.skuCode}</strong></td>
                  <td><div>{r.productName}</div><div className="muted" style={{ fontSize: 12 }}>{r.supplierName}</div></td>
                  <td className="tnum">{r.stockOnHand}</td>
                  <td className="tnum">{r.inTransitQty}</td>
                  <td className="tnum">{r.safetyStock}</td>
                  <td>
                    {r.needsReorder
                      ? <span className="badge danger">Đặt +{r.suggestedPoQty} sp</span>
                      : <span className="badge success">Đủ tồn</span>}
                  </td>
                  <td>
                    <button type="button" className="btn ghost xs" onClick={() => handleCreatePoFromRop(r)}>Tạo PO ngay</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar
          page={ropPage}
          pageSize={ropSize}
          totalItems={rops.length}
          onPageChange={setRopPage}
          onPageSizeChange={setRopSize}
          pageSizeOptions={[10, 15, 25, 50]}
          itemLabel="SKU ROP"
        />
      </div>
    </div>
  );
}
