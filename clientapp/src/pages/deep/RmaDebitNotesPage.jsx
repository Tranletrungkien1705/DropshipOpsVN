import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function RmaDebitNotesPage({ notify, onNavigate }) {
  const [data, setData] = useState({ rmaStates: [], summary: {}, rmaCases: [], debitNotes: [] });
  const [form, setForm] = useState({ orderCode: '', skuCode: '', customerName: '', phone: '', reason: '', qcGrade: 'Grade B', refundAmountVnd: '' });

  const load = useCallback(async () => {
    try {
      const res = await api.getRmaDeep();
      setData(res || { rmaStates: [], summary: {}, rmaCases: [], debitNotes: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được dữ liệu RMA.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  async function handleCreateRma(e) {
    e.preventDefault();
    try {
      await api.createRmaCase({ ...form, refundAmountVnd: Number(form.refundAmountVnd) || 0 });
      notify?.('Đã mở hồ sơ RMA 9 bước.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleTransitionRma(rma, targetState, withReplacement = false) {
    try {
      await api.transitionRmaCase(rma.id, { targetState, createReplacementOrder: withReplacement });
      notify?.(`RMA ${rma.rmaCode} -> ${targetState}`, 'ok');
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

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'RMA 9 Bước & Debit Note 1688',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('rma'), 'DropshipOpsVN-RMA-DebitNotes.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('rma'), 'DropshipOpsVN-RMA-DebitNotes.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Trung tâm RMA 9 Bước &amp; Phiếu Đòi Bồi hoàn Xưởng 1688 (Debit Note)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Quy trình RMA khép kín có đối chứng video + tem QR nội tại (/verify), xuất đơn đổi mới 0đ &amp; tạo Debit Note tiếng Trung trừ công nợ xưởng 1688.
            </p>
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn ghost sm" onClick={() => onNavigate?.('finance-law', 'verify-qr')}>
              <Icon name="shieldCheck" size={14} /> Mở cổng /verify QR
            </button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Tổng hồ sơ RMA" value={s.totalRma ?? 0} sub={`${s.openRma ?? 0} đang xử lý`} />
          <KpiCard label="Supplier Debit Notes" value={s.totalDebitNotes ?? 0} sub="Đòi bồi hoàn 1688" tone="warning" />
          <KpiCard label="Tổng đòi xưởng (CNY)" value={`${Number(s.totalClaimCny || 0).toFixed(1)} ¥`} sub="Khấu trừ PO kế tiếp" tone="info" />
          <KpiCard label="Giá trị quy đổi VNĐ" value={fmtMoney(s.totalClaimVnd || 0)} sub="Bảo vệ biên lợi nhuận" tone="success" />
        </div>
      </div>

      {/* Create RMA & List */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Hồ sơ Đổi trả RMA (9 Trạng thái)</h3>
        <form onSubmit={handleCreateRma} className="form-grid" style={{ marginBottom: 12 }}>
          <label className="field"><span>Mã đơn</span><input className="input" required placeholder="VD: DH-000123" value={form.orderCode} onChange={(e) => setForm({ ...form, orderCode: e.target.value })} /></label>
          <label className="field"><span>SKU</span><input className="input" required value={form.skuCode} onChange={(e) => setForm({ ...form, skuCode: e.target.value })} /></label>
          <label className="field"><span>Khách hàng</span><input className="input" required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></label>
          <label className="field"><span>Số điện thoại</span><input className="input" required placeholder="0903xxxxxx" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></label>
          <label className="field"><span>Số tiền hoàn (VND)</span><input className="input" type="number" min="0" required value={form.refundAmountVnd} onChange={(e) => setForm({ ...form, refundAmountVnd: e.target.value })} /></label>
          <label className="field"><span>Phân loại QC</span><select className="input" value={form.qcGrade} onChange={(e) => setForm({ ...form, qcGrade: e.target.value })}><option value="Grade A">Grade A</option><option value="Grade B">Grade B</option><option value="Grade C">Grade C</option></select></label>
          <label className="field"><span>Lý do đổi trả</span><input className="input" required value={form.reason} onChange={(e) => setForm({ ...form, reason: e.target.value })} /></label>
          <div className="row" style={{ alignItems: 'flex-end' }}>
            <button type="submit" className="btn primary sm">Tạo RMA</button>
          </div>
        </form>

        <div className="table-wrap">
          <table className="ops-table">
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
              {(data.rmaCases || []).map((r) => (
                <tr key={r.id}>
                  <td><strong>{r.rmaCode}</strong></td>
                  <td><div>{r.orderCode}</div><div className="muted" style={{ fontSize: 12 }}>{r.skuCode}</div></td>
                  <td><div>{r.customerName} ({r.maskedPhone})</div><div className="muted" style={{ fontSize: 12 }}>{r.reason}</div></td>
                  <td>
                    <select className="input" style={{ padding: '4px 8px', fontSize: 12 }} value={r.state} onChange={(e) => handleTransitionRma(r, e.target.value)}>
                      {(data.rmaStates || []).map((st) => <option key={st} value={st}>{st}</option>)}
                    </select>
                  </td>
                  <td style={{ fontSize: 12 }}>
                    <span className="badge info">{r.qcGrade}</span>{' '}
                    {r.replacementOrderCode && <span className="badge success">{r.replacementOrderCode}</span>}
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6 }}>
                      <button type="button" className="btn ghost xs" onClick={() => handleTransitionRma(r, 'RefundedOrExchanged', true)}>Đổi 0đ</button>
                      <button type="button" className="btn primary xs" onClick={() => handleTransitionRma(r, 'SupplierChargeback', false)}>Đòi xưởng 1688</button>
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
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Phiếu Đòi Bồi Hoàn Xưởng 1688 (Supplier Debit Notes)</h3>
        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>Mã Debit Note</th>
                <th>Xưởng &amp; SKU</th>
                <th>Số lượng &amp; Số tiền đòi</th>
                <th>Mẫu tin nhắn tiếng Trung (WeChat / 1688)</th>
                <th>Trạng thái</th>
                <th>Cập nhật</th>
              </tr>
            </thead>
            <tbody>
              {(data.debitNotes || []).map((dn) => (
                <tr key={dn.id}>
                  <td><strong>{dn.debitNoteCode}</strong><div className="muted" style={{ fontSize: 11 }}>{dn.rmaCode}</div></td>
                  <td><div>{dn.supplierName}</div><div className="muted" style={{ fontSize: 12 }}>{dn.skuCode} ({dn.poCode})</div></td>
                  <td className="tnum">{dn.defectQty} sp · <strong>{dn.claimAmountCny}¥</strong> ({fmtMoney(dn.claimAmountVnd)})</td>
                  <td style={{ maxWidth: 320, fontSize: 12 }}>{dn.cnMessageTemplate}</td>
                  <td><span className={`badge ${dn.status === 'SETTLED' || dn.status === 'DEDUCTED_NEXT_PO' ? 'success' : 'warning'}`}>{dn.status}</span></td>
                  <td>
                    <select className="input" style={{ fontSize: 12, padding: '4px 8px' }} value={dn.status} onChange={(e) => handleDebitStatus(dn, e.target.value)}>
                      <option value="DRAFT">DRAFT</option>
                      <option value="SENT_1688">SENT_1688</option>
                      <option value="DEDUCTED_NEXT_PO">DEDUCTED_NEXT_PO</option>
                      <option value="SETTLED">SETTLED</option>
                    </select>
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
