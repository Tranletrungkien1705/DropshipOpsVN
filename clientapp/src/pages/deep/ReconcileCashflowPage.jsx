import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { DeepFullPageHeader, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function ReconcileCashflowPage({ notify }) {
  const [recon, setRecon] = useState({ summary: {}, batches: [], disputes: [] });
  const [cash, setCash] = useState({ summary: {}, jars: [], runway30Days: [] });
  const [statusFilter, setStatusFilter] = useState('Tất cả');

  // Full-Page Workspace state: 'list' | 'detail-batch'
  const [viewMode, setViewMode] = useState('list');
  const [selectedBatchId, setSelectedBatchId] = useState(null);
  const [detailTab, setDetailTab] = useState('3way'); // '3way' | 'disputes' | 'cashflow'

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

  const batches = recon.batches || [];
  const disputes = recon.disputes || [];

  const activeBatch = useMemo(
    () => batches.find((b) => b.id === selectedBatchId) || null,
    [batches, selectedBatchId]
  );

  const batchDisputes = useMemo(() => {
    if (!activeBatch) return [];
    return disputes.filter(
      (d) => String(d.settlementBatchCode).toUpperCase() === String(activeBatch.batchCode).toUpperCase()
        || String(d.orderCode).toUpperCase() === String(activeBatch.orderCode).toUpperCase()
    );
  }, [activeBatch, disputes]);

  const openBatchDetail = useCallback((batch, tab = '3way') => {
    if (!batch) return;
    setSelectedBatchId(batch.id);
    setDetailTab(tab);
    setViewMode('detail-batch');
  }, []);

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

  async function handleDisputeStatus(dispute, nextStatus) {
    try {
      await api.updateDisputeStatus(dispute.id, { status: nextStatus });
      notify?.(`Phiếu khiếu nại ${dispute.disputeCode} -> ${nextStatus}`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleExportBatchPdf(batch) {
    try {
      await api.export.tablePdf({
        title: `Biên bản Đối soát 3 Chiều — ${batch.batchCode}`,
        subtitle: `Nguồn: ${batch.channelOrCarrier} · Đơn ${batch.orderCode} · Vận đơn ${batch.trackingCode}`,
        fileName: `DropshipOpsVN-DoiSoat-${batch.batchCode}`,
        columns: ['Chiều đối chiếu', 'Giá trị / Thông số', 'Chênh lệch & Ghi chú'],
        rows: [
          ['1. Kỳ vọng OMS', fmtMoney(batch.expectedNetPayoutVnd), `Đơn hàng ${batch.orderCode}`],
          ['2. Sàn / ĐVVC chốt', fmtMoney(batch.platformSettledVnd), `Nguồn ${batch.channelOrCarrier}`],
          ['3. Bank thực nhận (TK 112)', fmtMoney(batch.bankCreditedVnd), `Chênh lệch Bank vs OMS: ${fmtMoney(batch.discrepancyVnd)}`],
          ['4. Cân nặng thực vs ĐVVC tính', `${batch.expectedWeightKg}kg / ${batch.billedWeightKg}kg`, batch.weightPenaltyVnd > 0 ? `Phạt lệch cân: ${fmtMoney(batch.weightPenaltyVnd)}` : 'Không lệch cân'],
          ['5. Trạng thái đối soát', batch.reconcileStatus, `Thời điểm chốt: ${fmtDate(batch.settledAtUtc)}`]
        ]
      }, `DropshipOpsVN-DoiSoat-${batch.batchCode}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không xuất được PDF đối soát.', 'err');
    }
  }

  const rs = recon.summary || {};
  const cs = cash.summary || {};

  useVinaPageExport(() => ({
    title: 'Đối soát 3 Chiều & Dòng tiền 6 Hũ',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('reconciliation'), 'DropshipOpsVN-DoiSoat-6Hu.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('reconciliation'), 'DropshipOpsVN-DoiSoat-6Hu.pdf')
  }), []);

  // ── FULL-PAGE SETTLEMENT BATCH 3-WAY RECONCILIATION DETAIL ─────────────────
  if (viewMode === 'detail-batch' && activeBatch) {
    const weightDiffKg = Math.round((Number(activeBatch.billedWeightKg || 0) - Number(activeBatch.expectedWeightKg || 0)) * 100) / 100;
    const isMatched = activeBatch.reconcileStatus === 'MATCHED';

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="Đối soát 3 Chiều & Dòng tiền 6 Hũ"
          documentLabel={activeBatch.batchCode}
          title={`Phiên Đối Soát 3 Chiều · ${activeBatch.batchCode} (${activeBatch.channelOrCarrier})`}
          subtitle={`Đơn hàng: ${activeBatch.orderCode} · Vận đơn: ${activeBatch.trackingCode || '—'} · Loại nguồn: ${activeBatch.sourceType || 'PLATFORM'} · Chốt phiên: ${fmtDate(activeBatch.settledAtUtc)}`}
          badges={(
            <>
              <span className={`badge ${isMatched ? 'success' : 'danger'}`}>{activeBatch.reconcileStatus}</span>
              {activeBatch.weightPenaltyVnd > 0 && <span className="badge danger">Phạt lệch cân: {fmtMoney(activeBatch.weightPenaltyVnd)}</span>}
              {batchDisputes.length > 0 && <span className="badge warning">{batchDisputes.length} phiếu Dispute</span>}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
              <button type="button" className="btn ghost sm" onClick={() => handleExportBatchPdf(activeBatch)}>
                <Icon name="printer" size={14} /> In biên bản đối soát (PDF A4)
              </button>
              {activeBatch.reconcileStatus !== 'MATCHED' && activeBatch.reconcileStatus !== 'DISPUTED' && (
                <button type="button" className="btn primary sm" onClick={() => handleOpenDispute(activeBatch.id)}>
                  <Icon name="alertTriangle" size={14} /> Mở Dispute Ticket ĐVVC
                </button>
              )}
            </>
          )}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="1. Kỳ vọng OMS" value={fmtMoney(activeBatch.expectedNetPayoutVnd)} sub={`Đơn ${activeBatch.orderCode}`} iconName="shoppingBag" />
          <KpiCard label="2. Sàn / ĐVVC chốt" value={fmtMoney(activeBatch.platformSettledVnd)} sub={activeBatch.channelOrCarrier} iconName="store" tone="info" />
          <KpiCard label="3. Bank thực nhận (TK 112)" value={fmtMoney(activeBatch.bankCreditedVnd)} sub={`Lệch: ${fmtMoney(activeBatch.discrepancyVnd)}`} iconName="wallet" tone={activeBatch.discrepancyVnd === 0 ? 'ok' : 'warn'} />
          <KpiCard label="Cân nặng (Thực vs ĐVVC)" value={`${activeBatch.expectedWeightKg}kg / ${activeBatch.billedWeightKg}kg`} sub={activeBatch.weightPenaltyVnd > 0 ? `Phạt ${fmtMoney(activeBatch.weightPenaltyVnd)}` : 'Khớp cân nặng'} iconName="package" tone={activeBatch.weightPenaltyVnd > 0 ? 'warn' : 'ok'} />
        </div>

        <div className="card" style={{ marginBottom: 0 }}>
          <div className="pill-tabs" role="tablist" style={{ marginBottom: 16 }}>
            <button type="button" role="tab" aria-selected={detailTab === '3way'} className={`pill-tab ${detailTab === '3way' ? 'active' : ''}`} onClick={() => setDetailTab('3way')}>
              <Icon name="calculator" size={14} /> 1. Đối chiếu 3 Chiều (OMS – Sàn/ĐVVC – Bank)
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'disputes'} className={`pill-tab ${detailTab === 'disputes' ? 'active' : ''}`} onClick={() => setDetailTab('disputes')}>
              <Icon name="alertTriangle" size={14} /> 2. Phiếu Khiếu nại ĐVVC ({batchDisputes.length})
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'cashflow'} className={`pill-tab ${detailTab === 'cashflow' ? 'active' : ''}`} onClick={() => setDetailTab('cashflow')}>
              <Icon name="wallet" size={14} /> 3. Tác động 6 Hũ Dòng tiền &amp; Runway
            </button>
          </div>

          {detailTab === '3way' && (
            <div style={{ display: 'grid', gap: 16 }}>
              <div className="table-wrap">
                <table className="ops-table" data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Chiều kiểm toán</th>
                      <th>Nguồn dữ liệu</th>
                      <th className="right">Giá trị ghi nhận</th>
                      <th className="right">Chênh lệch vs OMS</th>
                      <th>Đánh giá tự động</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr>
                      <td><strong>Chiều 1: Sổ OMS</strong></td>
                      <td>Đơn {activeBatch.orderCode} (Sau trừ phí sàn dự kiến)</td>
                      <td className="right tnum"><strong>{fmtMoney(activeBatch.expectedNetPayoutVnd)}</strong></td>
                      <td className="right tnum">0đ</td>
                      <td><span className="badge info">Chuẩn gốc</span></td>
                    </tr>
                    <tr>
                      <td><strong>Chiều 2: Sàn / ĐVVC chốt</strong></td>
                      <td>{activeBatch.channelOrCarrier} · Vận đơn {activeBatch.trackingCode}</td>
                      <td className="right tnum"><strong>{fmtMoney(activeBatch.platformSettledVnd)}</strong></td>
                      <td className="right tnum">{fmtMoney(Number(activeBatch.platformSettledVnd || 0) - Number(activeBatch.expectedNetPayoutVnd || 0))}</td>
                      <td>
                        <span className={`badge ${activeBatch.platformSettledVnd === activeBatch.expectedNetPayoutVnd ? 'success' : 'warning'}`}>
                          {activeBatch.platformSettledVnd === activeBatch.expectedNetPayoutVnd ? 'Khớp sàn' : 'Có sai lệch phí/cân'}
                        </span>
                      </td>
                    </tr>
                    <tr>
                      <td><strong>Chiều 3: Sao kê Bank (TK 112)</strong></td>
                      <td>Tiền thực tế đã về tài khoản ngân hàng</td>
                      <td className="right tnum"><strong>{fmtMoney(activeBatch.bankCreditedVnd)}</strong></td>
                      <td className="right tnum"><strong style={{ color: activeBatch.discrepancyVnd < 0 ? '#dc2626' : '#059669' }}>{fmtMoney(activeBatch.discrepancyVnd)}</strong></td>
                      <td><span className={`badge ${isMatched ? 'success' : 'danger'}`}>{activeBatch.reconcileStatus}</span></td>
                    </tr>
                  </tbody>
                </table>
              </div>

              <div className="drawer-section">
                <div className="drawer-section-title">Phân tích Sai lệch Cân nặng ĐVVC (Weight Overcharge Audit)</div>
                <div className="kv-grid">
                  <div><div className="kv-label">Cân nặng thực xuất kho (WMS)</div><div className="kv-val tnum">{activeBatch.expectedWeightKg} kg</div></div>
                  <div><div className="kv-label">Cân nặng ĐVVC tính cước</div><div className="kv-val tnum">{activeBatch.billedWeightKg} kg</div></div>
                  <div><div className="kv-label">Chênh lệch cân nặng</div><div className="kv-val tnum">{weightDiffKg > 0 ? `+${weightDiffKg} kg (ĐVVC cân cao hơn)` : `${weightDiffKg} kg`}</div></div>
                  <div><div className="kv-label">Tiền phạt lệch cân ước tính</div><div className="kv-val tnum" style={{ color: activeBatch.weightPenaltyVnd > 0 ? '#dc2626' : '#059669' }}>{fmtMoney(activeBatch.weightPenaltyVnd)}</div></div>
                </div>
              </div>
            </div>
          )}

          {detailTab === 'disputes' && (
            <div style={{ display: 'grid', gap: 14 }}>
              <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                <span className="muted" style={{ fontSize: 13 }}>Theo dõi hồ sơ khiếu nại đòi lại tiền lệch cân / COD thiếu từ Sàn &amp; ĐVVC.</span>
                {activeBatch.reconcileStatus !== 'MATCHED' && activeBatch.reconcileStatus !== 'DISPUTED' && (
                  <button type="button" className="btn primary sm" onClick={() => handleOpenDispute(activeBatch.id)}>
                    <Icon name="plus" size={14} /> Mở Dispute Ticket mới
                  </button>
                )}
              </div>

              <div className="table-wrap">
                <table className="ops-table" data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Mã Dispute</th>
                      <th>Loại sai lệch</th>
                      <th>Số tiền đòi hoàn</th>
                      <th>Bằng chứng 3 bên</th>
                      <th>Trạng thái</th>
                      <th>Cập nhật</th>
                    </tr>
                  </thead>
                  <tbody>
                    {batchDisputes.length === 0 && (
                      <tr><td colSpan={6} className="muted center">Chưa có phiếu khiếu nại ĐVVC nào cho phiên {activeBatch.batchCode}.</td></tr>
                    )}
                    {batchDisputes.map((d) => (
                      <tr key={d.id}>
                        <td><strong className="mono">{d.disputeCode}</strong><div className="muted" style={{ fontSize: 11 }}>{fmtDate(d.createdAtUtc)}</div></td>
                        <td><span className="badge danger">{d.disputeType}</span></td>
                        <td className="tnum"><strong>{fmtMoney(d.claimAmountVnd)}</strong></td>
                        <td style={{ fontSize: 12.5 }}>{d.evidenceSummary}</td>
                        <td><span className={`badge ${d.status === 'WON_REFUNDED' || d.status === 'CLOSED' ? 'success' : 'warning'}`}>{d.status}</span></td>
                        <td>
                          <select className="input" style={{ padding: '4px 8px', fontSize: 12 }} value={d.status} onChange={(e) => handleDisputeStatus(d, e.target.value)}>
                            <option value="OPEN">OPEN</option>
                            <option value="SUBMITTED">SUBMITTED</option>
                            <option value="WON_REFUNDED">WON_REFUNDED</option>
                            <option value="CLOSED">CLOSED</option>
                          </select>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          {detailTab === 'cashflow' && (
            <div style={{ display: 'grid', gap: 14 }}>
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
            <h2 style={{ margin: 0, fontSize: 18 }}>Đối soát 3 Chiều (Sàn/COD – OMS – Bank) &amp; Dòng tiền 6 Hũ (Runway 30 Ngày)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Phát hiện tự động phạt lệch cân nặng ĐVVC, COD chưa về Bank và tách bạch 6 hũ tiền mặt. Nhấn vào bất kỳ phiên đối soát nào để mở trang chi tiết 3 chiều toàn màn hình.
            </p>
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn primary sm" onClick={handleRun3Way}>
              <Icon name="zap" size={14} /> Chạy Đối soát 3 Chiều
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="Dòng tiền ngân hàng ròng" value={fmtMoney(cs.cashInBankVnd || 0)} sub="Chưa gồm số dư đầu kỳ" iconName="wallet" tone="ok" />
          <KpiCard label="Pending Sàn + COD" value={fmtMoney((cs.pendingPlatformVnd || 0) + (cs.pendingCodVnd || 0))} sub="Ví sàn & ĐVVC thu hộ" iconName="clock" tone="info" />
          <KpiCard label="Phạt lệch cân ĐVVC" value={fmtMoney(rs.totalWeightPenaltyVnd || 0)} sub={`${rs.weightPenaltyCount ?? 0} phiên lệch kg`} iconName="alertTriangle" tone="warn" />
          <KpiCard label="Vốn lưu động ròng" value={fmtMoney(cs.netWorkingCapitalVnd || 0)} sub={cs.runwayAlert ? 'Runway âm trong 30 ngày!' : 'Runway 30 ngày an toàn'} iconName="trendingUp" tone={cs.runwayAlert ? 'warn' : 'ok'} />
        </div>
      </div>

      {/* 6-Jar Cashflow Cards */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="wallet" size={15} /> 6 Hũ Dòng tiền Thực tế (Cashflow 6-Jars)</h3>
        </div>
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
        <div className="card-header">
          <h3 className="card-title"><Icon name="calculator" size={15} /> Bảng Khớp Đối soát 3 Chiều &amp; Mở Khiếu nại ĐVVC ({batches.length})</h3>
          <select className="input" style={{ width: 210 }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="Tất cả">Tất cả trạng thái</option>
            <option value="MATCHED">MATCHED</option>
            <option value="WEIGHT_OVERCHARGE">WEIGHT_OVERCHARGE</option>
            <option value="UNCREDITED_ESCROW">UNCREDITED_ESCROW</option>
            <option value="FEE_VARIANCE">FEE_VARIANCE</option>
            <option value="DISPUTED">DISPUTED</option>
          </select>
        </div>

        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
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
              {batches.map((b) => (
                <tr
                  key={b.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openBatchDetail(b, '3way'); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openBatchDetail(b, '3way'); }}
                >
                  <td><strong className="mono">{b.batchCode}</strong></td>
                  <td><div>{b.channelOrCarrier}</div><div className="muted" style={{ fontSize: 12 }}>{b.orderCode} · {b.trackingCode}</div></td>
                  <td className="tnum">{fmtMoney(b.expectedNetPayoutVnd)}</td>
                  <td className="tnum">{fmtMoney(b.platformSettledVnd)}</td>
                  <td className="tnum"><strong>{fmtMoney(b.bankCreditedVnd)}</strong><div className="muted" style={{ fontSize: 11 }}>Lệch: {fmtMoney(b.discrepancyVnd)}</div></td>
                  <td className="tnum">{b.expectedWeightKg}kg / <strong>{b.billedWeightKg}kg</strong>{b.weightPenaltyVnd > 0 && <div className="badge danger">Phạt {fmtMoney(b.weightPenaltyVnd)}</div>}</td>
                  <td><span className={`badge ${b.reconcileStatus === 'MATCHED' ? 'success' : 'danger'}`}>{b.reconcileStatus}</span></td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openBatchDetail(b, '3way')}>Xem chi tiết</button>
                      {b.reconcileStatus !== 'MATCHED' && b.reconcileStatus !== 'DISPUTED' && (
                        <button type="button" className="btn primary xs" onClick={() => handleOpenDispute(b.id)}>Mở Dispute</button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* 30-Day Runway Strip */}
      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="trendingUp" size={15} /> Dự báo Runway Vốn lưu động 30 Ngày tới (Snapshot mỗi 5 ngày)</h3>
        </div>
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
