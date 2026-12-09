import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { api, downloadBinaryFile, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function ReconcileCashflowPage({ notify }) {
  const [recon, setRecon] = useState({ summary: {}, batches: [], disputes: [] });
  const [cash, setCash] = useState({ summary: {}, jars: [], runway30Days: [] });
  const [statusFilter, setStatusFilter] = useState('Tất cả');

  const load = useCallback(async () => {
    try {
      const [r, c] = await Promise.all([
        api.getReconciliation({ status: statusFilter === 'Tất cả' ? '' : statusFilter }),
        api.getCashflow6Jars()
      ]);
      setRecon(r || { summary: {}, batches: [], disputes: [] });
      setCash(c || { summary: {}, jars: [], runway30Days: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được dữ liệu Đối soát & Dòng tiền.', 'err');
    }
  }, [statusFilter, notify]);

  useEffect(() => { load(); }, [load]);

  async function handleRun3Way() {
    try {
      const res = await api.run3WayReconciliation();
      notify?.(`Đã đối soát ${res.checkedCount} phiên: ${res.discrepancyCount} phiên lệch (tạo ${res.alertsCreated} cảnh báo mới).`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleOpenDispute(batchId) {
    try {
      const t = await api.openReconcileDispute(batchId);
      notify?.(`Đã mở phiếu khiếu nại ${t.disputeCode} đòi ${fmtMoney(t.claimAmountVnd)}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const rs = recon.summary || {};
  const cs = cash.summary || {};

  useVinaPageExport(() => ({
    title: 'Đối soát 3 Chiều & Dòng tiền 6 Hũ',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('reconciliation'), 'DropshipOpsVN-DoiSoat-6Hu.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('reconciliation'), 'DropshipOpsVN-DoiSoat-6Hu.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Đối soát 3 Chiều (Sàn/COD – OMS – Bank) &amp; Dòng tiền 6 Hũ (Runway 30 Ngày)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Phát hiện tự động phạt lệch cân nặng ĐVVC, COD chưa về Bank và tách bạch 6 hũ tiền mặt để không tiêu nhầm vào tiền thuế/công nợ 1688.
            </p>
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn primary sm" onClick={handleRun3Way}>
              <Icon name="zap" size={14} /> Chạy Đối soát 3 Chiều
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Cash-in-Bank khả dụng" value={fmtMoney(cs.cashInBankVnd || 0)} sub="TK 111/112 thực có" tone="success" />
          <KpiCard label="Pending Sàn + COD" value={fmtMoney((cs.pendingPlatformVnd || 0) + (cs.pendingCodVnd || 0))} sub="Ví sàn & ĐVVC thu hộ" tone="info" />
          <KpiCard label="Phạt lệch cân ĐVVC" value={fmtMoney(rs.totalWeightPenaltyVnd || 0)} sub={`${rs.weightPenaltyCount ?? 0} phiên lệch kg`} tone="danger" />
          <KpiCard label="Vốn lưu động ròng" value={fmtMoney(cs.netWorkingCapitalVnd || 0)} sub={cs.runwayAlert ? 'Runway âm trong 30 ngày!' : 'Runway 30 ngày an toàn'} tone={cs.runwayAlert ? 'danger' : 'success'} />
        </div>
      </div>

      {/* 6-Jar Cashflow Cards */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>6 Hũ Dòng tiền Thực tế (Cashflow 6-Jars)</h3>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 10 }}>
          {(cash.jars || []).map((j) => (
            <div key={j.code} style={{ border: '1px solid #e2e8f0', borderRadius: 10, padding: 12, background: '#f8fafc' }}>
              <div style={{ fontSize: 12, fontWeight: 600 }}>{j.name}</div>
              <div style={{ fontSize: 18, fontWeight: 700, margin: '6px 0' }} className="tnum">{fmtMoney(j.amountVnd)}</div>
              <div className="muted" style={{ fontSize: 11 }}>{j.nature}</div>
            </div>
          ))}
        </div>
      </div>

      {/* 3-Way Reconciliation Table */}
      <div className="card">
        <div className="card-head">
          <h3 style={{ margin: 0, fontSize: 15 }}>Bảng Khớp Đối soát 3 Chiều &amp; Mở Khiếu nại ĐVVC</h3>
          <select className="input" style={{ width: 200 }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="Tất cả">Tất cả trạng thái</option>
            <option value="MATCHED">MATCHED</option>
            <option value="WEIGHT_OVERCHARGE">WEIGHT_OVERCHARGE</option>
            <option value="UNCREDITED_ESCROW">UNCREDITED_ESCROW</option>
            <option value="FEE_VARIANCE">FEE_VARIANCE</option>
            <option value="DISPUTED">DISPUTED</option>
          </select>
        </div>

        <div className="table-wrap" style={{ marginTop: 10 }}>
          <table className="ops-table">
            <thead>
              <tr>
                <th>Mã phiên</th>
                <th>Nguồn &amp; Đơn</th>
                <th>Kỳ vọng OMS</th>
                <th>Sàn/ĐVVC chốt</th>
                <th>Bank về</th>
                <th>Cân nặng (Thực / ĐVVC)</th>
                <th>Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {(recon.batches || []).map((b) => (
                <tr key={b.id}>
                  <td><strong>{b.batchCode}</strong></td>
                  <td><div>{b.channelOrCarrier}</div><div className="muted" style={{ fontSize: 12 }}>{b.orderCode} · {b.trackingCode}</div></td>
                  <td className="tnum">{fmtMoney(b.expectedNetPayoutVnd)}</td>
                  <td className="tnum">{fmtMoney(b.platformSettledVnd)}</td>
                  <td className="tnum"><strong>{fmtMoney(b.bankCreditedVnd)}</strong><div className="muted" style={{ fontSize: 11 }}>Lệch: {fmtMoney(b.discrepancyVnd)}</div></td>
                  <td className="tnum">{b.expectedWeightKg}kg / <strong>{b.billedWeightKg}kg</strong>{b.weightPenaltyVnd > 0 && <div className="badge danger">Phạt {fmtMoney(b.weightPenaltyVnd)}</div>}</td>
                  <td><span className={`badge ${b.reconcileStatus === 'MATCHED' ? 'success' : 'danger'}`}>{b.reconcileStatus}</span></td>
                  <td>
                    {b.reconcileStatus !== 'MATCHED' && b.reconcileStatus !== 'DISPUTED' && (
                      <button type="button" className="btn primary xs" onClick={() => handleOpenDispute(b.id)}>Mở Dispute Ticket</button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* 30-Day Runway Strip */}
      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Dự báo Runway Vốn lưu động 30 Ngày tới (Snapshot mỗi 5 ngày)</h3>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: 8 }}>
          {(cash.runway30Days || []).filter((d) => d.day === 1 || d.day % 5 === 0).map((d) => (
            <div key={d.day} style={{ border: '1px solid #e2e8f0', borderRadius: 8, padding: 10 }}>
              <div className="muted" style={{ fontSize: 12 }}>Ngày T+{d.day} ({d.dateLabel})</div>
              <div style={{ fontWeight: 700, fontSize: 15, color: d.projectedFreeCashVnd < 0 ? '#dc2626' : '#0f766e' }} className="tnum">
                {fmtMoney(d.projectedFreeCashVnd)}
              </div>
              <div className="muted" style={{ fontSize: 11 }}>Thu +{fmtMoney(d.inflowVnd)} · Chi -{fmtMoney(d.outflowVnd)}</div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
