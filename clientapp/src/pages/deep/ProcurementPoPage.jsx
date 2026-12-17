import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import PaginationBar from '../../components/PaginationBar';
import { DeepFullPageHeader, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

const PO_STEPS = [
  { key: 'PendingOwnerApproval', label: '1. Chờ Owner (>20tr)' },
  { key: 'Approved', label: '2. Đã duyệt PO' },
  { key: 'Ordered1688', label: '3. Đã đặt 1688 & Cọc 30%' },
  { key: 'InConsolidation', label: '4. Đang gom kiện TQ-VN' },
  { key: 'Completed', label: '5. Hoàn tất nhập kho VN' }
];

function poStepIndex(status) {
  const idx = PO_STEPS.findIndex((s) => s.key.toLowerCase() === String(status || '').toLowerCase());
  return idx >= 0 ? idx : 0;
}

export default function ProcurementPoPage({ notify }) {
  const [data, setData] = useState({ summary: {}, ropSuggestions: [], purchaseOrders: [], rmbLedger: [], consolidationParcels: [] });
  const [loading, setLoading] = useState(true);
  const [ropPage, setRopPage] = useState(1);
  const [ropSize, setRopSize] = useState(10);

  // Full-Page Workspace state: 'list' | 'detail-po' | 'create-po' | 'create-parcel'
  const [viewMode, setViewMode] = useState('list');
  const [selectedPoId, setSelectedPoId] = useState(null);
  const [detailTab, setDetailTab] = useState('po'); // 'po' | 'rmb' | 'parcels'
  const [advanceForm, setAdvanceForm] = useState({ order1688Ref: '', lockedRateVnd: 3595 });

  const [poForm, setPoForm] = useState({
    skuCode: 'OFF-LIGHTBAR-PRO',
    productName: 'Đèn treo màn hình chống chói',
    supplierCode: 'SUP-1688-SZ01',
    supplierName: 'Xưởng Quang Điện Thâm Quyến 1688',
    quantityOrdered: 120,
    unitPriceCny: 42.5,
    spotRateVnd: 3550,
    lockedRateVnd: 3595,
    paymentTerms: '30% cọc Alipay / 70% xuất xưởng'
  });

  const [rmbForm, setRmbForm] = useState({
    trancheLabel: 'Thanh toán 70% xuất xưởng 1688',
    paymentChannel: 'Alipay Đại lý',
    amountCny: '',
    spotRateVnd: 3550,
    lockedRateVnd: 3595,
    serviceFeeVnd: 150000
  });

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

  const pos = data.purchaseOrders || [];
  const rmbLedger = data.rmbLedger || [];
  const parcels = data.consolidationParcels || [];
  const rops = data.ropSuggestions || [];

  const pagedRops = useMemo(() => {
    const start = (ropPage - 1) * ropSize;
    return rops.slice(start, start + ropSize);
  }, [rops, ropPage, ropSize]);

  const activePo = useMemo(
    () => pos.find((p) => p.id === selectedPoId) || null,
    [pos, selectedPoId]
  );

  const poRmbEntries = useMemo(
    () => (activePo ? rmbLedger.filter((r) => String(r.poCode).toUpperCase() === String(activePo.poCode).toUpperCase()) : []),
    [activePo, rmbLedger]
  );

  const poParcels = useMemo(
    () => (activePo ? parcels.filter((c) => String(c.poCode).toUpperCase() === String(activePo.poCode).toUpperCase()) : []),
    [activePo, parcels]
  );

  const openPoDetail = useCallback((po, initialTab = 'po') => {
    if (!po) return;
    setSelectedPoId(po.id);
    setDetailTab(initialTab);
    setAdvanceForm({
      order1688Ref: po.order1688Ref || '',
      lockedRateVnd: po.lockedRateVnd || 3595
    });
    setRmbForm((prev) => ({
      ...prev,
      amountCny: String(Math.round((Number(po.totalCny || 0) * 0.7) * 100) / 100),
      spotRateVnd: po.spotRateVnd || 3550,
      lockedRateVnd: po.lockedRateVnd || 3595
    }));
    setParcelForm((prev) => ({
      ...prev,
      poCode: po.poCode
    }));
    setViewMode('detail-po');
  }, []);

  const openCreatePoWithRop = useCallback((ropItem) => {
    if (ropItem) {
      setPoForm({
        skuCode: ropItem.skuCode || '',
        productName: ropItem.productName || '',
        supplierCode: 'SUP-1688',
        supplierName: ropItem.supplierName || '',
        quantityOrdered: ropItem.suggestedPoQty > 0 ? ropItem.suggestedPoQty : 100,
        unitPriceCny: ropItem.factoryPriceCny || 35,
        spotRateVnd: 3550,
        lockedRateVnd: 3595,
        paymentTerms: '30% cọc Alipay / 70% xuất xưởng'
      });
    }
    setViewMode('create-po');
  }, []);

  async function handleCreatePoSubmit(e) {
    e.preventDefault();
    try {
      const created = await api.createPurchaseOrder({
        skuCode: poForm.skuCode,
        productName: poForm.productName,
        supplierCode: poForm.supplierCode,
        supplierName: poForm.supplierName,
        quantityOrdered: Number(poForm.quantityOrdered) || 100,
        unitPriceCny: Number(poForm.unitPriceCny) || 30,
        spotRateVnd: Number(poForm.spotRateVnd) || 3550,
        lockedRateVnd: Number(poForm.lockedRateVnd) || 3595
      });
      notify?.(`Đã tạo PO ${created?.poCode || ''} đặt xưởng cho ${poForm.skuCode}.`, 'ok');
      await load();
      if (created?.id) {
        setSelectedPoId(created.id);
        setDetailTab('po');
        setAdvanceForm({ order1688Ref: created.order1688Ref || '', lockedRateVnd: created.lockedRateVnd || 3595 });
        setParcelForm((prev) => ({ ...prev, poCode: created.poCode }));
        setViewMode('detail-po');
      } else {
        setViewMode('list');
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleQuickCreatePoFromRop(item) {
    try {
      const created = await api.createPurchaseOrder({
        skuCode: item.skuCode,
        productName: item.productName,
        supplierName: item.supplierName,
        quantityOrdered: item.suggestedPoQty > 0 ? item.suggestedPoQty : 100,
        unitPriceCny: item.factoryPriceCny,
        spotRateVnd: 3550,
        lockedRateVnd: 3595
      });
      notify?.(`Đã tạo nhanh PO ${created?.poCode || ''} cho ${item.skuCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleAdvancePo(po, customPayload = null) {
    try {
      await api.advancePurchaseOrder(po.id, customPayload || {
        order1688Ref: po.order1688Ref || '',
        lockedRateVnd: Number(po.lockedRateVnd) || 3595
      });
      notify?.(`Đã cập nhật bước tiếp theo cho ${po.poCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleRecordRmb(e) {
    e.preventDefault();
    if (!activePo) return;
    try {
      await api.recordRmbPayment(activePo.id, {
        trancheLabel: rmbForm.trancheLabel,
        paymentChannel: rmbForm.paymentChannel,
        amountCny: Number(rmbForm.amountCny) || 0,
        spotRateVnd: Number(rmbForm.spotRateVnd) || activePo.spotRateVnd,
        lockedRateVnd: Number(rmbForm.lockedRateVnd) || activePo.lockedRateVnd,
        serviceFeeVnd: Number(rmbForm.serviceFeeVnd) || 0
      });
      notify?.(`Đã ghi nhận đợt thanh toán RMB cho ${activePo.poCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleCreateParcel(e, stayInPoDetail = false) {
    e.preventDefault();
    try {
      const targetPoCode = stayInPoDetail && activePo ? activePo.poCode : parcelForm.poCode;
      const created = await api.createConsolidationParcel({
        ...parcelForm,
        poCode: targetPoCode,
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
      if (!stayInPoDetail) {
        const linked = pos.find((p) => p.poCode === targetPoCode);
        if (linked) {
          openPoDetail(linked, 'parcels');
        } else {
          setViewMode('list');
        }
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleExportPoPdf(po) {
    try {
      const rows = [
        ['Mã PO', po.poCode],
        ['SKU & Sản phẩm', `${po.skuCode} — ${po.productName}`],
        ['Xưởng 1688', `${po.supplierName} (${po.supplierCode || 'SUP-1688'})`],
        ['Mã đơn 1688', po.order1688Ref || 'Chưa cập nhật'],
        ['Số lượng × Đơn giá', `${po.quantityOrdered} sp × ${po.unitPriceCny} ¥ = ${po.totalCny} ¥`],
        ['Tỷ giá Spot / Khóa', `${po.spotRateVnd}đ → ${po.lockedRateVnd}đ / ¥`],
        ['Dự toán Landed Cost / sp', fmtMoney(po.forecastLandedCostVnd)],
        ['Trạng thái & Phê duyệt', `${po.status} (${po.approverRole || 'SOURCING'})`]
      ];
      await api.export.tablePdf({
        title: `Đơn đặt xưởng 1688 — ${po.poCode}`,
        subtitle: `SKU ${po.skuCode} · ${po.supplierName}`,
        fileName: `DropshipOpsVN-${po.poCode}`,
        columns: ['Hạng mục', 'Thông số chi tiết'],
        rows
      }, `DropshipOpsVN-${po.poCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không xuất được PDF PO.', 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'Thu mua PO 1688 & Gom kiện TQ-VN',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('procurement'), 'DropshipOpsVN-Procurement-PO.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('procurement'), 'DropshipOpsVN-Procurement-PO.pdf')
  }), []);

  // ── FULL-PAGE CREATE PO WORKSPACE ──────────────────────────────────────────
  if (viewMode === 'create-po') {
    const estTotalCny = (Number(poForm.quantityOrdered) || 0) * (Number(poForm.unitPriceCny) || 0);
    const estTotalVnd = estTotalCny * (Number(poForm.lockedRateVnd) || 3595);
    const estFxVar = estTotalCny * ((Number(poForm.lockedRateVnd) || 0) - (Number(poForm.spotRateVnd) || 0));
    const estUnitLanded = Math.round((Number(poForm.unitPriceCny) || 0) * (Number(poForm.lockedRateVnd) || 3595) * 1.18);
    const needsOwnerApproval = estTotalVnd > 20_000_000;

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="Thu mua PO & Gom kiện TQ-VN"
          documentLabel="Tạo PO đặt xưởng 1688 mới"
          title="Lập Đơn Đặt Xưởng 1688 (PO) & Khóa Tỷ Giá RMB"
          subtitle="Khai báo đầy đủ SKU, xưởng 1688, sản lượng, đơn giá RMB và tỷ giá khóa Alipay để tự động kiểm tra ngưỡng duyệt Owner (>20tr) và tính Landed Cost."
          badges={(
            <>
              <span className="badge primary">PO 1688 Full-Page Create</span>
              <span className={`badge ${needsOwnerApproval ? 'warning' : 'success'}`}>
                {needsOwnerApproval ? 'Ngưỡng >20tr · Chờ Owner duyệt' : 'Dưới 20tr · Sourcing duyệt ngay'}
              </span>
            </>
          )}
          onBack={() => setViewMode('list')}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Tổng tiền hàng (CNY)" value={`${estTotalCny.toLocaleString('vi-VN')} ¥`} sub={`${poForm.quantityOrdered} sp × ${poForm.unitPriceCny} ¥`} iconName="calculator" />
          <KpiCard label="Quy đổi VNĐ (Tỷ giá khóa)" value={fmtMoney(estTotalVnd)} sub={`Tỷ giá khóa ${poForm.lockedRateVnd}đ/¥`} iconName="wallet" tone="ok" />
          <KpiCard label="Chênh lệch FX dự kiến" value={fmtMoney(estFxVar)} sub={`Spot ${poForm.spotRateVnd}đ → Khóa ${poForm.lockedRateVnd}đ`} iconName="trendingUp" tone="info" />
          <KpiCard label="Dự toán Landed Cost / sp" value={fmtMoney(estUnitLanded)} sub="Bao gồm 18% cước & thông quan dự kiến" iconName="package" tone="warn" />
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title"><Icon name="store" size={16} /> Thông tin Xưởng 1688, SKU &amp; Điều khoản Tỷ giá</h3>
          </div>
          <form onSubmit={handleCreatePoSubmit} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <label className="field">
                <span>Mã SKU *</span>
                <input className="input" required value={poForm.skuCode} onChange={(e) => setPoForm({ ...poForm, skuCode: e.target.value })} placeholder="VD: OFF-LIGHTBAR-PRO" />
              </label>
              <label className="field">
                <span>Tên sản phẩm</span>
                <input className="input" value={poForm.productName} onChange={(e) => setPoForm({ ...poForm, productName: e.target.value })} placeholder="Tên sản phẩm tiếng Việt" />
              </label>
              <label className="field">
                <span>Mã xưởng (Supplier Code)</span>
                <input className="input" value={poForm.supplierCode} onChange={(e) => setPoForm({ ...poForm, supplierCode: e.target.value })} placeholder="VD: SUP-1688-SZ01" />
              </label>
              <label className="field">
                <span>Tên xưởng 1688 / NCC *</span>
                <input className="input" required value={poForm.supplierName} onChange={(e) => setPoForm({ ...poForm, supplierName: e.target.value })} />
              </label>
              <label className="field">
                <span>Số lượng đặt (sp) *</span>
                <input type="number" min={1} className="input" required value={poForm.quantityOrdered} onChange={(e) => setPoForm({ ...poForm, quantityOrdered: e.target.value })} />
              </label>
              <label className="field">
                <span>Đơn giá xưởng (¥ / sp) *</span>
                <input type="number" step="0.01" min={0.1} className="input" required value={poForm.unitPriceCny} onChange={(e) => setPoForm({ ...poForm, unitPriceCny: e.target.value })} />
              </label>
              <label className="field">
                <span>Tỷ giá Spot tham chiếu (VNĐ/¥)</span>
                <input type="number" className="input" value={poForm.spotRateVnd} onChange={(e) => setPoForm({ ...poForm, spotRateVnd: e.target.value })} />
              </label>
              <label className="field">
                <span>Tỷ giá Khóa Alipay (VNĐ/¥)</span>
                <input type="number" className="input" value={poForm.lockedRateVnd} onChange={(e) => setPoForm({ ...poForm, lockedRateVnd: e.target.value })} />
              </label>
              <label className="field" style={{ gridColumn: '1 / -1' }}>
                <span>Điều khoản thanh toán &amp; ghi chú đặt xưởng</span>
                <input className="input" value={poForm.paymentTerms} onChange={(e) => setPoForm({ ...poForm, paymentTerms: e.target.value })} />
              </label>
            </div>

            <div className="row" style={{ justifyContent: 'flex-end', gap: 10, paddingTop: 10, borderTop: '1px solid #f1f5f9' }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy &amp; Quay lại</button>
              <button type="submit" className="btn primary">
                <Icon name="checkCircle" size={14} /> Tạo PO Đặt Xưởng 1688
              </button>
            </div>
          </form>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE CREATE CONSOLIDATION PARCEL WORKSPACE ────────────────────────
  if (viewMode === 'create-parcel') {
    const volKg = Math.round(((Number(parcelForm.lengthCm) * Number(parcelForm.widthCm) * Number(parcelForm.heightCm)) / 6000) * 1000) / 1000;
    const chgKg = Math.max(Number(parcelForm.actualWeightKg) || 0, volKg);
    const estFreight = Math.round(chgKg * 35000);

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="Thu mua PO & Gom kiện TQ-VN"
          documentLabel="Gom kiện TQ-VN mới"
          title="Tạo Kiện Gom TQ-VN & Phân Bổ Landed Cost (C/O Form E)"
          subtitle="Tính tự động cân nặng quy đổi thể tích (L×W×H/6000), so sánh cân thực, chọn chính ngạch C/O Form E (0% NK) và phát hiện lệch vốn >5%."
          badges={(
            <>
              <span className="badge info">Consolidation Builder</span>
              <span className={`badge ${parcelForm.hasCoFormE ? 'success' : 'warning'}`}>
                {parcelForm.hasCoFormE ? 'Chính ngạch C/O Form E (0% NK)' : 'Tiểu ngạch (Thuế/Phụ phí 18%)'}
              </span>
            </>
          )}
          onBack={() => setViewMode('list')}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Cân thực tế" value={`${parcelForm.actualWeightKg} kg`} sub="Cân tại kho gom TQ" iconName="package" />
          <KpiCard label="Cân quy đổi (L×W×H/6000)" value={`${volKg} kg`} sub={`${parcelForm.lengthCm}×${parcelForm.widthCm}×${parcelForm.heightCm} cm`} iconName="layers" tone="info" />
          <KpiCard label="Trọng lượng tính cước" value={`${chgKg} kg`} sub={volKg > Number(parcelForm.actualWeightKg) ? 'Tính theo thể tích (hàng cồng kềnh)' : 'Tính theo cân nặng thực'} iconName="calculator" tone="warn" />
          <KpiCard label="Dự toán cước quốc tế" value={fmtMoney(estFreight)} sub="Đơn giá tham chiếu 35.000đ/kg" iconName="wallet" tone="ok" />
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title"><Icon name="package" size={16} /> Thông số Kiện gom &amp; Phương pháp phân bổ</h3>
          </div>
          <form onSubmit={(e) => handleCreateParcel(e, false)} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <label className="field">
                <span>Mã PO liên kết *</span>
                <select className="input" value={parcelForm.poCode} onChange={(e) => setParcelForm({ ...parcelForm, poCode: e.target.value })}>
                  {pos.length === 0 && <option value="">— Chưa có PO khả dụng —</option>}
                  {pos.map((p) => <option key={p.poCode} value={p.poCode}>{p.poCode} — {p.skuCode} ({p.quantityOrdered} sp)</option>)}
                </select>
              </label>
              <label className="field">
                <span>Mã vận đơn nội địa TQ (SF/ZTO/YTO)</span>
                <input className="input" required value={parcelForm.cnWaybillCodes} onChange={(e) => setParcelForm({ ...parcelForm, cnWaybillCodes: e.target.value })} />
              </label>
              <label className="field">
                <span>Kho gom đầu Trung Quốc</span>
                <input className="input" value={parcelForm.warehouseHub} onChange={(e) => setParcelForm({ ...parcelForm, warehouseHub: e.target.value })} />
              </label>
              <label className="field">
                <span>Cân nặng thực (kg)</span>
                <input type="number" step="0.1" className="input" value={parcelForm.actualWeightKg} onChange={(e) => setParcelForm({ ...parcelForm, actualWeightKg: e.target.value })} />
              </label>
              <label className="field">
                <span>Dài (cm)</span>
                <input type="number" className="input" value={parcelForm.lengthCm} onChange={(e) => setParcelForm({ ...parcelForm, lengthCm: e.target.value })} />
              </label>
              <label className="field">
                <span>Rộng (cm)</span>
                <input type="number" className="input" value={parcelForm.widthCm} onChange={(e) => setParcelForm({ ...parcelForm, widthCm: e.target.value })} />
              </label>
              <label className="field">
                <span>Cao (cm)</span>
                <input type="number" className="input" value={parcelForm.heightCm} onChange={(e) => setParcelForm({ ...parcelForm, heightCm: e.target.value })} />
              </label>
              <label className="field">
                <span>Phương pháp phân bổ Landed Cost</span>
                <select className="input" value={parcelForm.allocationMethod} onChange={(e) => setParcelForm({ ...parcelForm, allocationMethod: e.target.value })}>
                  <option value="BY_CHARGEABLE_WEIGHT">BY_CHARGEABLE_WEIGHT (Theo kg tính cước)</option>
                  <option value="BY_VOLUME_CBM">BY_VOLUME_CBM (Theo thể tích CBM)</option>
                  <option value="BY_FOB_VALUE">BY_FOB_VALUE (Theo giá trị FOB)</option>
                </select>
              </label>
            </div>
            <label className="row" style={{ gap: 8, cursor: 'pointer', fontSize: 13 }}>
              <input
                type="checkbox"
                checked={parcelForm.hasCoFormE}
                onChange={(e) => setParcelForm({ ...parcelForm, hasCoFormE: e.target.checked })}
              />
              <span><strong>Áp dụng C/O Form E chính ngạch</strong> (Thuế NK ưu đãi 0% · Chỉ chịu VAT 8% thay vì phụ phí tiểu ngạch 18%)</span>
            </label>
            <div className="row" style={{ justifyContent: 'flex-end', gap: 10, paddingTop: 10, borderTop: '1px solid #f1f5f9' }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy &amp; Quay lại</button>
              <button type="submit" className="btn primary">
                <Icon name="package" size={14} /> Gom kiện &amp; Tính phân bổ Landed Cost
              </button>
            </div>
          </form>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE PO DETAIL WORKSPACE (3 TABS) ─────────────────────────────────
  if (viewMode === 'detail-po' && activePo) {
    const curStepIdx = poStepIndex(activePo.status);
    const paidCny = poRmbEntries.reduce((acc, r) => acc + Number(r.amountCny || 0), 0);
    const totalPoVnd = Number(activePo.totalCny || 0) * Number(activePo.lockedRateVnd || 3595);
    const totalFxVar = poRmbEntries.reduce((acc, r) => acc + Number(r.fxVarianceVnd || 0), 0);
    const hasAlertParcel = poParcels.some((p) => p.hasVarianceAlert);

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="Thu mua PO & Gom kiện TQ-VN"
          documentLabel={activePo.poCode}
          title={`${activePo.poCode} · ${activePo.skuCode} — ${activePo.productName}`}
          subtitle={`Xưởng 1688: ${activePo.supplierName} (${activePo.supplierCode || 'SUP-1688'}) · Mã đơn 1688: ${activePo.order1688Ref || 'Chưa gắn mã'} · Cập nhật: ${fmtDate(activePo.updatedAtUtc)}`}
          badges={(
            <>
              <span className={`badge ${activePo.status === 'Completed' ? 'success' : 'primary'}`}>{activePo.status}</span>
              <span className="badge info">Duyệt bởi: {activePo.approverRole || 'SOURCING'}</span>
              {hasAlertParcel && <span className="badge danger">Cảnh báo lệch Landed Cost &gt;5%</span>}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
              <button type="button" className="btn ghost sm" onClick={() => handleExportPoPdf(activePo)}><Icon name="printer" size={14} /> In / PDF PO</button>
              {activePo.status !== 'Completed' && (
                <button
                  type="button"
                  className="btn primary sm"
                  onClick={() => handleAdvancePo(activePo, { order1688Ref: advanceForm.order1688Ref, lockedRateVnd: Number(advanceForm.lockedRateVnd) || activePo.lockedRateVnd })}
                >
                  <Icon name="arrowRight" size={14} /> Chuyển bước tiếp
                </button>
              )}
            </>
          )}
        />

        {/* Visual PO Workflow Stepper */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div style={{ fontSize: 12, fontWeight: 700, color: '#475569', textTransform: 'uppercase', marginBottom: 10 }}>
            Tiến trình Đơn đặt xưởng 1688 (5 bước khép kín)
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 8 }}>
            {PO_STEPS.map((st, idx) => {
              const done = idx < curStepIdx;
              const current = idx === curStepIdx;
              return (
                <div
                  key={st.key}
                  style={{
                    padding: '10px 12px',
                    borderRadius: 10,
                    border: `1.5px solid ${current ? '#00703c' : (done ? '#a7f3d0' : '#e2e8f0')}`,
                    background: current ? '#ecfdf5' : (done ? '#f0fdf4' : '#f8fafc'),
                    color: current ? '#065f46' : (done ? '#047857' : '#64748b'),
                    fontSize: 12.5,
                    fontWeight: current ? 700 : 600
                  }}
                >
                  <div className="row" style={{ gap: 6 }}>
                    <Icon name={done || current ? 'checkCircle' : 'clock'} size={14} />
                    <span>{st.label}</span>
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        {/* KPI Strip */}
        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Tổng giá trị PO (CNY)" value={`${Number(activePo.totalCny || 0).toLocaleString('vi-VN')} ¥`} sub={`${activePo.quantityOrdered} sp × ${activePo.unitPriceCny} ¥`} iconName="store" />
          <KpiCard label="Quy đổi & Khóa tỷ giá" value={fmtMoney(totalPoVnd)} sub={`Spot ${activePo.spotRateVnd}đ → Khóa ${activePo.lockedRateVnd}đ`} iconName="wallet" tone="ok" />
          <KpiCard label="Đã thanh toán Alipay/RMB" value={`${paidCny.toLocaleString('vi-VN')} ¥`} sub={`${poRmbEntries.length} đợt · Lệch FX ${fmtMoney(totalFxVar)}`} iconName="trendingUp" tone="info" />
          <KpiCard label="Dự toán Landed Cost / sp" value={fmtMoney(activePo.forecastLandedCostVnd)} sub={`${poParcels.length} kiện gom TQ-VN`} iconName="package" tone={hasAlertParcel ? 'warn' : 'brand'} />
        </div>

        {/* 3 Structured Tabs */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="pill-tabs" role="tablist" style={{ marginBottom: 16 }}>
            <button type="button" role="tab" aria-selected={detailTab === 'po'} className={`pill-tab ${detailTab === 'po' ? 'active' : ''}`} onClick={() => setDetailTab('po')}>
              <Icon name="store" size={14} /> 1. Chi tiết PO &amp; Xưởng 1688
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'rmb'} className={`pill-tab ${detailTab === 'rmb' ? 'active' : ''}`} onClick={() => setDetailTab('rmb')}>
              <Icon name="wallet" size={14} /> 2. Sổ thanh toán RMB / Alipay ({poRmbEntries.length})
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'parcels'} className={`pill-tab ${detailTab === 'parcels' ? 'active' : ''}`} onClick={() => setDetailTab('parcels')}>
              <Icon name="package" size={14} /> 3. Kiện gom &amp; Landed Cost ({poParcels.length})
            </button>
          </div>

          {detailTab === 'po' && (
            <div style={{ display: 'grid', gap: 16 }}>
              <div className="angle-grid-2">
                <div className="drawer-section">
                  <div className="drawer-section-title">Thông tin Đơn hàng &amp; Xưởng 1688</div>
                  <div className="kv-grid">
                    <div><div className="kv-label">Mã PO</div><div className="kv-val mono">{activePo.poCode}</div></div>
                    <div><div className="kv-label">Trạng thái</div><div className="kv-val">{activePo.status}</div></div>
                    <div><div className="kv-label">SKU</div><div className="kv-val mono">{activePo.skuCode}</div></div>
                    <div><div className="kv-label">Sản phẩm</div><div className="kv-val">{activePo.productName}</div></div>
                    <div><div className="kv-label">Xưởng cung ứng</div><div className="kv-val">{activePo.supplierName}</div></div>
                    <div><div className="kv-label">Mã xưởng</div><div className="kv-val mono">{activePo.supplierCode || 'SUP-1688'}</div></div>
                    <div><div className="kv-label">Mã đơn 1688</div><div className="kv-val mono">{activePo.order1688Ref || 'Chưa đặt trên 1688'}</div></div>
                    <div><div className="kv-label">Cấp phê duyệt</div><div className="kv-val">{activePo.approverRole}</div></div>
                  </div>
                </div>

                <div className="drawer-section">
                  <div className="drawer-section-title">Cấu trúc Giá vốn &amp; Điều chỉnh Tỷ giá Khóa</div>
                  <div className="kv-grid" style={{ marginBottom: 12 }}>
                    <div><div className="kv-label">Số lượng đặt</div><div className="kv-val tnum">{activePo.quantityOrdered} sản phẩm</div></div>
                    <div><div className="kv-label">Đơn giá xuất xưởng</div><div className="kv-val tnum">{activePo.unitPriceCny} ¥ / sp</div></div>
                    <div><div className="kv-label">Tỷ giá Spot</div><div className="kv-val tnum">{activePo.spotRateVnd} đ/¥</div></div>
                    <div><div className="kv-label">Tỷ giá Khóa Alipay</div><div className="kv-val tnum" style={{ color: '#00703c' }}>{activePo.lockedRateVnd} đ/¥</div></div>
                  </div>
                  <div style={{ padding: 12, borderRadius: 8, background: '#fff', border: '1px solid #e2e8f0', display: 'grid', gap: 10 }}>
                    <div style={{ fontSize: 12.5, fontWeight: 700 }}>Cập nhật mã đơn 1688 &amp; Chuyển bước PO</div>
                    <div className="form-grid">
                      <label className="field">
                        <span>Mã tham chiếu 1688</span>
                        <input className="input" value={advanceForm.order1688Ref} onChange={(e) => setAdvanceForm({ ...advanceForm, order1688Ref: e.target.value })} placeholder="VD: 1688-261212-8891" />
                      </label>
                      <label className="field">
                        <span>Tỷ giá Khóa Alipay (đ/¥)</span>
                        <input type="number" className="input" value={advanceForm.lockedRateVnd} onChange={(e) => setAdvanceForm({ ...advanceForm, lockedRateVnd: e.target.value })} />
                      </label>
                    </div>
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button
                        type="button"
                        className="btn primary sm"
                        disabled={activePo.status === 'Completed'}
                        onClick={() => handleAdvancePo(activePo, { order1688Ref: advanceForm.order1688Ref, lockedRateVnd: Number(advanceForm.lockedRateVnd) || activePo.lockedRateVnd })}
                      >
                        <Icon name="arrowRight" size={14} /> {activePo.status === 'Completed' ? 'PO đã hoàn tất' : 'Lưu & Chuyển bước tiếp theo'}
                      </button>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          )}

          {detailTab === 'rmb' && (
            <div style={{ display: 'grid', gap: 16 }}>
              <div className="drawer-section">
                <div className="drawer-section-title">Ghi nhận đợt thanh toán RMB / Alipay mới cho {activePo.poCode}</div>
                <form onSubmit={handleRecordRmb} className="form-grid">
                  <label className="field"><span>Đợt thanh toán</span><input className="input" required value={rmbForm.trancheLabel} onChange={(e) => setRmbForm({ ...rmbForm, trancheLabel: e.target.value })} /></label>
                  <label className="field"><span>Kênh thanh toán</span>
                    <select className="input" value={rmbForm.paymentChannel} onChange={(e) => setRmbForm({ ...rmbForm, paymentChannel: e.target.value })}>
                      <option>Alipay Đại lý</option><option>Chuyển khoản ngân hàng TQ</option><option>WeChat Pay Xưởng</option><option>TT Chính ngạch USD/CNY</option>
                    </select>
                  </label>
                  <label className="field"><span>Số tiền (CNY ¥)</span><input type="number" step="0.01" className="input" required value={rmbForm.amountCny} onChange={(e) => setRmbForm({ ...rmbForm, amountCny: e.target.value })} /></label>
                  <label className="field"><span>Tỷ giá Spot (đ/¥)</span><input type="number" className="input" value={rmbForm.spotRateVnd} onChange={(e) => setRmbForm({ ...rmbForm, spotRateVnd: e.target.value })} /></label>
                  <label className="field"><span>Tỷ giá Khóa (đ/¥)</span><input type="number" className="input" value={rmbForm.lockedRateVnd} onChange={(e) => setRmbForm({ ...rmbForm, lockedRateVnd: e.target.value })} /></label>
                  <label className="field"><span>Phí dịch vụ thanh toán hộ (VNĐ)</span><input type="number" className="input" value={rmbForm.serviceFeeVnd} onChange={(e) => setRmbForm({ ...rmbForm, serviceFeeVnd: e.target.value })} /></label>
                  <div className="row" style={{ alignItems: 'flex-end' }}>
                    <button type="submit" className="btn primary sm"><Icon name="plus" size={14} /> Ghi sổ RMB</button>
                  </div>
                </form>
              </div>

              <div className="table-wrap">
                <table className="ops-table" data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Đợt thanh toán</th>
                      <th>Kênh Alipay / Ngân hàng</th>
                      <th>Số tiền (CNY)</th>
                      <th>Tỷ giá Spot → Khóa</th>
                      <th>Phí dịch vụ</th>
                      <th>Chênh lệch FX (VNĐ)</th>
                      <th>Thời gian trả</th>
                    </tr>
                  </thead>
                  <tbody>
                    {poRmbEntries.length === 0 && (
                      <tr><td colSpan={7} className="muted center">Chưa có giao dịch RMB nào cho {activePo.poCode}. Khi chuyển bước sang Ordered1688 hệ thống sẽ tự tạo đợt cọc 30%, hoặc ghi nhận thủ công ở trên.</td></tr>
                    )}
                    {poRmbEntries.map((r) => (
                      <tr key={r.id}>
                        <td><strong>{r.trancheLabel}</strong></td>
                        <td><span className="badge info">{r.paymentChannel}</span></td>
                        <td className="tnum"><strong>{Number(r.amountCny || 0).toLocaleString('vi-VN')} ¥</strong></td>
                        <td className="tnum">{r.spotRateVnd}đ → <strong>{r.lockedRateVnd}đ</strong></td>
                        <td className="tnum">{fmtMoney(r.serviceFeeVnd)}</td>
                        <td className="tnum"><span className={`badge ${r.fxVarianceVnd > 0 ? 'warning' : 'success'}`}>{fmtMoney(r.fxVarianceVnd)}</span></td>
                        <td className="muted" style={{ fontSize: 12 }}>{fmtDate(r.paidAtUtc)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          {detailTab === 'parcels' && (
            <div style={{ display: 'grid', gap: 16 }}>
              {hasAlertParcel && (
                <div style={{ padding: '12px 14px', borderRadius: 10, background: '#fef2f2', border: '1px solid #fecaca', color: '#991b1b', fontSize: 13 }}>
                  <strong>Cảnh báo Landed Cost lệch &gt; 5%:</strong> Có kiện gom thuộc {activePo.poCode} vượt ngưỡng sai lệch 5% so với dự toán ban đầu. Hệ thống đã ghi nhận cảnh báo vào Exception Inbox &amp; đề xuất chạy lại Margin Guard.
                </div>
              )}

              <div className="drawer-section">
                <div className="drawer-section-title">Gom kiện mới cho {activePo.poCode} (C/O Form E &amp; L×W×H/6000)</div>
                <form onSubmit={(e) => handleCreateParcel(e, true)} className="form-grid">
                  <label className="field"><span>Vận đơn nội địa TQ</span><input className="input" value={parcelForm.cnWaybillCodes} onChange={(e) => setParcelForm({ ...parcelForm, cnWaybillCodes: e.target.value })} /></label>
                  <label className="field"><span>Kho gom TQ</span><input className="input" value={parcelForm.warehouseHub} onChange={(e) => setParcelForm({ ...parcelForm, warehouseHub: e.target.value })} /></label>
                  <label className="field"><span>Kg thực</span><input type="number" step="0.1" className="input" value={parcelForm.actualWeightKg} onChange={(e) => setParcelForm({ ...parcelForm, actualWeightKg: e.target.value })} /></label>
                  <label className="field"><span>Dài × Rộng × Cao (cm)</span>
                    <div className="row" style={{ gap: 4, flexWrap: 'nowrap' }}>
                      <input type="number" className="input" value={parcelForm.lengthCm} onChange={(e) => setParcelForm({ ...parcelForm, lengthCm: e.target.value })} />
                      <input type="number" className="input" value={parcelForm.widthCm} onChange={(e) => setParcelForm({ ...parcelForm, widthCm: e.target.value })} />
                      <input type="number" className="input" value={parcelForm.heightCm} onChange={(e) => setParcelForm({ ...parcelForm, heightCm: e.target.value })} />
                    </div>
                  </label>
                  <label className="field"><span>Phương pháp phân bổ</span>
                    <select className="input" value={parcelForm.allocationMethod} onChange={(e) => setParcelForm({ ...parcelForm, allocationMethod: e.target.value })}>
                      <option value="BY_CHARGEABLE_WEIGHT">BY_CHARGEABLE_WEIGHT</option>
                      <option value="BY_VOLUME_CBM">BY_VOLUME_CBM</option>
                      <option value="BY_FOB_VALUE">BY_FOB_VALUE</option>
                    </select>
                  </label>
                  <label className="field"><span>Hình thức thông quan</span>
                    <select className="input" value={parcelForm.hasCoFormE ? 'true' : 'false'} onChange={(e) => setParcelForm({ ...parcelForm, hasCoFormE: e.target.value === 'true' })}>
                      <option value="true">Chính ngạch C/O Form E (0% NK)</option>
                      <option value="false">Tiểu ngạch (18% phụ phí)</option>
                    </select>
                  </label>
                  <div className="row" style={{ alignItems: 'flex-end' }}>
                    <button type="submit" className="btn primary sm"><Icon name="package" size={14} /> Gom kiện &amp; Tính vốn</button>
                  </div>
                </form>
              </div>

              <div className="table-wrap">
                <table className="ops-table" data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Mã kiện</th>
                      <th>Vận đơn TQ &amp; Kho</th>
                      <th>Thực / Quy đổi (/6000) / Tính cước</th>
                      <th>Cước QT &amp; C/O Form E</th>
                      <th>Vốn phân bổ vs Dự toán</th>
                      <th>Sai lệch %</th>
                    </tr>
                  </thead>
                  <tbody>
                    {poParcels.length === 0 && (
                      <tr><td colSpan={6} className="muted center">Chưa có kiện gom nào cho PO {activePo.poCode}.</td></tr>
                    )}
                    {poParcels.map((c) => (
                      <tr key={c.id}>
                        <td><strong>{c.parcelCode}</strong><div className="muted" style={{ fontSize: 11 }}>{c.allocationMethod}</div></td>
                        <td><div>{c.cnWaybillCodes}</div><div className="muted" style={{ fontSize: 11 }}>{c.warehouseHub} · {c.status}</div></td>
                        <td className="tnum">{c.actualWeightKg}kg / {c.volumetricWeightKg}kg → <strong>{c.chargeableWeightKg}kg</strong></td>
                        <td>
                          <div className="tnum">{fmtMoney(c.totalIntlFreightVnd)}</div>
                          <span className={`badge ${c.hasCoFormE ? 'success' : 'warning'}`}>{c.hasCoFormE ? 'C/O Form E (0%)' : 'Tiểu ngạch'}</span>
                        </td>
                        <td className="tnum"><strong>{fmtMoney(c.allocatedUnitLandedCostVnd)}</strong> / {fmtMoney(c.forecastUnitLandedCostVnd)}</td>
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
          )}
        </div>
      </div>
    );
  }

  // ── DEFAULT LIST VIEW ──────────────────────────────────────────────────────
  return (
    <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
      <div className="card">
        <div className="card-header" style={{ marginBottom: 0, paddingBottom: 0, borderBottom: 'none' }}>
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Thu mua PO 1688, Khóa tỷ giá RMB &amp; Gom kiện TQ-VN</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Quét điểm đặt lại ROP (Stock + InTransit &lt; SafetyStock), phê duyệt PO, sổ chênh lệch tỷ giá Alipay/RMB &amp; phân bổ Landed Cost theo L×W×H/6000 + C/O Form E. Nhấn vào bất kỳ dòng PO/Kiện nào để mở trang chi tiết toàn màn hình.
            </p>
          </div>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn ghost sm" onClick={() => setViewMode('create-parcel')}><Icon name="package" size={14} /> + Gom kiện TQ-VN</button>
            <button type="button" className="btn primary sm" onClick={() => openCreatePoWithRop(null)}><Icon name="plus" size={14} /> + Tạo PO mới</button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="SKU chạm ngưỡng ROP" value={s.ropAlertCount ?? 0} sub="Cần lên PO bù hàng" iconName="alertTriangle" tone="warn" />
          <KpiCard label="Tổng PO đang chạy" value={s.totalPos ?? 0} sub={`${Number(s.totalPoCny || 0).toLocaleString('vi-VN')} ¥`} iconName="store" />
          <KpiCard label="Chênh lệch tỷ giá RMB" value={fmtMoney(s.totalFxVarianceVnd || 0)} sub="Locked vs Spot" iconName="trendingUp" tone="info" />
          <KpiCard label="Kiện lệch vốn > 5%" value={s.varianceAlertParcels ?? 0} sub="Đẩy cảnh báo Margin Guard" iconName="package" tone="warn" />
        </div>
      </div>

      {/* Purchase Orders */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="store" size={15} /> Đơn đặt xưởng (PO) &amp; Khóa tỷ giá RMB ({pos.length})</h3>
          <span className="muted" style={{ fontSize: 12 }}>Nhấn dòng để mở không gian chi tiết 3 tab (PO · Sổ RMB · Kiện gom)</span>
        </div>
        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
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
              {pos.map((po) => (
                <tr
                  key={po.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openPoDetail(po, 'po'); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openPoDetail(po, 'po'); }}
                >
                  <td><strong className="mono">{po.poCode}</strong></td>
                  <td><div><strong>{po.skuCode}</strong></div><div className="muted" style={{ fontSize: 12 }}>{po.supplierName}</div></td>
                  <td className="tnum">{po.quantityOrdered} × {po.unitPriceCny}¥ = <strong>{po.totalCny}¥</strong></td>
                  <td className="tnum">{po.spotRateVnd}đ → <strong>{po.lockedRateVnd}đ</strong></td>
                  <td className="tnum">{fmtMoney(po.forecastLandedCostVnd)}/sp</td>
                  <td className="mono" style={{ fontSize: 12 }}>{po.order1688Ref || '—'}</td>
                  <td><span className={`badge ${po.status === 'Completed' ? 'success' : 'info'}`}>{po.status}</span></td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openPoDetail(po, 'po')}>Xem chi tiết</button>
                      <button type="button" className="btn primary xs" disabled={po.status === 'Completed'} onClick={() => handleAdvancePo(po)}>Chuyển bước</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Consolidation Parcels Tracker */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="package" size={15} /> Kiện gom TQ-VN &amp; Phân bổ Landed Cost ({parcels.length})</h3>
          <button type="button" className="btn primary xs" onClick={() => setViewMode('create-parcel')}><Icon name="plus" size={13} /> Gom kiện mới</button>
        </div>
        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã kiện</th>
                <th>PO &amp; Vận đơn TQ</th>
                <th>Thực / Quy đổi (/6000) / Tính cước</th>
                <th>C/O Form E</th>
                <th>Vốn phân bổ vs Dự toán</th>
                <th>Sai lệch %</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {parcels.map((c) => {
                const linkedPo = pos.find((p) => String(p.poCode).toUpperCase() === String(c.poCode).toUpperCase());
                return (
                  <tr
                    key={c.id}
                    className="row-clickable"
                    onClick={(e) => { if (!isInteractiveClick(e) && linkedPo) openPoDetail(linkedPo, 'parcels'); }}
                    onDoubleClick={(e) => { if (!isInteractiveClick(e) && linkedPo) openPoDetail(linkedPo, 'parcels'); }}
                  >
                    <td><strong className="mono">{c.parcelCode}</strong><div className="muted" style={{ fontSize: 11 }}>{c.warehouseHub}</div></td>
                    <td><div><strong>{c.poCode}</strong></div><div className="muted" style={{ fontSize: 11 }}>{c.cnWaybillCodes}</div></td>
                    <td className="tnum">{c.actualWeightKg}kg / {c.volumetricWeightKg}kg → <strong>{c.chargeableWeightKg}kg</strong></td>
                    <td><span className={`badge ${c.hasCoFormE ? 'success' : 'warning'}`}>{c.hasCoFormE ? 'C/O Form E (0%)' : 'Tiểu ngạch'}</span></td>
                    <td className="tnum">{fmtMoney(c.allocatedUnitLandedCostVnd)} / {fmtMoney(c.forecastUnitLandedCostVnd)}</td>
                    <td>
                      <span className={`badge ${c.hasVarianceAlert ? 'danger' : 'success'}`}>
                        {c.variancePct > 0 ? `+${c.variancePct}%` : `${c.variancePct}%`} {c.hasVarianceAlert ? '(>5% Alert)' : ''}
                      </span>
                    </td>
                    <td>
                      {linkedPo && (
                        <button type="button" className="btn ghost xs" onClick={() => openPoDetail(linkedPo, 'parcels')}>Xem PO &amp; Kiện</button>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>

      {/* ROP Suggestions Table with Pagination */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="zap" size={15} /> Bộ quét Reorder Point (ROP) — Đề xuất đặt bù hàng tự động</h3>
        </div>
        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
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
                <tr
                  key={r.skuCode}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openCreatePoWithRop(r); }}
                >
                  <td><strong className="mono">{r.skuCode}</strong></td>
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
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openCreatePoWithRop(r)}>Mở form PO</button>
                      <button type="button" className="btn primary xs" onClick={() => handleQuickCreatePoFromRop(r)}>Tạo PO ngay</button>
                    </div>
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
