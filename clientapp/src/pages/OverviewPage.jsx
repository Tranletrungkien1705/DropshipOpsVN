import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import ExportButton from '../components/ExportButton';
import Tt78XmlPreviewModal from '../components/Tt78XmlPreviewModal';
import { api, fmtDate, fmtMoney } from '../api/client';
import { safeHttpUrl } from '../utils/safety';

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

const SWIMLANE_META = [
  {
    id: 'lane-1',
    badge: 'Tầng 1',
    title: 'Chuỗi Cung Ứng Đầu Vào: Nhà Sản Xuất ➔ Cập Cảng ➔ Nhập & Xuất Kho',
    tone: '#0f766e',
    bg: '#f0fdfa',
    border: '#99f6e4'
  },
  {
    id: 'lane-2',
    badge: 'Tầng 2',
    title: 'Bán Hàng, Truyền Thông, Gửi Mail/ZNS & Giao Tay Người Tiêu Dùng',
    tone: '#0369a1',
    bg: '#f0f9ff',
    border: '#bae6fd'
  },
  {
    id: 'lane-3',
    badge: 'Tầng 3',
    title: 'Bảo Hành Sau Bán, Hóa Đơn Điện Tử, Thuế 2026 & Quản Trị Luật',
    tone: '#7c3aed',
    bg: '#f5f3ff',
    border: '#ddd6fe'
  }
];

