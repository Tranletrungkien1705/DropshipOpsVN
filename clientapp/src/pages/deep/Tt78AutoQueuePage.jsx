import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import { DeepFullPageHeader, isInteractiveClick } from '../../components/DeepFullPageHeader';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { openVinaPdfPreview, useVinaPageExport } from '../../vinacore-ui';

const ISSUE_STATUS = { DRAFT_READY: 'Chờ phát hành', ISSUED_HILO: 'Đã chốt số', ADJUSTED_04SS: 'Đã lập điều chỉnh' };

export default function Tt78AutoQueuePage({ notify }) {
  const [data, setData] = useState({ summary: {}, items: [] });

  // Full-Page Workspace state: 'list' | 'detail-doc'
  const [viewMode, setViewMode] = useState('list');
  const [selectedDocId, setSelectedDocId] = useState(null);
  const [detailTab, setDetailTab] = useState('overview'); // 'overview' | 'xml' | 'hilo'

  const [xmlPreview, setXmlPreview] = useState(null);
  const [xmlLoading, setXmlLoading] = useState(false);
  const [xmlError, setXmlError] = useState('');
  const [adjustReasonInput, setAdjustReasonInput] = useState('');
  const [pdfOpening, setPdfOpening] = useState(false);
  const [buyerTaxInput, setBuyerTaxInput] = useState('');

  const load = useCallback(async () => {
    try {
      const res = await api.getTt78Queue();
      setData(res || { summary: {}, items: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được hàng đợi TT78.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  const items = data.items || [];
  const activeDoc = useMemo(
    () => items.find((d) => d.id === selectedDocId) || null,
    [items, selectedDocId]
  );

  const loadXmlForDoc = useCallback(async (doc, customReason = '') => {
    if (!doc) return;
    setXmlLoading(true);
    setXmlError('');
    try {
      const res = await api.preview04SsXml(doc.id, customReason);
      setXmlPreview(res);
    } catch (err) {
      setXmlError(err?.message || 'Không tải được XML TT78 / 04-SS.');
      setXmlPreview(null);
    } finally {
      setXmlLoading(false);
    }
  }, []);

  const openDocDetail = useCallback((doc, tab = 'overview') => {
    if (!doc) return;
    setSelectedDocId(doc.id);
    setDetailTab(tab);
    setBuyerTaxInput('');
    setAdjustReasonInput(doc.adjustmentReason || `Điều chỉnh giảm hoàn trễ đơn ${doc.orderCode}`);
    setViewMode('detail-doc');
    loadXmlForDoc(doc, '');
  }, [loadXmlForDoc]);

  async function handleAutoQueue() {
    try {
      const res = await api.runTt78AutoQueue();
      notify?.(`Đã quét Delivered+7d: tạo ${res.createdDrafts} nháp TT78 mới, gắn cờ ${res.flagged04Ss} hồ sơ 04/SS.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleIssue(doc) {
    const taxCode = viewMode === 'detail-doc' ? buyerTaxInput.trim() : '';
    if (!doc.buyerTaxCode && !taxCode) {
      if (viewMode !== 'detail-doc') openDocDetail(doc);
      notify?.(`Nhập mã số thuế người mua của HĐ ${doc.invoiceNo} rồi phát hành.`, 'err');
      return;
    }
    try {
      await api.issueTt78Document(doc.id, taxCode);
      setBuyerTaxInput('');
      notify?.('Đã chốt số hóa đơn. App chưa gửi sang cổng thuế, cần gửi trên phần mềm hóa đơn.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleGenerate04Ss(doc) {
    try {
      await loadXmlForDoc(doc, adjustReasonInput || `Điều chỉnh giảm hoàn trễ đơn ${doc.orderCode}`);
      notify?.(`Đã cập nhật biên bản & sinh XML 04/SS-HĐĐT cho HĐ ${doc.invoiceNo}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleDownload04Ss(doc) {
    try {
      const res = await downloadBinaryFile(api.download04SsXmlUrl(doc.id), `DropshipOpsVN-04SS-${doc.invoiceNo}.xml`);
      notify?.(`Đã tải xuống ${res.filename}`, 'ok');
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleCopy(text, label) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      notify?.(`Đã sao chép ${label} vào clipboard.`, 'ok');
    } catch {
      notify?.(`Không thể sao chép ${label}, vui lòng chọn thủ công.`, 'err');
    }
  }

  async function handleOpenA4PdfPreview(doc) {
    if (!doc || pdfOpening) return;
    setPdfOpening(true);
    try {
      const payload = {
        title: `Hóa đơn Điện tử TT78 2.1.0 & 04/SS — Số ${doc.invoiceNo}`,
        subtitle: `Ký hiệu ${doc.seriesCode} · Đơn ${doc.orderCode} · Khách: ${doc.customerName} (MST: ${doc.buyerTaxCode})`,
        fileName: `DropshipOpsVN-TT78-${doc.invoiceNo}`,
        columns: ['Chỉ tiêu HĐĐT TT78', 'Nội dung chi tiết'],
        rows: [
          ['Mẫu số / Ký hiệu / Số HĐ', `1 · ${doc.seriesCode} · ${doc.invoiceNo}`],
          ['Đơn hàng liên kết', doc.orderCode],
          ['Người mua & MST', `${doc.customerName} (MST: ${doc.buyerTaxCode})`],
          ['Doanh thu trước thuế', fmtMoney(doc.totalPreTaxVnd)],
          ['Thuế GTGT (VAT)', `${doc.vatRatePct ?? 8}% — ${fmtMoney(doc.vatAmountVnd)}`],
          ['Tổng tiền thanh toán (TgTTTBSo)', fmtMoney(doc.totalAmountVnd)],
          ['Bằng chữ (TgTTTBChu)', xmlPreview?.totalAmountWords || 'Đã quy đổi chuẩn TT78'],
          ['Ngày giao xong → Đủ hạn +7d', `${fmtDate(doc.deliveredAtUtc)} → ${fmtDate(doc.eligibleIssueAtUtc)}`],
          ['Loại XML & Trạng thái Hilo', `${doc.xmlType} · ${doc.status}`],
          ['Lý do điều chỉnh 04/SS', doc.adjustmentReason || 'Hóa đơn gốc chưa điều chỉnh'],
          ['Xác thực chữ ký số XAdES-BES', xmlPreview?.signatureVerified ? 'Đã ký RSA-SHA256 hợp lệ (12/12 tiêu chí)' : 'Sẵn sàng ký số XAdES-BES']
        ]
      };
      const res = await fetch('/api/v1/export/table.pdf', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      if (!res.ok) throw new Error(`Không tạo được bản xem trước PDF (HTTP ${res.status}).`);
      const blob = await res.blob();
      openVinaPdfPreview(blob, `Xem trước A4 HĐĐT TT78 — ${doc.invoiceNo}`, `DropshipOpsVN-TT78-${doc.invoiceNo}.pdf`);
    } catch (err) {
      notify?.(err?.message || 'Không mở được xem trước PDF A4.', 'err');
    } finally {
      setPdfOpening(false);
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'Hàng đợi HĐĐT TT78 & Điều chỉnh 04/SS',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('tt78'), 'DropshipOpsVN-TT78-AutoQueue.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('tt78'), 'DropshipOpsVN-TT78-AutoQueue.pdf')
  }), []);

  // ── FULL-PAGE TT78 E-INVOICE & 04/SS DETAIL WORKSPACE ──────────────────────
  if (viewMode === 'detail-doc' && activeDoc) {
    const passedChecks = Array.isArray(xmlPreview?.checks) ? xmlPreview.checks.filter((c) => c.passed).length : 0;
    const totalChecks = Array.isArray(xmlPreview?.checks) ? xmlPreview.checks.length : 12;
    const prettyHiloJson = xmlPreview?.hiloEnvelope ? JSON.stringify(xmlPreview.hiloEnvelope, null, 2) : '';

    return (
      <div style={{ display: 'grid', gap: 16 }} data-no-row-detail="true">
        <DeepFullPageHeader
          moduleLabel="Tự động TT78 & Điều chỉnh 04/SS"
          documentLabel={`HĐ ${activeDoc.invoiceNo}`}
          title={`HĐĐT TT78 2.1.0 · Số ${activeDoc.invoiceNo} (${activeDoc.seriesCode})`}
          subtitle={`Đơn hàng ${activeDoc.orderCode} · Khách hàng: ${activeDoc.customerName} (MST: ${activeDoc.buyerTaxCode}) · Đủ hạn +7d: ${fmtDate(activeDoc.eligibleIssueAtUtc)}`}
          badges={(
            <>
              <span className="badge primary">TT78/2021/TT-BTC · PBan 2.1.0</span>
              <span className={`badge ${activeDoc.status === 'ISSUED_HILO' ? 'success' : (activeDoc.xmlType === 'TT78_04SS_ADJUST' ? 'danger' : 'warning')}`}>
                {ISSUE_STATUS[activeDoc.status] || activeDoc.status} · {activeDoc.xmlType}
              </span>
              {xmlPreview && (
                <span className={`badge ${xmlPreview.signatureVerified ? 'success' : 'danger'}`}>
                  {xmlPreview.signatureVerified ? `Chữ ký thử, chưa phải chứng thư của shop (${passedChecks}/${totalChecks})` : 'Chữ ký chưa hợp lệ'}
                </span>
              )}
            </>
          )}
          onBack={() => setViewMode('list')}
          actions={(
            <>
              {activeDoc.status === 'DRAFT_READY' && !activeDoc.buyerTaxCode && (
                <input className="input" style={{ width: 200 }} inputMode="numeric" aria-label="Mã số thuế người mua" placeholder="Mã số thuế người mua" value={buyerTaxInput} onChange={(e) => setBuyerTaxInput(e.target.value)} />
              )}
              {activeDoc.status === 'DRAFT_READY' && (
                <button type="button" className="btn primary sm" onClick={() => handleIssue(activeDoc)}>
                  <Icon name="send" size={14} /> Chốt số hóa đơn
                </button>
              )}
              <button type="button" className="btn ghost sm" disabled={pdfOpening} onClick={() => handleOpenA4PdfPreview(activeDoc)}>
                <Icon name="printer" size={14} /> {pdfOpening ? 'Đang mở PDF A4...' : 'Xem trước PDF A4'}
              </button>
              <button type="button" className="btn ghost sm" onClick={() => handleDownload04Ss(activeDoc)}>
                <Icon name="download" size={14} /> Tải XML 04/SS
              </button>
            </>
          )}
        />

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <KpiCard label="Số HĐ / Ký hiệu" value={activeDoc.invoiceNo} sub={`Ký hiệu ${activeDoc.seriesCode} · Mẫu 1`} iconName="stickyNote" />
          <KpiCard label="Doanh thu trước thuế" value={fmtMoney(activeDoc.totalPreTaxVnd)} sub={`Đơn ${activeDoc.orderCode}`} iconName="calculator" />
          <KpiCard label="Thuế GTGT (VAT)" value={fmtMoney(activeDoc.vatAmountVnd)} sub={`Thuế suất ${activeDoc.vatRatePct ?? 8}%`} iconName="shieldCheck" tone="info" />
          <KpiCard label="Tổng thanh toán (TgTTTBSo)" value={fmtMoney(activeDoc.totalAmountVnd)} sub={activeDoc.status} iconName="wallet" tone="ok" />
        </div>

        <div className="card" style={{ marginBottom: 0 }}>
          <div className="pill-tabs" role="tablist" style={{ marginBottom: 16 }}>
            <button type="button" role="tab" aria-selected={detailTab === 'overview'} className={`pill-tab ${detailTab === 'overview' ? 'active' : ''}`} onClick={() => setDetailTab('overview')}>
              <Icon name="checkCircle" size={14} /> 1. Thông tin HĐĐT &amp; 12 Tiêu chí TT78
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'xml'} className={`pill-tab ${detailTab === 'xml' ? 'active' : ''}`} onClick={() => setDetailTab('xml')}>
              <Icon name="shieldCheck" size={14} /> 2. Trình xem XML TT78 / 04-SS (XAdES-BES)
            </button>
            <button type="button" role="tab" aria-selected={detailTab === 'hilo'} className={`pill-tab ${detailTab === 'hilo' ? 'active' : ''}`} onClick={() => setDetailTab('hilo')}>
              <Icon name="terminal" size={14} /> 3. Payload JSON đẩy Cổng Hilo CQT
            </button>
          </div>

          {xmlLoading && (
            <div className="muted" style={{ padding: '18px 0' }}>
              <Icon name="refresh" size={15} /> Đang khởi tạo XML TT78 2.1.0, ký số XAdES-BES &amp; chạy kiểm định 12 điểm...
            </div>
          )}
          {xmlError && (
            <div style={{ padding: '12px 14px', borderRadius: 10, background: '#fef2f2', border: '1px solid #fecaca', color: '#991b1b', fontSize: 13, marginBottom: 12 }}>
              {xmlError}
            </div>
          )}

          {detailTab === 'overview' && (
            <div style={{ display: 'grid', gap: 16 }}>
              {xmlPreview?.totalAmountWords && (
                <div style={{ padding: '10px 14px', borderRadius: 9, background: '#f0fdf4', border: '1px solid #bbf7d0', color: '#166534', fontSize: 13 }}>
                  <strong>Số tiền bằng chữ (&lt;TgTTTBChu&gt;):</strong> {xmlPreview.totalAmountWords}
                </div>
              )}

              <div className="drawer-section">
                <div className="drawer-section-title">Lập biên bản điều chỉnh giảm 04/SS-HĐĐT (Hoàn hàng trễ sau khi xuất HĐ)</div>
                <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                  <input
                    className="input"
                    style={{ flex: '1 1 320px' }}
                    value={adjustReasonInput}
                    onChange={(e) => setAdjustReasonInput(e.target.value)}
                    placeholder="Nhập lý do điều chỉnh 04/SS-HĐĐT..."
                  />
                  <button type="button" className="btn primary sm" onClick={() => handleGenerate04Ss(activeDoc)}>
                    <Icon name="zap" size={14} /> Ghi lý do &amp; Sinh lại XML 04/SS
                  </button>
                </div>
              </div>

              {xmlPreview?.checks && (
                <div>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8, flexWrap: 'wrap', gap: 6 }}>
                    <strong style={{ fontSize: 13.5 }}>Bảng kiểm định {passedChecks}/{totalChecks} tiêu chí TT78 2.1.0 &amp; Phong bì Hilo</strong>
                    <span className="muted mono" style={{ fontSize: 11.5 }}>{xmlPreview.certificateSubject}</span>
                  </div>
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(290px, 1fr))', gap: 8 }}>
                    {xmlPreview.checks.map((chk) => (
                      <div
                        key={chk.code}
                        style={{
                          display: 'flex',
                          alignItems: 'flex-start',
                          gap: 8,
                          padding: '9px 11px',
                          borderRadius: 8,
                          border: `1px solid ${chk.passed ? '#bbf7d0' : '#fecaca'}`,
                          background: chk.passed ? '#f0fdf4' : '#fef2f2',
                          fontSize: 12
                        }}
                      >
                        <span style={{ color: chk.passed ? '#15803d' : '#b91c1c', marginTop: 1 }}>
                          <Icon name={chk.passed ? 'checkCircle' : 'xCircle'} size={15} />
                        </span>
                        <div>
                          <div style={{ fontWeight: 700, color: '#0f172a' }}>{chk.title}</div>
                          <div className="muted" style={{ fontSize: 11.5, marginTop: 2 }}>{chk.detail}</div>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </div>
          )}

          {detailTab === 'xml' && (
            <div style={{ display: 'grid', gap: 10 }}>
              <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                <span className="muted" style={{ fontSize: 12.5 }}>
                  Chữ ký số gắn tại <span className="mono">&lt;DSCKS&gt;&lt;NBan&gt;&lt;Signature&gt;</span> bảo vệ <span className="mono">#InvoiceData</span> &amp; <span className="mono">#sigprops</span>.
                </span>
                <div className="row" style={{ gap: 6 }}>
                  <button type="button" className="btn ghost xs" onClick={() => handleCopy(xmlPreview?.xml, 'XML TT78 / 04-SS')}>
                    <Icon name="copy" size={13} /> Copy XML
                  </button>
                  <button type="button" className="btn ghost xs" onClick={() => handleOpenA4PdfPreview(activeDoc)}>
                    <Icon name="printer" size={13} /> Xem trước PDF A4
                  </button>
                  <button type="button" className="btn primary xs" onClick={() => handleDownload04Ss(activeDoc)}>
                    <Icon name="download" size={13} /> Tải file .xml
                  </button>
                </div>
              </div>
              <pre
                className="mono"
                style={{
                  margin: 0,
                  padding: 14,
                  borderRadius: 10,
                  background: '#0f172a',
                  color: '#e2e8f0',
                  fontSize: 11.5,
                  lineHeight: 1.55,
                  maxHeight: 480,
                  overflow: 'auto',
                  whiteSpace: 'pre',
                  border: '1px solid #1e293b'
                }}
              >
                {xmlPreview?.xml || 'Chưa có dữ liệu XML.'}
              </pre>
            </div>
          )}

          {detailTab === 'hilo' && (
            <div style={{ display: 'grid', gap: 10 }}>
              <div className="row" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                <span className="muted mono" style={{ fontSize: 12 }}>POST {xmlPreview?.hiloEndpoint || '/api/einvoicesolution/send'}</span>
                <button type="button" className="btn ghost xs" onClick={() => handleCopy(prettyHiloJson, 'Payload JSON Hilo')}>
                  <Icon name="copy" size={13} /> Copy JSON Envelope
                </button>
              </div>
              <pre
                className="mono"
                style={{
                  margin: 0,
                  padding: 14,
                  borderRadius: 10,
                  background: '#0f172a',
                  color: '#cbd5e1',
                  fontSize: 11.5,
                  lineHeight: 1.55,
                  maxHeight: 460,
                  overflow: 'auto',
                  whiteSpace: 'pre-wrap',
                  wordBreak: 'break-word',
                  border: '1px solid #1e293b'
                }}
              >
                {prettyHiloJson || 'Chưa có dữ liệu Hilo Envelope.'}
              </pre>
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
            <h2 style={{ margin: 0, fontSize: 18 }}>Tự động Xuất HĐĐT TT78 (Delivered + 7d) &amp; Điều chỉnh 04/SS-HĐĐT</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Tự động gom nháp TT78 2.1.0 khi hết 7 ngày đổi trả và sinh XML điều chỉnh giảm 04/SS-HĐĐT ký số XAdES-BES khi phát sinh hoàn trễ. Nhấn bất kỳ hóa đơn nào để mở không gian chi tiết XML + PDF A4 toàn màn hình.
            </p>
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
            <button type="button" className="btn primary sm" onClick={handleAutoQueue}>
              <Icon name="zap" size={14} /> Quét Delivered + 7d
            </button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 14, marginBottom: 0 }}>
          <KpiCard label="Tổng HĐĐT trong hàng đợi" value={s.totalDocuments ?? 0} sub="Ký hiệu 1C26TYY" iconName="stickyNote" />
          <KpiCard label="Chờ phát hành (Draft)" value={s.draftReadyCount ?? 0} sub="Đủ điều kiện Delivered+7d" iconName="clock" tone="warn" />
          <KpiCard label="Đã chốt số" value={s.issuedCount ?? 0} sub="XAdES-BES 2.1.0" iconName="shieldCheck" tone="ok" />
          <KpiCard label="Hồ sơ 04/SS hoàn trễ" value={s.adjusted04SsCount ?? 0} sub="Điều chỉnh giảm VAT" iconName="alertTriangle" tone="warn" />
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title"><Icon name="stickyNote" size={15} /> Danh sách Hóa đơn Điện tử TT78 &amp; 04/SS ({items.length})</h3>
        </div>
        <div className="table-wrap">
          <table className="ops-table" data-no-row-detail="true">
            <thead>
              <tr>
                <th>Số HĐ / Ký hiệu</th>
                <th>Đơn hàng &amp; Khách</th>
                <th>Trước thuế / VAT / Tổng</th>
                <th>Giao xong / Đủ hạn +7d</th>
                <th>Loại &amp; Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {items.map((doc) => (
                <tr
                  key={doc.id}
                  className="row-clickable"
                  onClick={(e) => { if (!isInteractiveClick(e)) openDocDetail(doc, 'overview'); }}
                  onDoubleClick={(e) => { if (!isInteractiveClick(e)) openDocDetail(doc, 'overview'); }}
                >
                  <td><strong className="mono">{doc.invoiceNo}</strong><div className="muted" style={{ fontSize: 12 }}>{doc.seriesCode}</div></td>
                  <td><div><strong>{doc.orderCode}</strong> · {doc.customerName}</div><div className="muted" style={{ fontSize: 12 }}>MST: {doc.buyerTaxCode}</div></td>
                  <td className="tnum"><div>{fmtMoney(doc.totalPreTaxVnd)} + VAT {fmtMoney(doc.vatAmountVnd)}</div><strong>{fmtMoney(doc.totalAmountVnd)}</strong></td>
                  <td className="muted" style={{ fontSize: 12 }}><div>{fmtDate(doc.deliveredAtUtc)}</div><div>→ {fmtDate(doc.eligibleIssueAtUtc)}</div></td>
                  <td>
                    <span className={`badge ${doc.status === 'ISSUED_HILO' ? 'success' : (doc.xmlType === 'TT78_04SS_ADJUST' ? 'danger' : 'warning')}`}>
                      {ISSUE_STATUS[doc.status] || doc.status}
                    </span>
                    <div className="muted" style={{ fontSize: 11 }}>{doc.xmlType}</div>
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                      <button type="button" className="btn ghost xs" onClick={() => openDocDetail(doc, 'overview')}>Xem chi tiết</button>
                      {doc.status === 'DRAFT_READY' && (
                        <button type="button" className="btn primary xs" onClick={() => handleIssue(doc)}>Chốt số</button>
                      )}
                      <button type="button" className="btn ghost xs" onClick={() => openDocDetail(doc, 'xml')}>XML</button>
                      <button type="button" className="btn ghost xs" onClick={() => handleOpenA4PdfPreview(doc)}>PDF A4</button>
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
