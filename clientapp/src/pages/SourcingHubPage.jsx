import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import SkuAnalysis360Drawer from '../components/sourcing/SkuAnalysis360Drawer';
import KpiCard from '../components/KpiCard';
import PaginationBar from '../components/PaginationBar';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../api/client';
import { safeHttpUrl } from '../utils/safety';
import { useVinaPageExport } from '../vinacore-ui';

const CATEGORIES = [
  'Tất cả',
  'Vật dụng văn phòng',
  'Công nghệ & Desk Setup',
  'Gia dụng thông minh',
  'Chăm sóc cá nhân',
  'Phụ kiện Ô tô & Du lịch',
  'Thú cưng & Học tập',
  'Mẹ & Bé',
  'Sức khỏe & Thể thao',
  'Thời trang & Phụ kiện (Không size)',
  'Smart Home & Decor',
  'Cắm trại & Outdoor',
  'Dụng cụ DIY & Sửa chữa',
  'Thiết bị Livestream & Creator',
  'Quà tặng Doanh nghiệp B2B',
  'Đồ chơi Giáo dục & STEM'
];

const PLATFORMS = ['Tất cả', '1688', 'TikTok Shop VN', 'Tổng kho VN'];
const VERDICTS = ['Tất cả', 'NÊN LÀM', 'COMBO / GOM LÔ', 'LOẠI'];
const SORTS = [
  { id: 'cheapest', label: 'Giá vốn rẻ nhất' },
  { id: 'margin', label: 'Biên lãi cao nhất' },
  { id: 'trust', label: 'Uy tín cao nhất' },
  { id: 'price_multiple', label: 'Hệ số giá cao nhất' }
];

const TEST_14D_STORAGE_KEY = 'dropshipopsvn.sourcing.test14d.v1';
const MAX_WARMUP_RETRIES = 24;
const MAX_TRANSIENT_RETRIES = 6;
const WARMUP_RETRY_DELAY_MS = 2500;

const CSV_HEADER_LINE =
  'SkuCode,ProductName,Category,SourcePlatform,SupplierName,FactoryPriceCny,DomesticCnShipCny,LocalWholesaleVnd,WeightKg,MarketPriceTikTokVn,TargetSalePriceVnd,SourceUrl';

const CSV_SAMPLE_LINES = `${CSV_HEADER_LINE}
DESK-LAMP-MAG,Đèn kẹp màn hình chống chói từ tính USB,Công nghệ & Desk Setup,1688,Xưởng Chiếu sáng Thâm Quyến,32,4,0,0.42,329000,369000,https://s.1688.com
HOME-VAC-MINI,Máy hút bụi cầm tay không dây 12000Pa,Gia dụng thông minh,1688,Xưởng Gia dụng Ninh Ba,38,5,0,0.48,349000,399000,https://s.1688.com`;

const TEST_14D_PHASES = [
  {
    id: 'phase-1',
    days: 'Ngày 1 - 3',
    title: 'Nhập mẫu & Dựng nội dung Hook 3 giây',
    badge: 'Khởi động vốn nhỏ',
    steps: [
      { id: 'd1-select', text: 'Chốt 3-5 mã Winner có Landed Cost <= 1/2.5 giá bán và trọng lượng < 600g (ưu tiên 2 mã Desk Setup + 2 mã ngách nhẹ).' },
      { id: 'd2-sample', text: 'Đặt mỗi mã 2-5 mẫu test từ Tổng kho VN (nếu có sẵn) hoặc tiểu ngạch 1688 (vốn mẫu < 2.5 triệu đồng).' },
      { id: 'd3-video', text: 'Quay 3 góc video cận cảnh giải quyết nỗi đau (theo kịch bản 9:16), không đọc thông số khô khan.' }
    ]
  },
  {
    id: 'phase-2',
    days: 'Ngày 4 - 7',
    title: 'Micro-Test TikTok Video & KOC Affiliate',
    badge: 'Đo nhu cầu thật',
    steps: [
      { id: 'd4-post', text: 'Đăng 6-9 video ngắn organic + gắn giỏ hàng TikTok Shop kiểm tra tỷ lệ giữ chân 3 giây đầu (>35%).' },
      { id: 'd5-koc', text: 'Gửi mẫu cho 8-10 micro-KOC (10k-50k follow) chạy hoa hồng Affiliate 14% để lấy tín hiệu đơn tự nhiên.' },
      { id: 'd6-ctr', text: 'Đo CTR (mục tiêu >= 2.5%) và tỷ lệ nhấn mua; loại ngay mã không có bình luận hỏi giá sau 72h.' }
    ]
  },
  {
    id: 'phase-3',
    days: 'Ngày 8 - 10',
    title: 'Kiểm toán COD, Tỷ lệ Hoàn & Lãi Ròng thực',
    badge: 'Lọc rủi ro hoàn đơn',
    steps: [
      { id: 'd8-confirm', text: 'Kích hoạt ZNS / gọi xác nhận đơn hàng giá trị > 250k và chấm điểm SĐT bom hàng trước khi giao ĐVVC.' },
      { id: 'd9-vietqr', text: 'Tặng voucher giảm 10k-15k khi thanh toán trước qua VietQR để kéo tỷ lệ hoàn COD xuống dưới 12%.' },
      { id: 'd10-audit', text: 'Đối soát chi phí Ads + phí sàn 14% + phí hoàn 28k/đơn hoàn; giữ lại mã có biên ròng thực >= 15%.' }
    ]
  },
  {
    id: 'phase-4',
    days: 'Ngày 11 - 14',
    title: 'Scale Lô >500kg & Fulfillment HN/HCM',
    badge: 'Mở rộng biên lãi',
    steps: [
      { id: 'd11-oem', text: 'Đàm phán trực tiếp xưởng Đầu Trâu qua WeChat/1688: lấy bản OEM trắng hoặc khắc laser logo, giảm 10-15% giá xưởng.' },
      { id: 'd12-bulk', text: 'Chuyển sang gom lô >500kg / ghép cont C/O Form E (cước 16k-18k/kg) cho Top 2 SKU thắng để hạ đáy Landed Cost.' },
      { id: 'd14-fulfill', text: 'Nhập tồn kho tại HN/HCM đảm bảo SLA giao ĐVVC < 24h trên sàn và đồng bộ quy trình vận hành.' }
    ]
  }
];

const COST_DOWN_CARDS = [
  {
    id: 'oem',
    title: '1. Đàm phán OEM trắng qua WeChat / 1688',
    tag: 'Giảm 10% - 15% giá xưởng',
    icon: 'award',
    desc: 'Liên hệ xưởng cấp 2/Đầu Trâu, bỏ bao bì màu thương hiệu Trung Quốc sang hộp kraft trơn OEM trắng hoặc khắc laser logo riêng từ MOQ 50.',
    actionLabel: 'Lọc xưởng Đầu Trâu 1688',
    filterPlatform: '1688'
  },
  {
    id: 'bulk',
    title: '2. Gom lô >500kg & Ghép Cont C/O Form E',
    tag: 'Cước 30k -> 16k-18k/kg',
    icon: 'layers',
    desc: 'Cắt phí mua hộ xuống 1%, chia ship nội địa TQ về 1.5 CNY/sp và đi chính ngạch ghép container để tối ưu thuế & có hóa đơn đầu vào.',
    actionLabel: 'Bật chế độ Lô >500kg',
    actionMode: 'bulk'
  },
  {
    id: 'vn-hub',
    title: '3. Tổng kho & Xưởng nội địa VN (HN / HCM)',
    tag: 'SLA <24h, thắng hàng nặng',
    icon: 'store',
    desc: 'Các mã nặng >1.2kg (gác chân Ergo, tay nâng màn hình, kệ gia vị thép, vali 80 bút) lấy thẳng Tổng kho VN rẻ hơn cước lẻ TQ và giao sàn kịp SLA.',
    actionLabel: 'Lọc Tổng kho VN',
    filterPlatform: 'Tổng kho VN'
  },
  {
    id: 'combo',
    title: '4. Đóng Combo / Bundle & Set Quà B2B',
    tag: 'AOV 350k - 1.2tr đ',
    icon: 'package',
    desc: 'Gộp 2-3 phụ kiện cùng xưởng thành giải pháp trọn gói hoặc Set quà doanh nghiệp in logo B2B để thoát hoàn toàn cuộc đua giá <100k trên sàn.',
    actionLabel: 'Xem mã Combo / Gom lô',
    filterVerdict: 'COMBO / GOM LÔ'
  }
];

const EMPTY_FORM = {
  skuCode: '',
  productName: '',
  category: 'Vật dụng văn phòng',
  subNiche: '',
  sourcePlatform: '1688',
  supplierName: '',
  supplierRegion: 'Thâm Quyến (Quảng Đông)',
  badgeTier: 'Đầu Trâu 1688',
  trustScore: 4.8,
  yearsInBusiness: 5,
  repeatBuyerRatePct: 38,
  moq: 5,
  factoryPriceCny: 25,
  domesticCnShipCny: 5,
  localWholesaleVnd: 0,
  weightKg: 0.35,
  marketPriceTikTokVn: 289000,
  targetSalePriceVnd: 349000,
  searchKeywordCn: '',
  sourceUrl: '',
  tikTokBenchmarkUrl: '',
  costDownStrategy: '',
  comboIdea: '',
  isRedOceanTrap: false,
  notes: ''
};

