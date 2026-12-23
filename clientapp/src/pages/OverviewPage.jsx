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
import { useVinaPageExport, VinaCursor, VinaMarquee } from '../vinacore-ui';
import PortHero from '../scene/PortHero';

const HEADLINE = 'Bán hàng Trung Quốc về Việt Nam, gọn trong 6 bước';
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
      // each part shows as soon as its own data arrives
      const show = (set) => (res) => {
        if (mountedRef.current && !controller.signal.aborted && res && res.warmingUp !== true) set(res);
        return res;
      };
      const [ovRes, ledgerRes] = await Promise.all([
        api.getOverview({ signal: controller.signal }).then(show(setOverviewData)),
        api.getLedgerBatches({}, { signal: controller.signal }).then(show(setLedgerData))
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
  const cnyRateLabel = Math.round(Number(liveFx.cnyToVnd || 3550)).toLocaleString('vi-VN');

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

  const openTickets = afterSales.openTickets ?? 0;
  const totalTickets = afterSales.totalTickets ?? 0;
  const avgResolutionHours = afterSales.avgResolutionHours ?? 0;

  const totalBatches = ledgerData?.totalBatches ?? ledger.totalBatches ?? batches.length;
  const totalNetProfitAfterTaxVnd = ledgerData?.totalNetProfitAfterTaxVnd ?? ledger.totalNetProfitAfterTaxVnd ?? 0;
  const totalLandedCapitalVnd = ledgerData?.totalLandedCapitalVnd ?? ledger.totalLandedCapitalVnd ?? 0;

  const activeWorkflows = workflows.activeWorkflows ?? 0;
  const totalWorkflows = workflows.totalWorkflows ?? 0;
  const totalRuns = workflows.totalRuns ?? 0;

  const totalActionAlerts = codHighRiskOrders + lowStockAlertsCount + overdueSlaCount + openTickets;

  const steps = useMemo(() => ([
    {
      num: 1,
      short: 'Tìm nguồn hàng',
      icon: 'search',
      note: `${winnersCount} sản phẩm nên làm`,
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
      short: 'Định giá, đăng bán',
      icon: 'tag',
      note: `1 tệ = ${cnyRateLabel} đ`,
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
      short: 'Nhận đơn',
      icon: 'shoppingBag',
      note: `${pendingOrders} đơn chờ xử lý`,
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
      short: 'Giao hàng',
      icon: 'package',
      note: `${inTransitCount + customsCount} lô đang về`,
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
      short: 'Chăm sóc khách',
      icon: 'users',
      note: `${openTickets} phiếu cần xử lý`,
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
      short: 'Tính lãi',
      icon: 'wallet',
      note: `Lãi ${fmtMoney(totalNetProfitAfterTaxVnd)}`,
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

  // null while its source has not answered yet, so a wait never looks like a real 0
  const channel = crossFilters.find((x) => x.dimension === 'channel')?.value || '';
  const drill = (query) => () => { setDrillQuery(query); setDrillOpen(true); };
  const figures = [
    { label: 'Biên lãi trung bình', value: overviewData && `${Number(avgWinnerMarginPct).toLocaleString('vi-VN')}%`, sub: `${winnersCount}/${totalSkus} sản phẩm nên làm`, onClick: drill({ metric: 'margin', dimension: 'sku', value: '', channel }) },
    { label: 'Đơn hàng', value: overviewData && Number(totalOrders).toLocaleString('vi-VN'), sub: `${codHighRiskOrders} đơn dễ bị bom hàng`, onClick: drill({ metric: 'cod_return', dimension: 'channel', value: channel }) },
    { label: 'Sản phẩm trong kho', value: (ledgerData || overviewData) && Number(totalStockAvailable).toLocaleString('vi-VN'), sub: `${lowStockAlertsCount} lô sắp hết`, onClick: drill({ metric: 'stock', dimension: 'warehouse', value: '' }) },
    { label: 'Doanh số từ KOC', value: overviewData && fmtMoney(totalGmvVnd), sub: `${totalCampaigns} chiến dịch`, onClick: drill({ metric: 'koc_gmv', dimension: 'koc', value: '' }) }
  ];
  const waiting = error ? 'Chưa tải được số liệu' : 'Đang tải số liệu';

  return (
    <div className="ov-wrap">
      <style>{`
        .vsky-main { isolation: isolate; overflow-x: clip; }
        .content-body { overflow-x: visible; }
        .content-body > .ov-wrap { animation: none; }
        .ov-wrap { --ink: #0b3b25; --soft: #45564f; --line: #dfe9e4; }
        body:has(.ov-wrap) { --vc-fab-label: none; --vc-fab-padding: 0; }
        .ov-wrap { display: grid; gap: 88px; width: 100%; max-width: 1180px; margin: 0 auto; padding-bottom: 96px; font-size: 16px; line-height: 1.65; color: #1d2b26; }
        .ov-wrap > * { min-width: 0; }
        .ov-wrap h2 { margin: 0; font-size: clamp(22px, 2.4vw, 30px); font-weight: 600; line-height: 1.3; color: var(--ink); text-wrap: balance; }
        .ov-wrap p { margin: 0; }
        .ov-hero { position: relative; display: grid; align-items: center; width: 100vw; margin: 0 calc(50% - 50vw); min-height: min(860px, calc(100vh - 117px)); padding: 32px max(24px, calc(50vw - 590px)); color: #f3f6f4; background: #101a22; overflow: hidden; }
        .ov-hero-text { position: relative; max-width: 470px; pointer-events: none; }
        .ov-hero-text button { pointer-events: auto; }
        .ph-scene, .ph-scene > * { position: absolute; inset: 0; width: 100%; height: 100%; }
        .ph-scene img { object-fit: cover; }
        .ph-scene canvas { opacity: 0; transition: opacity 0.9s; }
        .ph-scene.is-ready canvas { opacity: 1; }
        .ph-shade { pointer-events: none; background: linear-gradient(90deg, rgba(8, 16, 24, 0.86), rgba(8, 16, 24, 0.62) 30%, transparent 58%), linear-gradient(transparent 82%, rgba(8, 16, 24, 0.6)); }
        .ph-stops { position: absolute; left: max(24px, calc(50vw - 590px)); top: 16px; }
        .ph-stops button { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
        .ph-stops button:focus-visible { width: auto; height: auto; padding: 10px 18px; clip-path: none; border: 0; border-radius: 8px; background: #fff; color: #0b3b25; font: inherit; }
        .ov-wrap .ph-now { position: absolute; right: max(24px, calc(50vw - 590px)); bottom: 20px; max-width: none; margin: 0; font-size: 16px; color: #e6ece9; text-shadow: 0 1px 6px #000; pointer-events: none; }
        .ov-wrap .ov-hero h1 { margin: 0; font-size: clamp(32px, 4.3vw, 56px); font-weight: 700; line-height: 1.18; color: #fff; text-wrap: balance; }
        .ov-hero h1 span { display: inline-block; }
        html[data-vm="on"] .ov-hero h1 span { animation: vm-rise 0.6s cubic-bezier(0.2, 0.8, 0.3, 1) both !important; animation-delay: calc(var(--i) * 45ms); }
        .ov-hero p { max-width: 48ch; margin: 20px 0 32px; font-size: 18px; color: #d9e2de; }
        .ov-hero .ov-link { color: #fff; }
        .ov-hero-cta { display: flex; flex-wrap: wrap; align-items: center; gap: 12px 28px; }
        .ov-cta { min-height: 52px; padding: 0 30px; border: 0; border-radius: 999px; background: #00703c; color: #fff; font: inherit; font-size: 17px; font-weight: 600; cursor: pointer; }
        .ov-cta:hover { background: #005a30; }
        .ov-link { padding: 8px 0; border: 0; background: transparent; color: #00703c; font: inherit; font-size: 16px; font-weight: 500; text-align: left; cursor: pointer; }
        .ov-link:hover { text-decoration: underline; text-underline-offset: 5px; }
        .ov-wrap :is(.ov-cta, .ov-link, .ov-figure):focus-visible { outline: 3px solid #e8833a; outline-offset: 4px; }
        .ov-ticker { display: grid; gap: 16px; margin-top: -56px; }
        .ov-figures { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 32px 40px; }
        .ov-figure { display: grid; gap: 6px; padding: 0; border: 0; background: none; font: inherit; text-align: left; color: var(--soft); cursor: pointer; }
        .ov-figure strong { font-size: clamp(24px, 2.7vw, 36px); font-weight: 600; line-height: 1.25; color: var(--ink); white-space: nowrap; transition: color 0.25s; }
        .ov-figure:hover strong { color: #00804a; }
        .ov-figure .ov-wait { height: 36px; width: 70%; border-radius: 8px; background: #e0eee8; }
        .ov-steps { position: relative; display: grid; gap: 56px; margin-top: 40px; }
        .ov-steps::before, .ov-steps::after { content: ''; position: absolute; top: 28px; bottom: 60px; left: 27px; width: 2px; background: var(--line); }
        .ov-steps::after { background: linear-gradient(#00804a, #2fae7a); transform-origin: top; }
        @supports (animation-timeline: view()) {
          html[data-vm="on"] .ov-steps::after { animation: ov-grow linear both !important; animation-timeline: view() !important; animation-range: entry 60% exit 10% !important; }
          @keyframes ov-grow { from { transform: scaleY(0); } }
        }
        .ov-step { position: relative; z-index: 1; display: grid; grid-template-columns: 56px minmax(0, 1fr) minmax(0, 1fr); gap: 12px 40px; scroll-margin-top: 90px; }
        .ov-step-icon { display: grid; place-items: center; width: 56px; height: 56px; border-radius: 50%; background: #e2f4ec; color: #00703c; box-shadow: 0 0 0 8px #fcfdfc; }
        .ov-wrap .ov-step h3 { margin: 0 0 8px; font-size: 20px; font-weight: 600; line-height: 1.4; color: var(--ink); }
        .ov-step ul { display: grid; gap: 10px; margin: 0; padding-left: 18px; color: var(--soft); }
        .ov-stat { color: var(--soft); }
        .ov-alert { color: #9a4a12; font-weight: 500; }
        .ov-step-links, .ov-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 28px; }
        .ov-pair { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 72px 80px; align-items: start; }
        .ov-head { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 4px 24px; margin-bottom: 12px; }
        .ov-rows { margin: 0; padding: 0; list-style: none; }
        .ov-rows li { padding: 18px 0; border-top: 1px solid var(--line); }
        .ov-rows strong { display: block; font-weight: 600; line-height: 1.5; color: var(--ink); }
        .ov-rows small { font-size: 14px; color: #5b6a64; }
        .ov-batches { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 0 40px; }
        .ov-batches button { width: 100%; padding: 0; border: 0; background: none; font: inherit; text-align: left; color: inherit; cursor: pointer; }
        .ov-batches button:hover strong { color: #00804a; }
        .ov-bar { display: block; height: 4px; margin-top: 10px; border-radius: 2px; background: var(--line); }
        .ov-bar span { display: block; height: 100%; border-radius: 2px; background: #2fae7a; }
        .ov-late { color: #b42318; }
        .ov-notice { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 24px; color: #9a4a12; }
        @media (min-width: 961px) and (max-height: 700px) {
          .ov-wrap .ov-hero h1 { font-size: 40px; }
          .ov-hero p { margin: 14px 0 22px; }
        }
        @media (max-width: 960px) {
          .ov-wrap { gap: 64px; }
          .ov-hero { align-items: start; min-height: 800px; padding-top: 32px; }
          .ph-shade { background: linear-gradient(rgba(8, 16, 24, 0.84), rgba(8, 16, 24, 0.6) 42%, transparent 60%); }
          .ov-wrap .ph-now { display: none; }
          .ov-figures { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 32px 20px; }
          .ov-figure strong { font-size: clamp(20px, 5.6vw, 32px); }
          .ov-pair { grid-template-columns: minmax(0, 1fr); }
          .ov-step { grid-template-columns: 56px minmax(0, 1fr); gap: 12px 20px; }
          .ov-step ul { grid-column: 2; }
        }
      `}</style>
      <VinaCursor />

      <header className="ov-hero">
        <PortHero
          steps={steps.map((st) => ({ label: st.short, note: overviewData ? st.note : waiting }))}
          onPick={(i) => scrollToStep(steps[i].num)}
        />
        <div className="ov-hero-text">
          <h1 aria-label={HEADLINE}>{HEADLINE.split(' ').map((w, i) => <React.Fragment key={i}><span aria-hidden="true" style={{ '--i': i }}>{w}</span>{' '}</React.Fragment>)}</h1>
          <p>Từ tìm nguồn 1688, tính giá, nhận đơn, giao hàng đến tính lãi ròng. Làm lần lượt, mỗi bước mở đúng màn hình cần dùng.</p>
          <div className="ov-hero-cta">
            <button type="button" className="ov-cta vm-shine" data-magnet onClick={steps[0].onOpen}>Tìm nguồn hàng</button>
            <button type="button" className="ov-link" onClick={() => scrollToStep(1)}>Xem cả 6 bước ↓</button>
          </div>
        </div>
      </header>

      <div className="ov-ticker">
        <VinaMarquee
          label="Tin thị trường mới"
          items={overviewData ? [`Tỷ giá ${liveFx.isLive ? 'hôm nay' : 'tham chiếu'}: 1 tệ = ${cnyRateLabel} đ`, ...marketAlerts.map((a) => a.title)] : []}
        />
        <div className="vm-led" />
        {warmingUp && (
          <p className="ov-notice" role="status">
            Hệ thống đang nạp dữ liệu, tự thử lại sau 2,5 giây ({warmupAttempt}/{MAX_WARMUP_ATTEMPTS}).
            <button type="button" className="ov-link" onClick={() => loadControlTower({ manual: true })}>Thử ngay</button>
          </p>
        )}
        {error && !warmingUp && (
          <p className="ov-notice" role="alert">
            {error}
            <button type="button" className="ov-link" onClick={() => loadControlTower({ manual: true })}>Tải lại</button>
          </p>
        )}
      </div>

      <section className="vm-reveal" aria-label="Số liệu chính">
        <CrossFilterBreadcrumb
          filters={crossFilters}
          onRemove={(cf) => setCrossFilters((prev) => prev.filter((x) => !(x.dimension === cf.dimension && x.value === cf.value)))}
          onClearAll={() => setCrossFilters([])}
        />
        <div className="ov-figures">
          {figures.map((f) => (
            <button key={f.label} type="button" className="ov-figure" onClick={f.onClick} title="Bấm để xem chi tiết">
              <span>{f.label}</span>
              {f.value ? <strong>{f.value}</strong> : <span className="ov-wait" />}
              <span>{f.value ? f.sub : waiting}</span>
            </button>
          ))}
        </div>
      </section>

      <section>
        <h2>6 bước, từ xưởng đến tiền về</h2>
        <div className="ov-steps">
          {steps.map((s) => (
            <article key={s.num} id={`ov-step-${s.num}`} className="ov-step vm-reveal" aria-label={`Bước ${s.num}`}>
              <span className="ov-step-icon"><Icon name={s.icon} size={24} /></span>
              <div>
                <h3>{s.num}. {s.title}</h3>
                <p className="ov-stat">{overviewData ? s.stat : waiting}</p>
                {s.alert && <p className="ov-alert">{s.alert}</p>}
                <div className="ov-step-links">
                  <button type="button" className="ov-link" onClick={s.onOpen}>{s.cta} →</button>
                  {s.secondary && <button type="button" className="ov-link" onClick={s.secondary.onClick}>{s.secondary.label} →</button>}
                </div>
              </div>
              <ul>{s.todo.map((t) => <li key={t}>{t}</li>)}</ul>
            </article>
          ))}
        </div>
      </section>

      <section className="vm-reveal">
        <header className="ov-head">
          <h2>Lô hàng đang ở đâu</h2>
          <button type="button" className="ov-link" onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview' })}>Mở bản đồ lô hàng →</button>
        </header>
        {batches.length === 0 && <p className="ov-stat">{ledgerData ? 'Chưa có lô hàng nào.' : waiting}</p>}
        <ul className="ov-rows ov-batches">
          {batches.map((b) => (
            <li key={b.id || b.batchCode}>
              <button type="button" onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview', batchId: b.id })}>
                <strong>{b.productName || b.batchCode}</strong>
                <small className={b.slaStatus === 'Quá hạn' ? 'ov-late' : undefined}>{b.batchCode} · {resolveBatchStationLabel(b)}</small>
                <span className="ov-bar"><span style={{ width: `${(Math.min(7, Number(b.currentStage) || 0) / 7) * 100}%` }} /></span>
              </button>
            </li>
          ))}
        </ul>
      </section>

      <div className="ov-pair vm-reveal">
        <section>
          <header className="ov-head">
            <h2>Tin thị trường</h2>
            <button type="button" className="ov-link" onClick={() => go('sourcing', 'scanner')}>Quét tin mới →</button>
          </header>
          {marketAlerts.length === 0 && <p className="ov-stat">{overviewData ? 'Chưa có tin mới.' : waiting}</p>}
          <ul className="ov-rows">
            {marketAlerts.map((alert) => {
              const href = safeHttpUrl(alert.articleUrl);
              return (
                <li key={alert.id || alert.title}>
                  <strong>{alert.title}</strong>
                  <small>{alert.sourceName || 'Nguồn tổng hợp'} · {fmtDate(alert.publishedAtUtc)} · Tác động {String(alert.impactLevel || 'trung bình').toLowerCase()}</small>
                  {alert.actionHint && <p className="ov-stat">{alert.actionHint}</p>}
                  {href && <a className="ov-link" href={href} target="_blank" rel="noopener noreferrer">Đọc bài gốc →</a>}
                </li>
              );
            })}
          </ul>
        </section>

        <section>
          <header className="ov-head">
            <h2>Hàng sắp hết</h2>
            <button type="button" className="ov-link" onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse' })}>Mở kho →</button>
          </header>
          {lowStockAlerts.length === 0 && <p className="ov-stat">{overviewData ? 'Mọi lô hàng đều còn đủ (trên 60 sản phẩm).' : waiting}</p>}
          <ul className="ov-rows">
            {lowStockAlerts.map((item) => (
              <li key={item.id || item.batchCode}>
                <strong>{item.productName}</strong>
                <small>Còn {item.stockAvailable} sản phẩm · {item.destinationWarehouse || 'Kho VN'} · {item.batchCode}</small>
                <div><button type="button" className="ov-link" onClick={() => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse', batchId: item.id })}>Lập đơn nhập thêm →</button></div>
              </li>
            ))}
          </ul>
        </section>
      </div>

      <section className="ov-tools" aria-label="Công cụ">
        <button type="button" className="ov-link" onClick={() => setTt78ModalOpen(true)}>Xem mẫu hóa đơn điện tử</button>
        <button type="button" className="ov-link" onClick={() => setShareOpen(true)}>Chia sẻ báo cáo</button>
        <button type="button" className="ov-link" onClick={() => loadControlTower({ manual: true })} disabled={loading}>{loading ? 'Đang tải...' : 'Làm mới số liệu'}</button>
        <SaveViewPopover
          screenKey="overview"
          reportKey="revenue-pnl"
          currentFilters={{ channel: channel || 'Tất cả' }}
          crossFilters={crossFilters}
          onApplyView={(v) => setCrossFilters(Array.isArray(v?.crossFilters) ? v.crossFilters : [])}
          notify={notify}
        />
      </section>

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
