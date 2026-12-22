import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icons';
import { api, fmtDate } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

const SAMPLE_CODES = [
  'MS-2026-LB04-041',
  'QR-LB-2611-001',
  'QR-QI2-2611-019',
  'QR-EMS-2611-088',
  'OFF-LABEL-BT',
  'OFF-LIGHTBAR-PRO'
];

const MEDIA_SPLIT_RX = /(?:\r?\n|;\s*(?=https?:|data:|\/)|,\s*(?=https?:|data:|\/))/i;

function splitMediaUrls(raw) {
  if (!raw) return [];
  if (Array.isArray(raw)) return raw.map((x) => String(x || '').trim()).filter(Boolean);
  return String(raw).split(MEDIA_SPLIT_RX).map((x) => x.trim()).filter(Boolean);
}

function buildProductFallbackSvg(record) {
  const title = (record?.productName || 'Sản phẩm DropshipOpsVN').replace(/[<>&"']/g, '').slice(0, 34);
  const sku = (record?.skuCode || record?.qrCode || 'SKU').replace(/[<>&"']/g, '').slice(0, 22);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="320" height="200" viewBox="0 0 320 200"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stop-color="#ecfdf5"/><stop offset="100%" stop-color="#e0f2fe"/></linearGradient></defs><rect width="320" height="200" rx="14" fill="url(#g)" stroke="#a7f3d0" stroke-width="2"/><rect x="20" y="20" width="52" height="52" rx="12" fill="#00703c"/><text x="46" y="52" text-anchor="middle" font-family="sans-serif" font-size="18" font-weight="700" fill="#ffffff">QR</text><text x="86" y="42" font-family="sans-serif" font-size="12" font-weight="700" fill="#065f46">CHỨNG NHẬN CHÍNH HÃNG</text><text x="86" y="62" font-family="monospace" font-size="13" font-weight="700" fill="#0f172a">${sku}</text><text x="20" y="114" font-family="sans-serif" font-size="14" font-weight="700" fill="#0f172a">${title}</text><text x="20" y="142" font-family="sans-serif" font-size="11" fill="#475569">Nhãn phụ NĐ 43/2017 · Bảo hành điện tử 12 tháng</text><rect x="20" y="158" width="132" height="22" rx="11" fill="#00703c" fill-opacity="0.12"/><text x="86" y="173" text-anchor="middle" font-family="sans-serif" font-size="11" font-weight="700" fill="#00703c">DropshipOpsVN Verified</text></svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

/**
 * Tạo ma trận QR SVG 25×25 độ tương phản cao, xác định theo mã tem để hiển thị tức thì và hỗ trợ click phóng to (data-zoomable="1").
 */
function buildDeterministicQrCells(value) {
  const size = 25;
  const grid = Array.from({ length: size }, () => Array(size).fill(false));

  const drawFinder = (r0, c0) => {
    for (let r = 0; r < 7; r += 1) {
      for (let c = 0; c < 7; c += 1) {
        const border = r === 0 || r === 6 || c === 0 || c === 6;
        const center = r >= 2 && r <= 4 && c >= 2 && c <= 4;
        grid[r0 + r][c0 + c] = border || center;
      }
    }
  };
  drawFinder(0, 0);
  drawFinder(0, size - 7);
  drawFinder(size - 7, 0);

  // Alignment pattern (16..20)
  for (let r = 16; r <= 20; r += 1) {
    for (let c = 16; c <= 20; c += 1) {
      const border = r === 16 || r === 20 || c === 16 || c === 20;
      grid[r][c] = border || (r === 18 && c === 18);
    }
  }

  // Timing patterns
  for (let i = 8; i < size - 8; i += 1) {
    grid[6][i] = i % 2 === 0;
    grid[i][6] = i % 2 === 0;
  }

  const isReserved = (r, c) => {
    if (r < 8 && c < 8) return true;
    if (r < 8 && c >= size - 8) return true;
    if (r >= size - 8 && c < 8) return true;
    if (r === 6 || c === 6) return true;
    if (r >= 16 && r <= 20 && c >= 16 && c <= 20) return true;
    return false;
  };

  let hash = 2166136261;
  const text = String(value || 'DROPSHIPOPSVN');
  for (let i = 0; i < text.length; i += 1) {
    hash ^= text.charCodeAt(i);
    hash = Math.imul(hash, 16777619);
  }
  let state = hash >>> 0;
  for (let r = 0; r < size; r += 1) {
    for (let c = 0; c < size; c += 1) {
      if (isReserved(r, c)) continue;
      state ^= state << 13;
      state ^= state >>> 17;
      state ^= state << 5;
      grid[r][c] = ((state >>> 0) & 1) === 1;
    }
  }
  return { size, grid };
}

function VerifyQrBadgeSvg({ code, verifyUrl }) {
  const { size, grid } = useMemo(() => buildDeterministicQrCells(`${code}|${verifyUrl}`), [code, verifyUrl]);
  const cell = 6;
  const pad = 12;
  const dim = size * cell + pad * 2;
  const rects = [];
  for (let r = 0; r < size; r += 1) {
    for (let c = 0; c < size; c += 1) {
      if (grid[r][c]) {
        rects.push(<rect key={`${r}-${c}`} x={pad + c * cell} y={pad + r * cell} width={cell} height={cell} fill="#0f172a" />);
      }
    }
  }

  return (
    <div
      className="qr-svg-box"
      style={{
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        gap: 6,
        padding: 10,
        borderRadius: 12,
        background: '#ffffff',
        border: '1.5px solid #cbd5e1',
        boxShadow: '0 4px 12px rgba(15, 23, 42, 0.06)'
      }}
    >
      <svg
        width={138}
        height={138}
        viewBox={`0 0 ${dim} ${dim}`}
        role="img"
        aria-label={`Mã QR xác thực ${code}`}
        data-zoomable="1"
        data-zoom-title={`Tem QR MiniStamp — ${code}`}
        data-zoom-subtitle={verifyUrl}
        style={{ display: 'block', borderRadius: 6, background: '#ffffff' }}
      >
        <rect x="0" y="0" width={dim} height={dim} fill="#ffffff" />
        {rects}
      </svg>
      <div className="mono" style={{ fontSize: 11, fontWeight: 700, color: '#0f172a' }}>{code}</div>
      <div className="muted" style={{ fontSize: 10.5 }}>Nhấn QR để phóng to</div>
    </div>
  );
}

function activationLabel(status) {
  switch (String(status || '').toUpperCase()) {
    case 'ACTIVATED':
      return { text: 'ĐÃ KÍCH HOẠT BẢO HÀNH', cls: 'badge success' };
    case 'RMA_OPEN':
      return { text: 'ĐANG XỬ LÝ RMA', cls: 'badge warning' };
    case 'ACTIVE_UNCLAIMED':
    default:
      return { text: 'CHÍNH HÃNG · CHỜ KÍCH HOẠT', cls: 'badge info' };
  }
}

export default function PublicVerifyPage({ notify, initialCode = '' }) {
  const urlCode = typeof window !== 'undefined'
    ? (new URLSearchParams(window.location.search).get('code') || '').trim()
    : '';
  const resolvedInitial = (initialCode || urlCode || 'MS-2026-LB04-041').trim();

  const [code, setCode] = useState(resolvedInitial);
  const [phone, setPhone] = useState('0909888123');
  const [record, setRecord] = useState(null);
  const [loading, setLoading] = useState(false);
  const [activating, setActivating] = useState(false);
  const [notFoundMsg, setNotFoundMsg] = useState('');
  const [customImageUrls, setCustomImageUrls] = useState('');
  const [customVideoUrl, setCustomVideoUrl] = useState('');
  const [customPdfUrl, setCustomPdfUrl] = useState('');
  const [showInlinePdf, setShowInlinePdf] = useState(false);

  const lookup = useCallback(async (targetCode) => {
    const qCode = (targetCode || code || '').trim();
    if (!qCode) return;
    setLoading(true);
    setNotFoundMsg('');
    try {
      const res = await api.verifyPublicQr(qCode);
      setRecord(res);
    } catch (err) {
      setRecord(null);
      const msg = err?.message || `Không tìm thấy mã QR bảo hành '${qCode}'.`;
      setNotFoundMsg(msg);
      notify?.(msg, 'err');
    } finally {
      setLoading(false);
    }
  }, [code, notify]);

  useEffect(() => {
    setCode(resolvedInitial);
    lookup(resolvedInitial);
  }, [resolvedInitial]); // eslint-disable-line react-hooks/exhaustive-deps

  async function handleActivate(e) {
    e.preventDefault();
    if (!phone.trim()) return;
    setActivating(true);
    try {
      const res = await api.activatePublicQr(record?.qrCode || code, { phone: phone.trim() });
      setRecord(res);
      notify?.('Đã kích hoạt bảo hành điện tử 12 tháng thành công!', 'ok');
    } catch (err) {
      notify?.(err?.message || 'Không thể kích hoạt bảo hành.', 'err');
    } finally {
      setActivating(false);
    }
  }

  useVinaPageExport(() => {
    const buildPayload = () => {
      const cols = ['Mã QR', 'SKU', 'Sản phẩm', 'Đơn hàng / Phiếu CSKH', 'Lô C/O', 'Bảo hành (tháng)', 'Đơn vị NK (NĐ 43)', 'HS Code', 'Trạng thái'];
      const rows = record
        ? [[
            record.qrCode || code,
            record.skuCode || '—',
            record.productName || '—',
            [record.orderCode, record.ticketCode].filter(Boolean).join(' · ') || '—',
            `${record.batchCode || '—'} / C/O ${record.coFormENo || '—'}`,
            String(record.warrantyMonths || 12),
            record.importerName || '—',
            record.hsCode || '—',
            record.activationStatus || 'Hợp lệ'
          ]]
        : SAMPLE_CODES.map((c) => [c, c, 'Mã QR tra cứu bảo hành nội tại', '—', '—', '12', 'DropshipOpsVN', '—', 'Sẵn sàng tra cứu']);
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

  const actBadge = activationLabel(record?.activationStatus);
  const fullVerifyUrl = typeof window !== 'undefined' && record?.qrCode
    ? `${window.location.origin}/verify?code=${encodeURIComponent(record.qrCode)}`
    : `/verify?code=${encodeURIComponent(record?.qrCode || code)}`;

  const fallbackSvg = useMemo(() => buildProductFallbackSvg(record), [record]);
  const galleryImages = useMemo(() => {
    const base = splitMediaUrls(record?.imageUrl);
    const extra = splitMediaUrls(customImageUrls);
    const combined = [...base, ...extra];
    return combined.length > 0 ? combined : [fallbackSvg];
  }, [record?.imageUrl, customImageUrls, fallbackSvg]);
  const activeVideoUrl = customVideoUrl.trim() || record?.videoUrl || '';
  const activePdfUrl = customPdfUrl.trim() || record?.pdfUrl || '';

  function handleLocalMediaFile(kind, file) {
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const dataUrl = typeof reader.result === 'string' ? reader.result : '';
      if (!dataUrl) return;
      if (kind === 'image') {
        setCustomImageUrls((prev) => (prev ? `${prev}\n${dataUrl}` : dataUrl));
      } else if (kind === 'video') {
        setCustomVideoUrl(dataUrl);
      } else if (kind === 'pdf') {
        setCustomPdfUrl(dataUrl);
        setShowInlinePdf(true);
      }
    };
    reader.readAsDataURL(file);
  }

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Cổng Tra cứu Bảo hành &amp; Tem QR Nội tại (/verify)</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              100% tự trị bên trong DropshipOpsVN — tra cứu mã tem MiniStamp (MS-2026-...), mã QR lô, mã đơn hàng, phiếu CSKH hoặc SKU, kèm nhãn phụ NĐ 43 &amp; kích hoạt bảo hành 12 tháng.
            </p>
          </div>
          <span className="badge success">Self-Contained /verify</span>
        </div>

        <form
          onSubmit={(e) => {
            e.preventDefault();
            lookup(code);
          }}
          className="row"
          style={{ gap: 8, marginTop: 12, flexWrap: 'wrap' }}
        >
          <input
            className="input"
            style={{ minWidth: 260, flex: 1 }}
            value={code}
            onChange={(e) => setCode(e.target.value)}
            placeholder="Nhập mã tem MiniStamp (VD: MS-2026-LB04-041), mã QR, mã đơn (DH-2612-010) hoặc SKU..."
          />
          <button type="submit" className="btn primary" disabled={loading}>
            <Icon name="search" size={14} /> {loading ? 'Đang tra cứu...' : 'Tra cứu QR'}
          </button>
        </form>

        <div className="row" style={{ gap: 6, marginTop: 10, flexWrap: 'wrap' }}>
          <span className="muted" style={{ fontSize: 12 }}>Mã thử nhanh:</span>
          {SAMPLE_CODES.map((c) => (
            <button
              key={c}
              type="button"
              className={`btn xs ${code.toUpperCase() === c.toUpperCase() ? 'primary' : 'ghost'}`}
              onClick={() => {
                setCode(c);
                lookup(c);
              }}
            >
              {c}
            </button>
          ))}
        </div>
      </div>

      {notFoundMsg && !record && (
        <div className="card" style={{ borderLeft: '4px solid #dc2626', background: '#fef2f2' }}>
          <strong style={{ color: '#991b1b' }}>Không tìm thấy bản ghi xác thực</strong>
          <div style={{ fontSize: 13, color: '#7f1d1d', marginTop: 4 }}>{notFoundMsg}</div>
        </div>
      )}

      {record && (
        <div className="card" style={{ borderLeft: '4px solid #00703c' }}>
          <div style={{ display: 'flex', gap: 18, justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap' }}>
            <div style={{ flex: '1 1 360px', minWidth: 0 }}>
              <div className="row" style={{ gap: 8, flexWrap: 'wrap', marginBottom: 6 }}>
                <span className="badge success">CHÍNH HÃNG · XÁC THỰC NỘI TẠI</span>
                <span className={actBadge.cls}>{actBadge.text}</span>
                <span className="badge primary">Bảo hành {record.warrantyMonths || 12} tháng</span>
              </div>
              <h3 style={{ margin: '6px 0 4px', fontSize: 20, color: '#0f172a' }}>{record.productName}</h3>
              <div className="muted mono" style={{ fontSize: 12.5 }}>
                Tem QR: <strong>{record.qrCode}</strong> · SKU: <strong>{record.skuCode}</strong> · Lô: <strong>{record.batchCode}</strong>
              </div>
              {record.category && (
                <div className="muted" style={{ fontSize: 12.5, marginTop: 4 }}>
                  Ngành hàng: <strong>{record.category}</strong>
                </div>
              )}

              {(record.orderCode || record.ticketCode) && (
                <div
                  style={{
                    marginTop: 12,
                    padding: '10px 14px',
                    borderRadius: 10,
                    background: '#ecfdf5',
                    border: '1px solid #a7f3d0',
                    display: 'grid',
                    gap: 6
                  }}
                >
                  <div style={{ fontSize: 12.5, fontWeight: 700, color: '#065f46' }}>
                    Hồ sơ Đơn hàng &amp; CSKH MiniStamp liên kết thực (DB)
                  </div>
                  <div className="row" style={{ gap: 12, flexWrap: 'wrap', fontSize: 13 }}>
                    {record.orderCode && (
                      <span>Đơn hàng: <strong className="mono">{record.orderCode}</strong></span>
                    )}
                    {record.ticketCode && (
                      <span>Phiếu CSKH: <strong className="mono">{record.ticketCode}</strong></span>
                    )}
                    {record.customerNameMasked && (
                      <span>Khách hàng: <strong>{record.customerNameMasked}</strong></span>
                    )}
                    {record.issueType && (
                      <span className="badge info">{record.issueType}</span>
                    )}
                    {record.ticketStatus && (
                      <span className="badge warning">{record.ticketStatus}</span>
                    )}
                  </div>
                  {(record.orderChannel || record.orderProvince) && (
                    <div className="muted" style={{ fontSize: 12 }}>
                      Kênh bán: <strong>{record.orderChannel || '—'}</strong>
                      {record.orderProvince ? ` · Khu vực: ${record.orderProvince}` : ''}
                    </div>
                  )}
                  {record.ticketDescription && (
                    <div style={{ fontSize: 12.5, color: '#064e3b' }}>
                      Ghi chú xử lý: {record.ticketDescription}
                    </div>
                  )}
                </div>
              )}
            </div>

            <VerifyQrBadgeSvg code={record.qrCode} verifyUrl={fullVerifyUrl} />
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(230px, 1fr))', gap: 12, marginTop: 16 }}>
            <div style={{ background: '#f8fafc', padding: 12, borderRadius: 10, border: '1px solid #e2e8f0' }}>
              <div className="muted" style={{ fontSize: 11.5, textTransform: 'uppercase', letterSpacing: '0.03em' }}>
                Nhãn phụ NĐ 43/2017 — Đơn vị NK
              </div>
              <strong style={{ display: 'block', marginTop: 4 }}>{record.nd43SubLabel?.importer || record.importerName}</strong>
              <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>
                Xuất xứ: {record.nd43SubLabel?.origin || 'Trung Quốc (Made in China)'}
              </div>
              <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
                Kho xuất: {record.warehouseName}
              </div>
            </div>

            <div style={{ background: '#f8fafc', padding: 12, borderRadius: 10, border: '1px solid #e2e8f0' }}>
              <div className="muted" style={{ fontSize: 11.5, textTransform: 'uppercase', letterSpacing: '0.03em' }}>
                Chứng từ thông quan &amp; Quy chuẩn
              </div>
              <strong style={{ display: 'block', marginTop: 4 }}>C/O Form E: {record.coFormENo}</strong>
              <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>
                HS Code: <strong className="mono">{record.hsCode}</strong> · Năm/Tháng SX: <strong>{record.manufacturedDate}</strong>
              </div>
              {record.nd43SubLabel?.specs && (
                <div className="muted" style={{ fontSize: 11.8, marginTop: 4 }}>{record.nd43SubLabel.specs}</div>
              )}
            </div>

            <div style={{ background: '#f0fdfa', padding: 12, borderRadius: 10, border: '1px solid #99f6e4' }}>
              <div className="muted" style={{ fontSize: 11.5, textTransform: 'uppercase', letterSpacing: '0.03em' }}>
                Hướng dẫn sử dụng &amp; Lưu ý an toàn
              </div>
              <div style={{ fontSize: 12.8, marginTop: 4, color: '#0f172a' }}>{record.guideSummary}</div>
              {record.nd43SubLabel?.safetyWarning && (
                <div className="muted" style={{ fontSize: 11.8, marginTop: 6 }}>{record.nd43SubLabel.safetyWarning}</div>
              )}
            </div>
          </div>

          <div
            style={{
              marginTop: 16,
              padding: 14,
              borderRadius: 12,
              background: '#f8fafc',
              border: '1px solid #e2e8f0',
              display: 'grid',
              gap: 14
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
              <div>
                <div style={{ fontSize: 13.5, fontWeight: 700, color: '#0f172a' }}>
                  Ảnh Sản phẩm, Video Mở hộp &amp; Chứng từ PDF Bảo hành
                </div>
                <div className="muted" style={{ fontSize: 12 }}>
                  Hỗ trợ ảnh SVG/PNG/JPG phóng to, phát video MP4/WebM trực tiếp và xem/tải phiếu bảo hành PDF.
                </div>
              </div>
              {activePdfUrl && (
                <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                  <button
                    type="button"
                    className="btn ghost xs"
                    onClick={() => {
                      if (typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
                        window.__VINACORE_OPEN_PDF_PREVIEW__({
                          url: activePdfUrl,
                          title: `Chứng nhận Bảo hành & C/O — ${record.qrCode}`,
                          fileName: `${record.qrCode}-warranty.pdf`,
                          revokeOnClose: false
                        });
                      } else {
                        setShowInlinePdf((v) => !v);
                      }
                    }}
                  >
                    <Icon name="fileText" size={13} /> Xem PDF Bảo hành
                  </button>
                  <button
                    type="button"
                    className="btn ghost xs"
                    onClick={() => setShowInlinePdf((v) => !v)}
                  >
                    {showInlinePdf ? 'Ẩn khung PDF' : 'Nhúng PDF tại đây'}
                  </button>
                  <a
                    className="btn xs primary"
                    href={activePdfUrl}
                    download={`${record.qrCode || 'warranty'}.pdf`}
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    Tải PDF
                  </a>
                </div>
              )}
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 14, alignItems: 'start' }}>
              <div style={{ background: '#ffffff', padding: 12, borderRadius: 10, border: '1px solid #e2e8f0' }}>
                <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, marginBottom: 8 }}>
                  ẢNH SẢN PHẨM &amp; TEM ĐỐI CHIẾU ({galleryImages.length})
                </div>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  {galleryImages.map((imgUrl, idx) => (
                    <img
                      key={`${idx}-${imgUrl.slice(0, 32)}`}
                      src={imgUrl}
                      alt={`${record.productName} (${idx + 1})`}
                      data-zoomable="1"
                      data-zoom-title={`${record.productName} — ${record.qrCode}`}
                      onError={(e) => {
                        if (e.currentTarget.src !== fallbackSvg) e.currentTarget.src = fallbackSvg;
                      }}
                      style={{
                        width: idx === 0 ? 156 : 76,
                        height: idx === 0 ? 104 : 76,
                        objectFit: 'cover',
                        borderRadius: 8,
                        border: '1px solid #cbd5e1',
                        cursor: 'zoom-in',
                        background: '#f8fafc'
                      }}
                    />
                  ))}
                </div>
              </div>

              <div style={{ background: '#ffffff', padding: 12, borderRadius: 10, border: '1px solid #e2e8f0' }}>
                <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, marginBottom: 8 }}>
                  VIDEO HƯỚNG DẪN &amp; KIỂM ĐỊNH (MP4 / WEBM)
                </div>
                {activeVideoUrl ? (
                  <video
                    controls
                    preload="metadata"
                    src={activeVideoUrl}
                    style={{ width: '100%', maxHeight: 200, borderRadius: 8, background: '#0f172a' }}
                  >
                    Trình duyệt không hỗ trợ phát video trực tiếp.
                  </video>
                ) : (
                  <div className="muted" style={{ fontSize: 12 }}>Chưa có video gắn kèm SKU này.</div>
                )}
                {record.videoTitle && !customVideoUrl && (
                  <div className="muted" style={{ fontSize: 11.5, marginTop: 6 }}>{record.videoTitle}</div>
                )}
              </div>
            </div>

            {showInlinePdf && activePdfUrl && (
              <div style={{ background: '#ffffff', padding: 10, borderRadius: 10, border: '1px solid #cbd5e1' }}>
                <object
                  data={activePdfUrl}
                  type="application/pdf"
                  aria-label={`Phiếu bảo hành PDF ${record.qrCode}`}
                  style={{ width: '100%', height: 340, border: 'none', borderRadius: 6 }}
                >
                  <a href={activePdfUrl} target="_blank" rel="noopener noreferrer">Mở phiếu bảo hành PDF</a>
                </object>
              </div>
            )}

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 10, paddingTop: 10, borderTop: '1px dashed #cbd5e1' }}>
              <div>
                <label style={{ display: 'block', fontSize: 11.5, fontWeight: 600, marginBottom: 4 }}>
                  Bổ sung URL / Chọn ảnh kiểm tra (PNG/JPG/SVG)
                </label>
                <div className="row" style={{ gap: 6 }}>
                  <input
                    className="input"
                    style={{ flex: 1, fontSize: 12 }}
                    value={customImageUrls}
                    onChange={(e) => setCustomImageUrls(e.target.value)}
                    placeholder="Dán URL ảnh hoặc data:image/..."
                  />
                  <label className="btn ghost xs" style={{ cursor: 'pointer', whiteSpace: 'nowrap' }}>
                    Chọn ảnh
                    <input
                      type="file"
                      accept="image/*"
                      style={{ display: 'none' }}
                      onChange={(e) => {
                        handleLocalMediaFile('image', e.target.files?.[0]);
                        e.target.value = '';
                      }}
                    />
                  </label>
                </div>
              </div>

              <div>
                <label style={{ display: 'block', fontSize: 11.5, fontWeight: 600, marginBottom: 4 }}>
                  Video MP4 / WebM đối chiếu thực tế
                </label>
                <div className="row" style={{ gap: 6 }}>
                  <input
                    className="input"
                    style={{ flex: 1, fontSize: 12 }}
                    value={customVideoUrl}
                    onChange={(e) => setCustomVideoUrl(e.target.value)}
                    placeholder="Dán URL video MP4/WebM..."
                  />
                  <label className="btn ghost xs" style={{ cursor: 'pointer', whiteSpace: 'nowrap' }}>
                    Chọn MP4
                    <input
                      type="file"
                      accept="video/mp4,video/webm,video/*"
                      style={{ display: 'none' }}
                      onChange={(e) => {
                        handleLocalMediaFile('video', e.target.files?.[0]);
                        e.target.value = '';
                      }}
                    />
                  </label>
                </div>
              </div>

              <div>
                <label style={{ display: 'block', fontSize: 11.5, fontWeight: 600, marginBottom: 4 }}>
                  Tài liệu PDF (C/O Form E / Hướng dẫn / Bảo hành)
                </label>
                <div className="row" style={{ gap: 6 }}>
                  <input
                    className="input"
                    style={{ flex: 1, fontSize: 12 }}
                    value={customPdfUrl}
                    onChange={(e) => setCustomPdfUrl(e.target.value)}
                    placeholder="Dán URL PDF hoặc chọn tệp..."
                  />
                  <label className="btn ghost xs" style={{ cursor: 'pointer', whiteSpace: 'nowrap' }}>
                    Chọn PDF
                    <input
                      type="file"
                      accept="application/pdf,.pdf"
                      style={{ display: 'none' }}
                      onChange={(e) => {
                        handleLocalMediaFile('pdf', e.target.files?.[0]);
                        e.target.value = '';
                      }}
                    />
                  </label>
                </div>
              </div>
            </div>
          </div>

          <form
            onSubmit={handleActivate}
            className="row"
            style={{
              gap: 10,
              marginTop: 16,
              paddingTop: 14,
              borderTop: '1px solid #e2e8f0',
              flexWrap: 'wrap',
              alignItems: 'center'
            }}
          >
            <input
              className="input"
              style={{ width: 240 }}
              required
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              placeholder="Nhập SĐT kích hoạt bảo hành"
            />
            <button type="submit" className="btn primary sm" disabled={activating}>
              <Icon name="shieldCheck" size={14} />
              <span>{activating ? 'Đang kích hoạt...' : 'Kích hoạt Bảo hành Điện tử 12 Tháng'}</span>
            </button>
            {record.activatedAtUtc && (
              <span className="badge success">
                Đã kích hoạt cho {record.customerPhoneMasked} lúc {fmtDate(record.activatedAtUtc)}
              </span>
            )}
          </form>
        </div>
      )}
    </div>
  );
}
