import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { DeepFullPageHeader, DeepQrZoomCard, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function WmsDeepPage({ notify }) {
  const [data, setData] = useState({ summary: {}, waves: [], returnInspections: [] });

  // Full-Page Workspace state: 'list' | 'detail-wave' | 'create-wave' | 'detail-qc' | 'create-qc'
  const [viewMode, setViewMode] = useState('list');
  const [selectedWaveId, setSelectedWaveId] = useState(null);
  const [selectedQcId, setSelectedQcId] = useState(null);

  const [scanInput, setScanInput] = useState('OFF-LIGHTBAR-PRO');
  const [scanQty, setScanQty] = useState(1);
  const [scanLogs, setScanLogs] = useState([]);

  const [waveForm, setWaveForm] = useState({
    carrierName: 'SPX Express',
    cutOffSlot: '16:00',
    orderCodesCsv: 'DH-261203, DH-261207, DH-261211',
    totalUnits: 6
  });

  const [qcForm, setQcForm] = useState({
    orderCode: 'DH-261210',
    trackingCode: 'VTP261210',
    skuCode: 'CARE-EMS-NECK',
    qcGrade: 'Grade C',
    sealQrCode: 'QR-EMS-2612-09',
    unboxingVideoNote: 'Hàng hoàn về kiểm tra lỗi mạch NSX — lập Debit Note 1688',
    quantity: 1
  });

  const load = useCallback(async () => {
    try {
      const res = await api.getWmsDeep();
      setData(res || { summary: {}, waves: [], returnInspections: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được WMS Deep.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  const waves = data.waves || [];
  const returnInspections = data.returnInspections || [];

  const activeWave = useMemo(
    () => waves.find((w) => w.id === selectedWaveId) || null,
    [waves, selectedWaveId]
  );

  const activeQc = useMemo(
    () => returnInspections.find((r) => r.id === selectedQcId) || null,
    [returnInspections, selectedQcId]
  );

  const openWaveWorkbench = useCallback((wave) => {
    if (!wave) return;
    setSelectedWaveId(wave.id);
    setScanInput(wave.lastScannedSku || 'OFF-LIGHTBAR-PRO');
    setScanQty(1);
    setViewMode('detail-wave');
  }, []);

  const openQcDetail = useCallback((qc) => {
    if (!qc) return;
    setSelectedQcId(qc.id);
    setViewMode('detail-qc');
  }, []);

  async function handleCreateWave(e) {
    e.preventDefault();
    try {
      const created = await api.createPickingWave({
        ...waveForm,
        totalUnits: Number(waveForm.totalUnits) || 4
      });
      notify?.(`Đã tạo Wave Picking ${created?.waveCode || ''} theo giờ cắt ${waveForm.cutOffSlot}.`, 'ok');
      await load();
      if (created?.id) {
        setSelectedWaveId(created.id);
        setViewMode('detail-wave');
      } else {
        setViewMode('list');
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleScan(wave, customSku = null, customQty = 1) {
    try {
      const skuToScan = (customSku || scanInput || 'OFF-LIGHTBAR-PRO').trim().toUpperCase();
      const inc = Math.max(1, Number(customQty) || 1);
      const updated = await api.verifyScanToPack(wave.id, {
        skuCode: skuToScan,
        scannedUnitsIncrement: inc
      });
      setScanLogs((prev) => [
        {
          id: `${Date.now()}-${Math.random()}`,
          waveCode: wave.waveCode,
          skuCode: skuToScan,
          qty: inc,
          scannedTotal: updated?.scannedUnits ?? (wave.scannedUnits + inc),
          totalUnits: updated?.totalUnits ?? wave.totalUnits,
          at: new Date().toLocaleTimeString('vi-VN')
        },
        ...prev.slice(0, 14)
      ]);
      notify?.(`Scan-to-Pack khớp 100% (${skuToScan} +${inc}) + cấp tem NĐ43 cho ${wave.waveCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handlePrintNd43Labels(wave, specificOrder = null) {
    try {
      const ordersList = String(wave.orderCodesCsv || '')
        .split(',')
        .map((x) => x.trim())
        .filter(Boolean);
      const targetOrders = specificOrder ? [specificOrder] : (ordersList.length > 0 ? ordersList : [wave.waveCode]);
      const rows = targetOrders.map((ord, idx) => [
        `${wave.qrSealBatch}-${String(idx + 1).padStart(2, '0')}`,
        ord,
        wave.lastScannedSku || 'OFF-LIGHTBAR-PRO',
        'Trung Quốc (Made in China) · NK: CÔNG TY TNHH TMĐT DROPSHIPOPSVN',
        'Đáp ứng NĐ 43/2017 & NĐ 111/2021 · Quét QR /verify bảo hành 12 tháng'
      ]);
      await api.export.tablePdf({
        title: `Phiếu in Nhãn phụ NĐ 43/2017 & Dải QR — ${wave.waveCode}`,
        subtitle: `ĐVVC: ${wave.carrierName} (Cắt ${wave.cutOffSlot}) · Tổng tem: ${wave.nd43SubLabelCount}`,
        fileName: `DropshipOpsVN-ND43-${wave.waveCode}`,
        columns: ['Mã Tem QR Seal', 'Mã Đơn Hàng', 'SKU', 'Xuất xứ & Đơn vị NK', 'Chuẩn Pháp lý NĐ 43'],
        rows
      }, `DropshipOpsVN-ND43-${wave.waveCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không in được nhãn phụ NĐ 43.', 'err');
    }
  }

  async function handleRecordQc(e) {
    e.preventDefault();
    try {
      const created = await api.recordReturnQc({
        ...qcForm,
        quantity: Number(qcForm.quantity) || 1
      });
      notify?.(
        created.debitNoteCode
          ? `Đã phân hạng Grade C -> Tự động sinh Debit Note ${created.debitNoteCode}!`
          : `Đã ghi nhận QC hàng hoàn (${created.qcGrade}).`,
        'ok'
      );
      await load();
      if (created?.id) {
        setSelectedQcId(created.id);
        setViewMode('detail-qc');
      } else {
        setViewMode('list');
      }
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleEscalateGradeCDebitNote(qc) {
    try {
      const created = await api.recordReturnQc({
        orderCode: qc.orderCode,
        trackingCode: qc.trackingCode,
        skuCode: qc.skuCode,
        qcGrade: 'Grade C',
        sealQrCode: qc.sealQrCode,
        unboxingVideoNote: `${qc.unboxingVideoNote || 'Lỗi NSX'} — Chuyển hạng Grade C lập SupplierDebitNote 1688`,
        quantity: qc.quantity || 1,
        unitCostVnd: qc.unitCostVnd || 0
      });
      notify?.(`Đã tự động sinh Supplier Debit Note ${created?.debitNoteCode || 'DN1688'} cho đơn ${qc.orderCode}!`, 'ok');
      await load();
      if (created?.id) setSelectedQcId(created.id);
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleExportQcPdf(qc) {
    try {
      await api.export.tablePdf({
        title: `Biên bản Kiểm định QC Hàng Hoàn — ${qc.returnCode}`,
        subtitle: `Đơn ${qc.orderCode} · SKU ${qc.skuCode} · ${qc.qcGrade}`,
        fileName: `DropshipOpsVN-QC-${qc.returnCode}`,
        columns: ['Chỉ tiêu kiểm định', 'Kết quả thực tế'],
        rows: [
          ['Mã kiểm định QC', qc.returnCode],
          ['Mã đơn / Vận đơn', `${qc.orderCode} · ${qc.trackingCode || '—'}`],
          ['SKU / Sản phẩm', `${qc.skuCode} — ${qc.productName}`],
          ['Phân hạng & Hành động', `${qc.qcGrade} (${qc.qcAction})`],
          ['Mã Tem Seal QR', qc.sealQrCode],
          ['Số lượng / Giá vốn', `${qc.quantity} sp · ${fmtMoney(qc.unitCostVnd)}`],
          ['In lại nhãn phụ NĐ 43', qc.nd43SubLabelReprint ? 'Có (Grade B)' : 'Không'],
          ['Debit Note Xưởng 1688', qc.debitNoteCode || 'Không phát sinh'],
          ['Ghi chú video mở hoàn', qc.unboxingVideoNote || '—']
        ]
      }, `DropshipOpsVN-QC-${qc.returnCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không xuất được biên bản QC.', 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'WMS Wave Pick, Scan-to-Pack & QC Hoàn',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('wms'), 'DropshipOpsVN-WMS-Deep.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('wms'), 'DropshipOpsVN-WMS-Deep.pdf')
  }), []);

  // ── FULL-PAGE CREATE WAVE ──────────────────────────────────────────────────
  if (viewMode === 'create-wave') {
    const parsedOrders = String(waveForm.orderCodesCsv || '').split(',').map((x) => x.trim()).filter(Boolean);
    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="WMS Wave Picking & QC Hoàn"
          documentLabel="Tạo Wave Picking mới"
          title="Khởi tạo Sóng Nhặt Hàng (Wave Picking) theo Khung giờ Cắt ĐVVC"
          subtitle="Gom đơn hàng cùng ĐVVC vào 1 sóng nhặt, cấp dải tem QR Seal Batch nội tại và mở bàn Scan-to-Pack ngay sau khi tạo."
          badges={<span className="badge primary">Wave Picking Builder</span>}
          onBack={() => setViewMode('list')}
        />

        <div className="card">
          <div className="card-header">
            <h3 className="card-title"><Icon name="listChecks" size={15} /> Cấu hình Sóng nhặt hàng ({parsedOrders.length} đơn)</h3>
          </div>
          <form onSubmit={handleCreateWave} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <label className="field">
                <span>Hãng vận chuyển (ĐVVC) *</span>
                <select className="input" value={waveForm.carrierName} onChange={(e) => setWaveForm({ ...waveForm, carrierName: e.target.value })}>
                  <option>SPX Express</option><option>GHN Express</option><option>J&amp;T Express</option><option>Viettel Post</option><option>GHTK</option>
                </select>
              </label>
              <label className="field">
                <span>Khung giờ cắt bàn giao *</span>
                <select className="input" value={waveForm.cutOffSlot} onChange={(e) => setWaveForm({ ...waveForm, cutOffSlot: e.target.value })}>
                  <option value="11:00">11:00 sáng (Sóng sáng)</option>
                  <option value="16:00">16:00 chiều (Sóng chiều)</option>
                  <option value="19:30">19:30 tối (Sóng hỏa tốc)</option>
                </select>
              </label>
              <label className="field">
                <span>Tổng số sản phẩm (Units) cần quét *</span>
                <input type="number" min={1} className="input" required value={waveForm.totalUnits} onChange={(e) => setWaveForm({ ...waveForm, totalUnits: e.target.value })} />
              </label>
              <label className="field" style={{ gridColumn: '1 / -1' }}>
                <span>Danh sách mã đơn trong sóng (ngăn cách bằng dấu phẩy) *</span>
                <input className="input" required value={waveForm.orderCodesCsv} onChange={(e) => setWaveForm({ ...waveForm, orderCodesCsv: e.target.value })} />
              </label>
            </div>
            <div className="row" style={{ justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy</button>
              <button type="submit" className="btn primary"><Icon name="checkCircle" size={14} /> Tạo Wave &amp; Mở bàn Scan-to-Pack</button>
            </div>
          </form>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE CREATE RETURN QC ─────────────────────────────────────────────
  if (viewMode === 'create-qc') {
    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="WMS Wave Picking & QC Hoàn"
          documentLabel="Ghi nhận QC Hàng hoàn mới"
          title="Kiểm định QC Hàng Hoàn 3 Hạng (Grade A / B / C)"
          subtitle="Đối chứng tem Seal QR + video mở kiện hàng hoàn. Nếu chọn Grade C (Lỗi xưởng), hệ thống tự động sinh SupplierDebitNote tiếng Trung đòi xưởng 1688."
          badges={(
            <span className={`badge ${qcForm.qcGrade === 'Grade A' ? 'success' : (qcForm.qcGrade === 'Grade B' ? 'warning' : 'danger')}`}>
              {qcForm.qcGrade}
            </span>
          )}
          onBack={() => setViewMode('list')}
        />

        {qcForm.qcGrade === 'Grade C' && (
          <div style={{ padding: '12px 16px', borderRadius: 10, background: '#fef2f2', border: '1px solid #fecaca', color: '#991b1b', fontSize: 13 }}>
            <strong>Tự động kích hoạt SupplierDebitNote 1688:</strong> Khi lưu QC <strong>Grade C</strong>, hệ thống sẽ tự động sinh phiếu đòi bồi hoàn tiếng Trung (WeChat/1688) để khấu trừ vào PO kế tiếp.
          </div>
        )}

        <div className="card">
          <div className="card-header">
            <h3 className="card-title"><Icon name="shieldCheck" size={15} /> Phiếu kiểm định hàng hoàn tại kho</h3>
          </div>
          <form onSubmit={handleRecordQc} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <label className="field"><span>Mã đơn hàng *</span><input className="input" required value={qcForm.orderCode} onChange={(e) => setQcForm({ ...qcForm, orderCode: e.target.value })} /></label>
              <label className="field"><span>Mã vận đơn hoàn</span><input className="input" value={qcForm.trackingCode} onChange={(e) => setQcForm({ ...qcForm, trackingCode: e.target.value })} /></label>
              <label className="field"><span>Mã SKU *</span><input className="input" required value={qcForm.skuCode} onChange={(e) => setQcForm({ ...qcForm, skuCode: e.target.value })} /></label>
              <label className="field"><span>Số lượng hoàn</span><input type="number" min={1} className="input" value={qcForm.quantity} onChange={(e) => setQcForm({ ...qcForm, quantity: e.target.value })} /></label>
              <label className="field"><span>Phân hạng QC *</span>
                <select className="input" value={qcForm.qcGrade} onChange={(e) => setQcForm({ ...qcForm, qcGrade: e.target.value })}>
                  <option value="Grade A">Grade A: Nguyên seal — Nhập lại tồn bán ngay</option>
                  <option value="Grade B">Grade B: Rách vỏ hộp — Đóng gói lại &amp; in lại tem NĐ 43</option>
                  <option value="Grade C">Grade C: Lỗi kỹ thuật NSX — Tự sinh Debit Note 1688</option>
                </select>
              </label>
              <label className="field"><span>Mã Tem Seal QR trên kiện</span><input className="input" value={qcForm.sealQrCode} onChange={(e) => setQcForm({ ...qcForm, sealQrCode: e.target.value })} /></label>
              <label className="field" style={{ gridColumn: '1 / -1' }}><span>Biên bản / Ghi chú Video mở hoàn (đối chứng sàn &amp; xưởng)</span>
                <textarea rows={3} className="input" value={qcForm.unboxingVideoNote} onChange={(e) => setQcForm({ ...qcForm, unboxingVideoNote: e.target.value })} />
              </label>
            </div>
            <div className="row" style={{ justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn ghost" onClick={() => setViewMode('list')}>Hủy</button>
              <button type="submit" className="btn primary"><Icon name="checkCircle" size={14} /> Lưu kết quả Kiểm định QC</button>
            </div>
          </form>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE WAVE WORKBENCH ───────────────────────────────────────────────
  if (viewMode === 'detail-wave' && activeWave) {
    const waveOrders = String(activeWave.orderCodesCsv || '')
      .split(',')
      .map((x) => x.trim())
      .filter(Boolean);
    const pct = activeWave.totalUnits > 0 ? Math.min(100, Math.round((activeWave.scannedUnits * 100) / activeWave.totalUnits)) : 0;
    const isVerified = activeWave.scanToPackStatus === 'VERIFIED';

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="WMS Wave Picking & QC Hoàn"
          documentLabel={activeWave.waveCode}
          title={`Bàn Scan-to-Pack · ${activeWave.waveCode} (${activeWave.carrierName})`}
          subtitle={`Giờ cắt bàn giao: ${activeWave.cutOffSlot} · Dải tem QR: ${activeWave.qrSealBatch} · Cập nhật: ${fmtDate(activeWave.updatedAtUtc)}`}
          badges={(
            <>
              <span className={`badge ${isVerified ? 'success' : 'warning'}`}>{activeWave.scanToPackStatus} ({pct}%)</span>
              <span className="badge info">{activeWave.carrierName} · Cắt {activeWave.cutOffSlot}</span>
              <span className="badge primary">{activeWave.nd43SubLabelCount} tem NĐ 43 đã cấp</span>
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
              <button type="button" className="btn primary sm" onClick={() => handlePrintNd43Labels(activeWave)}>
                <Icon name="printer" size={14} /> In nhãn phụ NĐ 43 (PDF A4)
              </button>
            </>
          )}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Tiến độ Scan-to-Pack" value={`${activeWave.scannedUnits} / ${activeWave.totalUnits} sp`} sub={`${pct}% hoàn thành`} iconName="listChecks" tone={isVerified ? 'ok' : 'warn'} />
          <KpiCard label="Số đơn trong sóng" value={waveOrders.length || activeWave.totalOrders} sub={`ĐVVC ${activeWave.carrierName}`} iconName="shoppingBag" />
          <KpiCard label="Tem NĐ 43 / 111 đã in" value={activeWave.nd43SubLabelCount} sub="Cấp tự động theo lượt quét" iconName="printer" tone="info" />
          <KpiCard label="SKU quét gần nhất" value={activeWave.lastScannedSku || 'Chưa quét'} sub={`Seal Batch: ${activeWave.qrSealBatch}`} iconName="zap" />
        </div>

        {/* Real SKU / Order Scan-to-Pack Input Bar + QR Batch Preview */}
        <div className="dash-grid-2" style={{ marginBottom: 0 }}>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title"><Icon name="zap" size={16} /> Quét mã vạch SKU / Mã đơn (Scan-to-Pack Barcode Input)</h3>
              <span className="badge primary">{activeWave.scannedUnits}/{activeWave.totalUnits} units</span>
            </div>

            <div style={{ marginBottom: 12 }}>
              <div className="match-bar-track" style={{ height: 10 }}>
                <div className="match-bar-fill" style={{ width: `${pct}%`, background: isVerified ? '#059669' : '#0f766e' }} />
              </div>
            </div>

            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (!isVerified) handleScan(activeWave, scanInput, scanQty);
              }}
              style={{ display: 'grid', gap: 10 }}
            >
              <div className="row" style={{ gap: 8, alignItems: 'flex-end', flexWrap: 'wrap' }}>
                <label className="field" style={{ flex: '2 1 240px' }}>
                  <span>Nhập hoặc bắn súng Barcode SKU / Mã đơn *</span>
                  <input
                    className="input mono"
                    value={scanInput}
                    onChange={(e) => setScanInput(e.target.value)}
                    placeholder="VD: OFF-LIGHTBAR-PRO hoặc DH-261203"
                    disabled={isVerified}
                  />
                </label>
                <label className="field" style={{ width: 100 }}>
                  <span>SL quét</span>
                  <input type="number" min={1} max={50} className="input" value={scanQty} onChange={(e) => setScanQty(e.target.value)} disabled={isVerified} />
                </label>
                <button type="submit" className="btn primary" disabled={isVerified} style={{ height: 37 }}>
                  <Icon name="checkCircle" size={14} /> {isVerified ? 'Đã khóa sóng 100%' : 'Xác thực Scan-to-Pack'}
                </button>
              </div>
              <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                <span className="muted" style={{ fontSize: 12 }}>Quét nhanh SKU mẫu:</span>
                {['OFF-LIGHTBAR-PRO', 'TECH-HUB-USB4', 'CARE-EMS-NECK'].map((sku) => (
                  <button
                    key={sku}
                    type="button"
                    className="btn ghost xs"
                    disabled={isVerified}
                    onClick={() => {
                      setScanInput(sku);
                      handleScan(activeWave, sku, 1);
                    }}
                  >
                    +1 {sku}
                  </button>
                ))}
              </div>
            </form>

            {scanLogs.filter((l) => l.waveCode === activeWave.waveCode).length > 0 && (
              <div style={{ marginTop: 14, display: 'grid', gap: 6 }}>
                <div style={{ fontSize: 11.5, fontWeight: 700, color: '#64748b', textTransform: 'uppercase' }}>Nhật ký quét phiên hiện tại</div>
                {scanLogs.filter((l) => l.waveCode === activeWave.waveCode).map((log) => (
                  <div key={log.id} style={{ padding: '7px 10px', borderRadius: 8, background: '#ecfdf5', border: '1px solid #a7f3d0', fontSize: 12.5, display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                    <span><strong className="mono">{log.skuCode}</strong> ×{log.qty} → Khớp đóng gói ({log.scannedTotal}/{log.totalUnits})</span>
                    <span className="muted">{log.at}</span>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className="card" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 10 }}>
            <div style={{ fontSize: 13, fontWeight: 700, color: '#0f172a' }}>Dải Tem QR Seal &amp; Nhãn NĐ 43</div>
            <DeepQrZoomCard
              code={activeWave.qrSealBatch}
              title={`Dải Tem QR Seal — ${activeWave.waveCode}`}
              subtitle={`${activeWave.carrierName} · Giờ cắt ${activeWave.cutOffSlot}`}
              sizePx={136}
            />
            <button type="button" className="btn ghost sm" onClick={() => handlePrintNd43Labels(activeWave)}>
              <Icon name="printer" size={14} /> Xem trước &amp; In Tem NĐ 43 (A4)
            </button>
          </div>
        </div>

        {/* Orders List in Wave */}
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <h3 className="card-title"><Icon name="shoppingBag" size={15} /> Danh sách Đơn hàng thuộc Sóng {activeWave.waveCode} ({waveOrders.length} đơn)</h3>
          </div>
          <div className="table-wrap">
            <table className="ops-table" data-no-row-detail="true">
              <thead>
                <tr>
                  <th>#</th>
                  <th>Mã Đơn hàng</th>
                  <th>ĐVVC &amp; Giờ cắt</th>
                  <th>Mã Seal QR gán cho đơn</th>
                  <th>Trạng thái đóng gói</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {waveOrders.map((ordCode, idx) => {
                  const unitReady = idx < activeWave.scannedUnits || isVerified;
                  return (
                    <tr key={ordCode}>
                      <td className="tnum">{idx + 1}</td>
                      <td><strong className="mono">{ordCode}</strong></td>
                      <td>{activeWave.carrierName} · {activeWave.cutOffSlot}</td>
                      <td className="mono" style={{ fontSize: 12 }}>{activeWave.qrSealBatch}-{String(idx + 1).padStart(2, '0')}</td>
                      <td>
                        <span className={`badge ${unitReady ? 'success' : 'warning'}`}>
                          {unitReady ? 'Đã khớp Scan-to-Pack' : 'Chờ quét đóng gói'}
                        </span>
                      </td>
                      <td>
                        <div className="row" style={{ gap: 6 }}>
                          {!isVerified && (
                            <button type="button" className="btn primary xs" onClick={() => handleScan(activeWave, ordCode, 1)}>Quét đơn này</button>
                          )}
                          <button type="button" className="btn ghost xs" onClick={() => handlePrintNd43Labels(activeWave, ordCode)}>
                            <Icon name="printer" size={12} /> In tem NĐ 43
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    );
  }

  // ── FULL-PAGE RETURN QC DETAIL ─────────────────────────────────────────────
  if (viewMode === 'detail-qc' && activeQc) {
    const gradeTone = activeQc.qcGrade === 'Grade A' ? 'success' : (activeQc.qcGrade === 'Grade B' ? 'warning' : 'danger');
    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="WMS Wave Picking & QC Hoàn"
          documentLabel={activeQc.returnCode}
          title={`Hồ sơ Kiểm định Hàng Hoàn · ${activeQc.returnCode} (${activeQc.qcGrade})`}
          subtitle={`Đơn ${activeQc.orderCode} · Vận đơn ${activeQc.trackingCode || '—'} · SKU ${activeQc.skuCode} (${activeQc.productName}) · Kiểm bởi ${activeQc.inspectedBy || 'Kho & Đóng gói'}`}
          badges={(
            <>
              <span className={`badge ${gradeTone}`}>{activeQc.qcGrade}: {activeQc.qcAction}</span>
              {activeQc.nd43SubLabelReprint && <span className="badge info">Yêu cầu in lại tem NĐ 43</span>}
              {activeQc.debitNoteCode && <span className="badge danger">Debit Note: {activeQc.debitNoteCode}</span>}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={() => handleExportQcPdf(activeQc)}>
                <Icon name="printer" size={14} /> In biên bản QC (PDF A4)
              </button>
              {!activeQc.debitNoteCode && (
                <button type="button" className="btn primary sm" onClick={() => handleEscalateGradeCDebitNote(activeQc)}>
                  <Icon name="award" size={14} /> Tạo SupplierDebitNote 1688 (Grade C)
                </button>
              )}
            </>
          )}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Phân hạng QC" value={activeQc.qcGrade} sub={activeQc.qcAction} iconName="shieldCheck" tone={activeQc.qcGrade === 'Grade A' ? 'ok' : 'warn'} />
          <KpiCard label="Số lượng & Giá vốn" value={`${activeQc.quantity} sp`} sub={fmtMoney((activeQc.unitCostVnd || 0) * (activeQc.quantity || 1))} iconName="package" />
          <KpiCard label="Tem Seal QR đối chứng" value={activeQc.sealQrCode} sub="Nhấn mã QR bên dưới để phóng to" iconName="search" tone="info" />
          <KpiCard label="Supplier Debit Note 1688" value={activeQc.debitNoteCode || 'Chưa phát sinh'} sub={activeQc.debitNoteCode ? 'Đã tự động sinh phiếu đòi xưởng' : 'Chỉ áp dụng cho Grade C'} iconName="award" tone={activeQc.debitNoteCode ? 'warn' : 'brand'} />
        </div>

        <div className="dash-grid-2" style={{ marginBottom: 0 }}>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title"><Icon name="listChecks" size={15} /> Chi tiết Kiểm định Grade A / B / C &amp; Bằng chứng Video</h3>
            </div>
            <div className="kv-grid" style={{ marginBottom: 14 }}>
              <div><div className="kv-label">Mã biên bản QC</div><div className="kv-val mono">{activeQc.returnCode}</div></div>
              <div><div className="kv-label">Thời gian kiểm định</div><div className="kv-val">{fmtDate(activeQc.inspectedAtUtc)}</div></div>
              <div><div className="kv-label">Mã đơn hàng</div><div className="kv-val mono">{activeQc.orderCode}</div></div>
              <div><div className="kv-label">Mã vận đơn hoàn</div><div className="kv-val mono">{activeQc.trackingCode || '—'}</div></div>
              <div><div className="kv-label">Mã SKU</div><div className="kv-val mono">{activeQc.skuCode}</div></div>
              <div><div className="kv-label">Tên sản phẩm</div><div className="kv-val">{activeQc.productName}</div></div>
              <div><div className="kv-label">Đơn giá vốn</div><div className="kv-val tnum">{fmtMoney(activeQc.unitCostVnd)}</div></div>
              <div><div className="kv-label">In lại nhãn NĐ 43</div><div className="kv-val">{activeQc.nd43SubLabelReprint ? 'Bắt buộc in lại' : 'Giữ nguyên tem gốc'}</div></div>
            </div>

            <div className="drawer-section" style={{ marginBottom: 12 }}>
              <div className="drawer-section-title">Ghi chú Video Mở Hàng Hoàn (Đối chứng Khiếu nại)</div>
              <div style={{ fontSize: 13.5, color: '#0f172a', lineHeight: 1.55 }}>
                {activeQc.unboxingVideoNote || 'Chưa có ghi chú video mở kiện.'}
              </div>
            </div>

            {activeQc.debitNoteCode ? (
              <div style={{ padding: '12px 14px', borderRadius: 10, background: '#ecfdf5', border: '1px solid #a7f3d0', color: '#065f46', fontSize: 13 }}>
                <strong>Đã liên kết Supplier Debit Note:</strong> <span className="mono">{activeQc.debitNoteCode}</span> — Hệ thống đã tự động sinh phiếu bồi hoàn lỗi xưởng 1688 (Grade C) kèm mẫu tin nhắn WeChat tiếng Trung.
              </div>
            ) : (
              <div style={{ padding: '12px 14px', borderRadius: 10, background: '#fffbeb', border: '1px solid #fde68a', color: '#92400e', fontSize: 13, display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                <span>Nếu phát hiện lỗi phần cứng/NSX sau khi test kỹ, bạn có thể chuyển sang <strong>Grade C</strong> để tự động tạo <code>SupplierDebitNote</code> đòi xưởng 1688.</span>
                <button type="button" className="btn primary xs" onClick={() => handleEscalateGradeCDebitNote(activeQc)}>
                  Sinh Debit Note 1688 ngay
                </button>
              </div>
            )}
          </div>

          <div className="card" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 12 }}>
            <div style={{ fontSize: 13.5, fontWeight: 700, color: '#0f172a' }}>Tem Seal QR Đối chứng Kiện Hoàn</div>
            <DeepQrZoomCard
              code={activeQc.sealQrCode}
              title={`Tem Seal QR Hàng Hoàn — ${activeQc.sealQrCode}`}
              subtitle={`Đơn ${activeQc.orderCode} · ${activeQc.skuCode} · ${activeQc.qcGrade}`}
              sizePx={156}
            />
            <div className="muted center" style={{ fontSize: 12, maxWidth: 280 }}>
              Nhấn trực tiếp vào mã QR phía trên để phóng to toàn màn hình kiểm tra đối chiếu với tem niêm phong khi xuất kho.
            </div>
          </div>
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
            <h2 style={{ margin: 0, fontSize: 18 }}>WMS Wave Picking, Bàn Scan-to-Pack &amp; Return QC 3 Hạng (A / B / C)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Gom sóng nhặt theo giờ cắt ĐVVC (11:00 / 16:00), xác thực Scan-to-Pack chống đóng nhầm, log dải tem NĐ 43/111 &amp; phân hạng hàng hoàn Grade A/B/C. Nhấn vào dòng Wave hoặc QC để mở bàn thao tác toàn màn hình.
            </p>
          </div>
          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn ghost sm" onClick={() => setViewMode('create-qc')}><Icon name="shieldCheck" size={14} /> + Ghi nhận QC Hoàn</button>
            <button type="button" className="btn primary sm" onClick={() => setViewMode('create-wave')}><Icon name="plus" size={14} /> + Tạo Wave Picking</button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="Wave Picking" value={s.totalWaves ?? 0} sub={`${s.verifiedWaves ?? 0} đã Scan-to-Pack 100%`} iconName="listChecks" />
          <KpiCard label="Tem NĐ 43 / 111 đã in" value={s.totalNd43Labels ?? 0} sub="Gắn dải QR bảo hành nội tại" iconName="printer" tone="info" />
          <KpiCard label="Hoàn Grade A / B" value={`${s.gradeACount ?? 0} / ${s.gradeBCount ?? 0}`} sub="Nhập lại bán / Đóng gói lại" iconName="checkCircle" tone="ok" />
          <KpiCard label="Hoàn Grade C (Lỗi xưởng)" value={s.gradeCCount ?? 0} sub="Tự sinh Debit Note 1688" iconName="alertTriangle" tone="warn" />
        </div>
      </div>

      {/* Wave Picking & Scan-to-Pack */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="listChecks" size={15} /> Sóng nhặt hàng (Wave Picking) &amp; Bàn Scan-to-Pack ({waves.length})</h3>
          <button type="button" className="btn primary xs" onClick={() => setViewMode('create-wave')}><Icon name="plus" size={12} /> Tạo Wave</button>
        </div>

        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã Wave</th>
                <th>ĐVVC &amp; Giờ cắt</th>
                <th>Đơn trong sóng</th>
                <th>Scan-to-Pack</th>
                <th>Dải QR &amp; Nhãn NĐ 43</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {waves.map((w) => (
                <tr
                  key={w.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openWaveWorkbench(w); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openWaveWorkbench(w); }}
                >
                  <td><strong className="mono">{w.waveCode}</strong></td>
                  <td>{w.carrierName} · <strong>{w.cutOffSlot}</strong></td>
                  <td style={{ fontSize: 12 }}>{w.orderCodesCsv}</td>
                  <td>
                    <span className={`badge ${w.scanToPackStatus === 'VERIFIED' ? 'success' : 'warning'}`}>
                      {w.scannedUnits}/{w.totalUnits} ({w.scanToPackStatus})
                    </span>
                  </td>
                  <td style={{ fontSize: 12 }}><span className="mono">{w.qrSealBatch}</span> · <strong>{w.nd43SubLabelCount} tem NĐ43</strong></td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openWaveWorkbench(w)}>Mở bàn Scan</button>
                      <button type="button" className="btn primary xs" disabled={w.scanToPackStatus === 'VERIFIED'} onClick={() => handleScan(w, w.lastScannedSku || 'OFF-LIGHTBAR-PRO', 1)}>
                        Quét (+1)
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Return QC 3 Grades */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="shieldCheck" size={15} /> Kiểm định QC Hàng hoàn (Grade A / B / C) ({returnInspections.length})</h3>
          <button type="button" className="btn primary xs" onClick={() => setViewMode('create-qc')}><Icon name="plus" size={12} /> Ghi nhận QC</button>
        </div>

        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã QC</th>
                <th>Đơn / SKU</th>
                <th>Phân hạng QC</th>
                <th>Seal QR &amp; Video mở hoàn</th>
                <th>NĐ 43 / Debit Note 1688</th>
                <th>Thời gian</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {returnInspections.map((r) => (
                <tr
                  key={r.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openQcDetail(r); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openQcDetail(r); }}
                >
                  <td><strong className="mono">{r.returnCode}</strong></td>
                  <td><div>{r.orderCode} · <strong>{r.skuCode}</strong></div><div className="muted" style={{ fontSize: 12 }}>{r.productName}</div></td>
                  <td>
                    <span className={`badge ${r.qcGrade === 'Grade A' ? 'success' : (r.qcGrade === 'Grade B' ? 'warning' : 'danger')}`}>
                      {r.qcGrade}: {r.qcAction}
                    </span>
                  </td>
                  <td style={{ fontSize: 12 }}><div className="mono">{r.sealQrCode}</div><div className="muted">{r.unboxingVideoNote}</div></td>
                  <td style={{ fontSize: 12 }}>
                    {r.nd43SubLabelReprint && <span className="badge info">In lại NĐ43</span>}{' '}
                    {r.debitNoteCode && <span className="badge danger">{r.debitNoteCode}</span>}
                  </td>
                  <td className="muted" style={{ fontSize: 12 }}>{fmtDate(r.inspectedAtUtc)}</td>
                  <td>
                    <button type="button" className="btn ghost xs" onClick={() => openQcDetail(r)}>Xem chi tiết</button>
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