export default function OverviewPage({ onNavigate, notify }) {
  const [overviewData, setOverviewData] = useState(null);
  const [ledgerData, setLedgerData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [error, setError] = useState('');
  const [viewMode, setViewMode] = useState('all');
  const [tt78ModalOpen, setTt78ModalOpen] = useState(false);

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
        notifyRef.current?.('Đã đồng bộ Bản đồ Luồng Nghiệp vụ 12 khối mới nhất.', 'ok');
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

  const swimlanes = useMemo(() => ([
    {
      ...SWIMLANE_META[0],
      blocks: [
        {
          id: 1,
          num: '01',
          title: 'Nhà Sản Xuất / Xưởng 1688',
          metric: `${totalSkus} SKU`,
          sub: `${winnersCount} NÊN LÀM · Biên TB ${avgWinnerMarginPct}%`,
          ecosystem: '1688 / MiniPIM',
          iconName: 'store',
          category: 'physical',
          alertCount: 0,
          alertText: '',
          onClick: () => go('sourcing', 'suppliers')
        },
        {
          id: 2,
          num: '02',
          title: 'Quét Thị Trường & Xu Hướng Live',
          metric: `${marketAlerts.length} tin Live`,
          sub: `FX 1¥ = ${cnyRateLabel}đ · RSS TMĐT VN`,
          ecosystem: 'Live Crawler',
          iconName: 'globe',
          category: 'other',
          alertCount: 0,
          alertText: '',
          onClick: () => go('sourcing', 'scanner')
        },
        {
          id: 3,
          num: '03',
          title: 'Vận Chuyển & Cập Cảng / Thông Quan C/O',
          metric: `${inTransitCount + customsCount} lô trên tuyến`,
          sub: `${inTransitCount} đang đi · ${customsCount} tại cảng/cửa khẩu · C/O tiết kiệm ${fmtMoney(coSavings)}`,
          ecosystem: 'MiniOrigin / MiniGeo',
          iconName: 'layers',
          category: 'physical',
          alertCount: overdueSlaCount,
          alertText: overdueSlaCount > 0 ? `${overdueSlaCount} quá hạn SLA` : '',
          onClick: () => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview' })
        },
        {
          id: 4,
          num: '04',
          title: 'Nhập Kho, Tồn Kho & Xuất Kho',
          metric: `${Number(totalStockAvailable).toLocaleString('vi-VN')} sp tồn`,
          sub: `${lowStockAlertsCount} lô sắp hết hàng cần lập PO`,
          ecosystem: 'MiniWMS',
          iconName: 'package',
          category: 'physical',
          alertCount: lowStockAlertsCount,
          alertText: lowStockAlertsCount > 0 ? `${lowStockAlertsCount} lô sắp cạn` : '',
          onClick: () => go('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'warehouse' })
        }
      ]
    },
    {
      ...SWIMLANE_META[1],
      blocks: [
        {
          id: 5,
          num: '05',
          title: 'Studio Video Bán Hàng 9:16',
          metric: '120 kịch bản',
          sub: 'Render .webm 540×960 + .srt tại trình duyệt',
          ecosystem: 'Video Studio',
          iconName: 'play',
          category: 'finance',
          alertCount: 0,
          alertText: '',
          onClick: () => go('content-koc', 'video-studio')
        },
        {
          id: 6,
          num: '06',
          title: 'Booking KOC & Affiliate',
          metric: `${totalCampaigns} KOC`,
          sub: `GMV ${fmtMoney(totalGmvVnd)} · Thuế 7% / 10% TNCN`,
          ecosystem: 'MiniContract / KOC',
          iconName: 'users',
          category: 'finance',
          alertCount: 0,
          alertText: '',
          onClick: () => go('content-koc', 'koc-affiliate')
        },
        {
          id: 7,
          num: '07',
          title: 'Đơn Đa Kênh, Chống Bom COD & Gửi Mail/ZNS',
          metric: `${totalOrders} đơn`,
          sub: `${codHighRiskOrders} rủi ro COD cao · ${pendingOrders} chờ gửi ZNS/Mail`,
          ecosystem: 'MiniNotify / MiniSales',
          iconName: 'mail',
          category: 'finance',
          alertCount: codHighRiskOrders,
          alertText: codHighRiskOrders > 0 ? `${codHighRiskOrders} rủi ro COD` : '',
          onClick: () => go('orders-fulfill', 'orders-cod')
        },
        {
          id: 8,
          num: '08',
          title: 'Nhãn Phụ NĐ 43, Tem QR & Giao Người Tiêu Dùng',
          metric: `${deliveredOrders} giao OK`,
          sub: 'Dán nhãn phụ NĐ 43/111 + QR chống tráo COD',
          ecosystem: 'MiniStamp / MiniTrace',
          iconName: 'tag',
          category: 'physical',
          alertCount: 0,
          alertText: '',
          onClick: () => go('finance-law', 'after-sales', { afterSalesTab: 'label' })
        }
      ]
    },
    {
      ...SWIMLANE_META[2],
      blocks: [
        {
          id: 9,
          num: '09',
          title: 'Bảo Hành Điện Tử, Đổi Trả & CSKH',
          metric: `${openTickets}/${totalTickets} phiếu mở`,
          sub: `Xử lý TB ${avgResolutionHours}h · Đổi mới 7 ngày & BH 12T`,
          ecosystem: 'MiniService / MiniCSKH',
          iconName: 'award',
          category: 'physical',
          alertCount: openTickets,
          alertText: openTickets > 0 ? `${openTickets} phiếu mở` : '',
          onClick: () => go('finance-law', 'after-sales', { afterSalesTab: 'tickets' })
        },
        {
          id: 10,
          num: '10',
          title: 'Hóa Đơn Điện Tử & 7 Chế Độ Thuế 2026',
          metric: fmtMoney(totalNetProfitAfterTaxVnd),
          sub: `Lãi sau thuế ${totalBatches} lô · HĐĐT NĐ 70 & NĐ 117/141`,
          ecosystem: 'QinvoiceLite / MiniTVAN',
          iconName: 'calculator',
          category: 'finance',
          alertCount: 0,
          alertText: '',
          onClick: () => go('finance-law', 'tax-pnl', { ledgerSubTab: 'tax' })
        },
        {
          id: 11,
          num: '11',
          title: 'Kế Toán Kép (7 Bút Toán) & Dòng Tiền',
          metric: fmtMoney(totalLandedCapitalVnd),
          sub: 'Tổng vốn lô · 7 bút toán cân đối TK 156/1331/511/8211',
          ecosystem: 'MiniAccounting / MiniReconcile',
          iconName: 'listChecks',
          category: 'finance',
          alertCount: 0,
          alertText: '',
          onClick: () => go('finance-law', 'tax-pnl', { ledgerSubTab: 'accounting' })
        },
        {
          id: 12,
          num: '12',
          title: 'Cấu Hình Workflow Tự Động & 12 Playbook Luật',
          metric: `${activeWorkflows}/${totalWorkflows} luồng bật`,
          sub: `${totalRuns} lượt chạy · 12 Playbook Luật & 35 App Live`,
          ecosystem: 'Workflow Studio / 35 Apps',
          iconName: 'sliders',
          category: 'finance',
          alertCount: 0,
          alertText: '',
          onClick: () => go('workflows', 'builder'),
          secondaryAction: {
            label: 'Mở 12 Playbook & 35 App',
            onClick: () => go('finance-law', 'playbooks')
          }
        }
      ]
    }
  ]), [
    totalSkus, winnersCount, avgWinnerMarginPct, marketAlerts.length, cnyRateLabel,
    inTransitCount, customsCount, coSavings, overdueSlaCount, totalStockAvailable,
    lowStockAlertsCount, totalCampaigns, totalGmvVnd, totalOrders, codHighRiskOrders,
    pendingOrders, deliveredOrders, openTickets, totalTickets, avgResolutionHours,
    totalNetProfitAfterTaxVnd, totalBatches, totalLandedCapitalVnd, activeWorkflows,
    totalWorkflows, totalRuns, go
  ]);

  const isBlockHighlighted = (block) => {
    if (viewMode === 'all') return true;
    if (viewMode === 'action') return block.alertCount > 0;
    if (viewMode === 'physical') return [1, 3, 4, 8, 9].includes(block.id);
    if (viewMode === 'finance') return [5, 6, 7, 10, 11, 12].includes(block.id);
    return true;
  };

  return (
    <div className="ov-wrap">
      <style>{`
        .ov-wrap { display: flex; flex-direction: column; gap: 14px; max-width: 100%; }
        .ov-filter-bar {
          display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 10px;
          padding: 10px 14px; background: #fff; border: 1px solid var(--border); border-radius: var(--radius-lg);
          box-shadow: var(--shadow-xs);
        }
        .ov-filter-pills { display: flex; align-items: center; flex-wrap: wrap; gap: 6px; }
        .ov-pill-btn {
          border: 1px solid var(--border); background: var(--surface-subtle); color: var(--text-secondary);
          padding: 6px 12px; border-radius: 999px; font-family: inherit; font-size: 12.2px; font-weight: 600;
          cursor: pointer; display: inline-flex; align-items: center; gap: 6px; transition: all .14s;
        }
        .ov-pill-btn:hover { border-color: var(--brand-border); color: var(--brand); background: var(--brand-soft); }
        .ov-pill-btn.active {
          background: var(--brand); color: #fff; border-color: var(--brand);
          box-shadow: 0 2px 8px rgba(15, 118, 110, 0.22);
        }
        .ov-pill-btn.warn-pill.active { background: #b45309; border-color: #b45309; box-shadow: 0 2px 8px rgba(180, 83, 9, 0.25); }

        .ov-lanes { display: flex; flex-direction: column; gap: 12px; }
        .ov-lane {
          background: #fff; border: 1px solid var(--border); border-radius: var(--radius-lg);
          padding: 12px 14px 14px; box-shadow: var(--shadow-xs);
        }
        .ov-lane-head {
          display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 8px;
          margin-bottom: 10px;
        }
        .ov-lane-title { display: flex; align-items: center; gap: 8px; font-weight: 700; font-size: 13px; color: var(--text); }
        .ov-lane-tag {
          font-size: 11px; font-weight: 800; padding: 2px 8px; border-radius: 6px;
          letter-spacing: 0.02em; text-transform: uppercase;
        }

        .ov-grid-4 {
          display: grid;
          grid-template-columns: repeat(4, minmax(0, 1fr));
          gap: 22px;
          align-items: stretch;
        }
        .ov-node-slot { position: relative; display: flex; min-width: 0; }
        .ov-node-arrow {
          position: absolute; right: -18px; top: 50%; transform: translateY(-50%);
          width: 14px; height: 22px; display: grid; place-items: center;
          color: #0f766e; font-size: 14px; font-weight: 800; pointer-events: none; user-select: none;
        }

        .ov-node-card {
          width: 100%; min-width: 0; text-align: left; font-family: inherit;
          background: #ffffff; border: 1.5px solid var(--border); border-radius: 11px;
          padding: 11px 12px; cursor: pointer;
          display: flex; flex-direction: column; justify-content: space-between; gap: 7px;
          transition: transform .15s ease, box-shadow .15s ease, border-color .15s ease, opacity .15s ease;
          position: relative;
        }
        .ov-node-card:hover {
          transform: translateY(-2px);
          border-color: var(--brand);
          box-shadow: 0 8px 20px -6px rgba(15, 118, 110, 0.22);
          background: #fcfffe;
        }
        .ov-node-card.has-alert {
          border-color: #f59e0b;
          background: linear-gradient(180deg, #fffbeb 0%, #ffffff 42%);
        }
        .ov-node-card.has-alert:hover { border-color: #d97706; box-shadow: 0 8px 20px -6px rgba(217, 119, 6, 0.28); }
        .ov-node-card.dimmed { opacity: 0.36; filter: grayscale(0.25); }
        .ov-node-card.dimmed:hover { opacity: 0.92; filter: none; }

        .ov-node-top { display: flex; align-items: center; justify-content: space-between; gap: 6px; }
        .ov-node-num {
          font-family: 'JetBrains Mono', monospace; font-size: 10.5px; font-weight: 700;
          padding: 1.5px 6px; border-radius: 5px; background: var(--brand-soft); color: var(--brand);
          border: 1px solid var(--brand-border);
        }
        .ov-node-title {
          font-weight: 700; font-size: 12.6px; color: var(--text); line-height: 1.32;
          display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
        }
        .ov-node-metric {
          font-family: 'JetBrains Mono', monospace; font-variant-numeric: tabular-nums;
          font-size: 17.5px; font-weight: 800; color: #0f172a; line-height: 1.2;
          white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
        }
        .ov-node-sub {
          font-size: 11.4px; color: var(--text-secondary); line-height: 1.35;
          display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
        }
        .ov-node-foot {
          display: flex; align-items: center; justify-content: space-between; gap: 6px;
          padding-top: 6px; border-top: 1px dashed #e2e8f0; margin-top: auto;
        }
        .ov-eco-tag {
          font-size: 10.5px; font-weight: 600; color: #475569; background: #f1f5f9;
          padding: 2px 6px; border-radius: 5px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
        }
        .ov-inline-chip {
          border: 1px solid var(--brand-border); background: var(--brand-soft); color: var(--brand-hover);
          font-family: inherit; font-size: 10.5px; font-weight: 700; padding: 2px 7px; border-radius: 5px;
          cursor: pointer; white-space: nowrap;
        }
        .ov-inline-chip:hover { background: var(--brand); color: #fff; border-color: var(--brand); }

        .ov-batch-strip {
          background: #fff; border: 1px solid var(--border); border-radius: var(--radius-lg);
          padding: 11px 14px; box-shadow: var(--shadow-xs);
        }
        .ov-batch-pills {
          display: flex; flex-wrap: wrap; gap: 7px; margin-top: 8px;
        }
        .ov-batch-pill {
          border: 1px solid var(--border); background: var(--surface-subtle); color: var(--text);
          border-radius: 8px; padding: 5px 9px; font-family: inherit; font-size: 11.5px; font-weight: 600;
          cursor: pointer; display: inline-flex; align-items: center; gap: 6px; transition: all .14s;
        }
        .ov-batch-pill:hover { border-color: var(--brand); background: var(--brand-soft); transform: translateY(-1px); }
        .ov-batch-pill.tone-danger { background: var(--err-bg); border-color: var(--err-border); color: var(--err); }
        .ov-batch-pill.tone-warning { background: var(--warn-bg); border-color: var(--warn-border); color: var(--warn); }
        .ov-batch-pill.tone-success { background: var(--ok-bg); border-color: var(--ok-border); color: var(--ok); }
        .ov-batch-pill.tone-primary { background: var(--info-bg); border-color: var(--info-border); color: var(--info); }

        @media (max-width: 1120px) {
          .ov-grid-4 { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; }
          .ov-node-arrow { display: none; }
        }
        @media (max-width: 640px) {
          .ov-grid-4 { grid-template-columns: 1fr; }
        }
      `}</style>

      {/* Executive Header */}
      <div className="view-header" style={{ marginBottom: 0 }}>
        <div>
          <h1 className="view-title">
            <Icon name="gitBranch" size={21} />
            <span>Bản Đồ Luồng Nghiệp Vụ Dropshipping Toàn Trình</span>
            <span className="badge primary">
              <span className="dot-live" />
              <span>100% Public · Manager Control Tower</span>
            </span>
          </h1>
          <p className="view-subtitle">
            Bấm trực tiếp vào bất kỳ khối trạng thái nào (Nhà sản xuất ➔ Cập cảng ➔ Nhập/Xuất kho ➔ Gửi Mail/ZNS ➔ Giao người tiêu dùng ➔ Bảo hành ➔ Hóa đơn &amp; Thuế) để mở đúng màn hình thao tác.
          </p>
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

          <ExportButton
            label="Xuất Excel (.xlsx)"
            iconName="fileSpreadsheet"
            className="btn ghost sm"
            url={() => api.export.opsDeepXlsxUrl('all')}
            fallbackName="DropshipOpsVN-TongHop-HeThong.xlsx"
            notify={notify}
          />

          <ExportButton
            label="In / Tải PDF"
            iconName="printer"
            className="btn ghost sm"
            url={() => api.export.opsDeepPdfUrl('all')}
            fallbackName="DropshipOpsVN-TongHop-HeThong.pdf"
            notify={notify}
          />

          <button
            type="button"
            className="btn ghost sm"
            onClick={() => setTt78ModalOpen(true)}
            title="Xem kiểm định 12 tiêu chí TT78 2.1.0, chữ ký XAdES-BES & JSON đẩy Cổng Hilo CQT"
          >
            <Icon name="shieldCheck" size={14} />
            <span>XML TT78 / Hilo</span>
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

      {/* Manager View Mode Filter Bar */}
      <div className="ov-filter-bar">
        <div className="ov-filter-pills" role="group" aria-label="Chế độ xem luồng nghiệp vụ">
          <button
            type="button"
            className={`ov-pill-btn ${viewMode === 'all' ? 'active' : ''}`}
            onClick={() => setViewMode('all')}
          >
            <Icon name="layers" size={13} />
            <span>Toàn bộ vòng đời (12 khối)</span>
          </button>

          <button
            type="button"
            className={`ov-pill-btn warn-pill ${viewMode === 'action' ? 'active' : ''}`}
            onClick={() => setViewMode('action')}
          >
            <Icon name="alertTriangle" size={13} />
            <span>Cần Manager xử lý ngay</span>
            <span
              className={`badge ${totalActionAlerts > 0 ? 'warning' : 'success'} mono`}
              style={{ padding: '0 6px', fontSize: 10.5 }}
            >
              {totalActionAlerts}
            </span>
          </button>

          <button
            type="button"
            className={`ov-pill-btn ${viewMode === 'physical' ? 'active' : ''}`}
            onClick={() => setViewMode('physical')}
          >
            <Icon name="package" size={13} />
            <span>Luồng Hàng Hóa Vật Lý</span>
          </button>

          <button
            type="button"
            className={`ov-pill-btn ${viewMode === 'finance' ? 'active' : ''}`}
            onClick={() => setViewMode('finance')}
          >
            <Icon name="calculator" size={13} />
            <span>Luồng Tiền, Hóa Đơn &amp; Thuế</span>
          </button>
        </div>

        <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
          <ExportButton
            label="Excel 120 SKU"
            iconName="fileSpreadsheet"
            className="btn ghost xs"
            url={() => api.export.sourcingXlsxUrl()}
            fallbackName="DropshipOpsVN-NguonHang-1688.xlsx"
            notify={notify}
          />
          <ExportButton
            label="Excel Lô P&L"
            iconName="fileSpreadsheet"
            className="btn ghost xs"
            url={() => api.export.ledgerXlsxUrl()}
            fallbackName="DropshipOpsVN-SoLo-Thue2026.xlsx"
            notify={notify}
          />
          <ExportButton
            label="Excel Đơn COD"
            iconName="fileSpreadsheet"
            className="btn ghost xs"
            url={() => api.export.ordersXlsxUrl()}
            fallbackName="DropshipOpsVN-DonHang-COD.xlsx"
            notify={notify}
          />
          <ExportButton
            label="PDF Thuế KOC"
            iconName="printer"
            className="btn ghost xs"
            url={() => api.export.kocTaxPdfUrl()}
            fallbackName="DropshipOpsVN-BangKe-Thue-KOC.pdf"
            notify={notify}
          />
          <button
            type="button"
            className="btn ghost xs"
            onClick={() => setTt78ModalOpen(true)}
            title="Xem kiểm định 12 tiêu chí TT78 2.1.0, chữ ký XAdES-BES & JSON đẩy Cổng Hilo CQT"
          >
            <Icon name="shieldCheck" size={13} />
            <span>XML TT78 / Hilo</span>
          </button>
          {sourcing.lastScanAtUtc && (
            <span className="muted" style={{ fontSize: 11.5 }}>
              Đồng bộ: <strong className="tnum">{fmtDate(sourcing.lastScanAtUtc)}</strong>
            </span>
          )}
        </div>
      </div>

      {/* Quick-Jump KPI Tiles to BI Reports (8) & Master Data Hub (10) */}
      <div className="hub-quick-tiles">
        <button
          type="button"
          className="hub-quick-tile"
          onClick={() => go('reports', 'revenue-pnl')}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 12, minWidth: 0 }}>
            <div className="kpi-icon tone-ok" style={{ width: 42, height: 42 }}>
              <Icon name="barChart" size={20} />
            </div>
            <div style={{ minWidth: 0 }}>
              <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--brand)', textTransform: 'uppercase' }}>
                Phân hệ BI · 8 Báo cáo Quản trị
              </div>
              <div style={{ fontSize: 15, fontWeight: 800, color: 'var(--text)' }}>
                Báo cáo Doanh thu &amp; Lợi nhuận Ròng P&amp;L
              </div>
              <div className="muted" style={{ fontSize: 11.8 }}>
                Lãi sau thuế {totalBatches} lô: <strong className="mono">{fmtMoney(totalNetProfitAfterTaxVnd)}</strong> · Tổng đơn: <strong className="mono">{totalOrders}</strong> · Xuất Excel/PDF
              </div>
            </div>
          </div>
          <span className="btn sm" style={{ flexShrink: 0 }}>
            <span>Mở Báo cáo</span>
            <Icon name="arrowRight" size={14} />
          </span>
        </button>

        <button
          type="button"
          className="hub-quick-tile"
          onClick={() => go('masters', 'products')}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 12, minWidth: 0 }}>
            <div className="kpi-icon tone-info" style={{ width: 42, height: 42 }}>
              <Icon name="layers" size={20} />
            </div>
            <div style={{ minWidth: 0 }}>
              <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--info)', textTransform: 'uppercase' }}>
                Nền tảng Dữ liệu Chuẩn · CRUD Thực
              </div>
              <div style={{ fontSize: 15, fontWeight: 800, color: 'var(--text)' }}>
                Danh mục Master Data (10 Bảng)
              </div>
              <div className="muted" style={{ fontSize: 11.8 }}>
                SKU · 15 Ngành · NCC · Kho/ĐVVC · 8 Kênh · Blacklist COD · KOC · Combo · Thuế 2026
              </div>
            </div>
          </div>
          <span className="btn ghost sm" style={{ flexShrink: 0 }}>
            <span>Mở Master (10)</span>
            <Icon name="arrowRight" size={14} />
          </span>
        </button>
      </div>

      {/* Visual 3-Swimlane x 4-Column Interactive Workflow Flowchart (12 Clickable Blocks) */}
      <div className="ov-lanes">
        {swimlanes.map((lane) => (
          <section key={lane.id} className="ov-lane">
            <div className="ov-lane-head">
              <div className="ov-lane-title">
                <span
                  className="ov-lane-tag"
                  style={{ background: lane.bg, color: lane.tone, border: `1px solid ${lane.border}` }}
                >
                  {lane.badge}
                </span>
                <span>{lane.title}</span>
              </div>
              <span className="muted" style={{ fontSize: 11.5 }}>
                Bấm từng khối để vào màn hình xử lý trực tiếp
              </span>
            </div>

            <div className="ov-grid-4">
              {lane.blocks.map((block, idx) => {
                const highlighted = isBlockHighlighted(block);
                const hasAlert = block.alertCount > 0;
                const cardClass = [
                  'ov-node-card',
                  hasAlert ? 'has-alert' : '',
                  !highlighted ? 'dimmed' : ''
                ].filter(Boolean).join(' ');

                const cardInner = (
                  <>
                    <div className="ov-node-top">
                      <span className="row" style={{ gap: 6 }}>
                        <span className="ov-node-num">{block.num}</span>
                        <Icon name={block.iconName} size={14} />
                      </span>
                      {hasAlert ? (
                        <span className="badge warning mono" style={{ fontSize: 10.5, padding: '1px 6px' }}>
                          {block.alertText}
                        </span>
                      ) : (
                        <Icon name="arrowRight" size={13} className="muted" />
                      )}
                    </div>

                    <div className="ov-node-title" title={block.title}>
                      {block.title}
                    </div>

                    <div className="ov-node-metric" title={block.metric}>
                      {block.metric}
                    </div>

                    <div className="ov-node-sub" title={block.sub}>
                      {block.sub}
                    </div>

                    <div className="ov-node-foot">
                      <span className="ov-eco-tag" title={block.ecosystem}>
                        {block.ecosystem}
                      </span>
                      {block.secondaryAction ? (
                        <button
                          type="button"
                          className="ov-inline-chip"
                          onClick={(e) => {
                            e.stopPropagation();
                            block.secondaryAction.onClick();
                          }}
                        >
                          {block.secondaryAction.label}
                        </button>
                      ) : (
                        <span style={{ fontSize: 10.5, fontWeight: 600, color: 'var(--brand)' }}>
                          Vào xử lý
                        </span>
                      )}
                    </div>
                  </>
                );

                return (
                  <div key={block.id} className="ov-node-slot">
                    {block.secondaryAction ? (
                      <div
                        role="button"
                        tabIndex={0}
                        className={cardClass}
                        onClick={block.onClick}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault();
                            block.onClick();
                          }
                        }}
                      >
                        {cardInner}
                      </div>
                    ) : (
                      <button
                        type="button"
                        className={cardClass}
                        onClick={block.onClick}
                      >
                        {cardInner}
                      </button>
                    )}

                    {idx < lane.blocks.length - 1 && (
                      <span className="ov-node-arrow" aria-hidden="true">➔</span>
                    )}
                  </div>
                );
              })}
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
    </div>
  );
}
