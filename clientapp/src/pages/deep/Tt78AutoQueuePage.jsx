import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import Tt78XmlPreviewModal from '../../components/Tt78XmlPreviewModal';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function Tt78AutoQueuePage({ notify }) {
  const [data, setData] = useState({ summary: {}, items: [] });
  const [selectedDoc, setSelectedDoc] = useState(null);

  const load = useCallback(async () => {
    try {
      const res = await api.getTt78Queue();
      setData(res || { summary: {}, items: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được hàng đợi TT78.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  async function handleAutoQueue() {
    try {
      const res = await api.runTt78AutoQueue();
      notify?.(`Đã quét Delivered+7d: tạo ${res.createdDrafts} nháp TT78 mới, gắn cờ ${res.flagged04Ss} hồ sơ 04/SS.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleIssue(id) {
    try {
      await api.issueTt78Document(id);
      notify?.('Đã phát hành hóa đơn điện tử lên cổng Hilo CQT.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  function handlePreview04Ss(doc) {
    setSelectedDoc(doc);
  }

  async function handleDownload04Ss(doc) {
    try {
      const res = await downloadBinaryFile(api.download04SsXmlUrl(doc.id), `DropshipOpsVN-04SS-${doc.invoiceNo}.xml`);
      notify?.(`Đã tải xuống ${res.filename}`, 'ok');
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const s = data.summary || {};

  useVinaPageExport(() => ({
    title: 'Hàng đợi HĐĐT TT78 & Điều chỉnh 04/SS',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('tt78'), 'DropshipOpsVN-TT78-AutoQueue.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('tt78'), 'DropshipOpsVN-TT78-AutoQueue.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Tự động Xuất HĐĐT TT78 (Delivered + 7d) &amp; Điều chỉnh 04/SS-HĐĐT</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Tự động gom nháp TT78 2.1.0 khi hết 7 ngày đổi trả và sinh XML điều chỉnh giảm 04/SS-HĐĐT ký số XAdES-BES khi phát sinh hoàn trễ.
            </p>
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button type="button" className="btn primary sm" onClick={handleAutoQueue}>
              <Icon name="zap" size={14} /> Quét Delivered + 7d
            </button>
          </div>
        </div>
        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Tổng HĐĐT trong hàng đợi" value={s.totalDocuments ?? 0} sub="Ký hiệu 1C26TYY" />
          <KpiCard label="Chờ phát hành (Draft)" value={s.draftReadyCount ?? 0} sub="Đủ điều kiện Delivered+7d" tone="warning" />
          <KpiCard label="Đã cấp mã Hilo" value={s.issuedCount ?? 0} sub="XAdES-BES 2.1.0" tone="success" />
          <KpiCard label="Hồ sơ 04/SS hoàn trễ" value={s.adjusted04SsCount ?? 0} sub="Điều chỉnh giảm VAT" tone="danger" />
        </div>
      </div>

      <div className="card">
        <div className="table-wrap">
          <table className="ops-table">
            <thead>
              <tr>
                <th>Số HĐ / Ký hiệu</th>
                <th>Đơn hàng &amp; Khách</th>
                <th>Trước thuế / VAT / Tổng</th>
                <th>Giao xong / Đủ hạn +7d</th>
                <th>Loại &amp; Trạng thái</th>
                <th>Thao tác XML TT78 / 04/SS</th>
              </tr>
            </thead>
            <tbody>
              {(data.items || []).map((doc) => (
                <tr key={doc.id}>
                  <td><strong>{doc.invoiceNo}</strong><div className="muted" style={{ fontSize: 12 }}>{doc.seriesCode}</div></td>
                  <td><div>{doc.orderCode} · {doc.customerName}</div><div className="muted" style={{ fontSize: 12 }}>MST: {doc.buyerTaxCode}</div></td>
                  <td className="tnum"><div>{fmtMoney(doc.totalPreTaxVnd)} + VAT {fmtMoney(doc.vatAmountVnd)}</div><strong>{fmtMoney(doc.totalAmountVnd)}</strong></td>
                  <td className="muted" style={{ fontSize: 12 }}><div>{fmtDate(doc.deliveredAtUtc)}</div><div>→ {fmtDate(doc.eligibleIssueAtUtc)}</div></td>
                  <td>
                    <span className={`badge ${doc.status === 'ISSUED_HILO' ? 'success' : (doc.xmlType === 'TT78_04SS_ADJUST' ? 'danger' : 'warning')}`}>
                      {doc.status}
                    </span>
                    <div className="muted" style={{ fontSize: 11 }}>{doc.xmlType}</div>
                  </td>
                  <td>
                    <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                      {doc.status === 'DRAFT_READY' && (
                        <button type="button" className="btn primary xs" onClick={() => handleIssue(doc.id)}>Phát hành Hilo</button>
                      )}
                      <button type="button" className="btn ghost xs" onClick={() => handlePreview04Ss(doc)}>Xem XML 04/SS</button>
                      <button type="button" className="btn ghost xs" onClick={() => handleDownload04Ss(doc)}>Tải 04/SS.xml</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <Tt78XmlPreviewModal
        open={Boolean(selectedDoc)}
        onClose={() => setSelectedDoc(null)}
        title={selectedDoc ? `XML Điều chỉnh 04/SS-HĐĐT · HĐ ${selectedDoc.invoiceNo}` : ''}
        subtitle={selectedDoc ? `Đơn ${selectedDoc.orderCode} · ${selectedDoc.customerName}` : ''}
        previewKey={selectedDoc ? `04ss-${selectedDoc.id}` : ''}
        loadPreview={selectedDoc ? () => api.preview04SsXml(selectedDoc.id, selectedDoc.adjustmentReason || `Điều chỉnh giảm hoàn trễ ${selectedDoc.orderCode}`) : null}
        downloadUrl={selectedDoc ? api.download04SsXmlUrl(selectedDoc.id) : null}
        fallbackFilename={selectedDoc ? `DropshipOpsVN-04SS-${selectedDoc.invoiceNo}.xml` : '04SS.xml'}
        notify={notify}
      />
    </div>
  );
}