function isTransientColdStartError(err) {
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

function getSafeReturnRatePct(val) {
  if (val === '' || val === null || val === undefined) return 15;
  const num = Number(val);
  if (Number.isNaN(num) || num < 0) return 15;
  return num;
}

function escapeCsvCell(val) {
  const raw = val === null || val === undefined ? '' : String(val);
  const safe = /^[=+\-@\t\r]/.test(raw) ? `'${raw}` : raw;
  return `"${safe.replace(/"/g, '""')}"`;
}

function getVerdictBadgeClass(verdict) {
  if (verdict === 'NÊN LÀM') return 'success';
  if (verdict === 'COMBO / GOM LÔ') return 'warning';
  return 'danger';
}

function getImpactBadgeClass(impact) {
  const normalized = String(impact || '').toLowerCase();
  if (normalized.includes('cao') || normalized.includes('high') || normalized.includes('khẩn')) return 'danger';
  if (normalized.includes('trung') || normalized.includes('medium')) return 'warning';
  return 'info';
}

function getTagTone(tag) {
  const normalized = String(tag || '').toLowerCase();
  if (normalized.includes('bẫy đỏ') || normalized.includes('cảnh báo') || normalized.includes('rủi ro')) {
    return { badge: 'danger', border: '#fecaca', bg: '#fff5f5' };
  }
  if (normalized.includes('vốn rẻ') || normalized.includes('rẻ nhất')) {
    return { badge: 'info', border: '#bae6fd', bg: '#f8fcff' };
  }
  if (normalized.includes('biên cao') || normalized.includes('thắng')) {
    return { badge: 'success', border: '#a7f3d0', bg: '#f6fef9' };
  }
  return { badge: 'primary', border: 'var(--brand-border)', bg: 'var(--brand-soft)' };
}

function formatRate(val, fallback = 3550) {
  const num = Number(val);
  if (!num || Number.isNaN(num)) return `${fallback.toLocaleString('vi-VN')}đ`;
  return `${Math.round(num).toLocaleString('vi-VN')}đ`;
}

export default function SourcingHubPage({
  subView = 'suppliers',
  onSelectSubView,
  onNavigate,
  notify,
  onOpenVideoStudio,
  onOffersLoaded,
  isAuthenticated = false
}) {
  const [categoryFilter, setCategoryFilter] = useState('Tất cả');
  const [platformFilter, setPlatformFilter] = useState('Tất cả');
  const [verdictFilter, setVerdictFilter] = useState('Tất cả');
  const [sortBy, setSortBy] = useState('cheapest');
  const [searchQuery, setSearchQuery] = useState('');

  // Live Unit Economics controls
  const [cnyRate, setCnyRate] = useState(3550);
  const [mode, setMode] = useState('retail');
  const [channel, setChannel] = useState('tiktok_affiliate');
  const [returnRatePct, setReturnRatePct] = useState(15);
  const [liveFx, setLiveFx] = useState(null);

  // Catalog & Summary state
  const [items, setItems] = useState([]);
  const [allOffers, setAllOffers] = useState([]);
  const [summary, setSummary] = useState(null);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [loading, setLoading] = useState(false);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  // Scanner & Trend Alerts state
  const [scanner, setScanner] = useState(null);
  const [scannerLoading, setScannerLoading] = useState(false);
  const [scannerWarmingUp, setScannerWarmingUp] = useState(false);
  const [scannerWarmupAttempt, setScannerWarmupAttempt] = useState(0);
  const [runningScan, setRunningScan] = useState(false);
  const [cooldownSecondsLeft, setCooldownSecondsLeft] = useState(0);

  // Live Competitor Probe inside Market Scanner
  const [probeQuery, setProbeQuery] = useState('Đèn kẹp màn hình chống chói');
  const [probeCategory, setProbeCategory] = useState('Tất cả');
  const [probeLoading, setProbeLoading] = useState(false);
  const [probeResult, setProbeResult] = useState(null);
  const [probeError, setProbeError] = useState('');

  // Drawer & Modals
  const [selectedOffer, setSelectedOffer] = useState(null);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [saving, setSaving] = useState(false);
  const [deletingId, setDeletingId] = useState(null);

  // Bulk CSV Import Modal
  const [bulkOpen, setBulkOpen] = useState(false);
  const [csvText, setCsvText] = useState('');
  const [updateExisting, setUpdateExisting] = useState(true);
  const [importingBulk, setImportingBulk] = useState(false);
  const [bulkResult, setBulkResult] = useState(null);

  const [checklist, setChecklist] = useState(() => {
    try {
      const saved = localStorage.getItem(TEST_14D_STORAGE_KEY);
      return saved ? JSON.parse(saved) : {};
    } catch {
      return {};
    }
  });

  // Stable refs
  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  const onOffersLoadedRef = useRef(onOffersLoaded);
  useEffect(() => {
    onOffersLoadedRef.current = onOffersLoaded;
  }, [onOffersLoaded]);

  const abortRef = useRef(null);
  const debounceRef = useRef(null);
  const reqSeqRef = useRef(0);

  const summaryAbortRef = useRef(null);
  const summaryDebounceRef = useRef(null);
  const summarySeqRef = useRef(0);

  const warmupRetryTimerRef = useRef(null);
  const warmupAttemptsRef = useRef(0);
  const itemsRef = useRef([]);

  const scannerAbortRef = useRef(null);
  const scannerRetryTimerRef = useRef(null);
  const scannerAttemptsRef = useRef(0);
  const autoProbeDoneRef = useRef(false);

  const isMountedRef = useRef(true);
  const offerBackdropDownRef = useRef(false);
  const bulkBackdropDownRef = useRef(false);

  const navigateSubView = useCallback((targetSub) => {
    if (typeof onSelectSubView === 'function') {
      onSelectSubView(targetSub);
      return;
    }
    onNavigate?.('sourcing', targetSub);
  }, [onSelectSubView, onNavigate]);

  const navigateModule = useCallback((tabId, targetSub) => {
    if (typeof onNavigate === 'function') {
      onNavigate(tabId, targetSub);
      return;
    }
    onSelectSubView?.(targetSub || tabId);
  }, [onNavigate, onSelectSubView]);

  const getEconParams = useCallback(() => ({
    cnyRate: Number(cnyRate) || 3550,
    mode,
    channel,
    returnRatePct: getSafeReturnRatePct(returnRatePct)
  }), [cnyRate, mode, channel, returnRatePct]);

  const emitFullCatalog = useCallback((fullList) => {
    if (!Array.isArray(fullList)) return;
    setAllOffers(fullList);
    onOffersLoadedRef.current?.(fullList);
  }, []);

  function scheduleWarmupRetry(maxRetries = MAX_WARMUP_RETRIES) {
    if (!isMountedRef.current) return;
    if (warmupRetryTimerRef.current) return;
    if (warmupAttemptsRef.current >= maxRetries) return;
    warmupAttemptsRef.current += 1;
    setWarmupAttempt(warmupAttemptsRef.current);
    warmupRetryTimerRef.current = setTimeout(() => {
      warmupRetryTimerRef.current = null;
      if (!isMountedRef.current) return;
      loadOffers(true);
      loadSummary(true);
    }, WARMUP_RETRY_DELAY_MS);
  }

  async function loadOffers(immediate = false) {
    if (debounceRef.current) clearTimeout(debounceRef.current);

    const run = async () => {
      if (abortRef.current) abortRef.current.abort();
      const controller = new AbortController();
      abortRef.current = controller;
      const reqId = ++reqSeqRef.current;
      setLoading(true);
      try {
        const econParams = getEconParams();
        const supRes = await api.getSourcingSuppliers(
          {
            ...econParams,
            category: categoryFilter,
            platform: platformFilter,
            verdict: verdictFilter,
            q: searchQuery,
            sort: sortBy
          },
          { signal: controller.signal }
        );

        if (controller.signal.aborted || reqId !== reqSeqRef.current) return;

        if (supRes?.warmingUp === true) {
          setWarmingUp(true);
          setItems([]);
          itemsRef.current = [];
          scheduleWarmupRetry(MAX_WARMUP_RETRIES);
          return;
        }

        warmupAttemptsRef.current = 0;
        setWarmupAttempt(0);
        setWarmingUp(false);
        if (warmupRetryTimerRef.current) {
          clearTimeout(warmupRetryTimerRef.current);
          warmupRetryTimerRef.current = null;
        }

        const newItems = Array.isArray(supRes?.items) ? supRes.items : [];
        itemsRef.current = newItems;
        setItems(newItems);

        const isDefaultFilters =
          categoryFilter === 'Tất cả' &&
          platformFilter === 'Tất cả' &&
          verdictFilter === 'Tất cả' &&
          !String(searchQuery || '').trim();
        if (isDefaultFilters) {
          emitFullCatalog(newItems);
        }

        setSelectedOffer((prev) => {
          if (!prev) return prev;
          const refreshed = newItems.find((x) => x.id === prev.id);
          return refreshed || prev;
        });
      } catch (err) {
        if (err?.name !== 'AbortError' && reqId === reqSeqRef.current) {
          if (
            itemsRef.current.length === 0 &&
            isTransientColdStartError(err) &&
            warmupAttemptsRef.current < MAX_TRANSIENT_RETRIES
          ) {
            setWarmingUp(true);
            scheduleWarmupRetry(MAX_TRANSIENT_RETRIES);
          } else {
            notifyRef.current?.(err.message || 'Không tải được dữ liệu nguồn hàng.', 'err');
          }
        }
      } finally {
        if (!controller.signal.aborted && reqId === reqSeqRef.current) {
          setLoading(false);
        }
      }
    };

    if (immediate) {
      await run();
    } else {
      debounceRef.current = setTimeout(run, 180);
    }
  }

  async function loadSummary(immediate = false) {
    if (summaryDebounceRef.current) clearTimeout(summaryDebounceRef.current);

    const run = async () => {
      if (summaryAbortRef.current) summaryAbortRef.current.abort();
      const controller = new AbortController();
      summaryAbortRef.current = controller;
      const reqId = ++summarySeqRef.current;
      try {
        const econParams = getEconParams();
        const isDefaultFilters =
          categoryFilter === 'Tất cả' &&
          platformFilter === 'Tất cả' &&
          verdictFilter === 'Tất cả' &&
          !String(searchQuery || '').trim();

        const sumRes = await api.getSourcingSummary(econParams, { signal: controller.signal });
        let allRes = null;
        if (!isDefaultFilters) {
          allRes = await api.getSourcingSuppliers(econParams, { signal: controller.signal });
        }

        if (controller.signal.aborted || reqId !== summarySeqRef.current) return;

        if (sumRes?.warmingUp === true || allRes?.warmingUp === true) {
          setWarmingUp(true);
          scheduleWarmupRetry(MAX_WARMUP_RETRIES);
          return;
        }

        warmupAttemptsRef.current = 0;
        setWarmupAttempt(0);
        setWarmingUp(false);
        setSummary(sumRes?.summary || null);
        if (Array.isArray(allRes?.items)) {
          const fullList = allRes.items;
          emitFullCatalog(fullList);
          setSelectedOffer((prev) => {
            if (!prev) return prev;
            const refreshed = fullList.find((x) => x.id === prev.id);
            return refreshed || prev;
          });
        }
      } catch (err) {
        if (err?.name !== 'AbortError' && reqId === summarySeqRef.current) {
          if (
            itemsRef.current.length === 0 &&
            isTransientColdStartError(err) &&
            warmupAttemptsRef.current < MAX_TRANSIENT_RETRIES
          ) {
            setWarmingUp(true);
            scheduleWarmupRetry(MAX_TRANSIENT_RETRIES);
          } else {
            notifyRef.current?.(err.message || 'Không tải được tổng hợp Unit Economics.', 'err');
          }
        }
      }
    };

    if (immediate) {
      await run();
    } else {
      summaryDebounceRef.current = setTimeout(run, 180);
    }
  }

  function scheduleScannerWarmupRetry(maxRetries = MAX_WARMUP_RETRIES) {
    if (!isMountedRef.current) return;
    if (scannerRetryTimerRef.current) return;
    if (scannerAttemptsRef.current >= maxRetries) return;
    scannerAttemptsRef.current += 1;
    setScannerWarmupAttempt(scannerAttemptsRef.current);
    scannerRetryTimerRef.current = setTimeout(() => {
      scannerRetryTimerRef.current = null;
      if (!isMountedRef.current) return;
      loadScanner(true);
    }, WARMUP_RETRY_DELAY_MS);
  }

  async function loadScanner(isRetry = false) {
    if (scannerAbortRef.current) scannerAbortRef.current.abort();
    const controller = new AbortController();
    scannerAbortRef.current = controller;
    if (!isRetry) {
      setScannerLoading(true);
    }
    try {
      const data = await api.getSourcingScanner({ signal: controller.signal });
      if (controller.signal.aborted || !isMountedRef.current) return;
      if (data) {
        setScanner(data);
        setCooldownSecondsLeft(Math.max(0, Number(data.cooldownRemainingSeconds) || 0));
        if (data.liveFx) {
          setLiveFx(data.liveFx);
        }
        if (data.warmingUp === true) {
          setScannerWarmingUp(true);
          scheduleScannerWarmupRetry(MAX_WARMUP_RETRIES);
          return;
        }
      }
      scannerAttemptsRef.current = 0;
      setScannerWarmupAttempt(0);
      setScannerWarmingUp(false);
      if (scannerRetryTimerRef.current) {
        clearTimeout(scannerRetryTimerRef.current);
        scannerRetryTimerRef.current = null;
      }
    } catch (err) {
      if (err?.name !== 'AbortError' && isMountedRef.current) {
        if (isTransientColdStartError(err) && scannerAttemptsRef.current < MAX_TRANSIENT_RETRIES) {
          setScannerWarmingUp(true);
          scheduleScannerWarmupRetry(MAX_TRANSIENT_RETRIES);
        } else {
          notifyRef.current?.(err.message || 'Không tải được dữ liệu Job Quét thị trường.', 'err');
        }
      }
    } finally {
      if (!controller.signal.aborted && isMountedRef.current) {
        setScannerLoading(false);
      }
    }
  }

  useEffect(() => {
    setPage(1);
  }, [categoryFilter, platformFilter, verdictFilter, sortBy, searchQuery]);

  useEffect(() => {
    loadOffers(false);
    return () => {
      if (debounceRef.current) clearTimeout(debounceRef.current);
      if (abortRef.current) abortRef.current.abort();
    };
  }, [categoryFilter, platformFilter, verdictFilter, sortBy, searchQuery, cnyRate, mode, channel, returnRatePct]);

  useEffect(() => {
    loadSummary(false);
    return () => {
      if (summaryDebounceRef.current) clearTimeout(summaryDebounceRef.current);
      if (summaryAbortRef.current) summaryAbortRef.current.abort();
    };
  }, [cnyRate, mode, channel, returnRatePct]);

  useEffect(() => {
    let cancelled = false;
    isMountedRef.current = true;
    api
      .getLiveFx()
      .then((fx) => {
        if (!cancelled && fx) setLiveFx(fx);
      })
      .catch(() => {
        // Ignore transient FX fetch failures; default rate 3550 applies
      });

    return () => {
      cancelled = true;
      isMountedRef.current = false;
      if (warmupRetryTimerRef.current) {
        clearTimeout(warmupRetryTimerRef.current);
        warmupRetryTimerRef.current = null;
      }
      if (scannerRetryTimerRef.current) {
        clearTimeout(scannerRetryTimerRef.current);
        scannerRetryTimerRef.current = null;
      }
      if (scannerAbortRef.current) {
        scannerAbortRef.current.abort();
      }
    };
  }, []);

  useEffect(() => {
    if (subView === 'scanner') {
      loadScanner(false);
      if (!autoProbeDoneRef.current && !probeResult && !probeLoading) {
        autoProbeDoneRef.current = true;
        handleRunScannerProbe(null, true);
      }
    }
    return () => {
      if (scannerRetryTimerRef.current) {
        clearTimeout(scannerRetryTimerRef.current);
        scannerRetryTimerRef.current = null;
      }
      if (scannerAbortRef.current) {
        scannerAbortRef.current.abort();
      }
    };
  }, [subView]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    if (cooldownSecondsLeft <= 0) return undefined;
    const timer = setInterval(() => {
      setCooldownSecondsLeft((prev) => (prev > 1 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [cooldownSecondsLeft]);

  useEffect(() => {
    try {
      localStorage.setItem(TEST_14D_STORAGE_KEY, JSON.stringify(checklist));
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
  }, [checklist]);

  const categoryCounts = useMemo(() => {
    const map = { 'Tất cả': summary?.totalOffers ?? items.length };
    (summary?.categories || []).forEach((c) => {
      map[c.category] = c.totalOffers;
    });
    return map;
  }, [summary, items.length]);

  const allChecklistSteps = useMemo(
    () => TEST_14D_PHASES.flatMap((p) => p.steps),
    []
  );
  const doneStepsCount = allChecklistSteps.filter((s) => Boolean(checklist[s.id])).length;

  useVinaPageExport(() => {
    if (subView === 'scanner') {
      const buildPayload = () => {
        const trendAlerts = Array.isArray(scanner?.trendAlerts) ? scanner.trendAlerts : [];
        const recentLogs = Array.isArray(scanner?.recentLogs) ? scanner.recentLogs : [];
        const rows = [
          ...trendAlerts.map((a) => [
            'Tin xu hướng Live',
            a.signalCategory || 'Thị trường TMĐT',
            a.impactLevel || 'Trung bình',
            a.title || '—',
            a.actionHint || '—'
          ]),
          ...recentLogs.map((l) => [
            'Nhật ký Job Quét',
            l.triggerSource || 'Công khai',
            l.status || 'Success',
            `Quét ${l.totalSkusScanned ?? 0} SKU (${l.winnerCount ?? 0} Winner / ${l.trapCount ?? 0} Bẫy)`,
            l.topOpportunitySummary || '—'
          ])
        ];
        return {
          title: 'Job Quét Thị trường Đa nguồn & Tin TMĐT Live',
          subtitle: `FX 1 CNY = ${Math.round(Number(cnyRate) || 3550).toLocaleString('vi-VN')}đ · ${trendAlerts.length} tin Live · ${recentLogs.length} lượt quét`,
          fileName: 'DropshipOpsVN-Scanner-Live',
          columns: ['Loại', 'Nguồn / Phân nhóm', 'Mức độ / Trạng thái', 'Tiêu đề / Kết quả', 'Gợi ý hành động'],
          rows
        };
      };
      return {
        title: 'Job Quét Thị trường & Tin TMĐT Live',
        onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-Scanner-Live.xlsx'),
        onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-Scanner-Live.pdf')
      };
    }

    if (subView === 'arbitrage') {
      const evalPool = allOffers.length > 0 ? allOffers : items;
      const buildPayload = () => ({
        title: 'Phá vỡ Giá vốn 1688 & Bẫy Đại Dương Đỏ (15 Ngành)',
        subtitle: `Chế độ: ${mode} · Kênh: ${channel} · Tỷ lệ hoàn: ${getSafeReturnRatePct(returnRatePct)}%`,
        fileName: 'DropshipOpsVN-Arbitrage-1688',
        columns: ['SKU', 'Sản phẩm', 'Ngành', 'Nguồn', 'Giá vốn VNĐ', 'Giá TikTok VN', 'Lãi ròng VNĐ', 'Biên ròng %', 'Kết luận'],
        rows: evalPool.map((x) => [
          x.skuCode,
          x.productName,
          x.category,
          x.sourcePlatform,
          fmtMoney(x.activeLandedCostVnd),
          fmtMoney(x.marketPriceTikTokVn),
          fmtMoney(x.netProfitVnd),
          `${Number(x.netMarginPct || 0).toFixed(1)}%`,
          x.verdict
        ])
      });
      return {
        title: 'Phá vỡ Giá vốn 1688 & 15 Ngành',
        onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-Arbitrage-1688.xlsx'),
        onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-Arbitrage-1688.pdf')
      };
    }

    if (subView === 'validation-14d') {
      const topWinners = summary?.topWinners || [];
      const buildPayload = () => ({
        title: 'Kế hoạch Test Mẫu 14 Ngày & Top SKU Winner',
        subtitle: `Tiến độ checklist: ${doneStepsCount}/${allChecklistSteps.length} bước`,
        fileName: 'DropshipOpsVN-TestMau-14Ngay',
        columns: ['Nhóm / Thứ tự', 'Mã / SKU', 'Nội dung / Sản phẩm', 'Đơn vị / Giai đoạn', 'Giá vốn / Trạng thái', 'Biên lãi / Ghi chú'],
        rows: [
          ...topWinners.map((w, idx) => [
            `Top Winner #${idx + 1}`,
            w.skuCode,
            w.productName,
            w.supplierName,
            fmtMoney(w.activeLandedCostVnd),
            `${fmtMoney(w.netProfitVnd)} (${Number(w.netMarginPct || 0).toFixed(1)}%)`
          ]),
          ...TEST_14D_PHASES.flatMap((p) =>
            p.steps.map((s) => [
              p.days,
              s.id,
              p.title,
              p.badge,
              checklist[s.id] ? 'Đã hoàn tất' : 'Chưa tick',
              s.text
            ])
          )
        ]
      });
      return {
        title: 'Kế hoạch Test Mẫu 14 Ngày',
        onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-TestMau-14Ngay.xlsx'),
        onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-TestMau-14Ngay.pdf')
      };
    }

    // Default: suppliers (120 SKUs)
    const buildSuppliersPdfPayload = () => ({
      title: 'Danh mục Nguồn hàng 1688 & Đối chiếu Giá vốn TikTok VN',
      subtitle: `FX 1 CNY = ${Math.round(Number(cnyRate) || 3550).toLocaleString('vi-VN')}đ · Chế độ: ${mode} · Kênh: ${channel} · ${items.length} SKU`,
      fileName: 'DropshipOpsVN-NguonHang-1688',
      columns: ['SKU', 'Sản phẩm', 'Ngành', 'Nguồn / NCC', 'Vốn lẻ/chọn VNĐ', 'TikTok VN', 'Lãi ròng', 'Biên %', 'Kết luận'],
      rows: items.map((x) => [
        x.skuCode,
        x.productName,
        x.category,
        `${x.sourcePlatform} · ${x.supplierName}`,
        fmtMoney(x.activeLandedCostVnd),
        fmtMoney(x.marketPriceTikTokVn),
        fmtMoney(x.netProfitVnd),
        `${Number(x.netMarginPct || 0).toFixed(1)}%`,
        x.verdict
      ])
    });

    return {
      title: 'NCC 1688 & Giá vốn TikTok VN (120 SKU)',
      onExportExcel: () =>
        downloadBinaryFile(
          api.export.sourcingXlsxUrl({
            cnyRate,
            mode,
            channel,
            returnRatePct: getSafeReturnRatePct(returnRatePct),
            category: categoryFilter !== 'Tất cả' ? categoryFilter : undefined,
            verdict: verdictFilter !== 'Tất cả' ? verdictFilter : undefined,
            search: searchQuery.trim() || undefined
          }),
          'DropshipOpsVN-NguonHang-1688.xlsx'
        ),
      onExportPdf: () => api.export.tablePdf(buildSuppliersPdfPayload(), 'DropshipOpsVN-NguonHang-1688.pdf')
    };
  }, [
    subView,
    scanner,
    cnyRate,
    mode,
    channel,
    returnRatePct,
    categoryFilter,
    verdictFilter,
    searchQuery,
    items,
    allOffers,
    summary,
    doneStepsCount,
    allChecklistSteps.length,
    checklist
  ]);

  function openCreateModal() {
    setEditingId(null);
    setForm(EMPTY_FORM);
    setModalOpen(true);
  }

  function openEditModal(offer, e) {
    if (e) e.stopPropagation();
    setEditingId(offer.id);
    setForm({
      skuCode: offer.skuCode,
      productName: offer.productName,
      category: offer.category,
      subNiche: offer.subNiche || '',
      sourcePlatform: offer.sourcePlatform || '1688',
      supplierName: offer.supplierName || '',
      supplierRegion: offer.supplierRegion || '',
      badgeTier: offer.badgeTier || 'Đầu Trâu 1688',
      trustScore: offer.trustScore ?? 4.8,
      yearsInBusiness: offer.yearsInBusiness ?? 4,
      repeatBuyerRatePct: offer.repeatBuyerRatePct ?? 35,
      moq: offer.moq ?? 3,
      factoryPriceCny: offer.factoryPriceCny ?? 0,
      domesticCnShipCny: offer.domesticCnShipCny ?? 0,
      localWholesaleVnd: offer.localWholesaleVnd ?? 0,
      weightKg: offer.weightKg ?? 0.35,
      marketPriceTikTokVn: offer.marketPriceTikTokVn ?? 0,
      targetSalePriceVnd: offer.targetSalePriceVnd ?? 0,
      searchKeywordCn: offer.searchKeywordCn || '',
      sourceUrl: offer.sourceUrl || '',
      tikTokBenchmarkUrl: offer.tikTokBenchmarkUrl || '',
      costDownStrategy: offer.costDownStrategy || '',
      comboIdea: offer.comboIdea || '',
      isRedOceanTrap: Boolean(offer.isRedOceanTrap),
      notes: offer.notes || ''
    });
    setModalOpen(true);
  }

  async function handleSaveModal(e) {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        ...form,
        trustScore: Number(form.trustScore),
        yearsInBusiness: Number(form.yearsInBusiness),
        repeatBuyerRatePct: Number(form.repeatBuyerRatePct),
        moq: Number(form.moq),
        factoryPriceCny: Number(form.factoryPriceCny),
        domesticCnShipCny: Number(form.domesticCnShipCny),
        localWholesaleVnd: Number(form.localWholesaleVnd),
        weightKg: Number(form.weightKg),
        marketPriceTikTokVn: Number(form.marketPriceTikTokVn),
        targetSalePriceVnd: Number(form.targetSalePriceVnd)
      };

      const econParams = getEconParams();
      if (editingId) {
        const updated = await api.updateSupplierOffer(editingId, payload, econParams);
        notifyRef.current?.(`Đã cập nhật nguồn hàng ${updated.skuCode}.`, 'ok');
        setSelectedOffer(updated);
      } else {
        const created = await api.createSupplierOffer(payload, econParams);
        notifyRef.current?.(`Đã thêm mới nguồn hàng ${created.skuCode}.`, 'ok');
        setSelectedOffer(created);
      }

      setModalOpen(false);
      await Promise.all([loadOffers(true), loadSummary(true)]);
    } catch (err) {
      notifyRef.current?.(err.message || 'Lỗi khi lưu hồ sơ nguồn hàng.', 'err');
    } finally {
      setSaving(false);
    }
  }

  async function handleDeleteOffer(offer, e) {
    if (e) e.stopPropagation();
    setDeletingId(offer.id);
    try {
      await api.deleteSupplierOffer(offer.id);
      notifyRef.current?.(`Đã xóa nguồn hàng ${offer.skuCode}.`, 'ok');
      if (selectedOffer?.id === offer.id) setSelectedOffer(null);
      await Promise.all([loadOffers(true), loadSummary(true)]);
    } catch (err) {
      notifyRef.current?.(err.message || 'Không thể xóa nguồn hàng.', 'err');
    } finally {
      setDeletingId(null);
    }
  }

  function openBulkImportModal() {
    setBulkResult(null);
    setBulkOpen(true);
  }

  async function handleBulkImportSubmit(e) {
    e.preventDefault();
    const trimmed = String(csvText || '').trim();
    if (!trimmed) {
      notifyRef.current?.('Vui lòng dán nội dung CSV hoặc nhấn "Chèn mẫu 2 dòng CSV".', 'err');
      return;
    }

    setImportingBulk(true);
    setBulkResult(null);
    try {
      const econParams = getEconParams();
      const res = await api.bulkImportSuppliers(
        {
          csvContent: trimmed,
          updateExisting
        },
        econParams
      );
      setBulkResult(res);
      const imported = res?.importedCount ?? res?.ImportedCount ?? 0;
      const updated = res?.updatedCount ?? res?.UpdatedCount ?? 0;
      const skipped = res?.skippedCount ?? res?.SkippedCount ?? 0;
      notifyRef.current?.(
        `Nhập hàng loạt hoàn tất: +${imported} thêm mới, ${updated} cập nhật, ${skipped} bỏ qua.`,
        imported + updated > 0 ? 'ok' : 'err'
      );
      if (imported > 0 || updated > 0) {
        await Promise.all([loadOffers(true), loadSummary(true)]);
      }
    } catch (err) {
      notifyRef.current?.(err.message || 'Lỗi khi nhập CSV hàng loạt.', 'err');
    } finally {
      setImportingBulk(false);
    }
  }

  function handleApplyLiveFx() {
    const targetRate = Number(liveFx?.cnyToVnd);
    if (!targetRate || Number.isNaN(targetRate)) return;
    const rounded = Math.round(targetRate);
    setCnyRate(rounded);
    notifyRef.current?.(`Đã áp dụng tỷ giá Live 1¥ = ${rounded.toLocaleString('vi-VN')}đ vào bảng Unit Economics.`, 'ok');
  }

  async function handleRunScanner() {
    if (runningScan) return;
    if (!isAuthenticated) {
      notifyRef.current?.('Vui lòng đăng nhập MiniSSO để thực thi quét giá thị trường Live.', 'err');
      return;
    }
    setRunningScan(true);
    try {
      const res = await api.runSourcingScanner();
      if (res) {
        setScanner(res);
        const cd = Math.max(0, Number(res.cooldownRemainingSeconds) || 0);
        setCooldownSecondsLeft(cd);
        if (res.liveFx) {
          setLiveFx(res.liveFx);
        }
        if (res.throttled) {
          notifyRef.current?.(
            res.message || `Đang trong thời gian chờ (${cd}s). Vui lòng thử lại sau.`,
            'err'
          );
        } else {
          notifyRef.current?.(
            res.message ||
              `Đã quét ${res.totalSkus ?? 0} SKU: ${res.winnerCount ?? 0} mã NÊN LÀM, ${(res.trendAlerts || []).length} tín hiệu tin tức Live.`,
            'ok'
          );
        }
      }
    } catch (err) {
      const rawMsg = String(err?.message || '');
      const is429 = rawMsg.includes('429') || rawMsg.toLowerCase().includes('too many') || rawMsg.toLowerCase().includes('giới hạn');
      notifyRef.current?.(
        is429
          ? 'Đã chạm giới hạn quét công khai (4-6 lần/phút). Vui lòng đợi vài giây rồi thử lại.'
          : rawMsg || 'Không thể chạy quét thị trường lúc này.',
        'err'
      );
      try {
        const latest = await api.getSourcingScanner();
        if (latest) {
          setScanner(latest);
          setCooldownSecondsLeft(Math.max(0, Number(latest.cooldownRemainingSeconds) || 0));
          if (latest.liveFx) setLiveFx(latest.liveFx);
        }
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
    } finally {
      setRunningScan(false);
    }
  }

  async function handleRunScannerProbe(e, silent = false) {
    if (e) e.preventDefault();
    const qTrim = String(probeQuery || '').trim();
    if (!qTrim) {
      if (!silent) {
        notifyRef.current?.('Vui lòng nhập từ khóa sản phẩm để quét đối thủ & giá sàn Live.', 'err');
      }
      return;
    }
    setProbeLoading(true);
    setProbeError('');
    try {
      const res = await api.probeCompetitors({
        q: qTrim,
        category: probeCategory && probeCategory !== 'Tất cả' ? probeCategory : ''
      });
      setProbeResult(res);
      if (!silent) {
        notifyRef.current?.(`Đã quét đối thủ & giá sàn Live cho "${qTrim}".`, 'ok');
      }
    } catch (err) {
      const msg = err?.message || 'Không thể tra cứu đối thủ Live lúc này.';
      setProbeError(msg);
      if (!silent) {
        notifyRef.current?.(msg, 'err');
      }
    } finally {
      setProbeLoading(false);
    }
  }

  async function handleCopyText(text, label) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      notifyRef.current?.(`Đã sao chép ${label}.`, 'ok');
    } catch {
      notifyRef.current?.('Trình duyệt không cho phép sao chép tự động.', 'err');
    }
  }

  function openVideoForSku(skuCode) {
    setSelectedOffer(null);
    onOpenVideoStudio?.(skuCode || '');
  }

  function handleExportCsv() {
    const headers = [
      'SKU', 'Sản phẩm', 'Ngành hàng', 'Ngách', 'Nguồn', 'Nhà cung cấp', 'Khu vực', 'Huy hiệu',
      'Điểm uy tín', 'Giá xưởng (CNY)', 'Ship TQ (CNY)', 'Kho VN (VND)', 'Cân nặng (kg)',
      'Landed Cost Lẻ (VND)', 'Landed Cost Lô (VND)', 'Landed Cost Đang tính (VND)',
      'Giá TikTok VN (VND)', 'Giá bán mục tiêu (VND)', 'Hệ số giá (x)',
      'Lãi ròng (VND)', 'Biên ròng (%)', 'Kết luận', 'Từ khóa 1688'
    ];
    const rows = items.map((x) => [
      x.skuCode,
      x.productName,
      x.category,
      x.subNiche,
      x.sourcePlatform,
      x.supplierName,
      x.supplierRegion,
      x.badgeTier,
      x.trustScore,
      x.factoryPriceCny,
      x.domesticCnShipCny,
      x.localWholesaleVnd,
      x.weightKg,
      x.landedCostRetailVnd,
      x.landedCostBulkVnd,
      x.activeLandedCostVnd,
      x.marketPriceTikTokVn,
      x.targetSalePriceVnd,
      x.priceMultiple,
      x.netProfitVnd,
      x.netMarginPct,
      x.verdict,
      x.searchKeywordCn
    ]);

    const csvLines = [headers, ...rows].map((row) => row.map(escapeCsvCell).join(','));
    const blob = new Blob([`\uFEFF${csvLines.join('\r\n')}`], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `nguon-hang-dropshipopsvn-${mode}-${new Date().toISOString().slice(0, 10)}.csv`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
    notifyRef.current?.(`Đã xuất ${items.length} dòng CSV an toàn.`, 'ok');
  }

  function renderWarmupBanner() {
    if (!warmingUp) return null;
    return (
      <div
        className="card"
        role="status"
        style={{
          padding: '10px 14px',
          marginBottom: 14,
          background: 'var(--info-bg)',
          borderColor: 'var(--info-border)',
          color: 'var(--info)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 10
        }}
      >
        <span className="row" style={{ gap: 8, fontSize: 12.5, fontWeight: 600 }}>
          <Icon name="clock" size={15} />
          <span>
            Cơ sở dữ liệu đang khởi tạo sau cold-boot, hệ thống tự động tải lại mỗi 2,5 giây
            {warmupAttempt > 0 ? ` (lần thử ${warmupAttempt}/${MAX_WARMUP_RETRIES})` : ''}...
          </span>
        </span>
        <button
          type="button"
          className="btn ghost xs"
          onClick={() => {
            if (warmupRetryTimerRef.current) {
              clearTimeout(warmupRetryTimerRef.current);
              warmupRetryTimerRef.current = null;
            }
            loadOffers(true);
            loadSummary(true);
          }}
        >
          <Icon name="refresh" size={12} />
          <span>Thử lại ngay</span>
        </button>
      </div>
    );
  }

  function renderUnitEconomicsBar() {
    const liveRateRounded = liveFx?.cnyToVnd ? Math.round(Number(liveFx.cnyToVnd)) : 3550;
    return (
      <div className="econ-bar" aria-label="Bảng tham số Unit Economics trực tiếp">
        <div className="econ-bar-item">
          <span className="econ-bar-label">Tỷ giá CNY / VND</span>
          <input
            type="number"
            min={2500}
            max={5000}
            step={10}
            value={cnyRate}
            onChange={(e) => setCnyRate(e.target.value)}
            aria-label="Tỷ giá CNY sang VND"
          />
          <div className="fx-live-row">
            <span className={`fx-live-pill ${liveFx?.isLive ? 'live' : ''}`} title={liveFx?.source || 'open.er-api.com'}>
              <span className="dot-live" />
              <span>Tỷ giá thực Live: 1¥ = {liveRateRounded.toLocaleString('vi-VN')}đ</span>
            </span>
            {liveFx && (
              <button
                type="button"
                className="btn ghost xs fx-apply-btn"
                onClick={handleApplyLiveFx}
                title="Áp dụng tỷ giá Live CNY/VND vào tính toán"
              >
                Áp dụng tỷ giá Live
              </button>
            )}
          </div>
        </div>
        <div className="econ-bar-item">
          <span className="econ-bar-label">Chế độ nhập &amp; cước TQ-VN</span>
          <select value={mode} onChange={(e) => setMode(e.target.value)} aria-label="Chế độ nhập hàng">
            <option value="retail">Lẻ &lt;50kg (26k/kg · chia ship kiện)</option>
            <option value="bulk">Lô &gt;500kg (18.000đ/kg, -12% xưởng)</option>
            <option value="vn_warehouse">Tổng kho VN / Ghép cont (16.000đ/kg)</option>
          </select>
        </div>
        <div className="econ-bar-item">
          <span className="econ-bar-label">Kênh bán &amp; Chi phí Ads</span>
          <select value={channel} onChange={(e) => setChannel(e.target.value)} aria-label="Kênh bán">
            <option value="tiktok_affiliate">TikTok Shop 2026 (HH + 6% + 3k + KOC/Ads 18%)</option>
            <option value="shopee_search">Shopee VN 2026 (HH + 6% + 3k + PiShip + Ads 12%)</option>
            <option value="ads_landing">Landing Page Ads (2% + 26% Ads + 26k ship)</option>
          </select>
        </div>
        <div className="econ-bar-item">
          <span className="econ-bar-label">Tỷ lệ hoàn COD (%)</span>
          <input
            type="number"
            min={0}
            max={50}
            step={1}
            value={returnRatePct}
            onChange={(e) => setReturnRatePct(e.target.value)}
            aria-label="Tỷ lệ hoàn COD phần trăm"
          />
        </div>
      </div>
    );
  }

  function renderSuppliersView() {
    const totalPages = Math.max(1, Math.ceil(items.length / pageSize));
    const safePage = Math.min(page, totalPages);
    const pagedItems = items.slice((safePage - 1) * pageSize, safePage * pageSize);

    return (
      <>
        <div className="view-header">
          <div>
            <h1 className="view-title">
              <Icon name="store" size={20} />
              <span>NCC 1688 &amp; TikTok Shop VN — Đối chiếu Giá vốn Thực (100% Công khai)</span>
            </h1>
            <p className="view-subtitle">
              Chỉnh sửa trực tiếp, nhập hàng loạt CSV, tính đủ cước TQ–VN, phí sàn, Ads và tổn thất hoàn COD theo thời gian thực.
            </p>
          </div>
          <div className="row">
            <button
              type="button"
              className="btn ghost sm"
              onClick={() => navigateSubView('scanner')}
              title="Mở Job Quét Thị Trường Đa Nguồn & Tin tức TMĐT Live"
            >
              <Icon name="globe" size={14} />
              <span>Quét Thị Trường Live</span>
            </button>
            <button type="button" className="btn ghost sm" onClick={handleExportCsv}>
              <Icon name="download" size={14} />
              <span>Xuất CSV</span>
            </button>
            <button type="button" className="btn ghost sm" onClick={openBulkImportModal}>
              <Icon name="layers" size={14} />
              <span>Nhập CSV / Hàng loạt</span>
            </button>
            <button type="button" className="btn sm" onClick={openCreateModal}>
              <Icon name="plus" size={14} />
              <span>Thêm NCC mới</span>
            </button>
          </div>
        </div>

        {renderWarmupBanner()}

        <div className="kpi-grid">
          <KpiCard
            label="Tổng hồ sơ NCC"
            value={summary?.totalOffers ?? items.length}
            sub="15 ngành hàng đã kiểm định"
            iconName="store"
          />
          <KpiCard
            label="Đạt chuẩn NÊN LÀM"
            value={summary?.winnerCount ?? 0}
            sub={`Biên ròng TB: ${summary?.avgWinnerMarginPct ?? 0}%`}
            delta="Biên >= 15%"
            tone="ok"
            iconName="checkCircle"
          />
          <KpiCard
            label="Bẫy Đại Dương Đỏ (LOẠI)"
            value={summary?.trapCount ?? 0}
            sub="Giá vốn sát/cao hơn giá sàn VN"
            tone="warn"
            iconName="alertTriangle"
          />
          <KpiCard
            label="Landed Cost Winner rẻ nhất"
            value={fmtMoney(summary?.cheapestWinnerLandedVnd || 0)}
            sub={mode === 'bulk' ? 'Theo chế độ Lô >500kg' : mode === 'vn_warehouse' ? 'Theo Tổng kho / Cont' : 'Theo chế độ Nhập lẻ'}
            tone="info"
            iconName="calculator"
          />
        </div>

        <div className="pill-tabs sourcing-cats" role="tablist" aria-label="Lọc ngành hàng nguồn hàng">
          {CATEGORIES.map((cat) => (
            <button
              key={cat}
              type="button"
              role="tab"
              aria-selected={categoryFilter === cat}
              className={`pill-tab ${categoryFilter === cat ? 'active' : ''}`}
              onClick={() => setCategoryFilter(cat)}
            >
              <span>{cat}</span>
              <span className="mono" style={{ fontSize: 11, opacity: 0.85 }}>
                ({categoryCounts[cat] ?? 0})
              </span>
            </button>
          ))}
        </div>

        {renderUnitEconomicsBar()}

        <div className="filter-bar">
          <div className="f-item" style={{ flex: 2, minWidth: 220 }}>
            <label htmlFor="src-search">Tìm kiếm nhanh</label>
            <input
              id="src-search"
              type="text"
              placeholder="SKU, tên sản phẩm, xưởng 1688, từ khóa tiếng Trung..."
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
            />
          </div>
          <div className="f-item">
            <label htmlFor="src-platform">Nguồn cung</label>
            <select id="src-platform" value={platformFilter} onChange={(e) => setPlatformFilter(e.target.value)}>
              {PLATFORMS.map((p) => <option key={p} value={p}>{p}</option>)}
            </select>
          </div>
          <div className="f-item">
            <label htmlFor="src-verdict">Kết luận</label>
            <select id="src-verdict" value={verdictFilter} onChange={(e) => setVerdictFilter(e.target.value)}>
              {VERDICTS.map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
          </div>
          <div className="f-item">
            <label htmlFor="src-sort">Sắp xếp theo</label>
            <select id="src-sort" value={sortBy} onChange={(e) => setSortBy(e.target.value)}>
              {SORTS.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
            </select>
          </div>
        </div>

        <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table className="sourcing-table">
              <thead>
                <tr>
                  <th>SKU &amp; Sản phẩm</th>
                  <th>Ngành &amp; Nguồn</th>
                  <th>NCC &amp; Uy tín</th>
                  <th className="right">Giá vốn (Xưởng ➔ VN)</th>
                  <th className="right">Giá TikTok VN</th>
                  <th className="right">Lãi ròng</th>
                  <th>Kết luận</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {items.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="center muted" style={{ padding: 28 }}>
                      {loading || warmingUp ? (
                        <span className="row" style={{ justifyContent: 'center', gap: 8 }}>
                          <Icon name="refresh" size={15} />
                          <span>Đang đánh thức dữ liệu từ máy chủ (tự động thử lại mỗi 2,5 giây)...</span>
                        </span>
                      ) : (
                        'Không có nguồn hàng khớp bộ lọc hiện tại.'
                      )}
                    </td>
                  </tr>
                ) : (
                  pagedItems.map((o) => (
                    <tr
                      key={o.id}
                      className={`row-clickable ${o.isRedOceanTrap ? 'trap-row' : ''}`}
                      onClick={() => setSelectedOffer(o)}
                    >
                      <td style={{ minWidth: 150, maxWidth: 195 }}>
                        <div className="row" style={{ gap: 5, marginBottom: 2 }}>
                          <span className="mono" style={{ fontSize: 11, fontWeight: 700, color: 'var(--brand)' }}>
                            {o.skuCode}
                          </span>
                          {o.isRedOceanTrap && (
                            <span className="badge danger" style={{ fontSize: 10, padding: '1px 5px' }}>Bẫy Đỏ</span>
                          )}
                        </div>
                        <div style={{ fontWeight: 700, fontSize: 12.2, lineHeight: 1.32 }}>{o.productName}</div>
                        <div className="muted" style={{ fontSize: 10.8 }}>{o.subNiche}</div>
                        {Array.isArray(o.strengths) && o.strengths.length > 0 && (
                          <div style={{ marginTop: 3, fontSize: 10.2, color: 'var(--ok)', lineHeight: 1.3 }} title={o.strengths.join(' | ')}>
                            + {o.strengths[0].length > 44 ? `${o.strengths[0].slice(0, 44)}…` : o.strengths[0]}
                          </div>
                        )}
                      </td>
                      <td style={{ minWidth: 96, maxWidth: 126 }}>
                        <div style={{ fontWeight: 600, fontSize: 11.5, lineHeight: 1.3 }}>{o.category}</div>
                        <span
                          className={`badge ${o.sourcePlatform === '1688' ? 'primary' : o.sourcePlatform === 'Tổng kho VN' ? 'info' : 'secondary'}`}
                          style={{ marginTop: 4, fontSize: 10, padding: '1.5px 6px' }}
                        >
                          {o.sourcePlatform}
                        </span>
                      </td>
                      <td style={{ minWidth: 132, maxWidth: 168 }}>
                        <div style={{ fontWeight: 600, fontSize: 11.8, lineHeight: 1.3 }}>{o.supplierName}</div>
                        <div className="muted" style={{ fontSize: 10.5 }}>{o.supplierRegion}</div>
                        <div className="row" style={{ gap: 4, marginTop: 3 }}>
                          <span className="pill" style={{ fontSize: 10, padding: '1px 5px' }}>{o.badgeTier}</span>
                          <span className="mono" style={{ fontSize: 10.5, color: '#b45309', display: 'inline-flex', alignItems: 'center', gap: 2 }}>
                            <Icon name="star" size={10} filled />
                            {Number(o.trustScore).toFixed(1)} · {o.yearsInBusiness}n
                          </span>
                        </div>
                      </td>
                      <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                        <div style={{ fontWeight: 800, color: 'var(--text)' }}>{fmtMoney(o.activeLandedCostVnd)}</div>
                        <div className="muted" style={{ fontSize: 10.5 }}>
                          {o.factoryPriceCny > 0
                            ? `${Number(o.factoryPriceCny).toFixed(1)}¥ (+${Number(o.domesticCnShipCny).toFixed(0)}¥/kiện) · Lô ${fmtMoney(o.landedCostBulkVnd)}`
                            : `Kho VN · MOQ ${o.moq} · ${o.weightKg}kg`}
                        </div>
                      </td>
                      <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                        <div style={{ fontWeight: 700 }}>{fmtMoney(o.marketPriceTikTokVn)}</div>
                        <div className="muted" style={{ fontSize: 10.5 }}>
                          Mục tiêu: {fmtMoney(o.targetSalePriceVnd)} ({Number(o.priceMultiple).toFixed(2)}x)
                        </div>
                      </td>
                      <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                        <div style={{ fontWeight: 800, color: o.netProfitVnd > 0 ? 'var(--ok)' : 'var(--err)' }}>
                          {o.netProfitVnd > 0 ? '+' : ''}{fmtMoney(o.netProfitVnd)}
                        </div>
                        <div style={{ fontSize: 10.5, fontWeight: 700, color: o.netMarginPct >= 15 ? 'var(--ok)' : o.netMarginPct > 0 ? 'var(--warn)' : 'var(--err)' }}>
                          {Number(o.netMarginPct).toFixed(1)}% ròng
                        </div>
                      </td>
                      <td style={{ whiteSpace: 'nowrap' }}>
                        <span className={`badge ${getVerdictBadgeClass(o.verdict)}`} style={{ fontSize: 10.8, padding: '2px 7px' }}>{o.verdict}</span>
                      </td>
                      <td className="right" style={{ whiteSpace: 'nowrap' }}>
                        <div style={{ display: 'inline-flex', alignItems: 'center', justifyContent: 'flex-end', gap: 4 }}>
                          <button
                            type="button"
                            className="btn ghost xs"
                            style={{ padding: '4px 6px' }}
                            onClick={(e) => {
                              e.stopPropagation();
                              setSelectedOffer(o);
                            }}
                            title="Xem chi tiết nguồn hàng"
                            aria-label={`Xem chi tiết ${o.skuCode}`}
                          >
                            <Icon name="eye" size={13} />
                          </button>
                          <button
                            type="button"
                            className="btn ghost xs"
                            style={{ padding: '4px 6px' }}
                            onClick={(e) => openEditModal(o, e)}
                            title="Sửa hồ sơ nguồn hàng"
                            aria-label={`Sửa ${o.skuCode}`}
                          >
                            <Icon name="edit" size={13} />
                          </button>
                          <button
                            type="button"
                            className="btn danger-ghost xs"
                            style={{ padding: '4px 6px' }}
                            disabled={deletingId === o.id}
                            onClick={(e) => handleDeleteOffer(o, e)}
                            title="Xóa hồ sơ nguồn hàng"
                            aria-label={`Xóa ${o.skuCode}`}
                          >
                            <Icon name="trash" size={13} />
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
          <PaginationBar
            page={safePage}
            pageSize={pageSize}
            totalItems={items.length}
            onPageChange={setPage}
            onPageSizeChange={(sz) => {
              setPageSize(sz);
              setPage(1);
            }}
            itemLabel="SKU"
          />
        </div>
      </>
    );
  }

  function renderScannerView() {
    const topMovers = Array.isArray(scanner?.topMovers) ? scanner.topMovers : [];
    const trendAlerts = Array.isArray(scanner?.trendAlerts) ? scanner.trendAlerts : [];
    const recentLogs = Array.isArray(scanner?.recentLogs) ? scanner.recentLogs : [];
    const fxInfo = scanner?.liveFx || liveFx;
    const activeCooldown = cooldownSecondsLeft > 0 || Boolean(scanner?.throttled);
    const isWarmupActive = scanner?.warmingUp === true || scannerWarmingUp || (!scanner && scannerWarmupAttempt > 0);

    return (
      <div className="ops-scanner-view" style={{ minWidth: 0, maxWidth: '100%' }}>
        <section className="card" aria-label="Job Quét Thị Trường Đa Nguồn & Tin Tức TMĐT Live">
          <div className="card-header" style={{ gap: 12 }}>
            <div style={{ minWidth: 0, flex: '1 1 360px' }}>
              <div className="row" style={{ gap: 8, marginBottom: 6 }}>
                <span className="badge primary">
                  <Icon name="zap" size={12} />
                  <span>Công khai • Không cần đăng nhập</span>
                </span>
                <span className="badge info">
                  <Icon name="clock" size={12} />
                  <span>{scanner?.scheduleLabel || 'Quét đa nguồn theo yêu cầu'}</span>
                </span>
                <span className={`badge ${String(scanner?.newsFeedStatus || '').toLowerCase().includes('live') ? 'success' : 'secondary'}`}>
                  <Icon name="globe" size={12} />
                  <span>{scanner?.newsFeedStatus || 'Sẵn sàng thu thập RSS'}</span>
                </span>
                {fxInfo && (
                  <span className="fx-live-pill" title={`Nguồn tỷ giá: ${fxInfo.source || 'open.er-api.com'}`}>
                    <span className="dot-live" />
                    <span className="tnum">
                      1¥ = {formatRate(fxInfo.cnyToVnd || cnyRate)}
                      {Number(fxInfo.usdToVnd) > 0 ? ` • 1$ = ${formatRate(fxInfo.usdToVnd, 25400)}` : ''}
                      {fxInfo.isLive ? ' (Live)' : ' (Tham chiếu)'}
                    </span>
                  </span>
                )}
              </div>
              <h1 className="view-title" style={{ fontSize: 18 }}>
                <Icon name="globe" size={19} />
                <span>{scanner?.jobName || 'Job Quét Thị Trường Đa Nguồn & Tin Tức TMĐT Live'}</span>
              </h1>
              <p className="view-subtitle">
                Thu thập tỷ giá CNY/VND &amp; USD/VND thực, cào tin tức TMĐT &amp; Logistics từ Google News VN RSS và chấm điểm toàn bộ {scanner?.totalSkus ?? allOffers.length ?? 120} SKU theo thời gian thực.
              </p>
            </div>

            <div className="row" style={{ gap: 8, flexShrink: 0 }}>
              {activeCooldown && (
                <span className="badge warning tnum" role="status">
                  <Icon name="clock" size={12} />
                  <span>
                    {cooldownSecondsLeft > 0
                      ? `Chờ cooldown: ${cooldownSecondsLeft}s`
                      : 'Đang giới hạn nhịp quét công khai'}
                  </span>
                </span>
              )}

              <button
                type="button"
                className="btn"
                onClick={handleRunScanner}
                disabled={runningScan}
                style={{ padding: '9px 16px', fontSize: 13 }}
              >
                <span className={runningScan ? 'ops-spin' : ''} style={{ display: 'inline-flex' }}>
                  <Icon name={runningScan ? 'refresh' : 'play'} size={15} />
                </span>
                <span>{runningScan ? 'Đang quét Live...' : 'Quét Thị Trường & Tin Tức Live Ngay'}</span>
              </button>
            </div>
          </div>

          {isWarmupActive && (
            <div
              role="status"
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                gap: 10,
                padding: '9px 12px',
                marginBottom: 14,
                borderRadius: 9,
                background: 'var(--info-bg)',
                border: '1px solid var(--info-border)',
                color: 'var(--info)',
                fontSize: 12.5,
                fontWeight: 600
              }}
            >
              <span className="row" style={{ gap: 7 }}>
                <span className="ops-spin" style={{ display: 'inline-flex' }}>
                  <Icon name="refresh" size={15} />
                </span>
                <span>
                  {scanner?.message || 'Hệ thống đang khởi tạo dữ liệu quét thị trường, tự động đồng bộ lại mỗi 2,5 giây'}
                  {scannerWarmupAttempt > 0 ? ` (lần thử ${scannerWarmupAttempt}/${MAX_WARMUP_RETRIES})` : ''}...
                </span>
              </span>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() => {
                  if (scannerRetryTimerRef.current) {
                    clearTimeout(scannerRetryTimerRef.current);
                    scannerRetryTimerRef.current = null;
                  }
                  loadScanner(true);
                }}
              >
                <Icon name="refresh" size={12} />
                <span>Thử lại ngay</span>
              </button>
            </div>
          )}

          {/* 4 KPI Cards */}
          <div className="scanner-kpi-grid">
            <KpiCard
              label="Tổng SKU quét"
              value={scannerLoading && !scanner ? '...' : String(scanner?.totalSkus ?? allOffers.length ?? 0)}
              sub="Rà soát toàn danh mục 15 ngành"
              iconName="package"
              tone="brand"
            />
            <KpiCard
              label="Mã NÊN LÀM"
              value={scannerLoading && !scanner ? '...' : String(scanner?.winnerCount ?? 0)}
              sub={`Đã lọc ${scanner?.trapCount ?? 0} bẫy đỏ`}
              iconName="checkCircle"
              tone="ok"
            />
            <KpiCard
              label="Biên lãi TB"
              value={
                scannerLoading && !scanner
                  ? '...'
                  : `${Number(scanner?.avgWinnerMarginPct ?? 0).toFixed(1)}%`
              }
              sub="Sau phí sàn, ads & hoàn COD"
              iconName="trendingUp"
              tone="info"
            />
            <KpiCard
              label="Tín hiệu xu hướng Live"
              value={scannerLoading && !scanner ? '...' : String(trendAlerts.length)}
              sub="Tin TMĐT, Hải quan & Logistics VN"
              iconName="zap"
              tone="warn"
            />
          </div>

          {/* Tra cứu Đối thủ & Giá sàn Live (Đa nguồn) */}
          <div
            className="drawer-section"
            style={{ background: '#ffffff', marginBottom: 20, padding: '16px 18px' }}
            aria-label="Tra cứu Đối thủ và Giá sàn Live Đa nguồn"
          >
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
              <div>
                <strong style={{ fontSize: 14.5, color: 'var(--text)', display: 'inline-flex', alignItems: 'center', gap: 7 }}>
                  <Icon name="search" size={16} />
                  <span>Tra cứu Đối thủ &amp; Giá sàn Live (Đa nguồn)</span>
                </strong>
                <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
                  Nhập bất kỳ từ khóa sản phẩm nào để quét tín hiệu RSS Live, đối chiếu đối thủ tại VN, biểu phí sàn 2026 và mở 8 sàn TMĐT.
                </div>
              </div>
              <span className="badge primary">8 Nền tảng + Live RSS</span>
            </div>

            <form onSubmit={handleRunScannerProbe} className="filter-bar" style={{ marginBottom: 12 }}>
              <div className="f-item" style={{ flex: 2.2, minWidth: 220 }}>
                <label htmlFor="probe-q">Từ khóa sản phẩm cần tra cứu</label>
                <input
                  id="probe-q"
                  type="text"
                  placeholder="VD: Đèn kẹp màn hình, Bút gel xóa được, Giá đỡ laptop nhôm..."
                  value={probeQuery}
                  onChange={(e) => setProbeQuery(e.target.value)}
                />
              </div>
              <div className="f-item" style={{ flex: 1.2, minWidth: 180 }}>
                <label htmlFor="probe-cat">Ngành hàng (tùy chọn)</label>
                <select id="probe-cat" value={probeCategory} onChange={(e) => setProbeCategory(e.target.value)}>
                  {CATEGORIES.map((c) => (
                    <option key={c} value={c}>{c}</option>
                  ))}
                </select>
              </div>
              <div>
                <button type="submit" className="btn sm" disabled={probeLoading}>
                  <Icon name={probeLoading ? 'refresh' : 'globe'} size={14} />
                  <span>{probeLoading ? 'Đang quét...' : 'Quét đa nguồn Live'}</span>
                </button>
              </div>
            </form>

            {probeError && (
              <div className="login-error-alert" style={{ marginBottom: 12 }}>
                <Icon name="alertTriangle" size={14} />
                <span>{probeError}</span>
              </div>
            )}

            {/* 8 Direct Platform Search Buttons */}
            {(() => {
              const qEncoded = encodeURIComponent(String(probeQuery || '').trim() || 'gia dụng thông minh');
              const links =
                Array.isArray(probeResult?.searchLinks) && probeResult.searchLinks.length > 0
                  ? probeResult.searchLinks
                  : Array.isArray(probeResult?.liveSearchLinks) && probeResult.liveSearchLinks.length > 0
                  ? probeResult.liveSearchLinks
                  : [
                      { label: 'Shopee VN', url: `https://shopee.vn/search?keyword=${qEncoded}` },
                      { label: 'TikTok Shop', url: `https://www.tiktok.com/search?q=${qEncoded}` },
                      { label: 'Lazada VN', url: `https://www.lazada.vn/catalog/?q=${qEncoded}` },
                      { label: 'Tiki', url: `https://tiki.vn/search?q=${qEncoded}` },
                      { label: 'Google Shopping', url: `https://www.google.com/search?tbm=shop&q=${qEncoded}` },
                      { label: '1688 (Xưởng CN)', url: `https://s.1688.com/selloffer/offer_search.htm?keywords=${qEncoded}` },
                      { label: 'Taobao', url: `https://s.taobao.com/search?q=${qEncoded}` },
                      { label: 'Metric / Kalodata', url: `https://metric.vn/search?q=${qEncoded}` }
                    ];
              return (
                <div className="row" style={{ gap: 7, flexWrap: 'wrap', marginBottom: probeResult ? 14 : 0 }}>
                  <span className="muted" style={{ fontSize: 11.5, fontWeight: 600 }}>Mở tìm kiếm trực tiếp:</span>
                  {links.map((lnk, idx) => {
                    const href = safeHttpUrl(lnk.url);
                    if (!href) return null;
                    return (
                      <a key={idx} href={href} target="_blank" rel="noopener noreferrer" className="btn ghost xs">
                        <Icon name="externalLink" size={12} />
                        <span>{lnk.label || lnk.platform}</span>
                      </a>
                    );
                  })}
                </div>
              );
            })()}

            {probeResult && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                {/* Live RSS Signals */}
                <div>
                  <strong style={{ fontSize: 13, display: 'block', marginBottom: 8 }}>
                    Tín hiệu Tin tức &amp; Thị trường Live ({(probeResult.liveSignals || []).length})
                    {probeResult.liveSourceSummary && (
                      <span className="muted" style={{ fontWeight: 400, marginLeft: 8, fontSize: 12 }}>
                        · {probeResult.liveSourceSummary}
                      </span>
                    )}
                  </strong>
                  {Array.isArray(probeResult.liveSignals) && probeResult.liveSignals.length > 0 ? (
                    <div className="angle-grid-2">
                      {probeResult.liveSignals.map((sig, idx) => {
                        const sigUrl = safeHttpUrl(sig.articleUrl || sig.url || sig.link);
                        return (
                          <div
                            key={idx}
                            style={{
                              border: '1px solid var(--border)',
                              borderRadius: 9,
                              padding: '10px 12px',
                              background: 'var(--surface-subtle)',
                              display: 'flex',
                              flexDirection: 'column',
                              justifyContent: 'space-between',
                              gap: 6
                            }}
                          >
                            <div>
                              <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                                <span className="badge primary" style={{ fontSize: 10 }}>
                                  {sig.sourceName || sig.source || 'Google News VN'}
                                </span>
                                <span className="muted mono" style={{ fontSize: 10 }}>
                                  {fmtDate(sig.publishedAtUtc || sig.publishedAt)}
                                </span>
                              </div>
                              <div style={{ fontWeight: 700, fontSize: 12.5, lineHeight: 1.4 }}>{sig.title}</div>
                            </div>
                            {sigUrl && (
                              <div>
                                <a href={sigUrl} target="_blank" rel="noopener noreferrer" className="btn ghost xs">
                                  <Icon name="externalLink" size={11} />
                                  <span>Đọc bài gốc</span>
                                </a>
                              </div>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  ) : (
                    <div className="muted" style={{ fontSize: 12 }}>
                      Không có bài viết RSS trùng khớp từ khóa — tham khảo bảng đối thủ &amp; biểu phí 2026 bên dưới.
                    </div>
                  )}
                </div>

                {/* VN Competitors + 2026 Platform Fee Cards (Zero-Overflow) */}
                <div className="angle-grid-2">
                  <div style={{ minWidth: 0 }}>
                    <strong style={{ fontSize: 13, display: 'block', marginBottom: 8 }}>
                      Đối thủ &amp; Mặt bằng giá tham chiếu tại VN
                    </strong>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      {(Array.isArray(probeResult.competitors) && probeResult.competitors.length > 0
                        ? probeResult.competitors
                        : [
                            {
                              competitorName: 'Shop Mall / Gian hàng chính hãng',
                              channel: 'Shopee Mall',
                              priceRangeLabel: '220.000đ – 490.000đ',
                              weaknessToExploit: 'Giá thấp hơn 12-18% nhờ đi thẳng xưởng 1688, kèm combo quà tặng.'
                            },
                            {
                              competitorName: 'Shop Viral KOC TikTok',
                              channel: 'TikTok Shop',
                              priceRangeLabel: '149.000đ – 299.000đ',
                              weaknessToExploit: 'Tối ưu HDSD tiếng Việt + tem QR bảo hành MiniStamp giảm hoàn.'
                            }
                          ]
                      ).map((comp, idx) => (
                        <div
                          key={idx}
                          style={{
                            border: '1px solid var(--border)',
                            borderRadius: 10,
                            padding: '10px 12px',
                            background: 'var(--surface-subtle)',
                            minWidth: 0
                          }}
                        >
                          <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 8, marginBottom: 4 }}>
                            <div style={{ fontWeight: 700, fontSize: 12.6, color: 'var(--text)', wordBreak: 'break-word', flex: '1 1 160px' }}>
                              {comp.competitorName || comp.name}
                            </div>
                            <div className="row" style={{ gap: 6, flexShrink: 0 }}>
                              <span className="badge secondary" style={{ fontSize: 10.5 }}>{comp.channel || comp.platform}</span>
                              <span className="badge primary mono tnum" style={{ fontSize: 10.5 }}>
                                {comp.priceRangeLabel || comp.priceRange || comp.priceRangeVnd || '—'}
                              </span>
                            </div>
                          </div>
                          <div style={{ fontSize: 12, color: 'var(--brand-hover)', fontWeight: 600, lineHeight: 1.4, wordBreak: 'break-word' }}>
                            Khe hở: {comp.weaknessToExploit || comp.ourAngle || comp.gapToAttack || comp.counterMove || '—'}
                          </div>
                        </div>
                      ))}
                    </div>
                  </div>

                  <div style={{ minWidth: 0 }}>
                    <strong style={{ fontSize: 13, display: 'block', marginBottom: 8 }}>
                      Bảng Biểu phí Sàn TMĐT Việt Nam 2026
                    </strong>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      {(Array.isArray(probeResult.platformFees2026) && probeResult.platformFees2026.length > 0
                        ? probeResult.platformFees2026
                        : [
                            {
                              platform: 'Shopee VN',
                              commissionNote: probeResult.marketBaseline?.shopeeFee2026 || '12% – 15% (Freeship/Voucher Xtra)',
                              infraFee: '3.000đ/đơn',
                              note: 'PiShip & phạt đơn <60k'
                            },
                            {
                              platform: 'TikTok Shop VN',
                              commissionNote: probeResult.marketBaseline?.tikTokFee2026 || probeResult.marketBaseline?.tiktokFee2026 || '12.5% – 15% + 6% giao dịch',
                              infraFee: '3.000đ/đơn',
                              note: 'Khấu trừ thuế 1.5% NĐ 117'
                            },
                            {
                              platform: 'Lazada VN',
                              commissionNote: probeResult.marketBaseline?.lazadaFee2026 || '11% – 14%',
                              infraFee: 'Theo gói Max',
                              note: 'Ưu thế hàng cồng kềnh'
                            },
                            { platform: 'Tiki', commissionNote: '10% – 13% (FBT)', infraFee: 'Phí lưu kho', note: 'Tỷ lệ hoàn COD thấp nhất' }
                          ]
                      ).map((pf, idx) => (
                        <div
                          key={idx}
                          style={{
                            border: '1px solid var(--border)',
                            borderRadius: 10,
                            padding: '10px 12px',
                            background: '#fff',
                            minWidth: 0
                          }}
                        >
                          <div className="row" style={{ justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 4 }}>
                            <strong style={{ fontSize: 12.6, color: 'var(--text)' }}>{pf.platform || pf.platformName}</strong>
                            <span className="badge info mono tnum" style={{ fontSize: 10.5 }}>
                              Hạ tầng: {pf.infraFee || '3.000đ/đơn'}
                            </span>
                          </div>
                          <div className="mono" style={{ fontSize: 11.8, fontWeight: 600, color: 'var(--text-secondary)', wordBreak: 'break-word' }}>
                            {pf.commissionNote || pf.feeRate || pf.fee}
                          </div>
                          {pf.note && (
                            <div className="muted" style={{ fontSize: 11.5, marginTop: 3, wordBreak: 'break-word' }}>
                              {pf.note}
                            </div>
                          )}
                        </div>
                      ))}
                    </div>
                  </div>
                </div>
              </div>
            )}
          </div>

          {/* LIVE Vietnam E-Commerce & Logistics Trend Feed */}
          <div style={{ marginBottom: 20 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
              <div>
                <strong style={{ fontSize: 14.5, color: 'var(--text)' }}>
                  Luồng Tin Tức TMĐT &amp; Logistics Việt Nam Live (Google News VN RSS)
                </strong>
                <span className="muted" style={{ marginLeft: 8 }}>
                  ({trendAlerts.length} tín hiệu thị trường mới nhất)
                </span>
              </div>
              {fxInfo?.fetchedAtUtc && (
                <span className="muted tnum" style={{ fontSize: 11.5 }}>
                  Cập nhật FX: {fmtDate(fxInfo.fetchedAtUtc)}
                </span>
              )}
            </div>

            {scannerLoading && trendAlerts.length === 0 ? (
              <div className="muted" style={{ padding: '14px 0' }}>Đang tải tín hiệu tin tức thị trường...</div>
            ) : trendAlerts.length === 0 ? (
              <div
                style={{
                  padding: '16px',
                  borderRadius: 10,
                  border: '1px dashed var(--border-strong)',
                  background: 'var(--surface-subtle)',
                  color: 'var(--text-muted)',
                  fontSize: 12.5
                }}
              >
                Chưa có tín hiệu tin tức. Nhấn <strong>Quét Thị Trường &amp; Tin Tức Live Ngay</strong> để cào dữ liệu mới nhất.
              </div>
            ) : (
              <div className="trend-feed-grid">
                {trendAlerts.map((alert, idx) => {
                  const safeArticleLink = safeHttpUrl(alert.articleUrl);
                  return (
                    <article key={alert.id ?? `${alert.title}-${idx}`} className="trend-alert-card">
                      <div style={{ minWidth: 0 }}>
                        <div className="row" style={{ justifyContent: 'space-between', gap: 6, marginBottom: 6 }}>
                          <div className="row" style={{ gap: 5 }}>
                            <span className="badge primary" style={{ fontSize: 10.5 }}>
                              {alert.signalCategory || 'Thị trường TMĐT VN'}
                            </span>
                            <span className={`badge ${getImpactBadgeClass(alert.impactLevel)}`} style={{ fontSize: 10.5 }}>
                              Tác động: {alert.impactLevel || 'Trung bình'}
                            </span>
                          </div>
                          <span className={`badge ${alert.isLiveFeed ? 'success' : 'secondary'}`} style={{ fontSize: 10 }}>
                            {alert.isLiveFeed ? 'Live RSS' : 'Tín hiệu nền'}
                          </span>
                        </div>

                        <h3 style={{ margin: '0 0 6px', fontSize: 13.5, fontWeight: 700, color: 'var(--text)', lineHeight: 1.4 }}>
                          {alert.title}
                        </h3>

                        {alert.actionHint && (
                          <div
                            style={{
                              fontSize: 12,
                              color: 'var(--brand-hover)',
                              background: 'var(--brand-soft)',
                              border: '1px solid var(--brand-border)',
                              borderRadius: 7,
                              padding: '6px 9px',
                              lineHeight: 1.4,
                              marginBottom: 8
                            }}
                          >
                            <strong>Gợi ý hành động:</strong> {alert.actionHint}
                          </div>
                        )}
                      </div>

                      <div className="row" style={{ justifyContent: 'space-between', gap: 8, borderTop: '1px solid #f1f5f9', paddingTop: 8 }}>
                        <span className="muted tnum" style={{ fontSize: 11.2 }}>
                          {alert.sourceName || 'Google News VN'} · {fmtDate(alert.publishedAtUtc)}
                        </span>
                        {safeArticleLink ? (
                          <a
                            className="btn ghost xs"
                            href={safeArticleLink}
                            target="_blank"
                            rel="noopener noreferrer"
                          >
                            <Icon name="externalLink" size={12} />
                            <span>Đọc nguồn</span>
                          </a>
                        ) : (
                          <span className="muted" style={{ fontSize: 11 }}>Nội bộ</span>
                        )}
                      </div>
                    </article>
                  );
                })}
              </div>
            )}
          </div>

          {/* Top Movers Grid */}
          <div style={{ marginBottom: 20 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
              <div>
                <strong style={{ fontSize: 14, color: 'var(--text)' }}>
                  Top Movers — Cơ hội nổi bật &amp; Cảnh báo bẫy đỏ
                </strong>
                <span className="muted" style={{ marginLeft: 8 }}>
                  ({topMovers.length} điểm nhấn từ lần quét mới nhất)
                </span>
              </div>
            </div>

            {scannerLoading && topMovers.length === 0 ? (
              <div className="muted" style={{ padding: '14px 0' }}>
                Đang tải dữ liệu Top Movers...
              </div>
            ) : topMovers.length === 0 ? (
              <div
                style={{
                  padding: '16px',
                  borderRadius: 10,
                  border: '1px dashed var(--border-strong)',
                  background: 'var(--surface-subtle)',
                  color: 'var(--text-muted)',
                  fontSize: 12.5
                }}
              >
                Chưa có dữ liệu Top Movers. Nhấn <strong>Quét Thị Trường &amp; Tin Tức Live Ngay</strong> để tổng hợp các mã nổi bật.
              </div>
            ) : (
              <div className="scanner-movers-grid">
                {topMovers.map((m) => {
                  const tone = getTagTone(m.tag);
                  const isTrap = m.verdict === 'LOẠI' || String(m.tag || '').toLowerCase().includes('bẫy đỏ');
                  return (
                    <div
                      key={`${m.skuCode}-${m.tag || 'mover'}`}
                      style={{
                        border: `1px solid ${tone.border}`,
                        background: tone.bg,
                        borderRadius: 12,
                        padding: '13px 14px',
                        display: 'flex',
                        flexDirection: 'column',
                        justifyContent: 'space-between',
                        gap: 10,
                        minWidth: 0
                      }}
                    >
                      <div>
                        <div className="row" style={{ justifyContent: 'space-between', gap: 6, marginBottom: 6 }}>
                          <span className={`badge ${tone.badge}`}>
                            <Icon name={isTrap ? 'alertTriangle' : 'award'} size={11} />
                            <span>{m.tag || 'Cơ hội nổi bật'}</span>
                          </span>
                          <span className={`badge ${getVerdictBadgeClass(m.verdict)}`}>
                            {m.verdict || 'THEO DÕI'}
                          </span>
                        </div>

                        <div className="row" style={{ gap: 6, marginBottom: 3 }}>
                          <span className="mono" style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--brand)' }}>
                            {m.skuCode}
                          </span>
                          <span className="muted" style={{ fontSize: 11 }}>
                            • {m.sourcePlatform || '1688'}
                          </span>
                        </div>

                        <div
                          style={{
                            fontWeight: 700,
                            fontSize: 13.5,
                            color: 'var(--text)',
                            lineHeight: 1.35,
                            marginBottom: 4
                          }}
                        >
                          {m.productName}
                        </div>

                        <div className="muted" style={{ fontSize: 11.5 }}>
                          Ngành: {m.category || 'Tổng hợp'}
                        </div>
                      </div>

                      <div
                        style={{
                          display: 'grid',
                          gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
                          gap: 8,
                          padding: '9px 10px',
                          borderRadius: 8,
                          background: '#ffffff',
                          border: '1px solid var(--border)'
                        }}
                      >
                        <div>
                          <div className="kv-label">Landed Cost</div>
                          <div className="tnum" style={{ fontWeight: 700, fontSize: 12.5 }}>
                            {fmtMoney(m.activeLandedCostVnd)}
                          </div>
                        </div>
                        <div>
                          <div className="kv-label">Giá bán mục tiêu</div>
                          <div className="tnum" style={{ fontWeight: 700, fontSize: 12.5 }}>
                            {fmtMoney(m.targetSalePriceVnd)}
                          </div>
                        </div>
                        <div>
                          <div className="kv-label">Lãi ròng / đơn</div>
                          <div
                            className="tnum"
                            style={{
                              fontWeight: 700,
                              fontSize: 12.5,
                              color: Number(m.netProfitVnd || 0) >= 0 ? 'var(--ok)' : 'var(--err)'
                            }}
                          >
                            {fmtMoney(m.netProfitVnd)}
                          </div>
                        </div>
                        <div>
                          <div className="kv-label">Biên lãi / Hệ số</div>
                          <div className="tnum" style={{ fontWeight: 700, fontSize: 12.5 }}>
                            {Number(m.netMarginPct || 0).toFixed(1)}% •{' '}
                            <span style={{ color: 'var(--brand)' }}>
                              {Number(m.priceMultiple || 0).toFixed(2)}x
                            </span>
                          </div>
                        </div>
                      </div>

                      <div className="row" style={{ gap: 7 }}>
                        <button
                          type="button"
                          className="btn sm"
                          style={{ flex: 1 }}
                          onClick={() => navigateModule('workflows', 'builder')}
                          title="Mở Workflow Studio cho luồng dropshipping"
                        >
                          <Icon name="gitBranch" size={13} />
                          <span>Mở Workflow</span>
                        </button>
                        <button
                          type="button"
                          className="btn ghost sm"
                          onClick={() => openVideoForSku(m.skuCode)}
                          title="Mở Studio Kịch bản & Render Video cho SKU này"
                        >
                          <Icon name="play" size={13} />
                          <span>Làm Video</span>
                        </button>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>

          {/* Recent Logs Compact Zero-Overflow Table */}
          <div>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
              <strong className="row" style={{ fontSize: 13.5, gap: 6 }}>
                <Icon name="history" size={15} />
                <span>Lịch sử Chạy Job Quét</span>
              </strong>
              <span className="muted tnum" style={{ fontSize: 11.5 }}>
                Hiển thị {recentLogs.length} lần chạy gần nhất
              </span>
            </div>

            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Thời điểm</th>
                    <th>Nguồn chạy</th>
                    <th className="right">Tỷ giá CNY</th>
                    <th className="right">Tin xu hướng</th>
                    <th>SKU / Thắng / Bẫy</th>
                    <th>Tóm tắt cơ hội nổi bật</th>
                    <th className="right">Thời gian</th>
                    <th>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {recentLogs.length === 0 ? (
                    <tr>
                      <td colSpan={8} className="center muted" style={{ padding: 18 }}>
                        {scannerLoading ? 'Đang tải nhật ký quét...' : 'Chưa có lịch sử chạy Job Quét.'}
                      </td>
                    </tr>
                  ) : (
                    recentLogs.map((log, idx) => {
                      const statusText = String(log.status || 'Success');
                      const summaryText =
                        typeof log.topOpportunitySummary === 'string' && log.topOpportunitySummary.trim()
                          ? log.topOpportunitySummary
                          : '—';
                      const isOk =
                        statusText.toLowerCase().includes('thành công') ||
                        statusText.toLowerCase().includes('ok') ||
                        statusText.toLowerCase().includes('hoàn tất') ||
                        statusText.toLowerCase().includes('success');
                      return (
                        <tr key={log.id ?? `${log.scannedAtUtc}-${idx}`}>
                          <td className="tnum" style={{ whiteSpace: 'nowrap' }}>
                            {fmtDate(log.scannedAtUtc)}
                          </td>
                          <td>
                            <span className="badge secondary">{log.triggerSource || 'Quét công khai'}</span>
                          </td>
                          <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                            {formatRate(log.cnyRateUsed)}
                          </td>
                          <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                            {Number(log.trendSignalsFound ?? 0)}
                          </td>
                          <td className="tnum" style={{ whiteSpace: 'nowrap' }}>
                            <strong>{log.totalSkusScanned ?? 0}</strong>
                            {' / '}
                            <span style={{ color: 'var(--ok)', fontWeight: 700 }}>{log.winnerCount ?? 0}</span>
                            {' / '}
                            <span style={{ color: 'var(--err)', fontWeight: 700 }}>{log.trapCount ?? 0}</span>
                          </td>
                          <td style={{ maxWidth: 320 }}>
                            <div style={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
                              {log.topOpportunitySku && (
                                <span className="mono badge primary" style={{ fontSize: 10.5, alignSelf: 'flex-start' }}>
                                  {log.topOpportunitySku}
                                </span>
                              )}
                              <span style={{ fontSize: 11.8, color: 'var(--text-secondary)', lineHeight: 1.35, wordBreak: 'break-word' }}>
                                {summaryText}
                              </span>
                            </div>
                          </td>
                          <td className="right mono" style={{ whiteSpace: 'nowrap' }}>
                            {Number(log.durationMs ?? 0).toLocaleString('vi-VN')} ms
                          </td>
                          <td style={{ whiteSpace: 'nowrap' }}>
                            <span className={`badge ${isOk ? 'success' : 'warning'}`}>{statusText}</span>
                          </td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </section>
      </div>
    );
  }

  function renderArbitrageView() {
    const evalPool = allOffers.length > 0 ? allOffers : items;
    const traps = evalPool.filter((x) => x.isRedOceanTrap || x.verdict === 'LOẠI');
    const winners = evalPool
      .filter((x) => x.verdict === 'NÊN LÀM')
      .sort((a, b) => b.netMarginPct - a.netMarginPct || b.netProfitVnd - a.netProfitVnd)
      .slice(0, 8);
    const categories = summary?.categories || [];

    return (
      <>
        <div className="view-header">
          <div>
            <h1 className="view-title">
              <Icon name="trendingUp" size={20} />
              <span>Phá vỡ Giá vốn 1688 &amp; 15 Ngành Hàng Ra Tiền</span>
            </h1>
            <p className="view-subtitle">
              Đối chiếu trực diện Bẫy Đại Dương Đỏ vs Micro-Niche / Combo thắng và 4 đòn bẩy hạ giá vốn sâu hơn mặt bằng 1688.
            </p>
          </div>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => navigateSubView('suppliers')}
          >
            <Icon name="store" size={14} />
            <span>Mở bảng NCC chi tiết</span>
          </button>
        </div>

        {renderWarmupBanner()}
        {renderUnitEconomicsBar()}

        <div className="dash-grid-equal">
          <div className="card">
            <div className="card-header">
              <h2 className="card-title" style={{ color: 'var(--err)' }}>
                <Icon name="alertTriangle" size={16} />
                <span>Bẫy Đại Dương Đỏ (LOẠI ngay khi nhập lẻ)</span>
              </h2>
              <span className="badge danger">{traps.length} mã cảnh báo</span>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 9 }}>
              {traps.length === 0 ? (
                <div className="muted">Không có mã bẫy đỏ trong bộ lọc hiện tại.</div>
              ) : (
                traps.map((t) => (
                  <div
                    key={t.id}
                    className="launch-item trap-row"
                    style={{ cursor: 'pointer' }}
                    onClick={() => setSelectedOffer(t)}
                  >
                    <div style={{ minWidth: 0, flex: 1 }}>
                      <div className="row" style={{ gap: 6 }}>
                        <span className="mono" style={{ fontSize: 11, fontWeight: 700, color: 'var(--err)' }}>{t.skuCode}</span>
                        <span className="badge danger">{t.verdict}</span>
                      </div>
                      <div style={{ fontWeight: 700, fontSize: 13 }}>{t.productName}</div>
                      <div className="muted" style={{ fontSize: 11.5 }}>{t.notes}</div>
                    </div>
                    <div className="right mono" style={{ flexShrink: 0 }}>
                      <div style={{ fontWeight: 800, color: 'var(--err)' }}>Vốn: {fmtMoney(t.activeLandedCostVnd)}</div>
                      <div className="muted" style={{ fontSize: 11 }}>TikTok VN: {fmtMoney(t.marketPriceTikTokVn)}</div>
                      <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--err)' }}>
                        Lãi: {fmtMoney(t.netProfitVnd)}
                      </div>
                    </div>
                  </div>
                ))
              )}
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h2 className="card-title" style={{ color: 'var(--ok)' }}>
                <Icon name="checkCircle" size={16} />
                <span>Micro-Niche &amp; Combo Thắng (Biên ròng &gt;= 15%)</span>
              </h2>
              <span className="badge success">{winners.length} mã nổi bật</span>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 9 }}>
              {winners.map((w) => (
                <div
                  key={w.id}
                  className="launch-item"
                  style={{ cursor: 'pointer' }}
                  onClick={() => setSelectedOffer(w)}
                >
                  <div style={{ minWidth: 0, flex: 1 }}>
                    <div className="row" style={{ gap: 6 }}>
                      <span className="mono" style={{ fontSize: 11, fontWeight: 700, color: 'var(--brand)' }}>{w.skuCode}</span>
                      <span className="badge success">{Number(w.priceMultiple).toFixed(2)}x</span>
                    </div>
                    <div style={{ fontWeight: 700, fontSize: 13 }}>{w.productName}</div>
                    <div className="muted" style={{ fontSize: 11.5 }}>{w.category} · {w.supplierRegion}</div>
                  </div>
                  <div className="right mono" style={{ flexShrink: 0 }}>
                    <div style={{ fontWeight: 800, color: 'var(--ok)' }}>+{fmtMoney(w.netProfitVnd)}</div>
                    <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--ok)' }}>{Number(w.netMarginPct).toFixed(1)}% ròng</div>
                    <div className="muted" style={{ fontSize: 11 }}>Vốn: {fmtMoney(w.activeLandedCostVnd)}</div>
                  </div>
                </div>
              ))}
            </div>
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">
              <Icon name="sliders" size={16} />
              <span>4 Chiến lược Phá vỡ Giá vốn (Cost-Down Playbook)</span>
            </h2>
            <span className="muted">Áp dụng trực tiếp xuống bộ lọc bảng nguồn hàng</span>
          </div>
          <div className="dash-grid-equal" style={{ marginBottom: 0 }}>
            {COST_DOWN_CARDS.map((c) => (
              <div key={c.id} className="pivot-card">
                <div className="row" style={{ justifyContent: 'space-between' }}>
                  <span className="row" style={{ gap: 7, fontWeight: 700, fontSize: 13.5 }}>
                    <Icon name={c.icon} size={16} />
                    <span>{c.title}</span>
                  </span>
                  <span className="badge primary">{c.tag}</span>
                </div>
                <p className="muted" style={{ margin: 0, fontSize: 12.5 }}>{c.desc}</p>
                <div>
                  <button
                    type="button"
                    className="btn ghost xs"
                    onClick={() => {
                      setCategoryFilter('Tất cả');
                      setPlatformFilter(c.filterPlatform || 'Tất cả');
                      setVerdictFilter(c.filterVerdict || 'Tất cả');
                      setSearchQuery('');
                      if (c.actionMode) setMode(c.actionMode);
                      navigateSubView('suppliers');
                    }}
                  >
                    <span>{c.actionLabel}</span>
                    <Icon name="arrowRight" size={12} />
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">
              <Icon name="barChart" size={16} />
              <span>Kiểm định 15 Ngành hàng (Tỷ lệ Winner &amp; Biên ròng Trung bình)</span>
            </h2>
            <span className="muted">Nhấn vào từng ngành để nhảy thẳng vào danh sách NCC</span>
          </div>
          <div className="pivot-grid">
            {categories.map((cat) => {
              const barPct = Math.max(8, Math.min(100, Math.round(cat.winnerRatePct)));
              return (
                <div key={cat.category} className="pivot-card">
                  <div className="row" style={{ justifyContent: 'space-between' }}>
                    <strong style={{ fontSize: 13.5 }}>{cat.category}</strong>
                    <span className={`badge ${cat.winnerRatePct >= 75 ? 'success' : cat.winnerRatePct >= 50 ? 'primary' : 'warning'}`}>
                      {cat.winnerCount}/{cat.totalOffers} Winner ({cat.winnerRatePct}%)
                    </span>
                  </div>
                  <div className="match-wrap">
                    <div className="match-bar-track">
                      <div className="match-bar-fill" style={{ width: `${barPct}%` }} />
                    </div>
                    <span className="mono" style={{ fontSize: 11.5, fontWeight: 700 }}>{cat.avgNetMarginPct}% ròng TB</span>
                  </div>
                  <div className="kv-grid" style={{ gap: 6 }}>
                    <div>
                      <div className="kv-label">Vốn thấp nhất</div>
                      <div className="kv-val mono">{fmtMoney(cat.cheapestLandedCostVnd)}</div>
                    </div>
                    <div>
                      <div className="kv-label">Hệ số giá TB</div>
                      <div className="kv-val mono">{Number(cat.avgPriceMultiple).toFixed(2)}x</div>
                    </div>
                  </div>
                  {Array.isArray(cat.strengths) && cat.strengths.length > 0 && (
                    <div style={{ fontSize: 11.5, color: 'var(--ok)', background: 'var(--ok-bg)', border: '1px solid var(--ok-border)', borderRadius: 7, padding: '6px 8px' }}>
                      <strong>Điểm mạnh:</strong> {cat.strengths.slice(0, 2).join(' · ')}
                    </div>
                  )}
                  {Array.isArray(cat.weaknesses) && cat.weaknesses.length > 0 && (
                    <div style={{ fontSize: 11.5, color: 'var(--warn)', background: 'var(--warn-bg)', border: '1px solid var(--warn-border)', borderRadius: 7, padding: '6px 8px' }}>
                      <strong>Lưu ý / Điểm yếu:</strong> {cat.weaknesses.slice(0, 2).join(' · ')}
                    </div>
                  )}
                  {cat.bestChannels && (
                    <div className="muted" style={{ fontSize: 11.2 }}>
                      <strong>Kênh bán tối ưu:</strong> {cat.bestChannels}
                    </div>
                  )}
                  <div className="row" style={{ gap: 6 }}>
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={() => {
                        setCategoryFilter(cat.category);
                        setPlatformFilter('Tất cả');
                        setVerdictFilter('Tất cả');
                        setSearchQuery('');
                        navigateSubView('suppliers');
                      }}
                    >
                      <span>Lọc {cat.category}</span>
                      <Icon name="arrowRight" size={12} />
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      </>
    );
  }

  function renderValidation14dView() {
    const topWinners = summary?.topWinners || [];
    const pctDone = allChecklistSteps.length > 0
      ? Math.round((doneStepsCount * 100) / allChecklistSteps.length)
      : 0;

    return (
      <>
        <div className="view-header">
          <div>
            <h1 className="view-title">
              <Icon name="listChecks" size={20} />
              <span>Kế hoạch Test Mẫu 14 Ngày (Vốn tối thiểu)</span>
            </h1>
            <p className="view-subtitle">
              Top 5 Winner SKUs xếp hạng tự động theo biên lãi &amp; uy tín xưởng, kèm checklist thực chiến 14 ngày.
            </p>
          </div>
          <div className="row">
            <span className="badge primary">Tiến độ: {doneStepsCount}/{allChecklistSteps.length} ({pctDone}%)</span>
            <button
              type="button"
              className="btn gray xs"
              onClick={() => {
                setChecklist({});
                notifyRef.current?.('Đã đặt lại tiến độ checklist 14 ngày.', 'ok');
              }}
            >
              Đặt lại checklist
            </button>
          </div>
        </div>

        {renderWarmupBanner()}
        {renderUnitEconomicsBar()}

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">
              <Icon name="award" size={16} />
              <span>Top 5 SKU Vượt Vòng Kiểm Định (Sẵn sàng Test 14 Ngày)</span>
            </h2>
            <span className="muted">Tự động xếp hạng theo Biên lãi ròng &amp; Điểm uy tín NCC</span>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>#</th>
                  <th>SKU &amp; Sản phẩm</th>
                  <th>Ngành</th>
                  <th>NCC &amp; Cụm xưởng</th>
                  <th className="right">Vốn về tay VN</th>
                  <th className="right">Giá bán mục tiêu</th>
                  <th className="right">Lãi ròng / đơn</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {topWinners.map((w, idx) => (
                  <tr key={w.id} className="row-clickable" onClick={() => setSelectedOffer(w)}>
                    <td className="mono" style={{ fontWeight: 800 }}>#{idx + 1}</td>
                    <td>
                      <div className="mono" style={{ fontSize: 11, color: 'var(--brand)', fontWeight: 700 }}>{w.skuCode}</div>
                      <div style={{ fontWeight: 700 }}>{w.productName}</div>
                    </td>
                    <td>{w.category}</td>
                    <td>
                      <div style={{ fontWeight: 600 }}>{w.supplierName}</div>
                      <div className="muted" style={{ fontSize: 11 }}>{w.supplierRegion} · {w.trustScore} sao</div>
                    </td>
                    <td className="right mono">{fmtMoney(w.activeLandedCostVnd)}</td>
                    <td className="right mono">{fmtMoney(w.targetSalePriceVnd)} ({Number(w.priceMultiple).toFixed(2)}x)</td>
                    <td className="right mono" style={{ color: 'var(--ok)', fontWeight: 800 }}>
                      +{fmtMoney(w.netProfitVnd)} ({Number(w.netMarginPct).toFixed(1)}%)
                    </td>
                    <td className="right" style={{ whiteSpace: 'nowrap' }}>
                      <div style={{ display: 'inline-flex', gap: 5 }}>
                        <button
                          type="button"
                          className="btn ghost xs"
                          onClick={(e) => {
                            e.stopPropagation();
                            setSelectedOffer(w);
                          }}
                        >
                          <Icon name="eye" size={13} />
                          <span>Chi tiết</span>
                        </button>
                        <button
                          type="button"
                          className="btn xs"
                          onClick={(e) => {
                            e.stopPropagation();
                            openVideoForSku(w.skuCode);
                          }}
                        >
                          <Icon name="play" size={13} />
                          <span>Video</span>
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        <div className="dash-grid-equal">
          {TEST_14D_PHASES.map((phase) => {
            const phaseDone = phase.steps.filter((s) => checklist[s.id]).length;
            return (
              <div key={phase.id} className="check-phase">
                <div className="row" style={{ justifyContent: 'space-between' }}>
                  <div>
                    <div className="mono" style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--brand)' }}>{phase.days}</div>
                    <strong style={{ fontSize: 14.5 }}>{phase.title}</strong>
                  </div>
                  <span className={`badge ${phaseDone === phase.steps.length ? 'success' : 'secondary'}`}>
                    {phaseDone}/{phase.steps.length} · {phase.badge}
                  </span>
                </div>
                {phase.steps.map((step) => {
                  const checked = Boolean(checklist[step.id]);
                  return (
                    <label key={step.id} className={`check-item ${checked ? 'done' : ''}`} style={{ marginBottom: 0 }}>
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() => setChecklist((prev) => ({ ...prev, [step.id]: !prev[step.id] }))}
                      />
                      <span style={{ fontSize: 12.8, fontWeight: checked ? 600 : 500, color: 'var(--text)' }}>
                        {step.text}
                      </span>
                    </label>
                  );
                })}
              </div>
            );
          })}
        </div>
      </>
    );
  }

  const bulkImported = bulkResult?.importedCount ?? bulkResult?.ImportedCount ?? 0;
  const bulkUpdated = bulkResult?.updatedCount ?? bulkResult?.UpdatedCount ?? 0;
  const bulkSkipped = bulkResult?.skippedCount ?? bulkResult?.SkippedCount ?? 0;
  const bulkErrors = bulkResult?.errors ?? bulkResult?.Errors ?? [];

  return (
    <div style={{ minWidth: 0, maxWidth: '100%' }}>
      <style>{`
        @keyframes opsScannerSpin {
          from { transform: rotate(0deg); }
          to { transform: rotate(360deg); }
        }
        .ops-spin {
          animation: opsScannerSpin 0.9s linear infinite;
        }
        .scanner-kpi-grid {
          display: grid;
          grid-template-columns: repeat(4, minmax(0, 1fr));
          gap: 12px;
          margin-bottom: 16px;
        }
        .scanner-movers-grid {
          display: grid;
          grid-template-columns: repeat(3, minmax(0, 1fr));
          gap: 12px;
        }
        .trend-feed-grid {
          display: grid;
          grid-template-columns: repeat(2, minmax(0, 1fr));
          gap: 12px;
        }
        .trend-alert-card {
          border: 1px solid var(--border);
          background: #ffffff;
          border-radius: 12px;
          padding: 13px 14px;
          display: flex;
          flex-direction: column;
          justify-content: space-between;
          gap: 8px;
          min-width: 0;
          box-shadow: var(--shadow-xs);
        }
        .trend-alert-card:hover {
          border-color: var(--brand-border);
          box-shadow: var(--shadow-sm);
        }
        @media (max-width: 1220px) {
          .scanner-movers-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
        }
        @media (max-width: 960px) {
          .scanner-kpi-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
          .trend-feed-grid { grid-template-columns: 1fr; }
        }
        @media (max-width: 640px) {
          .scanner-kpi-grid,
          .scanner-movers-grid { grid-template-columns: 1fr; }
        }
      `}</style>

      {subView === 'scanner'
        ? renderScannerView()
        : subView === 'arbitrage'
        ? renderArbitrageView()
        : subView === 'validation-14d'
        ? renderValidation14dView()
        : renderSuppliersView()}

      <SkuAnalysis360Drawer
        offer={selectedOffer}
        onClose={() => setSelectedOffer(null)}
        cnyRate={cnyRate}
        mode={mode}
        channel={channel}
        returnRatePct={returnRatePct}
        deletingId={deletingId}
        onEdit={(item) => openEditModal(item)}
        onDelete={(item) => handleDeleteOffer(item)}
        onOpenVideo={(sku) => openVideoForSku(sku)}
        onNavigateModule={(tabId, targetSub) => navigateModule(tabId, targetSub)}
        onCopyText={handleCopyText}
        notify={notifyRef.current}
      />

      {modalOpen && (
        <div
          className="modal-bg"
          onMouseDown={(e) => { offerBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!saving && offerBackdropDownRef.current && e.target === e.currentTarget) setModalOpen(false);
            offerBackdropDownRef.current = false;
          }}
        >
          <div className="modal wide" role="dialog" aria-modal="true" aria-label={editingId ? 'Sửa hồ sơ nguồn hàng' : 'Thêm NCC mới'}>
            <div className="modal-head">
              <h2>{editingId ? `Cập nhật NCC ${form.skuCode}` : 'Thêm Nhà cung cấp / Nguồn hàng mới'}</h2>
              <button type="button" className="btn gray xs" onClick={() => setModalOpen(false)} aria-label="Đóng">
                <Icon name="x" size={14} />
              </button>
            </div>
            <form onSubmit={handleSaveModal}>
              <div className="modal-body">
                <div className="form-grid">
                  <div>
                    <label htmlFor="f-sku">Mã SKU *</label>
                    <input id="f-sku" required value={form.skuCode} onChange={(e) => setForm({ ...form, skuCode: e.target.value })} placeholder="VD: OFF-DESK-PAD" />
                  </div>
                  <div>
                    <label htmlFor="f-name">Tên sản phẩm *</label>
                    <input id="f-name" required value={form.productName} onChange={(e) => setForm({ ...form, productName: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-cat">Ngành hàng *</label>
                    <select id="f-cat" value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })}>
                      {CATEGORIES.filter((c) => c !== 'Tất cả').map((c) => <option key={c} value={c}>{c}</option>)}
                    </select>
                  </div>
                  <div>
                    <label htmlFor="f-niche">Phân khúc ngách</label>
                    <input id="f-niche" value={form.subNiche} onChange={(e) => setForm({ ...form, subNiche: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-plat">Nền tảng nguồn *</label>
                    <select id="f-plat" value={form.sourcePlatform} onChange={(e) => setForm({ ...form, sourcePlatform: e.target.value })}>
                      {PLATFORMS.filter((p) => p !== 'Tất cả').map((p) => <option key={p} value={p}>{p}</option>)}
                    </select>
                  </div>
                  <div>
                    <label htmlFor="f-sup">Tên Nhà cung cấp *</label>
                    <input id="f-sup" required value={form.supplierName} onChange={(e) => setForm({ ...form, supplierName: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-reg">Cụm xưởng / Khu vực</label>
                    <input id="f-reg" value={form.supplierRegion} onChange={(e) => setForm({ ...form, supplierRegion: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-badge">Huy hiệu</label>
                    <select id="f-badge" value={form.badgeTier} onChange={(e) => setForm({ ...form, badgeTier: e.target.value })}>
                      <option value="Đầu Trâu 1688">Đầu Trâu 1688</option>
                      <option value="Xưởng Thực lực 1688">Xưởng Thực lực 1688</option>
                      <option value="TikTok Mall / Top Shop">TikTok Mall / Top Shop</option>
                      <option value="Tổng kho Sỉ VN">Tổng kho Sỉ VN</option>
                    </select>
                  </div>
                  <div>
                    <label htmlFor="f-cny">Giá xưởng (CNY ¥)</label>
                    <input id="f-cny" type="number" step="0.1" min={0} value={form.factoryPriceCny} onChange={(e) => setForm({ ...form, factoryPriceCny: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-shipcn">Ship nội địa TQ (CNY ¥)</label>
                    <input id="f-shipcn" type="number" step="0.1" min={0} value={form.domesticCnShipCny} onChange={(e) => setForm({ ...form, domesticCnShipCny: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-local">Giá Tổng kho VN (VND)</label>
                    <input id="f-local" type="number" min={0} value={form.localWholesaleVnd} onChange={(e) => setForm({ ...form, localWholesaleVnd: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-wt">Cân nặng (kg) *</label>
                    <input id="f-wt" type="number" step="0.01" min={0.01} required value={form.weightKg} onChange={(e) => setForm({ ...form, weightKg: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-mkt">Giá TikTok VN (VND)</label>
                    <input id="f-mkt" type="number" min={0} value={form.marketPriceTikTokVn} onChange={(e) => setForm({ ...form, marketPriceTikTokVn: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-tgt">Giá bán mục tiêu (VND) *</label>
                    <input id="f-tgt" type="number" min={1000} required value={form.targetSalePriceVnd} onChange={(e) => setForm({ ...form, targetSalePriceVnd: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-trust">Điểm uy tín (0-5)</label>
                    <input id="f-trust" type="number" step="0.1" min={0} max={5} value={form.trustScore} onChange={(e) => setForm({ ...form, trustScore: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-moq">MOQ</label>
                    <input id="f-moq" type="number" min={1} value={form.moq} onChange={(e) => setForm({ ...form, moq: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-kw">Từ khóa tiếng Trung 1688</label>
                    <input id="f-kw" value={form.searchKeywordCn} onChange={(e) => setForm({ ...form, searchKeywordCn: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-url">Link nguồn HTTPS</label>
                    <input id="f-url" type="url" placeholder="https://s.1688.com/..." value={form.sourceUrl} onChange={(e) => setForm({ ...form, sourceUrl: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-tturl">Link TikTok Shop đối chiếu (https://)</label>
                    <input id="f-tturl" type="url" placeholder="https://www.tiktok.com/..." value={form.tikTokBenchmarkUrl} onChange={(e) => setForm({ ...form, tikTokBenchmarkUrl: e.target.value })} />
                  </div>
                </div>
                <div className="form-grid" style={{ marginTop: 11 }}>
                  <div>
                    <label htmlFor="f-cd">Chiến lược Cost-Down</label>
                    <textarea id="f-cd" rows={2} value={form.costDownStrategy} onChange={(e) => setForm({ ...form, costDownStrategy: e.target.value })} />
                  </div>
                  <div>
                    <label htmlFor="f-combo">Ý tưởng Combo / B2B</label>
                    <textarea id="f-combo" rows={2} value={form.comboIdea} onChange={(e) => setForm({ ...form, comboIdea: e.target.value })} />
                  </div>
                </div>
                <div style={{ marginTop: 11 }}>
                  <label htmlFor="f-notes">Ghi chú đàm phán / Đóng gói</label>
                  <textarea id="f-notes" rows={2} placeholder="Lưu ý MOQ, đóng gói chống sốc, biến động giá theo mùa..." value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} />
                </div>
                <div style={{ marginTop: 10 }}>
                  <label className="row" style={{ gap: 8, cursor: 'pointer' }}>
                    <input type="checkbox" checked={form.isRedOceanTrap} onChange={(e) => setForm({ ...form, isRedOceanTrap: e.target.checked })} />
                    <span>Đánh dấu là Bẫy Đại Dương Đỏ (giá vốn về tay sát/cao hơn giá sàn VN)</span>
                  </label>
                </div>
              </div>
              <div className="modal-foot">
                <button type="button" className="btn gray sm" onClick={() => setModalOpen(false)}>Hủy</button>
                <button type="submit" className="btn sm" disabled={saving}>
                  {saving ? 'Đang lưu...' : editingId ? 'Lưu cập nhật' : 'Tạo NCC mới'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {bulkOpen && (
        <div
          className="modal-bg"
          onMouseDown={(e) => { bulkBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!importingBulk && bulkBackdropDownRef.current && e.target === e.currentTarget) setBulkOpen(false);
            bulkBackdropDownRef.current = false;
          }}
        >
          <div className="modal wide" role="dialog" aria-modal="true" aria-label="Nhập hàng loạt CSV">
            <div className="modal-head">
              <h2>Nhập hàng loạt CSV (Tối đa 50 NCC / lần — Công khai)</h2>
              <button type="button" className="btn gray xs" onClick={() => setBulkOpen(false)} aria-label="Đóng">
                <Icon name="x" size={14} />
              </button>
            </div>
            <form onSubmit={handleBulkImportSubmit}>
              <div className="modal-body">
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                  <span className="muted" style={{ fontSize: 12 }}>
                    Cột chuẩn: <code className="mono">{CSV_HEADER_LINE}</code>
                  </span>
                  <button
                    type="button"
                    className="btn ghost xs"
                    onClick={() => setCsvText(CSV_SAMPLE_LINES)}
                  >
                    <Icon name="copy" size={12} />
                    <span>Chèn mẫu 2 dòng CSV</span>
                  </button>
                </div>

                <label htmlFor="bulk-csv-text">Nội dung CSV / Danh sách SKU</label>
                <textarea
                  id="bulk-csv-text"
                  rows={8}
                  className="mono"
                  style={{ fontSize: 12 }}
                  placeholder={CSV_SAMPLE_LINES}
                  value={csvText}
                  onChange={(e) => setCsvText(e.target.value)}
                />

                <div style={{ marginTop: 10 }}>
                  <label className="row" style={{ gap: 8, cursor: 'pointer' }}>
                    <input
                      type="checkbox"
                      checked={updateExisting}
                      onChange={(e) => setUpdateExisting(e.target.checked)}
                    />
                    <span>Cập nhật nếu trùng mã SKU</span>
                  </label>
                </div>

                {bulkResult && (
                  <div
                    style={{
                      marginTop: 12,
                      padding: 12,
                      borderRadius: 10,
                      border: '1px solid var(--border)',
                      background: 'var(--surface-subtle)'
                    }}
                  >
                    <div className="row" style={{ gap: 8, marginBottom: bulkErrors.length > 0 ? 8 : 0 }}>
                      <span className="badge success">Thêm mới (ImportedCount): {bulkImported}</span>
                      <span className="badge info">Cập nhật (UpdatedCount): {bulkUpdated}</span>
                      <span className="badge warning">Bỏ qua (SkippedCount): {bulkSkipped}</span>
                    </div>
                    {bulkErrors.length > 0 && (
                      <div
                        style={{
                          padding: 8,
                          borderRadius: 7,
                          background: 'var(--err-bg)',
                          border: '1px solid var(--err-border)',
                          color: 'var(--err)',
                          fontSize: 12
                        }}
                      >
                        <strong>Chi tiết lỗi / bỏ qua ({bulkErrors.length}):</strong>
                        <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
                          {bulkErrors.map((errLine, idx) => (
                            <li key={idx}>{errLine}</li>
                          ))}
                        </ul>
                      </div>
                    )}
                  </div>
                )}
              </div>
              <div className="modal-foot">
                <button type="button" className="btn gray sm" onClick={() => setBulkOpen(false)}>Đóng</button>
                <button type="submit" className="btn sm" disabled={importingBulk}>
                  <Icon name="layers" size={14} />
                  <span>{importingBulk ? 'Đang nhập CSV...' : 'Thực thi Nhập CSV'}</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
