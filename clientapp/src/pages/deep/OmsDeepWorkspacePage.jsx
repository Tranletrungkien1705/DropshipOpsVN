import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import PaginationBar from '../../components/PaginationBar';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function OmsDeepWorkspacePage({ notify }) {
  const [data, setData] = useState({ states15: [], summary: {}, orders: [], rescueQueue: [], recentHistories: [] });
  const [loading, setLoading] = useState(true);
  const [stateFilter, setStateFilter] = useState('Tất cả');
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [selectedOrder, setSelectedOrder] = useState(null);
  const [createOpen, setCreateOpen] = useState(false);
  const createBackdropDownRef = useRef(false);
  const [mergeTarget, setMergeTarget] = useState({ primary: 'DH-261204', secondary: 'DH-261212' });
  const [form, setForm] = useState({
    customerName: 'Nguyễn Thanh Hải',
    phone: '0909112233',
    channel: 'Facebook Ads',
    province: 'Cà Mau',
    paymentMethod: 'COD',
    priorReturnCount: 0,
    sku1: 'COMBO-DESK-PRO',
    qty1: 1,
    sku2: 'TECH-HUB-USB4',
    qty2: 1
  });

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
  const pagedOrders = useMemo(() => {
    const start = (page - 1) * pageSize;
    return orders.slice(start, start + pageSize);
  }, [orders, page, pageSize]);

  async function handleCreateOrder(e) {
    e.preventDefault();
    try {
      const lines = [{ skuCode: form.sku1, quantity: Number(form.qty1) || 1 }];
      if (form.sku2.trim()) {
        lines.push({ skuCode: form.sku2.trim(), quantity: Number(form.qty2) || 1 });
      }
      await api.createMultiLineOrder({
        customerName: form.customerName,
        phone: form.phone,
        channel: form.channel,
        province: form.province,
        paymentMethod: form.paymentMethod,
        priorReturnCount: Number(form.priorReturnCount) || 0,
        lines
      });
      notify?.('Đã tạo đơn đa dòng & tự động phân rã Combo BOM + chấm rủi ro COD.', 'ok');
      setCreateOpen(false);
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

  async function handleMerge() {
    try {
      await api.mergeOrders({
        primaryOrderCode: mergeTarget.primary,
        secondaryOrderCode: mergeTarget.secondary
      });
      notify?.(`Đã gộp ${mergeTarget.secondary} vào ${mergeTarget.primary} (tiết kiệm 24.000đ ship).`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleVietQr(orderCode, markPaid) {
    try {
      await api.vietQrDeposit(orderCode, { markPaid });
      notify?.(markPaid ? `Đã xác nhận cọc 20% VietQR cho ${orderCode}.` : `Đã gửi ZNS link cọc 20% VietQR cho ${orderCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleRescue(orderCode) {
    try {
      await api.rescueDelivery(orderCode, { actionNote: 'CSKH đã gọi khách chốt khung giờ giao lại & gửi ZNS bưu tá' });
      notify?.(`Đã giải cứu đơn ${orderCode} trước lần giao 3.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'OMS 15 Trạng thái & Giải cứu COD',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('oms'), 'DropshipOpsVN-OMS-15-State.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('oms'), 'DropshipOpsVN-OMS-15-State.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>OMS 15 Trạng thái, Đơn Đa dòng & Hàng đợi Giải cứu COD</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Phân rã Combo BOM, tách/gộp đơn tiết kiệm ship, VietQR cọc 20% cho đơn rủi ro cao (&gt;500k hoặc Risk &ge; 70) và giải cứu giao hỏng trước lần 3.
            </p>
          </div>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn primary sm" onClick={() => setCreateOpen(true)}>
              <Icon name="plus" size={14} />
              <span>Tạo đơn đa dòng</span>
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Tổng đơn OMS 15" value={s.totalOrders ?? 0} sub={`${s.totalLines ?? 0} dòng SKU (${s.comboExplodedLines ?? 0} Combo BOM)`} />
          <KpiCard label="Chờ cọc 20% VietQR" value={s.holdDepositCount ?? 0} sub="COD > 500k hoặc Risk >= 70" tone="warning" />
          <KpiCard label="Hàng đợi Giải cứu" value={s.rescueQueueCount ?? 0} sub="Xử lý trước lần giao 3" tone="danger" />
          <KpiCard label="Đã xác nhận VietQR" value={s.vietQrPaidCount ?? 0} sub="Giảm 100% nguy cơ bom" tone="success" />
        </div>
      </div>

      {/* Rescue Queue & Merge Quick Bar */}
      <div className="card">
        <div className="card-head">
          <h3 style={{ margin: 0, fontSize: 15 }}>Hàng đợi Giải cứu Giao hỏng & Gộp đơn tiết kiệm cước</h3>
          <div className="row" style={{ gap: 6 }}>
            <input className="input" style={{ width: 120 }} value={mergeTarget.primary} onChange={(e) => setMergeTarget((p) => ({ ...p, primary: e.target.value }))} placeholder="Đơn chính" />
            <input className="input" style={{ width: 120 }} value={mergeTarget.secondary} onChange={(e) => setMergeTarget((p) => ({ ...p, secondary: e.target.value }))} placeholder="Đơn gộp" />
            <button type="button" className="btn ghost sm" onClick={handleMerge}>Gộp đơn (-24k ship)</button>
          </div>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 10, marginTop: 10 }}>
          {(data.rescueQueue || []).slice(0, 4).map((r) => (
            <div key={r.orderCode} style={{ border: '1px solid #fed7aa', background: '#fffbeb', borderRadius: 10, padding: 12 }}>
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong>{r.orderCode} · {r.customerName}</strong>
                <span className={`badge ${r.riskScore >= 70 ? 'danger' : 'warning'}`}>{r.orderState} · {r.riskScore}đ</span>
              </div>
              <div className="muted" style={{ fontSize: 12, margin: '6px 0' }}>{r.failureReason || r.rescueAction} · {fmtMoney(r.totalValueVnd)}</div>
              <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                {r.vietQrDepositRequired && !r.vietQrPaid && (
                  <>
                    <button type="button" className="btn ghost xs" onClick={() => handleVietQr(r.orderCode, false)}>Gửi VietQR {fmtMoney(r.vietQrDepositAmountVnd)}</button>
                    <button type="button" className="btn primary xs" onClick={() => handleVietQr(r.orderCode, true)}>Xác nhận đã cọc 20%</button>
                  </>
                )}
                {r.orderState === 'DeliveryRescue' && (
                  <button type="button" className="btn primary xs" onClick={() => handleRescue(r.orderCode)}>Gọi &amp; ZNS giải cứu ngay</button>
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
              {(data.states15 || []).map((st) => <option key={st} value={st}>{st}</option>)}
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>

        <div className="table-wrap">
          <table className="ops-table">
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
                <tr key={o.orderCode} onDoubleClick={() => setSelectedOrder(o)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td>
                    <strong>{o.orderCode}</strong>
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
                      {(data.states15 || []).map((st) => <option key={st} value={st}>{st}</option>)}
                    </select>
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                      {(o.lines || []).length >= 2 && (
                        <button type="button" className="btn ghost xs" onClick={() => handleSplit(o.orderCode)}>Tách đơn</button>
                      )}
                      <button type="button" className="btn ghost xs" onClick={() => setSelectedOrder(o)}>Lịch sử</button>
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

      {selectedOrder && (
        <div className="card">
          <div className="card-head">
            <h3 style={{ margin: 0, fontSize: 15 }}>Nhật ký 15 Trạng thái &amp; Combo BOM: {selectedOrder.orderCode}</h3>
            <button type="button" className="btn ghost xs" onClick={() => setSelectedOrder(null)}>Đóng</button>
          </div>
          <div style={{ display: 'grid', gap: 6, marginTop: 8 }}>
            {(selectedOrder.history || []).map((h) => (
              <div key={h.id} style={{ fontSize: 13, padding: '6px 10px', background: '#f8fafc', borderRadius: 6 }}>
                <strong>{h.fromState} → {h.toState}</strong> · {h.actorRole} · <span className="muted">{fmtDate(h.changedAtUtc)}</span>
                <div className="muted">{h.note}</div>
              </div>
            ))}
            {(selectedOrder.history || []).length === 0 && <div className="muted" style={{ fontSize: 13 }}>Chưa có log chuyển trạng thái thêm.</div>}
          </div>
        </div>
      )}

      {createOpen && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-label="Tạo Đơn Đa dòng & Phân rã Combo BOM"
          onMouseDown={(e) => { createBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (createBackdropDownRef.current && e.target === e.currentTarget) setCreateOpen(false);
            createBackdropDownRef.current = false;
          }}
        >
          <div className="modal" style={{ maxWidth: 600 }}>
            <div className="card-head">
              <h3 style={{ margin: 0 }}>Tạo Đơn Đa dòng &amp; Phân rã Combo BOM</h3>
              <button type="button" className="btn ghost xs" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <form onSubmit={handleCreateOrder} className="form-grid" style={{ marginTop: 12 }}>
              <label className="field"><span>Khách hàng</span><input className="input" required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></label>
              <label className="field"><span>SĐT</span><input className="input" required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></label>
              <label className="field"><span>Kênh bán</span>
                <select className="input" value={form.channel} onChange={(e) => setForm({ ...form, channel: e.target.value })}>
                  <option>Facebook Ads</option><option>TikTok Shop</option><option>Shopee</option><option>Zalo OA</option><option>B2B</option>
                </select>
              </label>
              <label className="field"><span>Tỉnh/TP</span><input className="input" value={form.province} onChange={(e) => setForm({ ...form, province: e.target.value })} /></label>
              <label className="field"><span>Thanh toán</span>
                <select className="input" value={form.paymentMethod} onChange={(e) => setForm({ ...form, paymentMethod: e.target.value })}>
                  <option value="COD">COD (Tự động chấm điểm + VietQR cọc 20%)</option>
                  <option value="VietQR">VietQR trả trước</option>
                </select>
              </label>
              <label className="field"><span>Số lần hoàn cũ</span><input type="number" className="input" value={form.priorReturnCount} onChange={(e) => setForm({ ...form, priorReturnCount: e.target.value })} /></label>
              <label className="field"><span>SKU dòng 1 (hoặc Combo)</span><input className="input" required value={form.sku1} onChange={(e) => setForm({ ...form, sku1: e.target.value })} /></label>
              <label className="field"><span>SL dòng 1</span><input type="number" min={1} className="input" value={form.qty1} onChange={(e) => setForm({ ...form, qty1: e.target.value })} /></label>
              <label className="field"><span>SKU dòng 2</span><input className="input" value={form.sku2} onChange={(e) => setForm({ ...form, sku2: e.target.value })} /></label>
              <label className="field"><span>SL dòng 2</span><input type="number" min={1} className="input" value={form.qty2} onChange={(e) => setForm({ ...form, qty2: e.target.value })} /></label>
              <div className="row" style={{ gridColumn: '1 / -1', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn ghost" onClick={() => setCreateOpen(false)}>Hủy</button>
                <button type="submit" className="btn primary">Tạo đơn &amp; Chấm điểm COD</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
