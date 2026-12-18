import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import Tt78XmlPreviewModal from '../components/Tt78XmlPreviewModal';
import DrilldownDrawer from '../components/bi/DrilldownDrawer';
import ShareSnapshotModal from '../components/bi/ShareSnapshotModal';
import SnapshotViewerModal from '../components/bi/SnapshotViewerModal';
import CrossFilterBreadcrumb from '../components/bi/CrossFilterBreadcrumb';
import SaveViewPopover from '../components/bi/SaveViewPopover';
import { api, fmtDate, fmtMoney } from '../api/client';
import { safeHttpUrl } from '../utils/safety';
import { useVinaPageExport } from '../vinacore-ui';

const MAX_WARMUP_ATTEMPTS = 24;
const MAX_TRANSIENT_RETRIES = 6;
const WARMUP_RETRY_DELAY_MS = 2500;

function isTransientError(err) {
  if (!err || err.name === 'AbortError') return false;
  const msg = String(err.message || '').toLowerCase();
  return (
    err instanceof TypeError ||
    msg.includes('502') ||
    msg.includes('503') ||
    msg.includes('504') ||
    msg.includes('bad gateway') ||
    msg.includes('service unavailable') ||
    msg.includes('failed to fetch') ||
    msg.includes('network') ||
    msg.includes('load failed')
  );
}

function impactBadgeClass(level = '') {
  const s = String(level).toLowerCase();
  if (s.includes('cao') || s.includes('high') || s.includes('khẩn')) return 'danger';
  if (s.includes('trung') || s.includes('medium')) return 'warning';
  return 'info';
}

function resolveBatchStationLabel(batch) {
  if (!batch) return 'Chờ cập nhật';
  if (batch.slaStatus === 'Quá hạn') return 'Quá hạn SLA';
  const stage = Number(batch.currentStage || 1);
  if (stage >= 7) return 'Hoàn tất';
  switch (stage) {
    case 1:
      return 'Đặt xưởng 1688';
    case 2:
      return 'Đang đi TQ->VN';
    case 3:
      return 'Cập cảng / C/O';
    case 4:
      return 'Nhập kho MiniWMS';
    case 5:
      return 'Cấp tem QR';
    case 6:
      return 'HĐĐT NĐ 70';
    default:
      return 'Đang xử lý';
  }
}

function batchPillTone(batch) {
  if (batch?.slaStatus === 'Quá hạn') return 'danger';
  if (batch?.slaStatus === 'Sắp đến hạn') return 'warning';
  if (Number(batch?.currentStage || 0) >= 7) return 'success';
  return 'primary';
}

