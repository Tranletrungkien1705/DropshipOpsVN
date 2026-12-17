import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { DeepFullPageHeader, DeepQrZoomCard, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

const RMA_STATE_LABELS = {
  ReturnRequested: '1. Yêu cầu đổi trả',
  EvidenceReview: '2. Kiểm bằng chứng',
  Approved: '3. Đã duyệt RMA',
  DisputedToPlatform: '4. Khiếu nại sàn',
  ReturnInTransit: '5. Hàng hoàn đang về',
  WarehouseQC: '6. QC tại kho',
  RefundedOrExchanged: '7. Hoàn tiền / Đổi 0đ',
  CarrierClaim: '8. Đòi ĐVVC',
  SupplierChargeback: '9. Đòi Xưởng 1688',
  ClosedRejected: '10. Đóng / Từ chối'
};

function buildVietnameseClaimText(dn, rma) {
  if (dn) {
    return `Xin chào Quý xưởng ${dn.supplierName}! Hồ sơ bảo hành/kiểm định ${dn.rmaCode} thuộc PO ${dn.poCode} (SKU ${dn.skuCode}) ghi nhận ${dn.defectQty} sản phẩm lỗi chất lượng từ nhà sản xuất (Grade C, đã có video mở hàng và tem QR đối chứng). Đề nghị Quý xưởng xác nhận bồi hoàn ${dn.claimAmountCny} RMB (~${fmtMoney(dn.claimAmountVnd)}) và khấu trừ trực tiếp vào đơn hàng PO kế tiếp.`;
  }
  if (rma) {
    const estCny = Math.round(((Number(rma.refundAmountVnd || 150000) * 0.45) / 3580) * 100) / 100;
    return `Xin chào Quý xưởng 1688! Hồ sơ hậu mãi ${rma.rmaCode} (Đơn ${rma.orderCode} · SKU ${rma.skuCode}) xác nhận lỗi kỹ thuật nhà sản xuất (${rma.reason}). Đề nghị Quý xưởng bồi hoàn dự kiến ${estCny} RMB và khấu trừ trực tiếp vào PO kế tiếp.`;
  }
  return '';
}

function buildChineseClaimText(dn, rma) {
  if (dn?.cnMessageTemplate) return dn.cnMessageTemplate;
  if (rma) {
    const estCny = Math.round(((Number(rma.refundAmountVnd || 150000) * 0.45) / 3580) * 100) / 100;
    return `您好！售后单 ${rma.rmaCode}（订单 ${rma.orderCode}，SKU：${rma.skuCode}）经仓库开箱视频与质检核实属于工厂质量问题（原因：${rma.reason}），特此申请在下笔采购订单中扣减补偿 ${estCny} RMB。请查收核对并回复确认，谢谢合作！`;
  }
  return '';
}

export default function RmaDebitNotesPage({ notify, onNavigate }) {
  const [data, setData] = useState({ rmaStates: [], summary: {}, rmaCases: [], debitNotes: [] });

  // Full-Page Workspace state: 'list' | 'detail-rma' | 'detail-dn' | 'create-rma'
  const [viewMode, setViewMode] = useState('list');
  const [selectedRmaId, setSelectedRmaId] = useState(null);
  const [selectedDnId, setSelectedDnId] = useState(null);
  const [detailTab, setDetailTab] = useState('evidence'); // 'evidence' | 'wechat'

  const [form, setForm] = useState({
    orderCode: 'DH-261215',
    skuCode: 'OFF-LIGHTBAR-PRO',
    customerName: 'Trần Minh Quân',
    phone: '0903112288',
    reason: 'Đèn nhấp nháy mạch LED sau 3 ngày sử dụng (có video + tem QR)',
    qcGrade: 'Grade C',
    refundAmountVnd: '349000'
  });

  const load = useCallback(async () => {
    try {
      const res = await api.getRmaDeep();
      setData(res || { rmaStates: [], summary: {}, rmaCases: [], debitNotes: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được dữ liệu RMA.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  const rmaStates = data.rmaStates || [];
  const rmaCases = data.rmaCases || [];
  const debitNotes = data.debitNotes || [];

  const activeRma = useMemo(
    () => rmaCases.find((r) => r.id === selectedRmaId) || null,
    [rmaCases, selectedRmaId]
  );

  const linkedDebitNote = useMemo(() => {
    if (!activeRma) return null;
    return debitNotes.find(
      (dn) => String(dn.rmaCode).toUpperCase() === String(activeRma.rmaCode).toUpperCase()
        || String(dn.rmaCode).toUpperCase() === String(activeRma.orderCode).toUpperCase()
    ) || null;
  }, [activeRma, debitNotes]);

  const activeDn = useMemo(
    () => debitNotes.find((d) => d.id === selectedDnId) || null,
    [debitNotes, selectedDnId]
  );

  const openRmaDetail = useCallback((rma, tab = 'evidence') => {
    if (!rma) return;
    setSelectedRmaId(rma.id);
    setDetailTab(tab);
    setViewMode('detail-rma');
  }, []);

  const openDnDetail = useCallback((dn) => {
    if (!dn) return;
    setSelectedDnId(dn.id);
    setViewMode('detail-dn');
  }, []);

  async function handleCopyText(text, label) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      notify?.(`Đã sao chép ${label} vào clipboard.`, 'ok');
    } catch {
      notify?.(`Không thể tự động sao chép ${label}, vui lòng chọn và Ctrl+C.`, 'err');
    }
  }

  async function handleCreateRma(e) {
    e.preventDefault();
    try {
      const created = await api.createRmaCase({ ...form, refundAmountVnd: Number(form.refundAmountVnd) || 0 });
      notify?.(`Đã mở hồ sơ RMA 9 bước ${created?.rmaCode || ''}.`, 'ok');
      await load();
      if (created?.id) {
        setSelectedRmaId(created.id);
        setDetailTab('evidence');
        setViewMode('detail-rma');
      } else {
        setViewMode('list');
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleTransitionRma(rma, targetState, withReplacement = false) {
    try {
      await api.transitionRmaCase(rma.id, { targetState, createReplacementOrder: withReplacement });
      notify?.(
        withReplacement
          ? `RMA ${rma.rmaCode} -> ${targetState} (Đã xuất đơn đổi mới 0đ ${rma.orderCode}-RPL)`
          : `RMA ${rma.rmaCode} -> ${targetState}`,
        'ok'
      );
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleDebitStatus(dn, status) {
    try {
      await api.updateDebitNoteStatus(dn.id, { status });
      notify?.(`Debit Note ${dn.debitNoteCode} -> ${status}`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleExportRmaPdf(rma, dn) {
    try {
      await api.export.tablePdf({
        title: `Hồ sơ RMA 9 Bước & Đối chứng Xưởng — ${rma.rmaCode}`,
        subtitle: `Đơn ${rma.orderCode} · SKU ${rma.skuCode} · Trạng thái ${rma.state}`,
        fileName: `DropshipOpsVN-${rma.rmaCode}`,
        columns: ['Hạng mục hồ sơ', 'Chi tiết'],
        rows: [
          ['Mã RMA', rma.rmaCode],
          ['Đơn hàng / SKU', `${rma.orderCode} · ${rma.skuCode} (${rma.productName})`],
          ['Khách hàng', `${rma.customerName} (${rma.maskedPhone})`],
          ['Trạng thái 9 bước', `${rma.state} (${RMA_STATE_LABELS[rma.state] || rma.state})`],
          ['Hạng QC & Hoàn tiền', `${rma.qcGrade} · ${fmtMoney(rma.refundAmountVnd)}`],
          ['Đơn đổi mới 0đ', rma.replacementOrderCode || 'Chưa tạo'],
          ['Lý do đổi trả', rma.reason],
          ['Debit Note 1688', dn ? `${dn.debitNoteCode} (${dn.claimAmountCny}¥ · ${dn.status})` : 'Chưa phát sinh'],
          ['Tin nhắn WeChat tiếng Trung', buildChineseClaimText(dn, rma)]
        ]
      }, `DropshipOpsVN-${rma.rmaCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không xuất được PDF RMA.', 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'RMA 9 Bước & Debit Note 1688',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('rma'), 'DropshipOpsVN-RMA-DebitNotes.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('rma'), 'DropshipOpsVN-RMA-DebitNotes.pdf')
  }), []);

  // ── FULL-PAGE CREATE RMA ───────────────────────────────────────────────────
  if (viewMode === 'create-rma') {
    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="RMA 9 Bước & Debit Note 1688"
          documentLabel="Mở hồ sơ RMA mới"
          title="Khởi tạo Hồ sơ Đổi trả / Bảo hành RMA (9 Trạng thái)"
          subtitle="Tự động gắn đường dẫn đối chứng QR nội tại (/verify), hỗ trợ xuất đơn đổi 0đ và sinh phiếu đòi xưởng 1688 tiếng Trung."
          badges={<span className="badge primary">RMA 9-Step Intake</span>}
          onBack={() => setViewMode('list')}
        />

        <div className="card">
          <div className="card-header">
            <h3 className="card-title"><Icon name="award" size={15} /> Thông tin Yêu cầu RMA của Khách hàng</h3>
          </div>
          <form onSubmit={handleCreateRma} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <label className="field"><span>Mã đơn hàng *</span><input className="input" required placeholder="VD: DH-261215" value={form.orderCode} onChange={(e) => setForm({ ...form, orderCode: e.target.value })} /></label>
              <label className="field"><span>Mã SKU *</span><input className="input" required value={form.skuCode} onChange={(e) => setForm({ ...form, skuCode: e.target.value })} /></label>
              <label className="field"><span>Tên khách hàng *</span><input className="input" required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></label>
              <label className="field"><span>Số điện thoại *</span><input className="input" required placeholder="0903xxxxxx" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></label>
              <label className="field"><span>Số tiền hoàn / giá trị đối chiếu (VNĐ) *</span><input className="input" type="number" min="0" required value={form.refundAmountVnd} onChange={(e) => setForm({ ...form, refundAmountVnd: e.target.value })} /></label>
              <label className="field"><span>Phân loại QC dự kiến</span>
                <select className="input" value={form.qcGrade} onChange={(e) => setForm({ ...form, qcGrade: e.target.value })}>
                  <option value="Grade A">Grade A (Nguyên vẹn)</option>
                  <option value="Grade B">Grade B (Rách vỏ/Đóng lại)</option>
                  <option value="Grade C">Grade C (Lỗi xưởng → Đòi 1688)</option>
                </select>
              </label>
              <label className="field" style={{ gridColumn: '1 / -1' }}><span>Mô tả lỗi / Lý do đổi trả *</span>
                <textarea rows={3} className="input" required value={form.reason} onChange={(e) => setForm({ ...form, reason: e.target.value })} />
              </label>
            </div>
            <div className="row" style={{ justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy</button>
              <button type="submit" className="btn primary"><Icon name="checkCircle" size={14} /> Mở hồ sơ RMA 9 bước</button>
            </div>
          </form>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE DEBIT NOTE 1688 DETAIL ───────────────────────────────────────
  if (viewMode === 'detail-dn' && activeDn) {
    const relatedRma = rmaCases.find((r) => String(r.rmaCode).toUpperCase() === String(activeDn.rmaCode).toUpperCase()) || null;
    const cnMsg = buildChineseClaimText(activeDn, relatedRma);
    const vnMsg = buildVietnameseClaimText(activeDn, relatedRma);

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="RMA 9 Bước & Debit Note 1688"
          documentLabel={activeDn.debitNoteCode}
          title={`Phiếu Đòi Bồi Hoàn Xưởng 1688 · ${activeDn.debitNoteCode}`}
          subtitle={`Xưởng: ${activeDn.supplierName} · PO liên kết: ${activeDn.poCode} · Hồ sơ RMA: ${activeDn.rmaCode} · SKU: ${activeDn.skuCode}`}
          badges={(
            <>
              <span className={`badge ${activeDn.status === 'SETTLED' || activeDn.status === 'DEDUCTED_NEXT_PO' ? 'success' : 'warning'}`}>{activeDn.status}</span>
              <span className="badge info">{activeDn.claimAmountCny} ¥ (~{fmtMoney(activeDn.claimAmountVnd)})</span>
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={() => handleCopyText(cnMsg, 'tin nhắn WeChat tiếng Trung')}>
                <Icon name="copy" size={14} /> Copy tin WeChat tiếng Trung
              </button>
              {activeDn.status !== 'DEDUCTED_NEXT_PO' && activeDn.status !== 'SETTLED' && (
                <button type="button" className="btn primary sm" onClick={() => handleDebitStatus(activeDn, 'DEDUCTED_NEXT_PO')}>
                  <Icon name="checkCircle" size={14} /> Khấu trừ vào PO kế tiếp
                </button>
              )}
              {relatedRma && (
                <button type="button" className="btn ghost sm" onClick={() => openRmaDetail(relatedRma, 'wechat')}>
                  Mở hồ sơ {relatedRma.rmaCode}
                </button>
              )}
            </>
          )}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Số lượng lỗi (Grade C)" value={`${activeDn.defectQty} sp`} sub={`SKU ${activeDn.skuCode}`} iconName="package" tone="warn" />
          <KpiCard label="Giá trị đòi xưởng (CNY)" value={`${activeDn.claimAmountCny} ¥`} sub="Tự động quy đổi tỷ giá khóa" iconName="wallet" tone="info" />
          <KpiCard label="Giá trị quy đổi VNĐ" value={fmtMoney(activeDn.claimAmountVnd)} sub={`PO: ${activeDn.poCode}`} iconName="trendingUp" tone="ok" />
          <KpiCard label="Trạng thái xử lý" value={activeDn.status} sub={fmtDate(activeDn.createdAtUtc)} iconName="shieldCheck" />
        </div>

        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <h3 className="card-title"><Icon name="mail" size={16} /> Mẫu Tin Nhắn Đòi Xưởng 1688 / WeChat (Song ngữ Trung – Việt đầy đủ)</h3>
            <div className="row" style={{ gap: 6 }}>
              {['DRAFT', 'SENT_1688', 'DEDUCTED_NEXT_PO', 'SETTLED'].map((st) => (
                <button
                  key={st}
                  type="button"
                  className={`btn xs ${activeDn.status === st ? 'primary' : 'ghost'}`}
                  onClick={() => handleDebitStatus(activeDn, st)}
                >
                  {st}
                </button>
              ))}
            </div>
          </div>

          <div className="angle-grid-2">
            <div style={{ padding: 14, borderRadius: 10, background: '#f0fdf4', border: '1px solid #a7f3d0', display: 'grid', gap: 10 }}>
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong style={{ color: '#065f46', fontSize: 13 }}>Bản tiếng Trung gửi WeChat / WangWang 1688 (Nguyên văn)</strong>
                <button type="button" className="btn primary xs" onClick={() => handleCopyText(cnMsg, 'tin nhắn tiếng Trung (WeChat/1688)')}>
                  <Icon name="copy" size={12} /> Copy 1-click
                </button>
              </div>
              <div style={{ fontSize: 14, lineHeight: 1.7, color: '#0f172a', background: '#fff', padding: 12, borderRadius: 8, border: '1px solid #d1fae5', whiteSpace: 'pre-wrap' }}>
                {cnMsg}
              </div>
            </div>

            <div style={{ padding: 14, borderRadius: 10, background: '#f8fafc', border: '1px solid #e2e8f0', display: 'grid', gap: 10 }}>
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong style={{ color: '#0f172a', fontSize: 13 }}>Bản dịch tiếng Việt đối chiếu nội bộ</strong>
                <button type="button" className="btn ghost xs" onClick={() => handleCopyText(vnMsg, 'bản dịch tiếng Việt')}>
                  <Icon name="copy" size={12} /> Copy tiếng Việt
                </button>
              </div>
              <div style={{ fontSize: 13.5, lineHeight: 1.65, color: '#334155', background: '#fff', padding: 12, borderRadius: 8, border: '1px solid #e2e8f0', whiteSpace: 'pre-wrap' }}>
                {vnMsg}
              </div>
            </div>
          </div>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE RMA 9-STEP DETAIL WORKSPACE ──────────────────────────────────
  if (viewMode === 'detail-rma' && activeRma) {
    const activeStateIdx = rmaStates.findIndex((st) => st.toLowerCase() === String(activeRma.state || '').toLowerCase());
    const cnMessage = buildChineseClaimText(linkedDebitNote, activeRma);
    const vnMessage = buildVietnameseClaimText(linkedDebitNote, activeRma);
    const qrCodeVal = (activeRma.evidenceUrl || '').includes('code=')
      ? decodeURIComponent(activeRma.evidenceUrl.split('code=')[1] || `QR-${activeRma.skuCode}`)
      : `QR-${activeRma.skuCode}`;

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="RMA 9 Bước & Debit Note 1688"
          documentLabel={activeRma.rmaCode}
          title={`${activeRma.rmaCode} · Đơn ${activeRma.orderCode} (${activeRma.skuCode})`}
          subtitle={`Khách hàng: ${activeRma.customerName} (${activeRma.maskedPhone}) · Sản phẩm: ${activeRma.productName} · Cập nhật: ${fmtDate(activeRma.updatedAtUtc)}`}
          badges={(
            <>
              <span className="badge primary">{activeRma.state}</span>
              <span className={`badge ${activeRma.qcGrade === 'Grade A' ? 'success' : (activeRma.qcGrade === 'Grade B' ? 'warning' : 'danger')}`}>{activeRma.qcGrade}</span>
              {activeRma.replacementOrderCode && <span className="badge success">Đơn đổi 0đ: {activeRma.replacementOrderCode}</span>}
              {linkedDebitNote && <span className="badge warning">Debit Note: {linkedDebitNote.debitNoteCode} ({linkedDebitNote.status})</span>}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={() => handleExportRmaPdf(activeRma, linkedDebitNote)}>
                <Icon name="printer" size={14} /> In biên bản RMA (PDF)
              </button>
              <button type="button" className="btn ghost sm" onClick={() => handleTransitionRma(activeRma, 'RefundedOrExchanged', true)}>
                <Icon name="shoppingBag" size={14} /> Xuất đơn đổi mới 0đ
              </button>
              <button type="button" className="btn primary sm" onClick={() => handleTransitionRma(activeRma, 'SupplierChargeback', false)}>
                <Icon name="award" size={14} /> Đòi xưởng 1688 (Chargeback)
              </button>
            </>
          )}
        />

        {/* 9-Step Visual Stepper (Clickable to transition) */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
            <span style={{ fontSize: 12, fontWeight: 700, color: '#475569', textTransform: 'uppercase' }}>
              Quy trình RMA 9 Bước Khép Kín (Nhấn trực tiếp vào bước để chuyển trạng thái)
            </span>
            <span className="badge primary">Bước {Math.max(1, activeStateIdx + 1)} / {rmaStates.length || 10}</span>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(168px, 1fr))', gap: 8 }}>
            {rmaStates.map((st, idx) => {
              const isCurrent = idx === activeStateIdx;
              const isPast = idx < activeStateIdx;
              return (
                <button
                  key={st}
                  type="button"
                  onClick={() => handleTransitionRma(activeRma, st, st === 'RefundedOrExchanged')}
                  style={{
                    textAlign: 'left',
                    padding: '9px 11px',
                    borderRadius: 9,
                    border: `1.5px solid ${isCurrent ? '#00703c' : (isPast ? '#a7f3d0' : '#e2e8f0')}`,
                    background: isCurrent ? '#00703c' : (isPast ? '#ecfdf5' : '#f8fafc'),
                    color: isCurrent ? '#ffffff' : (isPast ? '#065f46' : '#475569'),
                    cursor: 'pointer',
                    fontFamily: 'inherit',
                    transition: 'all .14s'
                  }}
                >
                  <div style={{ fontSize: 11.5, fontWeight: 700 }}>{RMA_STATE_LABELS[st] || `${idx + 1}. ${st}`}</div>
                  <div style={{ fontSize: 10.5, opacity: isCurrent ? 0.9 : 0.75, marginTop: 2 }} className="mono">{st}</div>
                </button>
              );
            })}
          </div>
        </div>

        {/* KPI Strip */}
        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Trạng thái RMA" value={activeRma.state} sub={RMA_STATE_LABELS[activeRma.state] || ''} iconName="gitBranch" />
          <KpiCard label="Hạng QC tại kho" value={activeRma.qcGrade} sub={activeRma.qcGrade === 'Grade C' ? 'Lỗi xưởng NSX' : 'Kiểm định nội bộ'} iconName="shieldCheck" tone="warn" />
          <KpiCard label="Số tiền hoàn / đối chiếu" value={fmtMoney(activeRma.refundAmountVnd)} sub={`Đơn gốc ${activeRma.orderCode}`} iconName="wallet" tone="info" />
          <KpiCard label="Đơn đổi mới 0đ" value={activeRma.replacementOrderCode || 'Chưa xuất'} sub={activeRma.replacementOrderCode ? 'Đã tạo đơn bù 0đ' : 'Nhấn Xuất đơn đổi mới 0đ'} iconName="shoppingBag" tone={activeRma.replacementOrderCode ? 'ok' : 'brand'} />
        </div>

        {/* Tabs */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="pill-tabs" role="tablist" style={{ marginBottom: 14 }}>
            <button type="button" role="tab" aria-selected={detailTab === 'evidence'} className={`pill-tab ${detailTab === 'evidence' ? 'active' : ''}`} onClick={() => setDetailTab('evidence')}>
              <Icon name="shieldCheck" size={14} /> 1. Hồ sơ Khách hàng, Đơn hàng &amp; Bằng chứng QR
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'wechat'} className={`pill-tab ${detailTab === 'wechat' ? 'active' : ''}`} onClick={() => setDetailTab('wechat')}>
              <Icon name="mail" size={14} /> 2. Tin nhắn WeChat / 1688 Đòi Xưởng &amp; Khấu trừ PO
            </button>
          </div>

          {detailTab === 'evidence' && (
            <div className="dash-grid-2" style={{ marginBottom: 0 }}>
              <div className="drawer-section">
                <div className="drawer-section-title">Thông tin Khách hàng, Đơn hàng &amp; Lý do RMA</div>
                <div className="kv-grid" style={{ marginBottom: 12 }}>
                  <div><div className="kv-label">Mã RMA</div><div className="kv-val mono">{activeRma.rmaCode}</div></div>
                  <div><div className="kv-label">Mã đơn gốc</div><div className="kv-val mono">{activeRma.orderCode}</div></div>
                  <div><div className="kv-label">Khách hàng</div><div className="kv-val">{activeRma.customerName}</div></div>
                  <div><div className="kv-label">SĐT (đã che PII)</div><div className="kv-val mono">{activeRma.maskedPhone}</div></div>
                  <div><div className="kv-label">Mã SKU</div><div className="kv-val mono">{activeRma.skuCode}</div></div>
                  <div><div className="kv-label">Tên sản phẩm</div><div className="kv-val">{activeRma.productName}</div></div>
                </div>
                <div style={{ padding: 12, borderRadius: 8, background: '#fff', border: '1px solid #e2e8f0' }}>
                  <div className="kv-label" style={{ marginBottom: 4 }}>Mô tả lỗi &amp; Lý do đổi trả</div>
                  <div style={{ fontSize: 13.5, color: '#0f172a', lineHeight: 1.55 }}>{activeRma.reason}</div>
                </div>
                <div className="row" style={{ gap: 8, marginTop: 12 }}>
                  <button type="button" className="btn ghost sm" onClick={() => onNavigate?.('finance-law', 'verify-qr')}>
                    <Icon name="externalLink" size={13} /> Mở cổng tra cứu /verify QR
                  </button>
                  <button type="button" className="btn primary sm" onClick={() => setDetailTab('wechat')}>
                    <Icon name="mail" size={13} /> Sang tab Tin nhắn WeChat Đòi Xưởng
                  </button>
                </div>
              </div>

              <div className="drawer-section" style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 10 }}>
                <div style={{ fontSize: 13, fontWeight: 700, color: '#0f172a' }}>Bằng chứng Tem QR Nội tại (/verify)</div>
                <DeepQrZoomCard
                  code={qrCodeVal}
                  title={`Bằng chứng QR RMA — ${activeRma.rmaCode}`}
                  subtitle={activeRma.evidenceUrl || `/verify?code=${qrCodeVal}`}
                  sizePx={148}
                />
                <div className="mono muted" style={{ fontSize: 11.5 }}>{activeRma.evidenceUrl || `/verify?code=${qrCodeVal}`}</div>
              </div>
            </div>
          )}

          {/* Full WeChat Factory Claim section (always shown on Tab 2, and also quick-accessible) */}
          {detailTab === 'wechat' && (
            <div style={{ display: 'grid', gap: 14 }}>
              <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 8, padding: '10px 14px', borderRadius: 10, background: '#f8fafc', border: '1px solid #e2e8f0' }}>
                <div>
                  {linkedDebitNote ? (
                    <div style={{ fontSize: 13 }}>
                      Phiếu Debit Note đang liên kết: <strong className="mono">{linkedDebitNote.debitNoteCode}</strong> · Đòi <strong>{linkedDebitNote.claimAmountCny} ¥ ({fmtMoney(linkedDebitNote.claimAmountVnd)})</strong> · Trạng thái: <span className={`badge ${linkedDebitNote.status === 'DEDUCTED_NEXT_PO' || linkedDebitNote.status === 'SETTLED' ? 'success' : 'warning'}`}>{linkedDebitNote.status}</span>
                    </div>
                  ) : (
                    <div style={{ fontSize: 13 }}>
                      Chưa sinh bản ghi Debit Note chính thức cho <strong>{activeRma.rmaCode}</strong>. Nhấn nút bên phải để chuyển sang <code>SupplierChargeback</code> và tự động lưu Debit Note!
                    </div>
                  )}
                </div>
                <div className="row" style={{ gap: 8 }}>
                  {!linkedDebitNote ? (
                    <button type="button" className="btn primary sm" onClick={() => handleTransitionRma(activeRma, 'SupplierChargeback', false)}>
                      <Icon name="award" size={14} /> Tạo Supplier Debit Note 1688
                    </button>
                  ) : (
                    <>
                      <button type="button" className="btn ghost sm" onClick={() => handleDebitStatus(linkedDebitNote, 'SENT_1688')}>
                        Đánh dấu Đã gửi 1688
                      </button>
                      <button type="button" className="btn primary sm" onClick={() => handleDebitStatus(linkedDebitNote, 'DEDUCTED_NEXT_PO')}>
                        <Icon name="checkCircle" size={14} /> Khấu trừ vào PO kế tiếp
                      </button>
                    </>
                  )}
                </div>
              </div>

              <div className="angle-grid-2">
                <div style={{ padding: 14, borderRadius: 10, background: '#f0fdf4', border: '1px solid #a7f3d0', display: 'grid', gap: 10 }}>
                  <div className="row" style={{ justifyContent: 'space-between' }}>
                    <strong style={{ color: '#065f46', fontSize: 13 }}>Tin nhắn tiếng Trung gửi Xưởng 1688 / WeChat (Đầy đủ, không cắt chữ)</strong>
                    <button type="button" className="btn primary xs" onClick={() => handleCopyText(cnMessage, 'tin nhắn tiếng Trung WeChat/1688')}>
                      <Icon name="copy" size={12} /> Copy 1-click
                    </button>
                  </div>
                  <div style={{ fontSize: 14, lineHeight: 1.7, color: '#0f172a', background: '#fff', padding: 12, borderRadius: 8, border: '1px solid #d1fae5', whiteSpace: 'pre-wrap' }}>
                    {cnMessage}
                  </div>
                </div>

                <div style={{ padding: 14, borderRadius: 10, background: '#f8fafc', border: '1px solid #e2e8f0', display: 'grid', gap: 10 }}>
                  <div className="row" style={{ justifyContent: 'space-between' }}>
                    <strong style={{ color: '#0f172a', fontSize: 13 }}>Bản dịch tiếng Việt đầy đủ (Đối chiếu CSKH &amp; Kế toán)</strong>
                    <button type="button" className="btn ghost xs" onClick={() => handleCopyText(vnMessage, 'bản dịch tiếng Việt')}>
                      <Icon name="copy" size={12} /> Copy tiếng Việt
                    </button>
                  </div>
                  <div style={{ fontSize: 13.5, lineHeight: 1.65, color: '#334155', background: '#fff', padding: 12, borderRadius: 8, border: '1px solid #e2e8f0', whiteSpace: 'pre-wrap' }}>
                    {vnMessage}
                  </div>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Always-visible compact WeChat Copy banner when on Tab 1 too so operators never have to hunt */}
        {detailTab === 'evidence' && (
          <div className="card" style={{ marginBottom: 0, borderLeft: '4px solid #00703c' }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8, flexWrap: 'wrap', gap: 8 }}>
              <strong style={{ fontSize: 13.5, color: '#065f46' }}>Mẫu tin nhắn WeChat / 1688 đòi xưởng (Nguyên văn tiếng Trung + Tiếng Việt)</strong>
              <div className="row" style={{ gap: 6 }}>
                <button type="button" className="btn primary xs" onClick={() => handleCopyText(cnMessage, 'tin nhắn tiếng Trung')}>
                  <Icon name="copy" size={12} /> Copy tiếng Trung
                </button>
                {linkedDebitNote && linkedDebitNote.status !== 'DEDUCTED_NEXT_PO' && (
                  <button type="button" className="btn ghost xs" onClick={() => handleDebitStatus(linkedDebitNote, 'DEDUCTED_NEXT_PO')}>
                    Khấu trừ PO kế tiếp
                  </button>
                )}
              </div>
            </div>
            <div style={{ fontSize: 13.5, color: '#0f172a', background: '#f8fafc', padding: 10, borderRadius: 8, border: '1px solid #e2e8f0', whiteSpace: 'pre-wrap', marginBottom: 6 }}>
              {cnMessage}
            </div>
            <div className="muted" style={{ fontSize: 12.5, whiteSpace: 'pre-wrap' }}>{vnMessage}</div>
          </div>
        )}
      </div>
    );
  }

  // ── DEFAULT LIST VIEW ──────────────────────────────────────────────────────
  return (
    <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
      <div className="card">
        <div className="card-header" style={{ marginBottom: 0, paddingBottom: 0, borderBottom: 'none' }}>
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Trung tâm RMA 9 Bước &amp; Phiếu Đòi Bồi hoàn Xưởng 1688 (Debit Note)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Quy trình RMA khép kín có đối chứng video + tem QR nội tại (/verify), xuất đơn đổi mới 0đ &amp; tạo Debit Note tiếng Trung trừ công nợ xưởng 1688. Nhấn vào bất kỳ hồ sơ RMA hoặc Debit Note nào để mở trang chi tiết 9 bước.
            </p>
          </div>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn ghost sm" onClick={() => onNavigate?.('finance-law', 'verify-qr')}>
              <Icon name="shieldCheck" size={14} /> Mở cổng /verify QR
            </button>
            <button type="button" className="btn primary sm" onClick={() => setViewMode('create-rma')}>
              <Icon name="plus" size={14} /> + Mở hồ sơ RMA
            </button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="Tổng hồ sơ RMA" value={s.totalRma ?? 0} sub={`${s.openRma ?? 0} đang xử lý`} iconName="award" />
          <KpiCard label="Supplier Debit Notes" value={s.totalDebitNotes ?? 0} sub="Đòi bồi hoàn 1688" iconName="mail" tone="warn" />
          <KpiCard label="Tổng đòi xưởng (CNY)" value={`${Number(s.totalClaimCny || 0).toFixed(1)} ¥`} sub="Khấu trừ PO kế tiếp" iconName="wallet" tone="info" />
          <KpiCard label="Giá trị quy đổi VNĐ" value={fmtMoney(s.totalClaimVnd || 0)} sub="Bảo vệ biên lợi nhuận" iconName="trendingUp" tone="ok" />
        </div>
      </div>

      {/* RMA Cases List */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="award" size={15} /> Hồ sơ Đổi trả RMA 9 Trạng thái ({rmaCases.length})</h3>
          <button type="button" className="btn primary xs" onClick={() => setViewMode('create-rma')}><Icon name="plus" size={12} /> Tạo RMA mới</button>
        </div>

        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã RMA</th>
                <th>Đơn &amp; SKU</th>
                <th>Khách hàng &amp; Lý do</th>
                <th>Trạng thái (9-State)</th>
                <th>Đơn đổi 0đ / QC</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {rmaCases.map((r) => (
                <tr
                  key={r.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openRmaDetail(r, 'evidence'); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openRmaDetail(r, 'evidence'); }}
                >
                  <td><strong className="mono">{r.rmaCode}</strong></td>
                  <td><div><strong>{r.orderCode}</strong></div><div className="muted" style={{ fontSize: 12 }}>{r.skuCode}</div></td>
                  <td><div>{r.customerName} ({r.maskedPhone})</div><div className="muted" style={{ fontSize: 12 }}>{r.reason}</div></td>
                  <td>
                    <select className="input" style={{ padding: '4px 8px', fontSize: 12 }} value={r.state} onChange={(e) => handleTransitionRma(r, e.target.value)}>
                      {rmaStates.length === 0 && <option value={r.state || ''}>{r.state || '— Đang tải trạng thái —'}</option>}
                      {rmaStates.map((st) => <option key={st} value={st}>{st}</option>)}
                    </select>
                  </td>
                  <td style={{ fontSize: 12 }}>
                    <span className="badge info">{r.qcGrade}</span>{' '}
                    {r.replacementOrderCode && <span className="badge success">{r.replacementOrderCode}</span>}
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openRmaDetail(r, 'evidence')}>Xem chi tiết</button>
                      <button type="button" className="btn ghost xs" onClick={() => handleTransitionRma(r, 'RefundedOrExchanged', true)}>Đổi 0đ</button>
                      <button type="button" className="btn primary xs" onClick={() => handleTransitionRma(r, 'SupplierChargeback', false)}>Đòi 1688</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Supplier Debit Notes 1688 */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="mail" size={15} /> Phiếu Đòi Bồi Hoàn Xưởng 1688 — Supplier Debit Notes ({debitNotes.length})</h3>
          <span className="muted" style={{ fontSize: 12 }}>Nhấn dòng để mở toàn văn tin nhắn WeChat song ngữ &amp; khấu trừ PO</span>
        </div>
        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã Debit Note</th>
                <th>Xưởng &amp; SKU</th>
                <th>SL &amp; Số tiền đòi</th>
                <th>Mẫu tin nhắn tiếng Trung (WeChat / 1688)</th>
                <th>Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {debitNotes.map((dn) => (
                <tr
                  key={dn.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openDnDetail(dn); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openDnDetail(dn); }}
                >
                  <td><strong className="mono">{dn.debitNoteCode}</strong><div className="muted" style={{ fontSize: 11 }}>{dn.rmaCode}</div></td>
                  <td><div>{dn.supplierName}</div><div className="muted" style={{ fontSize: 12 }}>{dn.skuCode} ({dn.poCode})</div></td>
                  <td className="tnum">{dn.defectQty} sp · <strong>{dn.claimAmountCny}¥</strong> ({fmtMoney(dn.claimAmountVnd)})</td>
                  <td style={{ maxWidth: 320, fontSize: 12 }}>{dn.cnMessageTemplate}</td>
                  <td><span className={`badge ${dn.status === 'SETTLED' || dn.status === 'DEDUCTED_NEXT_PO' ? 'success' : 'warning'}`}>{dn.status}</span></td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openDnDetail(dn)}>Xem chi tiết</button>
                      <button type="button" className="btn ghost xs" onClick={() => handleCopyText(dn.cnMessageTemplate, `tin nhắn ${dn.debitNoteCode}`)}>Copy CN</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
