import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { TOP_TABS } from './components/Topbar';
import CommandPalette from './components/CommandPalette';
import PublicAccessModal from './components/PublicAccessModal';
import Tt78XmlPreviewModal from './components/Tt78XmlPreviewModal';
import Toast from './components/Toast';
import Icon from './components/Icons';
import { Bell, Globe, Search, ShieldCheck } from 'lucide-react';
import OverviewPage from './pages/OverviewPage';
import MasterDataHubPage from './pages/MasterDataHubPage';
import ReportsAnalyticsHubPage from './pages/ReportsAnalyticsHubPage';
import PulseSubscriptionsPage from './pages/PulseSubscriptionsPage';
import SubscribePulseModal from './components/bi/SubscribePulseModal';
import SnapshotViewerModal from './components/bi/SnapshotViewerModal';
import SourcingHubPage from './pages/SourcingHubPage';
import WorkflowBuilderPage from './pages/WorkflowBuilderPage';
import OrdersCodPage from './pages/OrdersCodPage';
import KocAffiliatePage from './pages/KocAffiliatePage';
import AfterSalesPage from './pages/AfterSalesPage';
import ShipmentLedgerView from './components/sourcing/ShipmentLedgerView';
import PlaybooksEcosystemView from './components/sourcing/PlaybooksEcosystemView';
import VideoRenderStudioView from './components/sourcing/VideoRenderStudioView';
import OmsDeepWorkspacePage from './pages/deep/OmsDeepWorkspacePage';
import ProcurementPoPage from './pages/deep/ProcurementPoPage';
import WmsDeepPage from './pages/deep/WmsDeepPage';
import RmaDebitNotesPage from './pages/deep/RmaDebitNotesPage';
import PublicVerifyPage from './pages/deep/PublicVerifyPage';
import ChannelListingsMarginPage from './pages/deep/ChannelListingsMarginPage';
import ReconcileCashflowPage from './pages/deep/ReconcileCashflowPage';
import Tt78AutoQueuePage from './pages/deep/Tt78AutoQueuePage';
import WorkspaceGovernancePage from './pages/deep/WorkspaceGovernancePage';
import Nd117TaxPage from './pages/Nd117TaxPage';
import { api } from './api/client';
import './vinacore-ui/styles/vinacore-responsive.css';
import {
  VinaCopilotDrawer,
  VinaLanguageSwitcher,
  VinaNotifBell,
  VinaPageExportProvider,
  VinaRowDetailHost,
  useVinaPageExportContext
} from './vinacore-ui/index.js';
import { VinaSkyTopbar } from './vinacore-ui/components/VinaSkyTopbar.jsx';

const MAX_WARMUP_RETRIES = 24;
const WARMUP_DELAY_MS = 2500;

const TAB_ALIASES = {
  orders: 'orders-fulfill',
  warehouse: 'orders-fulfill',
  video: 'content-koc',
  koc: 'content-koc',
  tax: 'finance-law',
  'pnl-ledger': 'finance-law',
  aftersales: 'finance-law',
  catalog: 'sourcing',
  playbooks: 'finance-law'
};

const SUB_ALIASES = {
  orders: 'orders-cod',
  warehouse: 'warehouse-gps',
  ledger: 'warehouse-gps',
  video: 'video-studio',
  koc: 'koc-affiliate',
  tax: 'tax-pnl',
  'pnl-ledger': 'tax-pnl',
  aftersales: 'after-sales',
  catalog: 'suppliers'
};

function SubbarExports({ activeTab, subView, onOpenTt78, notify }) {
  const { exportConfig } = useVinaPageExportContext();
  const [busyType, setBusyType] = useState(null);
  const showTt78 = activeTab === 'finance-law' || activeTab === 'nd117-tax' || (activeTab === 'orders-fulfill' && subView === 'orders-cod');
  const hasExcel = Boolean(exportConfig?.onExportExcel);
  const hasPdf = Boolean(exportConfig?.onExportPdf);
  if (!hasExcel && !hasPdf && !showTt78) return null;

  async function triggerExport(kind) {
    const fn = kind === 'excel' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf;
    if (!fn || busyType) return;
    setBusyType(kind);
    try {
      const res = await fn();
      if (res?.filename) notify?.(`Đã tải xuống ${res.filename}`, 'ok');
    } catch (err) {
      notify?.(err?.message || 'Không thể xuất báo cáo.', 'err');
    } finally {
      setBusyType(null);
    }
  }

  return (
    <>
      {hasExcel && (
        <button type="button" className="btn ghost xs" disabled={Boolean(busyType)} onClick={() => triggerExport('excel')}>
          <Icon name={busyType === 'excel' ? 'refresh' : 'fileSpreadsheet'} size={13} />
          <span>{busyType === 'excel' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}</span>
        </button>
      )}
      {hasPdf && (
        <button type="button" className="btn ghost xs" disabled={Boolean(busyType)} onClick={() => triggerExport('pdf')}>
          <Icon name={busyType === 'pdf' ? 'refresh' : 'printer'} size={13} />
          <span>{busyType === 'pdf' ? 'Đang xuất...' : 'In / Tải PDF'}</span>
        </button>
      )}
      {showTt78 && (
        <button type="button" className="btn ghost xs" onClick={onOpenTt78}>
          <Icon name="shieldCheck" size={13} />
          <span>XML TT78 / Hilo</span>
        </button>
      )}
    </>
  );
}