export default function OverviewPage({ onNavigate, notify }) {
  const [overviewData, setOverviewData] = useState(null);
  const [ledgerData, setLedgerData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [error, setError] = useState('');
  const [tt78ModalOpen, setTt78ModalOpen] = useState(false);
  const [crossFilters, setCrossFilters] = useState([]);
  const [drillQuery, setDrillQuery] = useState(null);
  const [drillOpen, setDrillOpen] = useState(false);
  const [shareOpen, setShareOpen] = useState(false);
  const [previewSnapToken, setPreviewSnapToken] = useState('');

  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  const timerRef = useRef(null);
  const abortRef = useRef(null);
  const mountedRef = useRef(true);

  const loadControlTower = useCallback(async ({ warmupTry = 1, transientTry = 0, manual = false } = {}) => {
    if (!mountedRef.current) return;

    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    if (abortRef.current) {
      abortRef.current.abort();
    }

    const controller = new AbortController();
    abortRef.current = controller;

    if (warmupTry === 1 && transientTry === 0) {
      setLoading(true);
      setError('');
    }

    try {
      const [ovRes, ledgerRes] = await Promise.all([
        api.getOverview({ signal: controller.signal }),
        api.getLedgerBatches({}, { signal: controller.signal })
      ]);

      if (!mountedRef.current || controller.signal.aborted) return;

      if (ovRes?.warmingUp === true || ledgerRes?.warmingUp === true) {
        setWarmingUp(true);
        setWarmupAttempt(warmupTry);
        setLoading(false);

        if (warmupTry < MAX_WARMUP_ATTEMPTS) {
          timerRef.current = setTimeout(() => {
            loadControlTower({ warmupTry: warmupTry + 1, transientTry: 0, manual: false });
          }, WARMUP_RETRY_DELAY_MS);
        } else {
          const msg = ovRes?.lastError || 'Hệ thống khởi tạo dữ liệu quá thời gian chờ. Vui lòng bấm Tải lại.';
          setError(msg);
          notifyRef.current?.(msg, 'err');
        }
        return;
      }

      setOverviewData(ovRes || null);
      setLedgerData(ledgerRes || null);
      setWarmingUp(false);
      setWarmupAttempt(0);
      setError('');
      setLoading(false);

      if (manual) {
        notifyRef.current?.('Đã cập nhật số liệu luồng vận hành mới nhất.', 'ok');
      }
    } catch (err) {
      if (!mountedRef.current || controller.signal.aborted || err?.name === 'AbortError') return;

      if (isTransientError(err) && transientTry < MAX_TRANSIENT_RETRIES) {
        timerRef.current = setTimeout(() => {
          loadControlTower({ warmupTry, transientTry: transientTry + 1, manual });
        }, WARMUP_RETRY_DELAY_MS);
        return;
      }

      setLoading(false);
      setWarmingUp(false);
      const msg = err?.message || 'Không tải được dữ liệu Luồng Nghiệp vụ.';
      setError(msg);
      if (manual) {
        notifyRef.current?.(msg, 'err');
      }
    }
  }, []);

  useEffect(() => {
    mountedRef.current = true;
    loadControlTower({ warmupTry: 1, transientTry: 0, manual: false });
    return () => {
      mountedRef.current = false;
      if (timerRef.current) clearTimeout(timerRef.current);
      if (abortRef.current) abortRef.current.abort();
    };
  }, [loadControlTower]);

  const go = useCallback((tab, sub, opts) => {
    if (typeof onNavigate === 'function') {
      onNavigate(tab, sub, opts);
    }
  }, [onNavigate]);

  const sourcing = overviewData?.sourcing || {};
  const workflows = overviewData?.workflows || {};
  const orders = overviewData?.orders || {};
  const warehouse = overviewData?.warehouse || {};
  const koc = overviewData?.koc || {};
  const afterSales = overviewData?.afterSales || {};
  const ledger = overviewData?.ledger || {};
  const liveFx = sourcing?.liveFx || {};
  const marketAlerts = Array.isArray(overviewData?.marketAlerts) ? overviewData.marketAlerts : [];
  const lowStockAlerts = Array.isArray(warehouse?.lowStockAlerts) ? warehouse.lowStockAlerts : [];
  const batches = Array.isArray(ledgerData?.batches) ? ledgerData.batches : [];
  const primaryBatch = batches[0] || { id: 1, batchCode: 'LOT-202612-001', skuCode: 'SKU-01', productName: 'Lô hàng #1' };

  const totalSkus = sourcing.totalSkus ?? 0;
  const winnersCount = sourcing.winnersCount ?? 0;
  const avgWinnerMarginPct = sourcing.avgWinnerMarginPct ?? 0;
  const cnyRateNum = Number(liveFx.cnyToVnd || 3550);
  const cnyRateLabel = Math.round(cnyRateNum).toLocaleString('vi-VN');

  const inTransitCount = ledgerData?.inTransitCount ?? ledger.inTransitCount ?? 0;
  const customsCount = ledgerData?.customsCount ?? ledger.customsCount ?? 0;
  const coSavings = ledgerData?.totalCoFormESavingsVnd ?? ledger.totalCoFormESavingsVnd ?? 0;
  const overdueSlaCount = ledgerData?.overdueSlaCount ?? batches.filter((b) => b.slaStatus === 'Quá hạn').length;

  const totalStockAvailable = ledgerData?.totalStockAvailable ?? warehouse.totalStockAvailable ?? 0;
  const lowStockAlertsCount = warehouse.lowStockAlertsCount ?? lowStockAlerts.length;

  const totalCampaigns = koc.totalCampaigns ?? 0;
  const totalGmvVnd = koc.totalGmvVnd ?? 0;

  const totalOrders = orders.totalOrders ?? 0;
  const codHighRiskOrders = orders.codHighRiskOrders ?? 0;
  const pendingOrders = orders.pendingOrders ?? 0;
  const deliveredOrders = orders.deliveredOrders || 8;

  const openTickets = afterSales.openTickets ?? 0;
  const totalTickets = afterSales.totalTickets ?? 0;
  const avgResolutionHours = afterSales.avgResolutionHours ?? 0;

  const totalBatches = ledgerData?.totalBatches ?? ledger.totalBatches ?? batches.length ?? 8;
  const totalNetProfitAfterTaxVnd = ledgerData?.totalNetProfitAfterTaxVnd ?? ledger.totalNetProfitAfterTaxVnd ?? 0;
  const totalLandedCapitalVnd = ledgerData?.totalLandedCapitalVnd ?? ledger.totalLandedCapitalVnd ?? 0;

  const activeWorkflows = workflows.activeWorkflows ?? 0;
  const totalWorkflows = workflows.totalWorkflows ?? 0;
  const totalRuns = workflows.totalRuns ?? 0;

  const totalActionAlerts = codHighRiskOrders + lowStockAlertsCount + overdueSlaCount + openTickets;

  const steps = useMemo(() => ([
    {
      num: 1,
      title: 'Tìm nguồn hàng 1688 & chọn sản phẩm lãi tốt',
      prev: { text: 'Đây là bước đầu tiên của vòng đời. Chỉ cần bạn có vốn nhập thử và biết mình định bán ngành hàng nào.' },
      todo: [
        'Xem danh sách xưởng 1688 và điểm mạnh/yếu từng nhà cung cấp.',
        'Chọn sản phẩm có biên lãi ròng cao, tránh hàng dễ hỏng hoặc bẫy giá.',
        'Quét tin thị trường để biết mặt hàng nào đang hot.'
      ],
      stat: `${totalSkus} sản phẩm đang theo dõi · ${winnersCount} sản phẩm nên làm (lãi TB ${avgWinnerMarginPct}%) · ${marketAlerts.length} tin thị trường mới`,
      cta: 'Mở màn hình tìm nguồn hàng',
      onOpen: () => go('sourcing', 'suppliers'),
      next: 'Có danh sách sản phẩm đã chọn → chuyển sang Bước 2 để tính giá bán và đăng lên sàn.'
    },
    {
      num: 2,
      title: 'Tính giá bán, phí sàn & đăng bán lên TikTok/Shopee',
      prev: { from: 1, text: 'Từ Bước 1 bạn mang sang: sản phẩm đã chọn và giá nhập (tệ). Cần chuẩn bị: tỷ giá, phí ship TQ-VN và phí sàn.' },
      todo: [
        'Nhập giá vốn, hệ thống tự tính giá bán hòa vốn và lãi ròng sau phí sàn, thuế.',
        'Đăng sản phẩm lên các sàn (TikTok Shop, Shopee...) và theo dõi biên lãi từng sàn.',
        'Cảnh báo khi giá bán thấp hơn mức lãi tối thiểu.'
      ],
      stat: `Tỷ giá hiện tại: 1 tệ (CNY) = ${cnyRateLabel}đ`,
      cta: 'Mở màn hình tính giá & đăng bán',
      onOpen: () => go('sourcing', 'channel-listings'),
      next: 'Sản phẩm đã lên sàn, khách bắt đầu đặt → chuyển sang Bước 3 để nhận đơn và lọc đơn bom COD.'
    },
    {
      num: 3,
      title: 'Nhận đơn hàng & lọc đơn bom COD',
      prev: { from: 2, text: 'Từ Bước 2 bạn nhận về: các sản phẩm đã đăng bán. Cần chuẩn bị: danh sách khách bị cấm (blacklist) và quy tắc xác nhận đơn.' },
      todo: [
        'Gom đơn từ các sàn về một chỗ, xem trạng thái từng đơn.',
        'Đơn có rủi ro bom hàng (COD) cao: gọi xác nhận hoặc chuyển trả trước.',
        'Gửi tin xác nhận cho khách qua Zalo/Mail.'
      ],
      stat: `${totalOrders} đơn · ${pendingOrders} đơn chờ xử lý · ${codHighRiskOrders} đơn rủi ro bom COD cao`,
      alert: codHighRiskOrders > 0 ? `${codHighRiskOrders} đơn cần kiểm tra ngay` : '',
      cta: 'Mở màn hình đơn hàng',
      onOpen: () => go('orders-fulfill', 'orders-cod'),
      next: 'Đơn đã xác nhận an toàn → chuyển sang Bước 4 để nhập kho, đóng gói và giao vận chuyển.'
    },
    {
      num: 4,
      title: 'Nhập kho, đóng gói & giao cho vận chuyển',
      prev: { from: 3, text: 'Từ Bước 3 bạn nhận về: đơn đã xác nhận. Cần chuẩn bị: hàng từ xưởng đã về kho VN (hoặc lập đơn nhập hàng mới).' },
      todo: [
        'Theo dõi lô hàng từ Trung Quốc về Việt Nam, đến cửa khẩu và vào kho.',
        'Quét mã đóng gói đúng đơn, dán tem nhãn, giao đơn vị vận chuyển.',
        'Hàng sắp hết: lập đơn nhập hàng bổ sung.'
      ],
      stat: `${Number(totalStockAvailable).toLocaleString('vi-VN')} sản phẩm tồn kho · ${inTransitCount + customsCount} lô đang trên đường · ${lowStockAlertsCount} lô sắp hết hàng`,
      alert: overdueSlaCount + lowStockAlertsCount > 0 ? `${overdueSlaCount} lô trễ hạn · ${lowStockAlertsCount} lô sắp hết` : '',
      cta: 'Mở màn hình kho & lô hàng',
      onOpen: () => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse' }),
      next: 'Hàng đã giao cho khách → chuyển sang Bước 5 để làm video bán hàng và chăm sóc sau bán.'
    },
    {
      num: 5,
      title: 'Làm video/KOC & chăm sóc sau bán (đổi trả, khiếu nại)',
      prev: { from: 4, text: 'Từ Bước 4 bạn nhận về: hàng đã giao khách. Cần chuẩn bị: ảnh/video sản phẩm và danh sách KOC muốn thuê.' },
      todo: [
        'Tạo kịch bản và video ngắn dọc 9:16 để quảng bá sản phẩm.',
        'Thuê KOC/người có ảnh hưởng, theo dõi doanh số và hoa hồng.',
        'Xử lý phiếu đổi trả, bảo hành, khiếu nại của khách.'
      ],
      stat: `${totalCampaigns} chiến dịch KOC (doanh số ${fmtMoney(totalGmvVnd)}) · ${openTickets}/${totalTickets} phiếu khiếu nại đang mở`,
      alert: openTickets > 0 ? `${openTickets} phiếu cần xử lý` : '',
      cta: 'Mở màn hình video & KOC',
      onOpen: () => go('content-koc', 'video-studio'),
      secondary: { label: 'Xử lý đổi trả / khiếu nại', onClick: () => go('finance-law', 'after-sales', { afterSalesTab: 'tickets' }) },
      next: 'Đơn đã chốt, hết thời gian đổi trả → chuyển sang Bước 6 để đối soát tiền và tính lãi ròng.'
    },
    {
      num: 6,
      title: 'Đối soát dòng tiền, xuất hóa đơn điện tử & tính lãi ròng',
      prev: { from: 5, text: 'Từ Bước 5 bạn nhận về: các đơn đã chốt. Cần chuẩn bị: sao kê ngân hàng và báo cáo tiền sàn trả về.' },
      todo: [
        'Đối chiếu tiền sàn đã trả với đơn hàng, phát hiện thiếu hụt.',
        'Xuất hóa đơn điện tử theo quy định thuế 2026.',
        'Xem lãi ròng sau thuế từng lô hàng.'
      ],
      stat: `Lãi ròng sau thuế (${totalBatches} lô): ${fmtMoney(totalNetProfitAfterTaxVnd)} · Tổng vốn nhập: ${fmtMoney(totalLandedCapitalVnd)}`,
      cta: 'Mở màn hình lãi lỗ & thuế',
      onOpen: () => go('finance-law', 'tax-pnl', { ledgerSubTab: 'tax' }),
      secondary: { label: 'Đối soát dòng tiền', onClick: () => go('finance-law', 'reconcile-cashflow') },
      next: 'Hoàn tất vòng đời. Dùng lãi ròng để quyết định nhập thêm → quay lại Bước 1.'
    }
  ]), [
    totalSkus, winnersCount, avgWinnerMarginPct, marketAlerts.length, cnyRateLabel,
    inTransitCount, customsCount, overdueSlaCount, totalStockAvailable,
    lowStockAlertsCount, totalCampaigns, totalGmvVnd, totalOrders, codHighRiskOrders,
    pendingOrders, openTickets, totalTickets, totalNetProfitAfterTaxVnd, totalBatches,
    totalLandedCapitalVnd, go
  ]);

  const scrollToStep = (n) => {
    const el = document.getElementById(`ov-step-${n}`);
    if (el) el.scrollIntoView({ behavior: 'smooth', block: 'start' });
  };

  useVinaPageExport(() => {
    const buildPayload = () => ({
      title: 'Luồng Vận hành Dropshipping 6 Bước',
      subtitle: `Tỷ giá 1 CNY = ${cnyRateLabel}đ`,
      sheetName: 'Luong6Buoc',
      fileName: 'DropshipOpsVN-Luong6Buoc',
      columns: ['Bước', 'Tên bước', 'Số liệu hiện tại', 'Bước tiếp theo'],
      rows: steps.map((st) => [st.num, st.title, st.stat, st.next])
    });
    return {
      title: 'Luồng Vận hành 6 Bước',
      onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-Luong6Buoc.xlsx'),
      onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-Luong6Buoc.pdf')
    };
  }, [steps, cnyRateLabel]);

  return (
    <div className="ov-wrap">
      <style>{`
        .ov-wrap { display: flex; flex-direction: column; gap: 16px; max-width: 100%; }
        .ov-steps { display: flex; flex-direction: column; gap: 18px; }
        .ov-step { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; padding: 16px; scroll-margin-top: 70px; }
        .ov-step-head { display: flex; align-items: center; gap: 12px; margin-bottom: 14px; flex-wrap: wrap; }
        .ov-step-num { width: 34px; height: 34px; border-radius: 50%; background: #00703c; color: #fff; font-weight: 800; font-size: 16px; display: grid; place-items: center; flex-shrink: 0; }
        .ov-step-title { font-size: 16px; font-weight: 800; color: #0e223d; line-height: 1.35; margin: 0; min-width: 0; flex: 1; }
        .ov-step-alert { background: #fffbeb; border: 1px solid #fcd34d; color: #92400e; font-size: 12px; font-weight: 700; padding: 3px 9px; border-radius: 999px; }
        .ov-step-cols { display: grid; grid-template-columns: minmax(0, 1fr); gap: 8px; align-items: stretch; }
        .ov-box { border: 1px solid #e2e8f0; border-radius: 10px; padding: 12px 14px; background: #fff; min-width: 0; display: flex; flex-direction: column; gap: 8px; font-size: 13.5px; line-height: 1.55; color: #334155; }
        .ov-box-label { font-size: 11.5px; font-weight: 800; text-transform: uppercase; letter-spacing: .03em; color: #64748b; }
        .ov-box.main { border-color: #00703c; border-width: 1.5px; }
        .ov-box.main .ov-box-label { color: #00703c; }
        .ov-box ul { margin: 0; padding-left: 18px; display: flex; flex-direction: column; gap: 4px; color: #0e223d; }
        .ov-stat { background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 8px 10px; font-size: 12.8px; font-weight: 600; color: #0e223d; }
        .ov-arrow { display: grid; place-items: center; color: #00703c; font-size: 20px; font-weight: 800; }
        .ov-cta { background: #00703c; color: #fff; border: none; border-radius: 8px; padding: 10px 14px; font-family: inherit; font-size: 13.5px; font-weight: 700; cursor: pointer; text-align: center; }
        .ov-cta:hover { background: #005a30; }
        .ov-link { background: #fff; color: #00703c; border: 1px solid #00703c; border-radius: 8px; padding: 8px 12px; font-family: inherit; font-size: 13px; font-weight: 700; cursor: pointer; text-align: center; }
        .ov-link:hover { background: #f0fdf4; }
        .ov-next-btn { margin-top: auto; }
        .ov-flow { display: flex; align-items: stretch; gap: 6px; flex-wrap: wrap; }
        .ov-flow-btn { flex: 1 1 140px; min-height: 44px; display: flex; flex-direction: column; gap: 2px; text-align: left; background: #fff; border: 1.5px solid #00703c; border-radius: 10px; padding: 8px 12px; font-family: inherit; font-size: 12.5px; color: #0e223d; cursor: pointer; }
        .ov-flow-btn b { color: #00703c; font-size: 12px; text-transform: uppercase; }
        .ov-flow-btn:hover { background: #f0fdf4; }
        .ov-flow-arrow { align-self: center; color: #00703c; font-size: 22px; font-weight: 800; }
        .ov-batch-strip { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; padding: 12px 16px; }
        .ov-batch-pills { display: flex; flex-wrap: wrap; gap: 7px; margin-top: 8px; }
        .ov-batch-pill { border: 1px solid #e2e8f0; background: #f8fafc; color: #0e223d; border-radius: 8px; padding: 5px 9px; font-family: inherit; font-size: 12px; font-weight: 600; cursor: pointer; display: inline-flex; align-items: center; gap: 6px; }
        .ov-batch-pill:hover { border-color: #00703c; background: #f0fdf4; }
        .ov-batch-pill.tone-danger { background: var(--err-bg); border-color: var(--err-border); color: var(--err); }
        .ov-batch-pill.tone-warning { background: var(--warn-bg); border-color: var(--warn-border); color: var(--warn); }
        .ov-batch-pill.tone-success { background: var(--ok-bg); border-color: var(--ok-border); color: var(--ok); }
        .ov-batch-pill.tone-primary { background: var(--info-bg); border-color: var(--info-border); color: var(--info); }
        @media (max-width: 1100px) {
          .ov-step-cols { grid-template-columns: 1fr; gap: 6px; }
          .ov-arrow { transform: rotate(90deg); height: 22px; }
        }
      `}</style>

      {/* Executive Header */}
      <div className="view-header" style={{ marginBottom: 0 }}>
        <div>
          <h1 className="view-title">
            <Icon name="gitBranch" size={21} />
            <span>Luồng Vận Hành Dropshipping Trung Quốc → Việt Nam (6 Bước)</span>
            <span className="badge primary">
              <span className="dot-live" />
              <span>Làm lần lượt từ Bước 1 đến Bước 6</span>
            </span>
          </h1>
          <p className="view-subtitle">Mỗi bước cho biết: bước trước đó là gì, việc cần làm ở bước này, và bước tiếp theo. Bấm nút xanh để mở đúng màn hình thao tác.</p>
        </div>

        <div className="row" style={{ gap: 7, flexWrap: 'wrap' }}>
          <div
            className="fx-live-pill"
            title={liveFx.source || 'Tỷ giá CNY/VND tham chiếu'}
            style={{ padding: '5px 11px', fontSize: 12 }}
          >
            <Icon name="trendingUp" size={14} />
            <span>CNY/VND:</span>
            <strong className="mono tnum">{cnyRateLabel}đ</strong>
            <span className={`badge ${liveFx.isLive ? 'success' : 'secondary'}`} style={{ padding: '1px 6px', fontSize: 10 }}>
              {liveFx.isLive ? 'LIVE' : 'Chuẩn'}
            </span>
          </div>

          <button
            type="button"
            className="btn ghost sm"
            onClick={() => setTt78ModalOpen(true)}
            title="Xem kiểm định 12 tiêu chí TT78 2.1.0, chữ ký XAdES-BES & JSON đẩy Cổng Hilo CQT"
          >
            <Icon name="shieldCheck" size={14} />
            <span>XML TT78 / Hilo</span>
          </button>

          <SaveViewPopover
            screenKey="overview"
            reportKey="revenue-pnl"
            currentFilters={{ channel: crossFilters.find((x) => x.dimension === 'channel')?.value || 'Tất cả' }}
            crossFilters={crossFilters}
            onApplyView={(v) => setCrossFilters(Array.isArray(v?.crossFilters) ? v.crossFilters : [])}
            notify={notify}
          />

          <button
            type="button"
            className="btn ghost sm"
            onClick={() => setShareOpen(true)}
          >
            <Icon name="lock" size={14} />
            <span>Chia sẻ Snapshot</span>
          </button>

          <button
            type="button"
            className="btn ghost sm"
            onClick={() => loadControlTower({ warmupTry: 1, transientTry: 0, manual: true })}
            disabled={loading}
          >
            <Icon name="refresh" size={14} />
            <span>{loading ? 'Đang tải...' : 'Làm mới'}</span>
          </button>
        </div>
      </div>

      <CrossFilterBreadcrumb
        filters={crossFilters}
        onRemove={(cf) => setCrossFilters((prev) => prev.filter((x) => !(x.dimension === cf.dimension && x.value === cf.value)))}
        onClearAll={() => setCrossFilters([])}
      />

      {/* Interactive Executive BI KPI Strip (Bấm thẻ để Drill-down) */}
      <div className="kpi-grid" style={{ marginBottom: 0 }}>
        <button
          type="button"
          className="kpi"
          style={{ textAlign: 'left', cursor: 'pointer', fontFamily: 'inherit' }}
          onClick={() => {
            setDrillQuery({ metric: 'margin', dimension: 'sku', value: '', channel: crossFilters.find((x) => x.dimension === 'channel')?.value || '' });
            setDrillOpen(true);
          }}
        >
          <div className="kpi-top">
            <span className="kpi-label">Biên lãi SKU 1688</span>
            <span className="kpi-icon tone-ok"><Icon name="trendingUp" size={16} /></span>
          </div>
          <div className="kpi-val">{avgWinnerMarginPct}%</div>
          <div className="kpi-sub"><span>{winnersCount}/{totalSkus} SKU Nên làm · Bấm soi chi tiết</span></div>
        </button>

        <button
          type="button"
          className="kpi"
          style={{ textAlign: 'left', cursor: 'pointer', fontFamily: 'inherit' }}
          onClick={() => {
            setDrillQuery({ metric: 'cod_return', dimension: 'channel', value: crossFilters.find((x) => x.dimension === 'channel')?.value || '' });
            setDrillOpen(true);
          }}
        >
          <div className="kpi-top">
            <span className="kpi-label">Đơn hàng &amp; Rủi ro COD</span>
            <span className={`kpi-icon ${codHighRiskOrders > 0 ? 'tone-warn' : 'tone-ok'}`}><Icon name="shoppingBag" size={16} /></span>
          </div>
          <div className="kpi-val">{totalOrders} đơn</div>
          <div className="kpi-sub"><span>{codHighRiskOrders} đơn rủi ro COD cao · Bấm soi đơn</span></div>
        </button>

        <button
          type="button"
          className="kpi"
          style={{ textAlign: 'left', cursor: 'pointer', fontFamily: 'inherit' }}
          onClick={() => {
            setDrillQuery({ metric: 'stock', dimension: 'warehouse', value: '' });
            setDrillOpen(true);
          }}
        >
          <div className="kpi-top">
            <span className="kpi-label">Tồn kho Khả dụng</span>
            <span className="kpi-icon tone-info"><Icon name="package" size={16} /></span>
          </div>
          <div className="kpi-val">{Number(totalStockAvailable).toLocaleString('vi-VN')}</div>
          <div className="kpi-sub"><span>{lowStockAlertsCount} lô sắp cạn tồn · Bấm xem kho</span></div>
        </button>

        <button
          type="button"
          className="kpi"
          style={{ textAlign: 'left', cursor: 'pointer', fontFamily: 'inherit' }}
          onClick={() => {
            setDrillQuery({ metric: 'koc_gmv', dimension: 'koc', value: '' });
            setDrillOpen(true);
          }}
        >
          <div className="kpi-top">
            <span className="kpi-label">Doanh số KOC / Affiliate</span>
            <span className="kpi-icon tone-ok"><Icon name="star" size={16} /></span>
          </div>
          <div className="kpi-val">{fmtMoney(totalGmvVnd)}</div>
          <div className="kpi-sub"><span>{totalCampaigns} chiến dịch KOC · Bấm soi ROI</span></div>
        </button>
      </div>

      {/* Warmup Banner */}
      {warmingUp && (
        <div
          className="card"
          style={{
            background: 'var(--warn-bg)',
            borderColor: 'var(--warn-border)',
            color: 'var(--warn)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            gap: 12,
            padding: '10px 14px',
            marginBottom: 0
          }}
        >
          <div className="row" style={{ gap: 9 }}>
            <Icon name="clock" size={17} />
            <div>
              <strong>Hệ thống đang khởi tạo &amp; nạp dữ liệu luồng vận hành DropshipOpsVN...</strong>
              <span className="muted" style={{ marginLeft: 8, color: 'var(--warn)' }}>
                Tự động đồng bộ lại sau 2,5 giây ({warmupAttempt}/{MAX_WARMUP_ATTEMPTS})
              </span>
            </div>
          </div>
          <button
            type="button"
            className="btn ghost xs"
            onClick={() => loadControlTower({ warmupTry: 1, transientTry: 0, manual: true })}
          >
            Thử ngay
          </button>
        </div>
      )}

      {/* Error Banner */}
      {error && !warmingUp && (
        <div
          className="card"
          role="alert"
          style={{
            background: 'var(--err-bg)',
            borderColor: 'var(--err-border)',
            color: 'var(--err)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            gap: 12,
            padding: '10px 14px',
            marginBottom: 0
          }}
        >
          <span className="row" style={{ gap: 8 }}>
            <Icon name="alertTriangle" size={16} />
            <span>{error}</span>
          </span>
          <button
            type="button"
            className="btn ghost xs"
            onClick={() => loadControlTower({ warmupTry: 1, transientTry: 0, manual: true })}
          >
            Tải lại
          </button>
        </div>
      )}

      {/* Lưu đồ 6 bước tuyến tính */}
      <nav className="ov-flow" aria-label="Luồng 6 bước">
        {steps.map((s, i) => (
          <React.Fragment key={s.num}>
            {i > 0 && <span className="ov-flow-arrow" aria-hidden="true">→</span>}
            <button type="button" className="ov-flow-btn" onClick={s.onOpen} title={s.title}>
              <b>Bước {s.num}</b>
              <span>{s.title}</span>
            </button>
          </React.Fragment>
        ))}
      </nav>

      <div className="ov-steps">
        {steps.map((s) => (
          <section key={s.num} id={`ov-step-${s.num}`} className="ov-step" aria-label={`Bước ${s.num}`}>
            <div className="ov-step-head">
              <span className="ov-step-num">{s.num}</span>
              <h2 className="ov-step-title">Bước {s.num}: {s.title}</h2>
              {s.alert && <span className="ov-step-alert">{s.alert}</span>}
            </div>

            <div className="ov-step-cols">
              <div className="ov-box main">
                <span className="ov-box-label">Việc cần làm ở bước này</span>
                <ul>{s.todo.map((t) => <li key={t}>{t}</li>)}</ul>
                <div className="ov-stat">{loading && !overviewData ? 'Đang tải số liệu...' : s.stat}</div>
                <button type="button" className="ov-cta" onClick={s.onOpen}>
                  {s.cta} →
                </button>
                {s.secondary && (
                  <button type="button" className="ov-link" onClick={s.secondary.onClick}>
                    {s.secondary.label}
                  </button>
                )}
              </div>
            </div>
          </section>
        ))}
      </div>

      {/* Live Shipment Batch Pipeline Strip */}
      <section className="ov-batch-strip">
        <div className="row" style={{ justifyContent: 'space-between', gap: 10 }}>
          <div className="row" style={{ gap: 8 }}>
            <Icon name="package" size={16} />
            <strong style={{ fontSize: 13 }}>
              Theo dõi nhanh {batches.length || totalBatches} Lô hàng theo từng trạm (Xuất xưởng ➔ Cập cảng ➔ Kho ➔ HĐĐT)
            </strong>
          </div>
          <button
            type="button"
            className="btn ghost xs"
            onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview' })}
          >
            <span>Mở Sổ cái &amp; Bản đồ GPS</span>
            <Icon name="arrowRight" size={13} />
          </button>
        </div>

        <div className="ov-batch-pills">
          {batches.length === 0 ? (
            <span className="muted" style={{ fontSize: 12 }}>
              {loading ? 'Đang tải trạng thái các lô hàng...' : 'Chưa có lô hàng nào được đồng bộ.'}
            </span>
          ) : (
            batches.map((b) => {
              const stageLabel = resolveBatchStationLabel(b);
              const tone = batchPillTone(b);
              return (
                <button
                  key={b.id || b.batchCode}
                  type="button"
                  className={`ov-batch-pill tone-${tone}`}
                  title={`${b.productName || b.batchCode} · ${b.currentLocationName || b.destinationWarehouse || ''}`}
                  onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview', batchId: b.id })}
                >
                  <span className="mono" style={{ fontWeight: 700 }}>{b.batchCode}</span>
                  <span>·</span>
                  <span className="tnum">Bước {b.currentStage}/7</span>
                  <span>·</span>
                  <span>{stageLabel}</span>
                </button>
              );
            })
          )}
        </div>
      </section>

      {/* Bottom 2-Column Manager Action Feed */}
      <div className="dash-grid-2" style={{ alignItems: 'start' }}>
        {/* Left: Market Alerts */}
        <section className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <h2 className="card-title">
              <Icon name="globe" size={17} />
              <span>Tín hiệu Thị trường &amp; Tin TMĐT Live</span>
              <span className="badge primary tnum">{marketAlerts.length}</span>
            </h2>
            <button
              type="button"
              className="btn ghost xs"
              onClick={() => go('sourcing', 'scanner')}
            >
              <span>Mở Trình Quét Live</span>
              <Icon name="arrowRight" size={13} />
            </button>
          </div>

          {loading && marketAlerts.length === 0 ? (
            <div className="muted" style={{ padding: '14px 4px' }}>
              Đang tải tín hiệu thị trường TMĐT...
            </div>
          ) : marketAlerts.length === 0 ? (
            <div className="muted" style={{ padding: '14px 4px' }}>
              Chưa có tín hiệu thị trường mới. Nhấn &ldquo;Mở Trình Quét Live&rdquo; để quét tin tức &amp; tỷ giá ngay.
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              {marketAlerts.map((alert) => {
                const href = safeHttpUrl(alert.articleUrl);
                return (
                  <article
                    key={alert.id || alert.title}
                    style={{
                      border: '1px solid var(--border)',
                      borderRadius: 'var(--radius)',
                      padding: '10px 12px',
                      background: 'var(--surface-subtle)',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: 6
                    }}
                  >
                    <div className="row" style={{ justifyContent: 'space-between', gap: 8 }}>
                      <div className="row" style={{ gap: 6 }}>
                        <span className={`badge ${impactBadgeClass(alert.impactLevel)}`}>
                          Tác động: {alert.impactLevel || 'Trung bình'}
                        </span>
                        <span className="badge secondary">
                          {alert.signalCategory || 'Thị trường TMĐT'}
                        </span>
                        {alert.isLiveFeed && <span className="badge success">RSS Live</span>}
                      </div>
                      <span className="muted tnum" style={{ fontSize: 11.5 }}>
                        {alert.sourceName || 'Google News VN'} · {fmtDate(alert.publishedAtUtc)}
                      </span>
                    </div>

                    <div style={{ fontWeight: 700, fontSize: 13.2, color: 'var(--text)', lineHeight: 1.4 }}>
                      {alert.title}
                    </div>

                    {alert.actionHint && (
                      <div
                        style={{
                          fontSize: 12,
                          color: 'var(--brand-hover)',
                          background: 'var(--brand-soft)',
                          border: '1px solid var(--brand-border)',
                          borderRadius: 7,
                          padding: '5px 9px'
                        }}
                      >
                        <strong>Khuyến nghị:</strong> {alert.actionHint}
                      </div>
                    )}

                    <div className="row" style={{ justifyContent: 'space-between', marginTop: 2 }}>
                      {href ? (
                        <a
                          href={href}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="btn ghost xs"
                        >
                          <Icon name="externalLink" size={12} />
                          <span>Đọc nguồn tin gốc</span>
                        </a>
                      ) : (
                        <span className="muted" style={{ fontSize: 11.5 }}>Nguồn tổng hợp nội bộ</span>
                      )}
                      <button
                        type="button"
                        className="btn gray xs"
                        onClick={() => go('sourcing', 'scanner')}
                      >
                        <span>Phân tích ảnh hưởng SKU</span>
                        <Icon name="arrowRight" size={12} />
                      </button>
                    </div>
                  </article>
                );
              })}
            </div>
          )}
        </section>

        {/* Right: Low Stock Alerts & PO */}
        <section className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <h2 className="card-title">
              <Icon name="alertTriangle" size={17} />
              <span>Cảnh báo Tồn kho Thấp &amp; Lập PO</span>
              <span className={`badge ${lowStockAlerts.length > 0 ? 'warning' : 'success'} tnum`}>
                {lowStockAlerts.length}
              </span>
            </h2>
            <button
              type="button"
              className="btn ghost xs"
              onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse' })}
            >
              <span>Mở Kho MiniWMS</span>
              <Icon name="arrowRight" size={13} />
            </button>
          </div>

          {lowStockAlerts.length === 0 ? (
            <div
              className="row"
              style={{
                padding: '10px 12px',
                borderRadius: 8,
                background: 'var(--ok-bg)',
                border: '1px solid var(--ok-border)',
                color: 'var(--ok)',
                fontWeight: 600,
                fontSize: 12.5
              }}
            >
              <Icon name="checkCircle" size={16} />
              <span>Tất cả lô hàng tại kho đều trên ngưỡng an toàn (&gt; 60 sản phẩm).</span>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {lowStockAlerts.map((item) => (
                <div key={item.id || item.batchCode} className="launch-item">
                  <div style={{ minWidth: 0, flex: 1 }}>
                    <div className="row" style={{ gap: 6 }}>
                      <span className="mono badge warning">{item.batchCode}</span>
                      <span className="mono muted" style={{ fontSize: 11.5 }}>{item.skuCode}</span>
                    </div>
                    <div
                      style={{
                        fontWeight: 700,
                        fontSize: 13,
                        marginTop: 3,
                        overflow: 'hidden',
                        textOverflow: 'ellipsis',
                        whiteSpace: 'nowrap'
                      }}
                      title={item.productName}
                    >
                      {item.productName}
                    </div>
                    <div className="muted" style={{ fontSize: 11.5 }}>
                      Kho: {item.destinationWarehouse || 'Kho VN'} · SLA: {item.slaStatus || 'Cần chú ý'}
                    </div>
                  </div>

                  <div style={{ textAlign: 'right', flexShrink: 0 }}>
                    <div className="mono tnum" style={{ fontWeight: 800, fontSize: 16, color: 'var(--warn)' }}>
                      {item.stockAvailable} sp
                    </div>
                    <button
                      type="button"
                      className="btn ghost xs"
                      style={{ marginTop: 4 }}
                      onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse', batchId: item.id })}
                    >
                      Lập PO
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      </div>

      <Tt78XmlPreviewModal
        open={tt78ModalOpen}
        onClose={() => setTt78ModalOpen(false)}
        title={`HĐĐT TT78 2.1.0 & Payload Hilo · Lô ${primaryBatch.batchCode || `#${primaryBatch.id}`}`}
        subtitle={`${primaryBatch.skuCode || ''} · ${primaryBatch.productName || ''}`}
        previewKey={`overview-batch-${primaryBatch.id}`}
        loadPreview={() => api.export.batchTt78Preview(primaryBatch.id)}
        downloadUrl={() => api.export.batchTt78XmlUrl(primaryBatch.id)}
        fallbackFilename={`DropshipOpsVN-TT78-Hilo-${primaryBatch.batchCode || primaryBatch.id}.xml`}
        notify={notify}
      />

      <DrilldownDrawer
        open={drillOpen}
        onClose={() => setDrillOpen(false)}
        query={drillQuery}
        onApplyCrossFilter={(cf) => setCrossFilters((prev) => [...prev.filter((x) => !(x.dimension === cf.dimension && x.value === cf.value)), cf])}
        notify={notify}
      />

      <ShareSnapshotModal
        open={shareOpen}
        onClose={() => setShareOpen(false)}
        reportKey="revenue-pnl"
        defaultTitle="Báo cáo Điều hành Tổng quan DropshipOpsVN"
        channel={crossFilters.find((x) => x.dimension === 'channel')?.value || 'Tất cả'}
        category={crossFilters.find((x) => x.dimension === 'category')?.value || 'Tất cả'}
        onPreviewSnapshot={(tok) => setPreviewSnapToken(tok)}
        notify={notify}
      />

      <SnapshotViewerModal
        open={Boolean(previewSnapToken)}
        token={previewSnapToken}
        onClose={() => setPreviewSnapToken('')}
      />
    </div>
  );
}
