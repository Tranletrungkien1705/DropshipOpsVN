import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function WmsDeepPage({ notify }) {
  const [data, setData] = useState({ summary: {}, waves: [], returnInspections: [] });
  const [waveForm, setWaveForm] = useState({ carrierName: 'SPX Express', cutOffSlot: '16:00', orderCodesCsv: 'DH-261203, DH-261207', totalUnits: 4 });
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

  async function handleCreateWave(e) {
    e.preventDefault();
    try {
      await api.createPickingWave(waveForm);
      notify?.('Đã tạo Wave Picking theo giờ cắt ĐVVC.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleScan(wave) {
    try {
      await api.verifyScanToPack(wave.id, { skuCode: 'OFF-LIGHTBAR-PRO', scannedUnitsIncrement: 1 });
      notify?.(`Scan-to-Pack khớp 100% + cấp tem NĐ43 cho ${wave.waveCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleRecordQc(e) {
    e.preventDefault();
    try {
      const created = await api.recordReturnQc(qcForm);
      notify?.(
        created.debitNoteCode
          ? `Đã phân hạng Grade C -> Tự động sinh Debit Note ${created.debitNoteCode}!`
          : `Đã ghi nhận QC hàng hoàn (${created.qcGrade}).`,
        'ok'
      );
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'WMS Wave Pick, Scan-to-Pack & QC Hoàn',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('wms'), 'DropshipOpsVN-WMS-Deep.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('wms'), 'DropshipOpsVN-WMS-Deep.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>WMS Wave Picking, Bàn Scan-to-Pack &amp; Return QC 3 Hạng (A / B / C)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Gom sóng nhặt theo giờ cắt ĐVVC (11:00 / 16:00), xác thực Scan-to-Pack chống đóng nhầm, log dải tem NĐ 43/111 &amp; phân hạng hàng hoàn Grade A/B/C.
            </p>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>
        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Wave Picking" value={s.totalWaves ?? 0} sub={`${s.verifiedWaves ?? 0} đã Scan-to-Pack 100%`} />
          <KpiCard label="Tem NĐ 43 / 111 đã in" value={s.totalNd43Labels ?? 0} sub="Gắn dải QR bảo hành nội tại" tone="info" />
          <KpiCard label="Hoàn Grade A / B" value={`${s.gradeACount ?? 0} / ${s.gradeBCount ?? 0}`} sub="Nhập lại bán / Đóng gói lại" tone="success" />
          <KpiCard label="Hoàn Grade C (Lỗi xưởng)" value={s.gradeCCount ?? 0} sub="Tự sinh Debit Note 1688" tone="danger" />
        </div>
      </div>

      {/* Wave Picking & Scan-to-Pack */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Sóng nhặt hàng (Wave Picking) &amp; Bàn Scan-to-Pack</h3>
        <form onSubmit={handleCreateWave} className="form-grid" style={{ marginBottom: 12 }}>
          <label className="field"><span>Hãng vận chuyển</span>
            <select className="input" value={waveForm.carrierName} onChange={(e) => setWaveForm({ ...waveForm, carrierName: e.target.value })}>
              <option>SPX Express</option><option>GHN Express</option><option>J&amp;T Express</option><option>Viettel Post</option>
            </select>
          </label>
          <label className="field"><span>Khung giờ cắt</span>
            <select className="input" value={waveForm.cutOffSlot} onChange={(e) => setWaveForm({ ...waveForm, cutOffSlot: e.target.value })}>
              <option value="11:00">11:00 sáng</option><option value="16:00">16:00 chiều</option>
            </select>
          </label>
          <label className="field"><span>Danh sách đơn</span><input className="input" value={waveForm.orderCodesCsv} onChange={(e) => setWaveForm({ ...waveForm, orderCodesCsv: e.target.value })} /></label>
          <div className="row" style={{ alignItems: 'flex-end' }}>
            <button type="submit" className="btn primary sm">Tạo Wave Picking</button>
          </div>
        </form>

        <div className="table-wrap">
          <table className="ops-table">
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
              {(data.waves || []).map((w) => (
                <tr key={w.id}>
                  <td><strong>{w.waveCode}</strong></td>
                  <td>{w.carrierName} · <strong>{w.cutOffSlot}</strong></td>
                  <td style={{ fontSize: 12 }}>{w.orderCodesCsv}</td>
                  <td>
                    <span className={`badge ${w.scanToPackStatus === 'VERIFIED' ? 'success' : 'warning'}`}>
                      {w.scannedUnits}/{w.totalUnits} ({w.scanToPackStatus})
                    </span>
                  </td>
                  <td style={{ fontSize: 12 }}>{w.qrSealBatch} · <strong>{w.nd43SubLabelCount} tem NĐ43</strong></td>
                  <td>
                    <button type="button" className="btn primary xs" disabled={w.scanToPackStatus === 'VERIFIED'} onClick={() => handleScan(w)}>
                      Quét Scan-to-Pack (+1)
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Return QC 3 Grades */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Kiểm định QC Hàng hoàn (Grade A / B / C)</h3>
        <form onSubmit={handleRecordQc} className="form-grid" style={{ marginBottom: 12 }}>
          <label className="field"><span>Mã đơn</span><input className="input" required value={qcForm.orderCode} onChange={(e) => setQcForm({ ...qcForm, orderCode: e.target.value })} /></label>
          <label className="field"><span>Mã vận đơn</span><input className="input" value={qcForm.trackingCode} onChange={(e) => setQcForm({ ...qcForm, trackingCode: e.target.value })} /></label>
          <label className="field"><span>SKU</span><input className="input" required value={qcForm.skuCode} onChange={(e) => setQcForm({ ...qcForm, skuCode: e.target.value })} /></label>
          <label className="field"><span>Hạng QC</span>
            <select className="input" value={qcForm.qcGrade} onChange={(e) => setQcForm({ ...qcForm, qcGrade: e.target.value })}>
              <option value="Grade A">Grade A: Nhập lại bán</option>
              <option value="Grade B">Grade B: Đóng gói lại (+in NĐ43)</option>
              <option value="Grade C">Grade C: Lỗi xưởng → Debit Note 1688</option>
            </select>
          </label>
          <label className="field" style={{ gridColumn: 'span 2' }}><span>Ghi chú Video mở hoàn &amp; Seal QR</span><input className="input" value={qcForm.unboxingVideoNote} onChange={(e) => setQcForm({ ...qcForm, unboxingVideoNote: e.target.value })} /></label>
          <div className="row" style={{ alignItems: 'flex-end' }}>
            <button type="submit" className="btn primary sm">Lưu kiểm định QC</button>
          </div>
        </form>

        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>Mã QC</th>
                <th>Đơn / SKU</th>
                <th>Phân hạng QC</th>
                <th>Seal QR &amp; Video mở hoàn</th>
                <th>NĐ 43 / Debit Note 1688</th>
                <th>Thời gian</th>
              </tr>
            </thead>
            <tbody>
              {(data.returnInspections || []).map((r) => (
                <tr key={r.id}>
                  <td><strong>{r.returnCode}</strong></td>
                  <td><div>{r.orderCode} · <strong>{r.skuCode}</strong></div><div className="muted" style={{ fontSize: 12 }}>{r.productName}</div></td>
                  <td>
                    <span className={`badge ${r.qcGrade === 'Grade A' ? 'success' : (r.qcGrade === 'Grade B' ? 'warning' : 'danger')}`}>
                      {r.qcGrade}: {r.qcAction}
                    </span>
                  </td>
                  <td style={{ fontSize: 12 }}><div>{r.sealQrCode}</div><div className="muted">{r.unboxingVideoNote}</div></td>
                  <td style={{ fontSize: 12 }}>
                    {r.nd43SubLabelReprint && <span className="badge info">In lại NĐ43</span>}{' '}
                    {r.debitNoteCode && <span className="badge danger">{r.debitNoteCode}</span>}
                  </td>
                  <td className="muted" style={{ fontSize: 12 }}>{fmtDate(r.inspectedAtUtc)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