function AppShell() {
  const isVerifyPath = typeof window !== 'undefined' && window.location.pathname.toLowerCase().startsWith('/verify');
  const isNd117Path = typeof window !== 'undefined' && window.location.pathname.toLowerCase().startsWith('/nd117-tax');
  const initialVerifyCode = typeof window !== 'undefined' ? (new URLSearchParams(window.location.search).get('code') || '') : '';
  const initialSnapshotToken = typeof window !== 'undefined' ? (new URLSearchParams(window.location.search).get('snapshot') || '') : '';
  const [activeTab, setActiveTab] = useState(isVerifyPath ? 'finance-law' : isNd117Path ? 'nd117-tax' : 'overview');
  const [subView, setSubView] = useState(isVerifyPath ? 'verify-qr' : isNd117Path ? 'nd117-tax' : 'command-center');
  const [navContext, setNavContext] = useState({
    ledgerSubTab: 'overview',
    afterSalesTab: 'tickets',
    batchId: null,
    masterKey: 'products',
    reportKey: 'revenue-pnl',
    nonce: 0
  });
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [accessModalOpen, setAccessModalOpen] = useState(false);
  const [cmdOpen, setCmdOpen] = useState(false);
  const [tt78ModalOpen, setTt78ModalOpen] = useState(false);
  const [pulseHeaderModalOpen, setPulseHeaderModalOpen] = useState(false);
  const [sharedSnapshotToken, setSharedSnapshotToken] = useState(initialSnapshotToken);
  const [tt78Batch, setTt78Batch] = useState({ id: 1, batchCode: 'LOT-202611-001', skuCode: 'OFF-LIGHTBAR-PRO', productName: 'Đèn treo màn hình chống chói' });
  const [toasts, setToasts] = useState([]);
  const [health, setHealth] = useState({
    provider: 'SQLite',
    dbConnected: true,
    dbReady: true,
    skuCount: 120,
    workflowCount: 6
  });
  const [sharedOffers, setSharedOffers] = useState([]);
  const [liveCnyRate, setLiveCnyRate] = useState(3550);
  const [videoSkuCode, setVideoSkuCode] = useState('');
  const [isAuthenticated, setIsAuthenticated] = useState(false);

  const notify = useCallback((message, type = 'ok') => {
    const id = `${Date.now()}-${Math.random()}`;
    setToasts((prev) => [...prev, { id, message, type }]);
    setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 4500);
  }, []);

  const dismissToast = useCallback((id) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const refreshHealthAndCatalog = useCallback(async () => {
    try {
      const [h, sup] = await Promise.all([
        api.health().catch(() => null),
        api.getSourcingSuppliers().catch(() => null)
      ]);
      if (h) setHealth(h);
      if (sup?.options?.cnyRate) {
        setLiveCnyRate(Number(sup.options.cnyRate) || 3550);
      }
      if (Array.isArray(sup?.items) && sup.items.length > 0) {
        setSharedOffers(sup.items);
      }
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
  }, []);

  // Boot: health check + background 120-SKU catalog cache with 24x warmup retry
  useEffect(() => {
    let cancelled = false;
    let healthTimer = null;
    let catalogTimer = null;

    async function pollHealth(attempt = 0) {
      if (cancelled) return;
      try {
        const h = await api.health();
        if (cancelled) return;
        if (h) setHealth(h);
        if (h?.dbReady === true) return;
      } catch {
        if (cancelled) return;
      }
      if (attempt < MAX_WARMUP_RETRIES) {
        healthTimer = setTimeout(() => pollHealth(attempt + 1), WARMUP_DELAY_MS);
      }
    }

    async function fetchCatalog(attempt = 0) {
      if (cancelled) return;
      try {
        const res = await api.getSourcingSuppliers();
        if (cancelled) return;
        if (res?.options?.cnyRate) {
          setLiveCnyRate(Number(res.options.cnyRate) || 3550);
        }
        if (Array.isArray(res?.items) && res.items.length > 0) {
          setSharedOffers(res.items);
        }
        if (res?.warmingUp === true && attempt < MAX_WARMUP_RETRIES) {
          catalogTimer = setTimeout(() => fetchCatalog(attempt + 1), WARMUP_DELAY_MS);
        }
      } catch (err) {
        if (cancelled) return;
        const msg = String(err?.message || '');
        if (err?.status === 401 || msg.includes('401') || msg.includes('Unauthorized')) return;
        if (attempt < MAX_WARMUP_RETRIES) {
          catalogTimer = setTimeout(() => fetchCatalog(attempt + 1), WARMUP_DELAY_MS);
        }
      }
    }

    fetch('/api/auth/session', { credentials: 'same-origin' })
      .then((r) => (r.ok ? r.json() : null))
      .then((s) => { if (!cancelled) setIsAuthenticated(Boolean(s?.authenticated)); })
      .catch(() => {});
    pollHealth(0);
    fetchCatalog(0);

    return () => {
      cancelled = true;
      if (healthTimer) clearTimeout(healthTimer);
      if (catalogTimer) clearTimeout(catalogTimer);
    };
  }, []);

  // Global Ctrl+K / Cmd+K shortcut for Command Palette + /nd117-tax browser history sync
  useEffect(() => {
    function onKeyDown(e) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdOpen((v) => !v);
      }
    }
    function onPopState(e) {
      const p = window.location.pathname.toLowerCase();
      if (p.startsWith('/nd117-tax')) {
        setActiveTab('nd117-tax');
        setSubView('nd117-tax');
      } else if (p.startsWith('/verify')) {
        setActiveTab('finance-law');
        setSubView('verify-qr');
      } else if (e?.state?.tab && e?.state?.sub) {
        setActiveTab(e.state.tab);
        setSubView(e.state.sub);
      } else {
        setActiveTab('overview');
        setSubView('command-center');
      }
    }
    window.addEventListener('keydown', onKeyDown);
    window.addEventListener('popstate', onPopState);
    return () => {
      window.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('popstate', onPopState);
    };
  }, []);

  const subMenus = useMemo(() => ({
    overview: {
      title: 'Bản đồ Luồng Nghiệp vụ',
      items: [
        { id: 'command-center', label: 'Luồng Vận hành 6 Bước', iconName: 'gitBranch' }
      ]
    },
    masters: {
      title: 'Danh mục Master (10)',
      items: [
        { id: 'products', label: '01. Vật phẩm / SKU & Biến thể', iconName: 'layers' },
        { id: 'categories', label: '02. Ngành hàng & Phí 2026', iconName: 'tag' },
        { id: 'suppliers', label: '03. Xưởng 1688 / Taobao / VN', iconName: 'store' },
        { id: 'warehouses', label: '04. Kho bãi & ĐVVC', iconName: 'package' },
        { id: 'channels', label: '05. Kênh bán & Gian hàng', iconName: 'globe' },
        { id: 'customers', label: '06. Khách hàng & Blacklist COD', iconName: 'users' },
        { id: 'koc-creators', label: '07. Hồ sơ KOC / Affiliate', iconName: 'star' },
        { id: 'price-combos', label: '08. Bảng giá & Combo AOV', iconName: 'calculator' },
        { id: 'tax-fx-rules', label: '09. Biểu thuế 2026 & Tỷ giá', iconName: 'shieldCheck' },
        { id: 'return-sla-templates', label: '10. Lý do Hoàn, SLA & ZNS', iconName: 'mail' }
      ]
    },
    reports: {
      title: 'Báo cáo & BI Pulse',
      items: [
        { id: 'revenue-pnl', label: '01. Doanh thu & Net P&L', iconName: 'barChart' },
        { id: 'sku-profitability', label: '02. Hiệu quả SKU 5 Kênh', iconName: 'trendingUp' },
        { id: 'inventory-aging', label: '03. Nhập-Xuất-Tồn & Tuổi tồn', iconName: 'package' },
        { id: 'cod-fulfillment', label: '04. Giao nhận & Hoàn COD', iconName: 'shoppingBag' },
        { id: 'cashflow-reconciliation', label: '05. Dòng tiền & Đối soát', iconName: 'wallet' },
        { id: 'marketing-koc-roas', label: '06. Ads, Video & KOC ROAS', iconName: 'play' },
        { id: 'tax-tt78-register', label: '07. Thuế 2026 & HĐĐT TT78', iconName: 'shieldCheck' },
        { id: 'after-sales-quality', label: '08. Bảo hành & Lỗi Xưởng', iconName: 'award' },
        { id: 'pulse-alerts', label: '09. Lịch Pulse & Cảnh báo BI', iconName: 'zap' }
      ]
    },
    sourcing: {
      title: 'Nguồn hàng & Quét Live',
      items: [
        { id: 'suppliers', label: 'NCC 1688 & Mạnh/Yếu', iconName: 'store', count: sharedOffers.length || 120 },
        { id: 'scanner', label: 'Job Quét Live & Tin TMĐT', iconName: 'zap' },
        { id: 'arbitrage', label: 'Phá vỡ Giá vốn & 15 Ngành', iconName: 'trendingUp' },
        { id: 'channel-listings', label: 'Niêm yết Đa sàn & Margin Guard', iconName: 'layers' }
      ]
    },
    workflows: {
      title: 'Workflow Dropshipping',
      items: [
        { id: 'builder', label: 'Trình Dựng & Chạy Workflow', iconName: 'gitBranch', count: health.workflowCount || 6 },
        { id: 'validation-14d', label: 'Kế hoạch Test Mẫu 14 Ngày', iconName: 'listChecks' }
      ]
    },
    'orders-fulfill': {
      title: 'Đơn hàng, COD & Kho',
      items: [
        { id: 'orders-cod', label: 'Đơn hàng & Chống bom COD', iconName: 'shoppingBag' },
        { id: 'warehouse-gps', label: 'Kho vận, Lô hàng & Bản đồ GPS', iconName: 'package' },
        { id: 'oms-deep', label: 'OMS 15 Trạng thái & Giải cứu COD', iconName: 'zap' },
        { id: 'procurement-po', label: 'Thu mua PO & Gom kiện TQ-VN', iconName: 'store' },
        { id: 'wms-deep', label: 'WMS Wave Pick / Scan-to-Pack / QC Hoàn', iconName: 'listChecks' },
        { id: 'rma-debit', label: 'RMA 9 Bước & Đòi Xưởng 1688', iconName: 'award' }
      ]
    },
    'content-koc': {
      title: 'Video Studio & KOC',
      items: [
        { id: 'video-studio', label: 'Kịch bản & Render Video .webm', iconName: 'play' },
        { id: 'koc-affiliate', label: 'Booking KOC & Thuế 7%/10%', iconName: 'users' }
      ]
    },
    'finance-law': {
      title: 'Thuế 2026, CSKH & Luật',
      items: [
        { id: 'tax-pnl', label: 'P&L, 7 Chế độ Thuế & Kế toán', iconName: 'calculator' },
        { id: 'nd117-tax', label: 'Thuế TMĐT NĐ 117/2025 (Sàn khấu trừ)', iconName: 'calculator' },
        { id: 'after-sales', label: 'CSKH, Bảo hành & Nhãn NĐ 43', iconName: 'award' },
        { id: 'playbooks', label: '12 Playbook Luật & 35 App', iconName: 'shieldCheck', count: 12 },
        { id: 'reconcile-cashflow', label: 'Đối soát 3 Chiều & Dòng tiền 6 Hũ', iconName: 'wallet' },
        { id: 'tt78-auto', label: 'Tự động TT78 & 04/SS', iconName: 'stickyNote' },
        { id: 'verify-qr', label: 'Tra cứu Bảo hành QR (/verify)', iconName: 'search' },
        { id: 'workspace-gov', label: 'Quản trị Shop, RBAC & Rules', fullLabel: 'Quản trị Shop (Onboarding, RBAC 6 Vai trò, Rules If-Then & Exception Inbox)', iconName: 'sliders' }
      ]
    },
    'nd117-tax': {
      title: 'Thuế TMĐT NĐ 117/2025',
      items: [
        { id: 'nd117-tax', label: 'Thuế TMĐT NĐ 117', iconName: 'calculator' }
      ]
    }
  }), [sharedOffers.length, health.workflowCount]);

  const skyGroups = useMemo(() => (
    TOP_TABS.map((t) => {
      const items = (subMenus[t.id]?.items || []).map((item) => ({
        id: `${t.id}:${item.id}`,
        tabId: t.id,
        subId: item.id,
        label: item.label,
        badge: item.count
      }));
      return {
        id: t.id,
        label: t.label,
        direct: t.id === 'overview' || t.id === 'nd117-tax',
        items
      };
    })
  ), [subMenus]);

  const handleOpenTopbarTt78 = useCallback(async () => {
    setTt78ModalOpen(true);
    try {
      const res = await api.getLedgerBatches({});
      const first = Array.isArray(res?.items) ? res.items[0] : null;
      if (first?.id) {
        setTt78Batch({
          id: first.id,
          batchCode: first.batchCode || `#${first.id}`,
          skuCode: first.skuCode || '',
          productName: first.productName || ''
        });
      }
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
  }, []);

  const handleNavigate = useCallback((tabId, subId, opts = {}) => {
    const rawTab = String(tabId || 'overview');
    const aliasedTab = TAB_ALIASES[rawTab];
    const resolvedTab = subMenus[rawTab]
      ? rawTab
      : aliasedTab && subMenus[aliasedTab]
        ? aliasedTab
        : 'overview';

    const impliedSub = !subId && aliasedTab ? (SUB_ALIASES[rawTab] || (rawTab === 'playbooks' ? 'playbooks' : null)) : null;
    const rawSub = subId || impliedSub;
    const mappedSub = rawSub ? (SUB_ALIASES[rawSub] || rawSub) : null;
    const validItems = subMenus[resolvedTab]?.items || [];
    const defaultSub = validItems[0]?.id || 'command-center';
    const resolvedSub = mappedSub && validItems.some((item) => item.id === mappedSub)
      ? mappedSub
      : defaultSub;

    setActiveTab(resolvedTab);
    setSubView(resolvedSub);
    setMobileNavOpen(false);

    if (typeof window !== 'undefined' && window.history?.pushState) {
      const isNd117Target = resolvedTab === 'nd117-tax' || resolvedSub === 'nd117-tax';
      const curPath = window.location.pathname.toLowerCase();
      if (isNd117Target && !curPath.startsWith('/nd117-tax')) {
        window.history.pushState({ tab: resolvedTab, sub: resolvedSub }, '', '/nd117-tax');
      } else if (!isNd117Target && curPath.startsWith('/nd117-tax')) {
        window.history.pushState({ tab: resolvedTab, sub: resolvedSub }, '', '/');
      }
    }

    const defaultLedgerSub = resolvedSub === 'tax-pnl' ? 'tax' : 'overview';
    const rawAfterSalesTab = opts?.afterSalesTab || 'tickets';
    const normalizedAfterSalesTab = rawAfterSalesTab === 'label' ? 'sublabel' : rawAfterSalesTab;

    setNavContext((prev) => ({
      ledgerSubTab: opts?.ledgerSubTab || defaultLedgerSub,
      afterSalesTab: normalizedAfterSalesTab,
      batchId: opts?.batchId ?? null,
      masterKey: resolvedTab === 'masters' ? resolvedSub : prev.masterKey,
      reportKey: resolvedTab === 'reports' ? resolvedSub : prev.reportKey,
      nonce: prev.nonce + 1
    }));
  }, [subMenus]);

  const handleOpenVideoStudio = useCallback((skuCode) => {
    setVideoSkuCode(skuCode || '');
    handleNavigate('content-koc', 'video-studio');
  }, [handleNavigate]);

  const handleSourcingSubView = useCallback((target) => {
    if (target === 'workflows') {
      handleNavigate('workflows', 'builder');
      return;
    }
    if (target === 'validation-14d') {
      handleNavigate('workflows', 'validation-14d');
      return;
    }
    handleNavigate('sourcing', target);
  }, [handleNavigate]);

  const handleLedgerSubViewNav = useCallback((target) => {
    if (target === 'playbooks') {
      handleNavigate('finance-law', 'playbooks');
      return;
    }
    if (target === 'pnl-ledger' || target === 'tax-pnl') {
      handleNavigate('finance-law', 'tax-pnl', { ledgerSubTab: 'tax' });
      return;
    }
    if (target === 'warehouse-gps') {
      handleNavigate('orders-fulfill', 'warehouse-gps', { ledgerSubTab: 'overview' });
      return;
    }
    if (target === 'overview' || target === 'warehouse' || target === 'tax' || target === 'accounting') {
      handleNavigate(activeTab, subView, { ledgerSubTab: target });
    }
  }, [activeTab, subView, handleNavigate]);

  const commands = useMemo(() => [
    {
      id: 'cmd-overview',
      label: 'Luồng Vận hành 6 Bước',
      hint: 'Luồng Nghiệp vụ',
      iconName: 'gitBranch',
      action: () => handleNavigate('overview', 'command-center')
    },
    {
      id: 'cmd-masters',
      label: 'Danh mục Master Data (10 Bảng chuẩn hóa)',
      hint: 'Master Data',
      iconName: 'layers',
      action: () => handleNavigate('masters', 'products')
    },
    {
      id: 'cmd-reports',
      label: 'Báo cáo Doanh thu, Lãi Ròng P&L & Vận hành BI (8)',
      hint: 'Báo cáo & Doanh thu',
      iconName: 'barChart',
      action: () => handleNavigate('reports', 'revenue-pnl')
    },
    {
      id: 'cmd-pulse-alerts',
      label: 'Lịch gửi Pulse BI & Cảnh báo Ngưỡng (COD/Margin/Tồn kho)',
      hint: 'Báo cáo & BI Pulse',
      iconName: 'zap',
      action: () => handleNavigate('reports', 'pulse-alerts')
    },
    {
      id: 'cmd-suppliers',
      label: 'NCC 1688 & Mạnh/Yếu (120 SKU)',
      hint: 'Nguồn hàng & Quét Live',
      iconName: 'store',
      action: () => handleNavigate('sourcing', 'suppliers')
    },
    {
      id: 'cmd-scanner',
      label: 'Job Quét Live & Tin TMĐT',
      hint: 'Nguồn hàng & Quét Live',
      iconName: 'zap',
      action: () => handleNavigate('sourcing', 'scanner')
    },
    {
      id: 'cmd-arbitrage',
      label: 'Phá vỡ Giá vốn & 15 Ngành hàng',
      hint: 'Nguồn hàng & Quét Live',
      iconName: 'trendingUp',
      action: () => handleNavigate('sourcing', 'arbitrage')
    },
    {
      id: 'cmd-wf-builder',
      label: 'Trình Dựng & Chạy Workflow Dropshipping',
      hint: 'Workflow Dropship',
      iconName: 'gitBranch',
      action: () => handleNavigate('workflows', 'builder')
    },
    {
      id: 'cmd-wf-14d',
      label: 'Kế hoạch Test Mẫu 14 Ngày',
      hint: 'Workflow Dropship',
      iconName: 'listChecks',
      action: () => handleNavigate('workflows', 'validation-14d')
    },
    {
      id: 'cmd-orders-cod',
      label: 'Đơn hàng & Chống bom COD',
      hint: 'Đơn hàng, COD & Kho',
      iconName: 'shoppingBag',
      action: () => handleNavigate('orders-fulfill', 'orders-cod')
    },
    {
      id: 'cmd-warehouse-gps',
      label: 'Kho vận, Lô hàng & Bản đồ GPS TQ-VN',
      hint: 'Đơn hàng, COD & Kho',
      iconName: 'package',
      action: () => handleNavigate('orders-fulfill', 'warehouse-gps')
    },
    {
      id: 'cmd-video-studio',
      label: 'Studio Kịch bản & Render Video 9:16 (.webm)',
      hint: 'Video Studio & KOC',
      iconName: 'play',
      action: () => handleNavigate('content-koc', 'video-studio')
    },
    {
      id: 'cmd-koc',
      label: 'Booking KOC & Thuế Khấu trừ 7% / 10%',
      hint: 'Video Studio & KOC',
      iconName: 'users',
      action: () => handleNavigate('content-koc', 'koc-affiliate')
    },
    {
      id: 'cmd-tax-pnl',
      label: 'P&L, 7 Chế độ Thuế 2026 & Kế toán kép',
      hint: 'Thuế 2026, CSKH & Luật',
      iconName: 'calculator',
      action: () => handleNavigate('finance-law', 'tax-pnl')
    },
    {
      id: 'cmd-after-sales',
      label: 'CSKH, Bảo hành & Nhãn phụ NĐ 43',
      hint: 'Thuế 2026, CSKH & Luật',
      iconName: 'award',
      action: () => handleNavigate('finance-law', 'after-sales')
    },
    {
      id: 'cmd-playbooks',
      label: '12 Playbook Luật 2026 & Danh bạ 35 App',
      hint: 'Thuế 2026, CSKH & Luật',
      iconName: 'shieldCheck',
      action: () => handleNavigate('finance-law', 'playbooks')
    },
    {
      id: 'cmd-nd117-tax',
      label: 'Thuế TMĐT NĐ 117/2025 — Sàn Khấu trừ Thay & Đối soát CTKT',
      hint: 'Thuế TMĐT NĐ 117',
      iconName: 'calculator',
      action: () => handleNavigate('nd117-tax', 'nd117-tax')
    }
  ], [handleNavigate]);

  const activeMenu = subMenus[activeTab] || subMenus.overview;
  const activeTabLabel = TOP_TABS.find((t) => t.id === activeTab)?.label || 'Luồng Nghiệp vụ';
  const activeSubLabel = activeMenu.items.find((i) => i.id === subView)?.label || activeMenu.items[0]?.label;

  return (
    <VinaPageExportProvider>
      <div className="vsky-shell">
        <VinaRowDetailHost />
        <VinaSkyTopbar
          brandName="DropshipOps VN"
          brandMark="DS"
          showAppSwitcher={false}
          publicNav
          onBrandClick={() => handleNavigate('overview', 'command-center')}
          groups={skyGroups}
          activeKey={`${activeTab}:${subView}`}
          onNavigate={(it) => handleNavigate(it.tabId, it.subId)}
          rightSlot={
            <>
              <VinaNotifBell />
              <VinaLanguageSwitcher />
              <button
                type="button"
                className="vsky-ops-btn ops-hide-xs"
                onClick={() => setPulseHeaderModalOpen(true)}
                title="Đăng ký nhận Báo cáo Pulse định kỳ & Cảnh báo Ngưỡng BI"
              >
                <Bell size={14} strokeWidth={1.85} aria-hidden="true" />
                <span className="ops-hide-xs">Pulse BI</span>
              </button>
              <span className="vsky-ops-pill ops-hide-xs" title="Cổng mở công khai — không cần đăng nhập">
                <Globe size={14} strokeWidth={1.85} aria-hidden="true" />
                <span className="ops-hide-xs">100% Public</span>
              </span>
              <button
                type="button"
                className="vsky-ops-btn primary"
                onClick={() => setAccessModalOpen(true)}
                title="Đăng ký Workspace Public & Quản lý Đồng thuận NĐ 13/2023"
              >
                <ShieldCheck size={14} strokeWidth={1.85} aria-hidden="true" />
                <span className="ops-hide-xs">Đăng ký Shop</span>
              </button>
              <button
                type="button"
                className="vsky-ops-btn"
                onClick={() => setCmdOpen(true)}
                title="Mở bảng lệnh nhanh (Ctrl+K)"
              >
                <Search size={14} strokeWidth={1.85} aria-hidden="true" />
                <span className="ops-hide-xs">Tìm nhanh</span>
                <span className="vsky-ops-kbd">Ctrl+K</span>
              </button>
            </>
          }
        />

        <main className="vsky-main">
          <div className="ops-subbar">
            <div className="breadcrumb">
              <span>{activeTabLabel}</span>
              <span>/</span>
              <strong>{activeSubLabel}</strong>
            </div>
            <div className="row" style={{ flexWrap: 'wrap', gap: 6 }}>
              <SubbarExports activeTab={activeTab} subView={subView} onOpenTt78={handleOpenTopbarTt78} notify={notify} />
              <span className={`badge ${health.dbConnected && health.dbReady !== false ? 'primary' : 'warning'}`}>
                <span className="dot-live" />
                <span>{health.dbConnected && health.dbReady !== false ? 'Dữ liệu sẵn sàng' : 'Đang nạp dữ liệu'}</span>
              </span>
              <button type="button" className="btn ghost xs" onClick={refreshHealthAndCatalog}>
                <Icon name="refresh" size={13} />
                <span>Đồng bộ 120 SKU</span>
              </button>
            </div>
          </div>

          <div className="content-body">
            {activeTab === 'overview' && (
              <OverviewPage
                subView={subView}
                onSelectSubView={(nextSub) => handleNavigate('overview', nextSub)}
                onNavigate={handleNavigate}
                notify={notify}
                health={health}
                sharedOffers={sharedOffers}
              />
            )}

            {activeTab === 'masters' && (
              <MasterDataHubPage
                initialMasterKey={navContext.masterKey || subView || 'products'}
                notify={notify}
              />
            )}

            {activeTab === 'reports' && subView === 'pulse-alerts' && (
              <PulseSubscriptionsPage notify={notify} />
            )}

            {activeTab === 'reports' && subView !== 'pulse-alerts' && (
              <ReportsAnalyticsHubPage
                initialReportKey={navContext.reportKey || subView || 'revenue-pnl'}
                onNavigate={handleNavigate}
                notify={notify}
              />
            )}

            {activeTab === 'sourcing' && subView !== 'channel-listings' && (
              <SourcingHubPage
                subView={subView}
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                onOffersLoaded={setSharedOffers}
                cnyRate={liveCnyRate}
                onSelectSubView={handleSourcingSubView}
                onNavigate={handleNavigate}
                onOpenVideoStudio={handleOpenVideoStudio}
                isAuthenticated={isAuthenticated}
                notify={notify}
              />
            )}

            {activeTab === 'sourcing' && subView === 'channel-listings' && (
              <ChannelListingsMarginPage notify={notify} />
            )}

            {activeTab === 'workflows' && subView === 'validation-14d' && (
              <SourcingHubPage
                subView="validation-14d"
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                onOffersLoaded={setSharedOffers}
                cnyRate={liveCnyRate}
                onSelectSubView={handleSourcingSubView}
                onNavigate={handleNavigate}
                onOpenVideoStudio={handleOpenVideoStudio}
                isAuthenticated={isAuthenticated}
                notify={notify}
              />
            )}

            {activeTab === 'workflows' && subView !== 'validation-14d' && (
              <WorkflowBuilderPage
                subView={subView}
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                cnyRate={liveCnyRate}
                onSelectSubView={(nextSub) => handleNavigate('workflows', nextSub)}
                onNavigate={handleNavigate}
                notify={notify}
              />
            )}

            {activeTab === 'orders-fulfill' && subView === 'orders-cod' && (
              <OrdersCodPage
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                onNavigate={handleNavigate}
                notify={notify}
              />
            )}

            {activeTab === 'orders-fulfill' && subView === 'warehouse-gps' && (
              <ShipmentLedgerView
                key={`ledger-warehouse-${navContext.ledgerSubTab || 'overview'}-${navContext.nonce}`}
                initialSubTab={navContext.ledgerSubTab || 'overview'}
                initialBatchId={navContext.batchId}
                notify={notify}
                onNavigateSubView={handleLedgerSubViewNav}
                onSelectSubView={handleLedgerSubViewNav}
                onNavigate={handleNavigate}
              />
            )}

            {activeTab === 'orders-fulfill' && subView === 'oms-deep' && (
              <OmsDeepWorkspacePage notify={notify} />
            )}

            {activeTab === 'orders-fulfill' && subView === 'procurement-po' && (
              <ProcurementPoPage notify={notify} />
            )}

            {activeTab === 'orders-fulfill' && subView === 'wms-deep' && (
              <WmsDeepPage notify={notify} />
            )}

            {activeTab === 'orders-fulfill' && subView === 'rma-debit' && (
              <RmaDebitNotesPage notify={notify} onNavigate={handleNavigate} />
            )}

            {activeTab === 'content-koc' && subView === 'video-studio' && (
              <VideoRenderStudioView
                offers={sharedOffers}
                initialSkuCode={videoSkuCode}
                cnyRate={liveCnyRate}
                isAuthenticated={isAuthenticated}
                notify={notify}
              />
            )}

            {activeTab === 'content-koc' && subView === 'koc-affiliate' && (
              <KocAffiliatePage
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                onNavigate={handleNavigate}
                notify={notify}
              />
            )}

            {activeTab === 'finance-law' && subView === 'tax-pnl' && (
              <ShipmentLedgerView
                key={`ledger-tax-${navContext.ledgerSubTab || 'tax'}-${navContext.nonce}`}
                initialSubTab={subView === 'tax-pnl' ? (navContext.ledgerSubTab || 'tax') : (navContext.ledgerSubTab || 'overview')}
                initialBatchId={navContext.batchId}
                notify={notify}
                onNavigateSubView={handleLedgerSubViewNav}
                onSelectSubView={handleLedgerSubViewNav}
                onNavigate={handleNavigate}
              />
            )}

            {activeTab === 'finance-law' && subView === 'after-sales' && (
              <AfterSalesPage
                key={`aftersales-${navContext.afterSalesTab || 'tickets'}-${navContext.nonce}`}
                offers={sharedOffers}
                sharedOffers={sharedOffers}
                initialTab={navContext.afterSalesTab || 'tickets'}
                onNavigate={handleNavigate}
                notify={notify}
              />
            )}

            {activeTab === 'finance-law' && subView === 'playbooks' && (
              <PlaybooksEcosystemView
                notify={notify}
                onNavigateSubView={handleLedgerSubViewNav}
                onSelectSubView={handleLedgerSubViewNav}
                onNavigate={handleNavigate}
              />
            )}

            {activeTab === 'finance-law' && subView === 'reconcile-cashflow' && (
              <ReconcileCashflowPage notify={notify} />
            )}

            {activeTab === 'finance-law' && subView === 'tt78-auto' && (
              <Tt78AutoQueuePage notify={notify} />
            )}

            {activeTab === 'finance-law' && subView === 'verify-qr' && (
              <PublicVerifyPage notify={notify} initialCode={initialVerifyCode} />
            )}

            {activeTab === 'finance-law' && subView === 'workspace-gov' && (
              <WorkspaceGovernancePage notify={notify} />
            )}

            {(activeTab === 'nd117-tax' || (activeTab === 'finance-law' && subView === 'nd117-tax')) && (
              <Nd117TaxPage notify={notify} />
            )}
          </div>
        </main>

      <CommandPalette
        open={cmdOpen}
        onClose={() => setCmdOpen(false)}
        commands={commands}
      />

      <PublicAccessModal
        open={accessModalOpen}
        onClose={() => setAccessModalOpen(false)}
        notify={notify}
      />

      <SubscribePulseModal
        open={pulseHeaderModalOpen}
        onClose={() => setPulseHeaderModalOpen(false)}
        defaultReportKey={activeTab === 'reports' && subView !== 'pulse-alerts' ? subView : 'revenue-pnl'}
        onOpenFullHub={() => handleNavigate('reports', 'pulse-alerts')}
        notify={notify}
      />

      <SnapshotViewerModal
        open={Boolean(sharedSnapshotToken)}
        token={sharedSnapshotToken}
        onClose={() => {
          setSharedSnapshotToken('');
          if (typeof window !== 'undefined' && window.history?.replaceState && window.location.search.includes('snapshot=')) {
            window.history.replaceState({}, '', window.location.pathname || '/');
          }
        }}
      />

      <Tt78XmlPreviewModal
        open={tt78ModalOpen}
        onClose={() => setTt78ModalOpen(false)}
        title={`HĐĐT TT78 2.1.0 & Payload Hilo · Lô ${tt78Batch.batchCode || `#${tt78Batch.id}`}`}
        subtitle={`${tt78Batch.skuCode || ''} · ${tt78Batch.productName || ''}`}
        previewKey={`topbar-batch-${tt78Batch.id}`}
        loadPreview={() => api.export.batchTt78Preview(tt78Batch.id)}
        downloadUrl={() => api.export.batchTt78XmlUrl(tt78Batch.id)}
        fallbackFilename={`DropshipOpsVN-TT78-Hilo-${tt78Batch.batchCode || tt78Batch.id}.xml`}
        notify={notify}
      />

      <Toast toasts={toasts} onDismiss={dismissToast} />

      <VinaCopilotDrawer
        botName="DropshipCopilot"
        roleLabel="Chủ shop Public · Sourcing · Vận hành · KOC"
        suggestedPrompts={[
          'Tìm top SKU 1688 biên ròng cao nhất không bẫy giá',
          'Tính lãi ròng và thuế 2026 giá bán 299k giá vốn 110k kênh TikTok Shop',
          'Danh sách đơn hàng rủi ro bom COD cao cần xử lý',
          'Tổng hợp dòng tiền 6 hũ và runway 30 ngày',
          'Tạo nháp PO nhập 100 cái SKU OFF-LIGHTBAR-PRO'
        ]}
        welcomeMessage="Xin chào! Tôi là DropshipCopilot — trợ lý AI vận hành Dropshipping VN. Tôi có thể tìm SKU 1688 biên ròng cao, tính lãi ròng & thuế 2026 (Shopee/TikTok), lọc đơn bom hàng COD, xem dòng tiền 6 hũ hoặc lập PO nhập hàng nháp (qua Thẻ Xác Nhận)."
        onActionConfirmed={() => refreshHealthAndCatalog()}
      />
      </div>
    </VinaPageExportProvider>
  );
}

// Cổng Public DropshipOpsVN: vào thẳng giao diện vận hành công khai không bắt đăng nhập (vẫn hỗ trợ đăng nhập tùy chọn trên topbar).
export default function App() {
  return <AppShell />;
}
