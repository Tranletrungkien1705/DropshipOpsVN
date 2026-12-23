import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import PaginationBar from '../../components/PaginationBar';
import { DeepFullPageHeader, DeepQrZoomCard, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

function parseComboBom(jsonStr) {
  if (!jsonStr) return [];
  try {
    const parsed = JSON.parse(jsonStr);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export default function OmsDeepWorkspacePage({ notify }) {
  const [data, setData] = useState({ states15: [], summary: {}, orders: [], rescueQueue: [], recentHistories: [] });
  const [loading, setLoading] = useState(true);
  const [stateFilter, setStateFilter] = useState('Tất cả');
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  // Full-Page Workspace state: 'list' | 'detail-order' | 'create-order'
  const [viewMode, setViewMode] = useState('list');
  const [selectedOrderCode, setSelectedOrderCode] = useState(null);
  const [detailTab, setDetailTab] = useState('lines'); // 'lines' | 'timeline' | 'shipping'
  const [rescueNote, setRescueNote] = useState('CSKH đã gọi khách chốt khung giờ giao lại & gửi ZNS bưu tá');
  const [mergeTarget, setMergeTarget] = useState({ primary: 'DH-261204', secondary: 'DH-261212' });

  // Multi-line Create Form state (dynamic lines)
  const [form, setForm] = useState({
    customerName: 'Nguyễn Thanh Hải',
    phone: '0909112233',
    channel: 'Facebook Ads',
    province: 'Cà Mau',
    paymentMethod: 'COD',
    priorReturnCount: 0
  });
  const [draftLines, setDraftLines] = useState([
    { skuCode: 'COMBO-DESK-PRO', productName: 'Combo Bàn làm việc Pro (Lightbar + Stand)', quantity: 1, unitSalePriceVnd: 0 },
    { skuCode: 'TECH-HUB-USB4', productName: 'Hub USB4 8-in-1 Nhôm CNC', quantity: 1, unitSalePriceVnd: 0 }
  ]);

  // Inline line add in detail view
  const [newLineDraft, setNewLineDraft] = useState({ skuCode: 'OFF-LIGHTBAR-PRO', quantity: 1, unitSalePriceVnd: 0 });

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api.getOmsDeep({ state: stateFilter === 'Tất cả' ? '' : stateFilter, q });
      setData(res || { states15: [], summary: {}, orders: [], rescueQueue: [], recentHistories: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được OMS Deep.', 'err');
    } finally {
      setLoading(false);
    }
  }, [stateFilter, q, notify]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => { setPage(1); }, [stateFilter, q, pageSize]);

  const orders = data.orders || [];
  const states15 = data.states15 || [];

  const pagedOrders = useMemo(() => {
    const start = (page - 1) * pageSize;
    return orders.slice(start, start + pageSize);
  }, [orders, page, pageSize]);

  const activeOrder = useMemo(
    () => orders.find((o) => o.orderCode === selectedOrderCode)
      || (data.rescueQueue || []).find((o) => o.orderCode === selectedOrderCode)
      || null,
    [orders, data.rescueQueue, selectedOrderCode]
  );

  const openOrderDetail = useCallback((order, tab = 'lines') => {
    if (!order?.orderCode) return;
    if (!orders.some((o) => o.orderCode === order.orderCode)) {
      setStateFilter('Tất cả');
      setQ('');
    }
    setSelectedOrderCode(order.orderCode);
    setDetailTab(tab);
    setMergeTarget((prev) => ({ ...prev, primary: order.orderCode }));
    setViewMode('detail-order');
  }, [orders]);

  async function handleCreateOrder(e) {
    e.preventDefault();
    try {
      const cleanLines = draftLines
        .filter((l) => String(l.skuCode || '').trim())
        .map((l) => ({
          skuCode: String(l.skuCode).trim(),
          productName: String(l.productName || '').trim(),
          quantity: Math.max(1, Number(l.quantity) || 1),
          unitSalePriceVnd: Number(l.unitSalePriceVnd) || 0
        }));
      if (cleanLines.length === 0) {
        notify?.('Vui lòng nhập ít nhất 1 dòng SKU.', 'err');
        return;
      }
      const created = await api.createMultiLineOrder({
        customerName: form.customerName,
        phone: form.phone,
        channel: form.channel,
        province: form.province,
        paymentMethod: form.paymentMethod,
        priorReturnCount: Number(form.priorReturnCount) || 0,
        lines: cleanLines
      });
      notify?.(`Đã tạo đơn đa dòng ${created?.order?.orderCode || ''} & tự động phân rã Combo BOM + chấm rủi ro COD.`, 'ok');
      setStateFilter('Tất cả');
      setQ('');
      await load();
      if (created?.order?.orderCode) {
        setSelectedOrderCode(created.order.orderCode);
        setDetailTab('lines');
        setViewMode('detail-order');
      } else {
        setViewMode('list');
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleAddLineToActiveOrder(e) {
    e.preventDefault();
    if (!activeOrder || !newLineDraft.skuCode.trim()) return;
    try {
      const existingLines = (activeOrder.lines || []).map((l) => ({
        skuCode: l.skuCode,
        productName: l.productName,
        quantity: l.quantity,
        unitSalePriceVnd: l.unitSalePriceVnd,
        splitGroup: l.splitGroup || 'MAIN'
      }));
      existingLines.push({
        skuCode: newLineDraft.skuCode.trim(),
        productName: '',
        quantity: Math.max(1, Number(newLineDraft.quantity) || 1),
        unitSalePriceVnd: Number(newLineDraft.unitSalePriceVnd) || 0,
        splitGroup: 'MAIN'
      });
      await api.updateOrderLines(activeOrder.orderCode, existingLines);
      notify?.(`Đã thêm dòng SKU ${newLineDraft.skuCode.trim().toUpperCase()} vào đơn ${activeOrder.orderCode}.`, 'ok');
      setNewLineDraft({ skuCode: '', quantity: 1, unitSalePriceVnd: 0 });
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleTransition(orderCode, targetState) {
    try {
      await api.transitionOrderState(orderCode, { targetState, note: `Chuyển trạng thái sang ${targetState}` });
      notify?.(`Đơn ${orderCode} -> ${targetState}`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleSplit(orderCode) {
    try {
      await api.splitOrder(orderCode);
      notify?.(`Đã tách đơn ${orderCode} thành nhánh sẵn kho & nhánh chờ TQ.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleMerge(primaryCode, secondaryCode) {
    try {
      const pCode = primaryCode || mergeTarget.primary;
      const sCode = secondaryCode || mergeTarget.secondary;
      await api.mergeOrders({
        primaryOrderCode: pCode,
        secondaryOrderCode: sCode
      });
      notify?.(`Đã gộp ${sCode} vào ${pCode} (tiết kiệm 24.000đ ship).`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleVietQr(orderCode, markPaid) {
    try {
      await api.vietQrDeposit(orderCode, { markPaid });
      notify?.(markPaid ? `Đã xác nhận cọc 20% VietQR cho ${orderCode}.` : `Đã tạo mã VietQR cọc 20% cho ${orderCode}, chờ gửi khách.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleRescue(orderCode, noteText = '') {
    try {
      await api.rescueDelivery(orderCode, { actionNote: noteText || rescueNote });
      notify?.(`Đã giải cứu đơn ${orderCode} trước lần giao 3.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleExportOrderPdf(order) {
    try {
      const rows = (order.lines || []).length > 0
        ? order.lines.map((l) => [
          l.skuCode,
          `${l.productName}${l.isCombo ? ' [COMBO BOM]' : ''}`,
          String(l.quantity),
          fmtMoney(l.unitSalePriceVnd),
          fmtMoney(l.lineTotalVnd),
          l.splitGroup || 'MAIN'
        ])
        : [[order.orderCode, 'Đơn hàng chuẩn 1 dòng', '1', fmtMoney(order.totalValueVnd), fmtMoney(order.totalValueVnd), 'MAIN']];
      await api.export.tablePdf({
        title: `Phiếu Đơn Hàng OMS 15 Trạng Thái — ${order.orderCode}`,
        subtitle: `Khách: ${order.customerName} (${order.maskedPhone}) · ${order.channel} · ${order.province} · Trạng thái: ${order.orderState}`,
        fileName: `DropshipOpsVN-OMS-${order.orderCode}`,
        columns: ['SKU', 'Sản phẩm / Combo BOM', 'SL', 'Đơn giá', 'Thành tiền', 'Nhánh tách'],
        rows
      }, `DropshipOpsVN-OMS-${order.orderCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không xuất được PDF đơn hàng.', 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'OMS 15 Trạng thái & Giải cứu COD',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('oms'), 'DropshipOpsVN-OMS-15-State.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('oms'), 'DropshipOpsVN-OMS-15-State.pdf')
  }), []);

  // ── FULL-PAGE CREATE MULTI-LINE COMBO BOM ORDER ────────────────────────────
  if (viewMode === 'create-order') {
    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="OMS 15 Trạng thái & Giải cứu COD"
          documentLabel="Tạo đơn đa dòng & Combo BOM"
          title="Tạo Đơn Hàng Đa Dòng & Tự Động Phân Rã Combo BOM"
          subtitle="Hệ thống tự động bóc tách cấu phần Combo BOM xuống SKU kho, chấm điểm rủi ro COD (0-100đ) và tự sinh yêu cầu cọc 20% VietQR khi COD > 500k hoặc Risk >= 70."
          badges={(
            <>
              <span className="badge primary">Multi-Line Order Builder</span>
              <span className="badge info">Auto Combo BOM Explode</span>
              <span className="badge warning">Anti-COD-Bomb Engine</span>
            </>
          )}
          onBack={() => setViewMode('list')}
        />

        <form onSubmit={handleCreateOrder} style={{ display: 'grid', gap: 16 }}>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title"><Icon name="users" size={15} /> 1. Thông tin Khách hàng, Kênh bán &amp; Tham số Chấm điểm COD</h3>
            </div>
            <div className="form-grid">
              <label className="field"><span>Khách hàng *</span><input className="input" required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></label>
              <label className="field"><span>Số điện thoại *</span><input className="input" required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></label>
              <label className="field"><span>Kênh bán</span>
                <select className="input" value={form.channel} onChange={(e) => setForm({ ...form, channel: e.target.value })}>
                  <option>Facebook Ads</option><option>TikTok Shop</option><option>Shopee</option><option>Zalo OA</option><option>B2B</option>
                </select>
              </label>
              <label className="field"><span>Tỉnh / Thành phố</span><input className="input" value={form.province} onChange={(e) => setForm({ ...form, province: e.target.value })} /></label>
              <label className="field"><span>Phương thức thanh toán</span>
                <select className="input" value={form.paymentMethod} onChange={(e) => setForm({ ...form, paymentMethod: e.target.value })}>
                  <option value="COD">COD (Chấm Risk + tự kích hoạt cọc 20% VietQR)</option>
                  <option value="VietQR">VietQR trả trước (0 rủi ro bom)</option>
                </select>
              </label>
              <label className="field"><span>Lịch sử hoàn cũ (số lần)</span><input type="number" min={0} className="input" value={form.priorReturnCount} onChange={(e) => setForm({ ...form, priorReturnCount: e.target.value })} /></label>
            </div>
          </div>

          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title"><Icon name="layers" size={15} /> 2. Danh sách Dòng hàng &amp; Combo BOM ({draftLines.length} dòng)</h3>
              <div className="row" style={{ gap: 6 }}>
                <button
                  type="button"
                  className="btn ghost xs"
                  onClick={() => setDraftLines((prev) => [...prev, { skuCode: 'COMBO-DESK-PRO', productName: 'Combo Desk Setup Pro', quantity: 1, unitSalePriceVnd: 0 }])}
                >
                  + Thêm Combo BOM mẫu
                </button>
                <button
                  type="button"
                  className="btn primary xs"
                  onClick={() => setDraftLines((prev) => [...prev, { skuCode: '', productName: '', quantity: 1, unitSalePriceVnd: 0 }])}
                >
                  <Icon name="plus" size={12} /> Thêm dòng SKU
                </button>
              </div>
            </div>

            <div className="table-wrap">
              <table className="ops-table" data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>#</th>
                    <th>Mã SKU / Mã Combo *</th>
                    <th>Tên sản phẩm (Tự điền nếu bỏ trống)</th>
                    <th style={{ width: 100 }}>Số lượng</th>
                    <th style={{ width: 150 }}>Đơn giá (0 = Tự lấy)</th>
                    <th style={{ width: 80 }}>Xóa</th>
                  </tr>
                </thead>
                <tbody>
                  {draftLines.map((line, idx) => (
                    <tr key={idx}>
                      <td className="tnum">{idx + 1}</td>
                      <td>
                        <input
                          className="input mono"
                          required
                          placeholder="VD: COMBO-DESK-PRO"
                          value={line.skuCode}
                          onChange={(e) => setDraftLines((prev) => prev.map((it, i) => (i === idx ? { ...it, skuCode: e.target.value } : it)))}
                        />
                      </td>
                      <td>
                        <input
                          className="input"
                          placeholder="Tự tra danh mục 120 SKU"
                          value={line.productName}
                          onChange={(e) => setDraftLines((prev) => prev.map((it, i) => (i === idx ? { ...it, productName: e.target.value } : it)))}
                        />
                      </td>
                      <td>
                        <input
                          type="number"
                          min={1}
                          className="input"
                          value={line.quantity}
                          onChange={(e) => setDraftLines((prev) => prev.map((it, i) => (i === idx ? { ...it, quantity: e.target.value } : it)))}
                        />
                      </td>
                      <td>
                        <input
                          type="number"
                          min={0}
                          className="input"
                          value={line.unitSalePriceVnd}
                          onChange={(e) => setDraftLines((prev) => prev.map((it, i) => (i === idx ? { ...it, unitSalePriceVnd: e.target.value } : it)))}
                        />
                      </td>
                      <td>
                        <button
                          type="button"
                          className="btn danger-ghost xs"
                          disabled={draftLines.length <= 1}
                          onClick={() => setDraftLines((prev) => prev.filter((_, i) => i !== idx))}
                        >
                          <Icon name="trash" size={12} />
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className="row" style={{ justifyContent: 'flex-end', gap: 10, marginTop: 14 }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy &amp; Quay lại</button>
              <button type="submit" className="btn primary"><Icon name="checkCircle" size={14} /> Tạo đơn &amp; Chấm điểm COD + Phân rã BOM</button>
            </div>
          </div>
        </form>
      </div>
    );
  }

  // ── FULL-PAGE ORDER DETAIL WORKSPACE (3 TABS) ──────────────────────────────
  if (viewMode === 'detail-order' && activeOrder) {
    const orderLines = activeOrder.lines || [];
    const orderHistory = activeOrder.history || [];
    const curStateIdx = states15.findIndex((st) => st.toLowerCase() === String(activeOrder.orderState || '').toLowerCase());
    const totalLanded = orderLines.reduce((acc, l) => acc + (Number(l.unitLandedCostVnd || 0) * Number(l.quantity || 1)), 0);
    const estGrossProfit = Number(activeOrder.totalValueVnd || 0) - totalLanded;

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="OMS 15 Trạng thái & Giải cứu COD"
          documentLabel={activeOrder.orderCode}
          title={`Đơn hàng ${activeOrder.orderCode} · ${activeOrder.customerName} (${activeOrder.maskedPhone})`}
          subtitle={`Kênh: ${activeOrder.channel} · Khu vực: ${activeOrder.province} · Cập nhật: ${fmtDate(activeOrder.updatedAtUtc)}`}
          badges={(
            <>
              <span className="badge primary">{activeOrder.orderState}</span>
              <span className={`badge ${activeOrder.riskScore >= 70 ? 'danger' : (activeOrder.riskScore >= 40 ? 'warning' : 'success')}`}>
                RiskScore: {activeOrder.riskScore}đ
              </span>
              {activeOrder.vietQrDepositRequired && (
                <span className={`badge ${activeOrder.vietQrPaid ? 'success' : 'warning'}`}>
                  VietQR 20%: {activeOrder.vietQrPaid ? 'Đã cọc' : `Chờ cọc ${fmtMoney(activeOrder.vietQrDepositAmountVnd)}`}
                </span>
              )}
              {activeOrder.parentSplitOrderCode && <span className="badge info">Tách từ {activeOrder.parentSplitOrderCode}</span>}
              {activeOrder.mergedIntoOrderCode && <span className="badge secondary">Đã gộp vào {activeOrder.mergedIntoOrderCode}</span>}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={() => handleExportOrderPdf(activeOrder)}>
                <Icon name="printer" size={14} /> In phiếu đơn (PDF A4)
              </button>
              {orderLines.length >= 2 && (
                <button type="button" className="btn ghost sm" onClick={() => handleSplit(activeOrder.orderCode)}>
                  <Icon name="gitBranch" size={14} /> Tách đơn A/B
                </button>
              )}
              {activeOrder.vietQrDepositRequired && !activeOrder.vietQrPaid && (
                <button type="button" className="btn primary sm" onClick={() => handleVietQr(activeOrder.orderCode, true)}>
                  <Icon name="checkCircle" size={14} /> Xác nhận đã cọc 20%
                </button>
              )}
              {activeOrder.orderState === 'DeliveryRescue' && (
                <button type="button" className="btn primary sm" onClick={() => handleRescue(activeOrder.orderCode)}>
                  <Icon name="zap" size={14} /> Giải cứu giao hỏng ngay
                </button>
              )}
            </>
          )}
        />

        {/* KPI Strip */}
        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Tổng giá trị đơn" value={fmtMoney(activeOrder.totalValueVnd)} sub={`${orderLines.length || 1} dòng SKU`} iconName="shoppingBag" />
          <KpiCard label="Điểm rủi ro COD" value={`${activeOrder.riskScore} / 100đ`} sub={activeOrder.riskScore >= 70 ? 'Rủi ro cao — Bắt buộc cọc' : 'Ngưỡng kiểm soát'} iconName="shieldCheck" tone={activeOrder.riskScore >= 70 ? 'warn' : 'ok'} />
          <KpiCard label="VietQR Cọc 20%" value={activeOrder.vietQrDepositRequired ? fmtMoney(activeOrder.vietQrDepositAmountVnd) : 'Miễn cọc'} sub={activeOrder.vietQrPaid ? 'Đã thu cọc' : 'Chưa thu cọc'} iconName="wallet" tone="info" />
          <KpiCard label="Lãi gộp ước tính (trước ship/ads)" value={fmtMoney(estGrossProfit)} sub={`Giá vốn ước tính ${fmtMoney(totalLanded)}`} iconName="trendingUp" tone="ok" />
        </div>

        {/* 3 Structured Tabs */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="pill-tabs" role="tablist" style={{ marginBottom: 16 }}>
            <button type="button" role="tab" aria-selected={detailTab === 'lines'} className={`pill-tab ${detailTab === 'lines' ? 'active' : ''}`} onClick={() => setDetailTab('lines')}>
              <Icon name="layers" size={14} /> 1. Dòng hàng &amp; Combo BOM ({orderLines.length})
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'timeline'} className={`pill-tab ${detailTab === 'timeline' ? 'active' : ''}`} onClick={() => setDetailTab('timeline')}>
              <Icon name="history" size={14} /> 2. Timeline 15 trạng thái &amp; COD Rescue ({orderHistory.length})
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'shipping'} className={`pill-tab ${detailTab === 'shipping' ? 'active' : ''}`} onClick={() => setDetailTab('shipping')}>
              <Icon name="package" size={14} /> 3. Vận đơn, Tách/Gộp &amp; Đối soát
            </button>
          </div>

          {detailTab === 'lines' && (
            <div style={{ display: 'grid', gap: 16 }}>
              <div className="table-wrap">
                <table className="ops-table" data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Mã SKU</th>
                      <th>Sản phẩm &amp; Cấu phần Combo BOM</th>
                      <th>Nhánh tách</th>
                      <th>SL</th>
                      <th>Giá bán</th>
                      <th>Giá vốn</th>
                      <th>Thành tiền</th>
                    </tr>
                  </thead>
                  <tbody>
                    {orderLines.length === 0 && (
                      <tr><td colSpan={7} className="muted center">Đơn 1 dòng chuẩn (chưa có bảng OrderLines chi tiết). Bạn có thể bổ sung dòng SKU bên dưới.</td></tr>
                    )}
                    {orderLines.map((l) => {
                      const bom = parseComboBom(l.comboBomJson);
                      return (
                        <tr key={l.id}>
                          <td><strong className="mono">{l.skuCode}</strong></td>
                          <td>
                            <div style={{ fontWeight: 600 }}>
                              {l.productName}{' '}
                              {l.isCombo && <span className="badge info">COMBO BOM</span>}
                            </div>
                            {bom.length > 0 && (
                              <div className="row" style={{ gap: 5, marginTop: 4, flexWrap: 'wrap' }}>
                                {bom.map((b, bi) => (
                                  <span key={bi} className="pill mono" style={{ fontSize: 11 }}>
                                    ↳ {b.sku} ×{b.qty}
                                  </span>
                                ))}
                              </div>
                            )}
                          </td>
                          <td><span className="badge secondary">{l.splitGroup || 'MAIN'}</span></td>
                          <td className="tnum"><strong>{l.quantity}</strong></td>
                          <td className="tnum">{fmtMoney(l.unitSalePriceVnd)}</td>
                          <td className="tnum muted">{fmtMoney(l.unitLandedCostVnd)}</td>
                          <td className="tnum"><strong>{fmtMoney(l.lineTotalVnd)}</strong></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              <div className="drawer-section">
                <div className="drawer-section-title">Bổ sung dòng SKU / Combo vào đơn {activeOrder.orderCode}</div>
                <form onSubmit={handleAddLineToActiveOrder} className="form-grid">
                  <label className="field"><span>Mã SKU / Combo</span><input className="input mono" required placeholder="VD: TECH-HUB-USB4" value={newLineDraft.skuCode} onChange={(e) => setNewLineDraft({ ...newLineDraft, skuCode: e.target.value })} /></label>
                  <label className="field"><span>Số lượng</span><input type="number" min={1} className="input" value={newLineDraft.quantity} onChange={(e) => setNewLineDraft({ ...newLineDraft, quantity: e.target.value })} /></label>
                  <label className="field"><span>Đơn giá (0 = Tự tra bảng giá)</span><input type="number" min={0} className="input" value={newLineDraft.unitSalePriceVnd} onChange={(e) => setNewLineDraft({ ...newLineDraft, unitSalePriceVnd: e.target.value })} /></label>
                  <div className="row" style={{ alignItems: 'flex-end' }}>
                    <button type="submit" className="btn primary sm"><Icon name="plus" size={14} /> Thêm dòng vào đơn</button>
                  </div>
                </form>
              </div>
            </div>
          )}

          {detailTab === 'timeline' && (
            <div style={{ display: 'grid', gap: 16 }}>
              {/* 15-State Interactive Pipeline */}
              <div className="drawer-section">
                <div className="drawer-section-title">
                  <span>Chuỗi 15 Trạng thái OMS (Nhấn để chuyển trạng thái trực tiếp)</span>
                  <span className="badge primary">Hiện tại: {activeOrder.orderState}</span>
                </div>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                  {states15.map((st, idx) => {
                    const isCur = idx === curStateIdx;
                    const isDone = curStateIdx >= 0 && idx < curStateIdx;
                    return (
                      <button
                        key={st}
                        type="button"
                        onClick={() => handleTransition(activeOrder.orderCode, st)}
                        className={`pill-tab ${isCur ? 'active' : ''}`}
                        style={isDone && !isCur ? { background: '#ecfdf5', borderColor: '#a7f3d0', color: '#065f46' } : undefined}
                      >
                        {idx + 1}. {st}
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* COD Rescue & VietQR 20% Panel */}
              <div className="dash-grid-2" style={{ marginBottom: 0 }}>
                <div className="drawer-section">
                  <div className="drawer-section-title">Bàn Giải cứu COD &amp; ZNS Bưu tá (Trước lần giao 3)</div>
                  <div className="kv-grid" style={{ marginBottom: 10 }}>
                    <div><div className="kv-label">Trạng thái Rescue</div><div className="kv-val">{activeOrder.rescueStatus || '—'}</div></div>
                    <div><div className="kv-label">Hạn SLA xử lý</div><div className="kv-val">{fmtDate(activeOrder.slaDeadlineUtc)}</div></div>
                    <div style={{ gridColumn: '1 / -1' }}><div className="kv-label">Nguyên nhân / Hành động gần nhất</div><div className="kv-val">{activeOrder.failureReason || activeOrder.rescueAction || 'Không có cảnh báo'}</div></div>
                  </div>
                  <div style={{ display: 'grid', gap: 8 }}>
                    <input className="input" value={rescueNote} onChange={(e) => setRescueNote(e.target.value)} placeholder="Ghi chú kết quả gọi khách & hẹn giờ giao lại..." />
                    <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                      <button type="button" className="btn primary sm" onClick={() => handleRescue(activeOrder.orderCode, rescueNote)}>
                        <Icon name="zap" size={14} /> Thực hiện Giải cứu &amp; Đẩy InTransit
                      </button>
                      <button type="button" className="btn ghost sm" onClick={() => handleVietQr(activeOrder.orderCode, false)}>
                        Tạo mã VietQR cọc 20%
                      </button>
                      <button type="button" className="btn ghost sm" onClick={() => handleVietQr(activeOrder.orderCode, true)}>
                        Xác nhận đã cọc 20%
                      </button>
                    </div>
                  </div>
                </div>

                <div className="drawer-section" style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 8 }}>
                  <div style={{ fontSize: 12.5, fontWeight: 700, color: '#0f172a' }}>Mã VietQR Cọc 20% ({fmtMoney(activeOrder.vietQrDepositAmountVnd || Math.round(activeOrder.totalValueVnd * 0.2))})</div>
                  <DeepQrZoomCard
                    code={activeOrder.orderCode}
                    title={`VietQR Cọc 20% — ${activeOrder.orderCode}`}
                    subtitle={activeOrder.vietQrPayload || `Cọc 20% đơn ${activeOrder.orderCode}`}
                    sizePx={126}
                  />
                </div>
              </div>

              {/* History Log */}
              <div>
                <div style={{ fontSize: 13, fontWeight: 700, marginBottom: 8 }}>Nhật ký chuyển trạng thái ({orderHistory.length})</div>
                <div style={{ display: 'grid', gap: 8 }}>
                  {orderHistory.length === 0 && <div className="muted">Chưa có log chuyển trạng thái thêm.</div>}
                  {orderHistory.map((h) => (
                    <div key={h.id} style={{ padding: '10px 12px', borderRadius: 9, background: '#f8fafc', border: '1px solid #e2e8f0', fontSize: 13 }}>
                      <div className="row" style={{ justifyContent: 'space-between' }}>
                        <strong>{h.fromState} → {h.toState}</strong>
                        <span className="muted" style={{ fontSize: 12 }}>{h.actorRole} · {fmtDate(h.changedAtUtc)}</span>
                      </div>
                      <div className="muted" style={{ marginTop: 3 }}>{h.note}</div>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          )}

          {detailTab === 'shipping' && (
            <div style={{ display: 'grid', gap: 16 }}>
              <div className="angle-grid-2">
                <div className="drawer-section">
                  <div className="drawer-section-title">Thông tin Giao vận &amp; Tách / Gộp đơn</div>
                  <div className="kv-grid">
                    <div><div className="kv-label">Số lần phát thất bại</div><div className="kv-val">{activeOrder.attemptCount || 0} lần</div></div>
                    <div><div className="kv-label">Hạn SLA giao nhận</div><div className="kv-val">{fmtDate(activeOrder.slaDeadlineUtc)}</div></div>
                    <div><div className="kv-label">Đơn gốc (nếu tách nhánh B)</div><div className="kv-val mono">{activeOrder.parentSplitOrderCode || 'Không'}</div></div>
                    <div><div className="kv-label">Gộp vào đơn chính</div><div className="kv-val mono">{activeOrder.mergedIntoOrderCode || 'Không'}</div></div>
                    <div><div className="kv-label">Tiền COD cần thu hộ</div><div className="kv-val tnum">{fmtMoney(activeOrder.vietQrPaid ? Math.max(0, activeOrder.totalValueVnd - activeOrder.vietQrDepositAmountVnd) : activeOrder.totalValueVnd)}</div></div>
                    <div><div className="kv-label">Trạng thái Đối soát dự kiến</div><div className="kv-val">{activeOrder.orderState === 'Settled' ? 'Đã đối soát về Bank' : 'Chờ đối soát 3 chiều'}</div></div>
                  </div>
                </div>

                <div className="drawer-section">
                  <div className="drawer-section-title">Gộp đơn cùng khách / địa chỉ (-24.000đ ship)</div>
                  <div style={{ display: 'grid', gap: 10 }}>
                    <label className="field">
                      <span>Mã đơn phụ cần gộp vào {activeOrder.orderCode}</span>
                      <input
                        className="input mono"
                        value={mergeTarget.secondary}
                        onChange={(e) => setMergeTarget((p) => ({ ...p, secondary: e.target.value }))}
                        placeholder="VD: DH-261212"
                      />
                    </label>
                    <div className="row" style={{ gap: 8 }}>
                      <button type="button" className="btn primary sm" onClick={() => handleMerge(activeOrder.orderCode, mergeTarget.secondary)}>
                        Gộp vào {activeOrder.orderCode} (-24k ship)
                      </button>
                      {orderLines.length >= 2 && (
                        <button type="button" className="btn ghost sm" onClick={() => handleSplit(activeOrder.orderCode)}>
                          Tách nhánh A/B ngay
                        </button>
                      )}
                    </div>
                  </div>
                </div>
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
            <h2 style={{ margin: 0, fontSize: 18 }}>OMS 15 Trạng thái, Đơn Đa dòng &amp; Hàng đợi Giải cứu COD</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Phân rã Combo BOM, tách/gộp đơn tiết kiệm ship, VietQR cọc 20% cho đơn rủi ro cao (&gt;500k hoặc Risk &ge; 70) và giải cứu giao hỏng trước lần 3. Nhấn bất kỳ đơn hàng nào để mở không gian chi tiết 3 tab.
            </p>
          </div>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn primary sm" onClick={() => setViewMode('create-order')}>
              <Icon name="plus" size={14} />
              <span>+ Tạo đơn đa dòng</span>
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="Tổng đơn OMS 15" value={s.totalOrders ?? 0} sub={`${s.totalLines ?? 0} dòng SKU (${s.comboExplodedLines ?? 0} Combo BOM)`} iconName="shoppingBag" />
          <KpiCard label="Chờ cọc 20% VietQR" value={s.holdDepositCount ?? 0} sub="COD > 500k hoặc Risk >= 70" iconName="wallet" tone="warn" />
          <KpiCard label="Hàng đợi Giải cứu" value={s.rescueQueueCount ?? 0} sub="Xử lý trước lần giao 3" iconName="alertTriangle" tone="warn" />
          <KpiCard label="Đã xác nhận VietQR" value={s.vietQrPaidCount ?? 0} sub="Giảm 100% nguy cơ bom" iconName="checkCircle" tone="ok" />
        </div>
      </div>

      {/* Rescue Queue & Merge Quick Bar */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="zap" size={15} /> Hàng đợi Giải cứu Giao hỏng &amp; Gộp đơn tiết kiệm cước</h3>
          <div className="row" style={{ gap: 6 }}>
            <input className="input" style={{ width: 120 }} value={mergeTarget.primary} onChange={(e) => setMergeTarget((p) => ({ ...p, primary: e.target.value }))} placeholder="Đơn chính" />
            <input className="input" style={{ width: 120 }} value={mergeTarget.secondary} onChange={(e) => setMergeTarget((p) => ({ ...p, secondary: e.target.value }))} placeholder="Đơn gộp" />
            <button type="button" className="btn ghost sm" onClick={() => handleMerge()}>Gộp đơn (-24k ship)</button>
          </div>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 10 }}>
          {(data.rescueQueue || []).slice(0, 4).map((r) => (
            <div
              key={r.orderCode}
              onClick={(e) => { if (!isInteractiveClick(e)) openOrderDetail(r, 'timeline'); }}
              style={{ border: '1px solid #fed7aa', background: '#fffbeb', borderRadius: 10, padding: 12, cursor: 'pointer' }}
            >
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong>{r.orderCode} · {r.customerName}</strong>
                <span className={`badge ${r.riskScore >= 70 ? 'danger' : 'warning'}`}>{r.orderState} · {r.riskScore}đ</span>
              </div>
              <div className="muted" style={{ fontSize: 12, margin: '6px 0' }}>{r.failureReason || r.rescueAction} · {fmtMoney(r.totalValueVnd)}</div>
              <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                <button type="button" className="btn ghost xs" onClick={() => openOrderDetail(r, 'timeline')}>Xem chi tiết</button>
                {r.vietQrDepositRequired && !r.vietQrPaid && (
                  <>
                    <button type="button" className="btn ghost xs" onClick={() => handleVietQr(r.orderCode, false)}>Tạo VietQR {fmtMoney(r.vietQrDepositAmountVnd)}</button>
                    <button type="button" className="btn primary xs" onClick={() => handleVietQr(r.orderCode, true)}>Xác nhận cọc 20%</button>
                  </>
                )}
                {r.orderState === 'DeliveryRescue' && (
                  <button type="button" className="btn primary xs" onClick={() => handleRescue(r.orderCode)}>Gọi &amp; ZNS giải cứu</button>
                )}
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* Main Orders Table */}
      <div className="card">
        <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <input className="input" style={{ width: 240 }} placeholder="Tìm mã đơn, khách, tỉnh..." value={q} onChange={(e) => setQ(e.target.value)} />
            <select className="input" style={{ width: 190 }} value={stateFilter} onChange={(e) => setStateFilter(e.target.value)}>
              <option value="Tất cả">Tất cả 15 trạng thái</option>
              {states15.map((st) => <option key={st} value={st}>{st}</option>)}
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>

        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã đơn</th>
                <th>Khách &amp; Kênh</th>
                <th>Dòng SKU / Combo BOM</th>
                <th>Tổng tiền</th>
                <th>Risk / VietQR 20%</th>
                <th>Trạng thái (15-State)</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={7} className="muted">Đang tải dữ liệu OMS...</td></tr>}
              {!loading && pagedOrders.length === 0 && <tr><td colSpan={7} className="muted">Không có đơn phù hợp.</td></tr>}
              {pagedOrders.map((o) => (
                <tr
                  key={o.orderCode}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openOrderDetail(o, 'lines'); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openOrderDetail(o, 'lines'); }}
                >
                  <td>
                    <strong className="mono">{o.orderCode}</strong>
                    {o.parentSplitOrderCode && <div className="muted" style={{ fontSize: 11 }}>Tách từ {o.parentSplitOrderCode}</div>}
                    {o.mergedIntoOrderCode && <div className="muted" style={{ fontSize: 11 }}>Đã gộp vào {o.mergedIntoOrderCode}</div>}
                  </td>
                  <td>
                    <div>{o.customerName} · {o.maskedPhone}</div>
                    <div className="muted" style={{ fontSize: 12 }}>{o.channel} · {o.province}</div>
                  </td>
                  <td>
                    {(o.lines || []).length === 0 ? <span className="muted">1 dòng chuẩn</span> : (
                      <div style={{ fontSize: 12 }}>
                        {o.lines.map((l) => (
                          <div key={l.id}>
                            <strong>{l.skuCode}</strong> ×{l.quantity} {l.isCombo && <span className="badge info">BOM</span>}
                          </div>
                        ))}
                      </div>
                    )}
                  </td>
                  <td className="tnum"><strong>{fmtMoney(o.totalValueVnd)}</strong></td>
                  <td>
                    <span className={`badge ${o.riskScore >= 70 ? 'danger' : (o.riskScore >= 40 ? 'warning' : 'success')}`}>{o.riskScore}đ</span>
                    {o.vietQrDepositRequired && (
                      <div style={{ fontSize: 11, marginTop: 3 }}>
                        VietQR: {fmtMoney(o.vietQrDepositAmountVnd)} ({o.vietQrPaid ? 'Đã cọc' : 'Chờ cọc'})
                      </div>
                    )}
                  </td>
                  <td>
                    <select
                      className="input"
                      style={{ padding: '4px 8px', fontSize: 12 }}
                      value={o.orderState}
                      onChange={(e) => handleTransition(o.orderCode, e.target.value)}
                    >
                      {states15.length === 0 && <option value={o.orderState || ''}>{o.orderState || '— Đang tải trạng thái —'}</option>}
                      {states15.map((st) => <option key={st} value={st}>{st}</option>)}
                    </select>
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openOrderDetail(o, 'lines')}>Xem chi tiết</button>
                      {(o.lines || []).length >= 2 && (
                        <button type="button" className="btn ghost xs" onClick={() => handleSplit(o.orderCode)}>Tách</button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <PaginationBar
          page={page}
          pageSize={pageSize}
          totalItems={orders.length}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
          pageSizeOptions={[10, 15, 25, 50]}
          itemLabel="đơn OMS"
        />
      </div>
    </div>
  );
}
