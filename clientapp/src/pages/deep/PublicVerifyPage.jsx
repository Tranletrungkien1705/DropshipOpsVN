import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import { api, fmtDate } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

const SAMPLE_CODES = ['QR-LB-2611-001', 'QR-QI2-2611-019', 'QR-EMS-2611-088', 'OFF-LIGHTBAR-PRO'];

export default function PublicVerifyPage({ notify, initialCode = '' }) {
  const [code, setCode] = useState(initialCode || 'QR-LB-2611-001');
  const [phone, setPhone] = useState('0909888123');
  const [record, setRecord] = useState(null);
  const [loading, setLoading] = useState(false);

  const lookup = useCallback(async (targetCode) => {
    const qCode = (targetCode || code || '').trim();
    if (!qCode) return;
    setLoading(true);
    try {
      const res = await api.verifyPublicQr(qCode);
      setRecord(res);
    } catch (err) {
      setRecord(null);
      notify?.(err.message || 'Không tìm thấy mã QR bảo hành.', 'err');
    } finally {
      setLoading(false);
    }
  }, [code, notify]);

  useEffect(() => {
    lookup(initialCode || 'QR-LB-2611-001');
  }, [initialCode]); // eslint-disable-line react-hooks/exhaustive-deps

  async function handleActivate(e) {
    e.preventDefault();
    try {
      const res = await api.activatePublicQr(record?.qrCode || code, { phone });
      setRecord(res);
      notify?.('Đã kích hoạt bảo hành điện tử 12 tháng thành công!', 'ok');
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  useVinaPageExport(() => {
    const buildPayload = () => {
      const cols = ['Mã QR', 'SKU', 'Sản phẩm', 'Lô C/O', 'Bảo hành (tháng)', 'Đơn vị NK (NĐ 43)', 'HS Code', 'Trạng thái'];
      const rows = record
        ? [[
            record.qrCode || code,
            record.skuCode || '—',
            record.productName || '—',
            `${record.batchCode || '—'} / C/O ${record.coFormENo || '—'}`,
            String(record.warrantyMonths || 12),
            record.importerName || '—',
            record.hsCode || '—',
            record.activationStatus || 'Hợp lệ'
          ]]
        : SAMPLE_CODES.map((c) => [c, c, 'Mã QR tra cứu bảo hành nội tại', '—', '12', 'DropshipOpsVN', '—', 'Sẵn sàng tra cứu']);
      return {
        title: record ? `Chứng nhận Bảo hành Tem QR ${record.qrCode}` : 'Cổng Tra cứu Bảo hành & Tem QR Nội tại (/verify)',
        subtitle: record ? `Kho xuất: ${record.warehouseName || '—'} · Ngày SX: ${record.manufacturedDate || '—'}` : 'Danh sách mã QR bảo hành mẫu nội tại',
        fileName: 'DropshipOpsVN-Verify-QR',
        columns: cols,
        rows
      };
    };
    return {
      title: 'Tra cứu Bảo hành QR (/verify)',
      onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-Verify-QR.xlsx'),
      onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-Verify-QR.pdf')
    };
  }, [record, code]);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Cổng Tra cứu Bảo hành &amp; Tem QR Nội tại (/verify)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              100% tự trị bên trong DropshipOpsVN — khách hàng cuối quét QR kiểm tra hàng chính hãng, lô C/O Form E, HDSD NĐ 43 và kích hoạt bảo hành 12 tháng.
            </p>
          </div>
          <span className="badge success">Self-Contained /verify</span>
        </div>

        <div className="row" style={{ gap: 8, marginTop: 12, flexWrap: 'wrap' }}>
          <input
            className="input"
            style={{ minWidth: 260, flex: 1 }}
            value={code}
            onChange={(e) => setCode(e.target.value)}
            placeholder="Nhập mã tem QR, mã lô hoặc SKU (VD: QR-LB-2611-001)..."
          />
          <button type="button" className="btn primary" onClick={() => lookup(code)} disabled={loading}>
            <Icon name="search" size={14} /> {loading ? 'Đang tra cứu...' : 'Tra cứu QR'}
          </button>
        </div>

        <div className="row" style={{ gap: 6, marginTop: 10, flexWrap: 'wrap' }}>
          <span className="muted" style={{ fontSize: 12 }}>Mã thử nhanh:</span>
          {SAMPLE_CODES.map((c) => (
            <button key={c} type="button" className="btn ghost xs" onClick={() => { setCode(c); lookup(c); }}>
              {c}
            </button>
          ))}
        </div>
      </div>

      {record && (
        <div className="card" style={{ borderLeft: '4px solid #0f766e' }}>
          <div className="card-head">
            <div>
              <span className="badge success">CHÍNH HÃNG · XÁC THỰC NỘI TẠI</span>
              <h3 style={{ margin: '6px 0 0', fontSize: 18 }}>{record.productName}</h3>
              <div className="muted" style={{ fontSize: 13 }}>Mã QR: <strong>{record.qrCode}</strong> · SKU: {record.skuCode} · Lô: {record.batchCode}</div>
            </div>
            <div style={{ textAlign: 'right' }}>
              <div className="badge info">Bảo hành {record.warrantyMonths} tháng</div>
              <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>Trạng thái: <strong>{record.activationStatus}</strong></div>
            </div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12, marginTop: 14 }}>
            <div style={{ background: '#f8fafc', padding: 12, borderRadius: 8 }}>
              <div className="muted" style={{ fontSize: 12 }}>Đơn vị nhập khẩu (NĐ 43/2017)</div>
              <strong>{record.importerName}</strong>
              <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>Kho xuất: {record.warehouseName}</div>
            </div>
            <div style={{ background: '#f8fafc', padding: 12, borderRadius: 8 }}>
              <div className="muted" style={{ fontSize: 12 }}>Chứng từ thông quan</div>
              <strong>C/O Form E: {record.coFormENo}</strong>
              <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>HS Code: {record.hsCode} · SX: {record.manufacturedDate}</div>
            </div>
            <div style={{ background: '#f0fdfa', padding: 12, borderRadius: 8 }}>
              <div className="muted" style={{ fontSize: 12 }}>Hướng dẫn sử dụng nhanh</div>
              <div style={{ fontSize: 13, marginTop: 4 }}>{record.guideSummary}</div>
            </div>
          </div>

          <form onSubmit={handleActivate} className="row" style={{ gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
            <input className="input" style={{ width: 220 }} required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="SĐT kích hoạt bảo hành" />
            <button type="submit" className="btn primary sm">Kích hoạt Bảo hành Điện tử 12 Tháng</button>
            {record.activatedAtUtc && (
              <span className="muted" style={{ fontSize: 12 }}>
                Đã kích hoạt cho {record.customerPhoneMasked} lúc {fmtDate(record.activatedAtUtc)}
              </span>
            )}
          </form>
        </div>
      )}
    </div>
  );
}
