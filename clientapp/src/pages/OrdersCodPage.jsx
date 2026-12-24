import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import DetailDrawer from '../components/DetailDrawer';
import Icon from '../components/Icons';
import ExportButton from '../components/ExportButton';
import KpiCard from '../components/KpiCard';
import PaginationBar from '../components/PaginationBar';
import Tt78XmlPreviewModal from '../components/Tt78XmlPreviewModal';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../api/client';
import { useVinaPageExport } from '../vinacore-ui';

const CHANNELS = [
  'Tất cả',
  'TikTok Shop',
  'Shopee',
  'Facebook Ads',
  'Zalo OA',
  'B2B Doanh nghiệp'
];

const ORDER_STATUSES = [
  'Tất cả',
  'Mới tạo',
  'Chờ xác nhận ZNS',
  'Đã đóng gói',
  'Đang giao',
  'Giao thành công',
  'Hoàn COD'
];

const RISK_LEVELS = ['Tất cả', 'Cao', 'Trung bình', 'Thấp'];

const CARRIERS = ['SPX Express', 'Giao Hàng Nhanh (GHN)', 'Viettel Post', 'J&T Express', 'GHTK'];

const PROVINCES = [
  'TP. Hồ Chí Minh',
  'Hà Nội',
  'Đà Nẵng',
  'Cần Thơ',
  'Hải Phòng',
  'Bình Dương',
  'Đồng Nai',
  'Nghệ An',
  'Thanh Hóa',
  'Khánh Hòa'
];

const REMOTE_PROVINCES = [
  'Cà Mau',
  'Kiên Giang',
  'Phú Quốc',
  'Hà Giang',
  'Cao Bằng',
  'Lai Châu',
  'Điện Biên',
  'Côn Đảo',
  'Lý Sơn'
];

const CHANNEL_BENCHMARKS_2026 = [
  {
    key: 'tiktok',
    title: 'TikTok Shop',
    badge: 'Hoàn 10–18%',
    badgeClass: 'badge warning',
    line: '12–15% + 6% + 3k, hoàn 10–18%, Non-Mall chịu 100% ship hoàn',
    toneBg: 'linear-gradient(135deg, #fffbeb 0%, #ffffff 100%)',
    toneBorder: '#fde68a'
  },
  {
    key: 'shopee',
    title: 'Shopee VN',
    badge: 'PiShip 2k',
    badgeClass: 'badge info',
    line: '10–16% + 6% + 3k + PiShip 2k miễn 100% ship hoàn',
    toneBg: 'linear-gradient(135deg, #f0f9ff 0%, #ffffff 100%)',
    toneBorder: '#bae6fd'
  },
  {
    key: 'landing',
    title: 'Landing Page COD',
    badge: '28k ship hoàn',
    badgeClass: 'badge danger',
    line: '2% cổng + 26% Ads + 28k ship hoàn 2 chiều',
    toneBg: 'linear-gradient(135deg, #fef2f2 0%, #ffffff 100%)',
    toneBorder: '#fecaca'
  }
];

function computeOrderUnitAnalysis(order) {
  if (!order) return null;
  const totalVal = Math.max(0, Number(order.totalValueVnd) || 0);
  const landedCost = Math.max(0, Number(order.landedCostTotalVnd) || 0);
  const platformAndShip = Math.max(0, Number(order.platformAndShipCostVnd) || 0);
  const channel = String(order.channel || '');
  const isTikTok = channel.includes('TikTok');
  const isShopee = channel.includes('Shopee');
  const isB2B = channel.includes('B2B');

  const infraFeeVnd = isTikTok || isShopee ? 3000 : 0;
  const remainingPlatformAndShip = Math.max(0, platformAndShip - infraFeeVnd);
  const deliveredProfitVnd = totalVal - landedCost - platformAndShip;
  const deliveredMarginPct = totalVal > 0 ? Math.round((deliveredProfitVnd * 1000) / totalVal) / 10 : 0;

  // Match backend OrdersController.cs Hoàn COD formula: -(28000 + round(totalValueVnd * 0.08))
  const codReturnFeeVnd = 28000;
  const codReturnWearAndAdsVnd = Math.round(totalVal * 0.08);
  const codBombLossVnd = -(codReturnFeeVnd + codReturnWearAndAdsVnd);

  const ordersToRecoverOneBomb =
    deliveredProfitVnd > 0 ? Math.ceil(Math.abs(codBombLossVnd) / deliveredProfitVnd) : null;

  let channelFeeBreakdown = '2% cổng + ~26% Ads & vận chuyển (Landing Page / FB / Zalo)';
  let returnRuleNote = 'Landing Page / FB COD tự chịu 28.000đ ship hoàn 2 chiều + chi phí Ads đã đốt.';
  if (isTikTok) {
    channelFeeBreakdown = '12–15% hoa hồng/sàn + ~6% thanh toán/ship + 3.000đ phí hạ tầng';
    returnRuleNote = 'Non-Mall TikTok Shop chịu 100% ship hoàn (hoàn TB ngành 10–18%).';
  } else if (isShopee) {
    channelFeeBreakdown = '10–16% cố định/dịch vụ + 6% + 3.000đ hạ tầng + PiShip 2.000đ';
    returnRuleNote = 'Có PiShip 2k được miễn 100% ship hoàn, nhưng vẫn mất chi phí đóng gói/tồn kho.';
  } else if (isB2B) {
    channelFeeBreakdown = '4% xử lý chứng từ / VAT B2B + cước vận chuyển lô';
    returnRuleNote = 'Đơn B2B theo hợp đồng doanh nghiệp, rủi ro bom COD rất thấp.';
  }

  const score = Number(order.riskScore) || 0;
  const isVietQr = order.paymentMethod === 'VietQR';
  const isRemote = REMOTE_PROVINCES.some((p) =>
    String(order.province || '').toLowerCase().includes(p.toLowerCase())
  );
  const isHighValueCod = !isVietQr && totalVal > 500000;
  const priorReturns = Number(order.priorReturnCount) || 0;

  const bullSignals = [];
  if (isVietQr) bullSignals.push('Đã thanh toán trước qua VietQR — 0% rủi ro bom hàng khi nhận.');
  if (order.znsConfirmed && !isVietQr) bullSignals.push('Khách đã xác nhận đơn qua Zalo ZNS / CSKH.');
  if (priorReturns === 0) bullSignals.push('Lịch sử SĐT sạch: 0 lần hoàn/bom hàng trước đó.');
  if (!isRemote) bullSignals.push(`Tuyến giao thuận lợi (${order.province || 'Nội địa'}) qua ${order.carrierName || 'ĐVVC'}.`);
  if (deliveredProfitVnd > 0) {
    bullSignals.push(`Biên lãi ròng dự kiến +${fmtMoney(deliveredProfitVnd)} (${deliveredMarginPct}%) nếu giao thành công.`);
  }
  if (isB2B) bullSignals.push('Khách B2B doanh nghiệp — có chứng từ & đầu mối nhận hàng cố định.');

  const bearSignals = [];
  if (!isVietQr) bearSignals.push('Hình thức COD thu hộ — khách có thể từ chối nhận tại cửa.');
  if (priorReturns > 0) {
    bearSignals.push(`Khách từng hoàn/bom hàng ${priorReturns} lần trước đó (+${priorReturns * 25} điểm rủi ro).`);
  }
  if (isHighValueCod) {
    bearSignals.push(`Đơn COD giá trị cao (${fmtMoney(totalVal)} > 500.000đ) — tổn thất bom đơn lên tới ${fmtMoney(Math.abs(codBombLossVnd))}.`);
  } else if (!isVietQr && totalVal > 300000) {
    bearSignals.push(`Đơn COD giá trị trung bình-cao (${fmtMoney(totalVal)} > 300.000đ).`);
  }
  if (!isVietQr && !order.znsConfirmed) {
    bearSignals.push('Chưa xác nhận Zalo ZNS — chưa chốt được khung giờ & thiện chí nhận hàng.');
  }
  if (isRemote) {
    bearSignals.push(`Tuyến giao xa/biên giới/hải đảo (${order.province}) — thời gian transit dài dễ đổi ý.`);
  }
  if (channel.includes('Facebook') || isTikTok) {
    bearSignals.push(`Kênh ${channel} có tỷ lệ mua ngẫu hứng cao (benchmark hoàn 10–18%).`);
  }
  if (bearSignals.length === 0) {
    bearSignals.push('Không phát hiện tín hiệu rủi ro đáng kể — vẫn nên dán tem QR MiniStamp chống tráo.');
  }

  let verdict = 'GO';
  let verdictTitle = 'GO — Xuất kho đóng gói ngay';
  let verdictDesc = 'Đơn an toàn (đã VietQR hoặc xác nhận ZNS với điểm rủi ro thấp). Bàn giao ĐVVC ngay.';
  let verdictBadge = 'badge success';

  if (!isVietQr && (score > 60 || priorReturns >= 2)) {
    verdict = 'HOLD';
    verdictTitle = 'CHẶN XUẤT KHO — Ép cọc / Đổi VietQR -15.000đ';
    verdictDesc = 'Điểm rủi ro COD cao (>60) hoặc từng bom hàng nhiều lần. Bắt buộc gọi/ZNS và mời chuyển khoản VietQR trước khi gửi ĐVVC.';
    verdictBadge = 'badge danger';
  } else if (!isVietQr && !order.znsConfirmed) {
    verdict = 'VERIFY';
    verdictTitle = 'TẠM GIỮ — Gửi ZNS xác nhận trong 2h';
    verdictDesc = 'Đơn COD chưa xác nhận ZNS. Gửi tin nhắn Zalo ZNS tự động chốt địa chỉ trước khi in vận đơn.';
    verdictBadge = 'badge warning';
  }

  return {
    totalVal,
    landedCost,
    platformAndShip,
    infraFeeVnd,
    remainingPlatformAndShip,
    deliveredProfitVnd,
    deliveredMarginPct,
    codReturnFeeVnd,
    codReturnWearAndAdsVnd,
    codBombLossVnd,
    ordersToRecoverOneBomb,
    channelFeeBreakdown,
    returnRuleNote,
    bullSignals,
    bearSignals,
    verdict,
    verdictTitle,
    verdictDesc,
    verdictBadge
  };
}

const MAX_WARMUP_ATTEMPTS = 24;
const MAX_TRANSIENT_RETRIES = 6;
const WARMUP_RETRY_MS = 2500;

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

function buildOrderConfirmationTemplates(order) {
  if (!order) return { znsMessage: '', emailSubject: '', emailBody: '', isHighRiskCod: false, deliveryEta: '' };
  const isHighRiskCod =
    order.paymentMethod === 'COD' &&
    (order.riskLevel === 'Cao' || Number(order.riskScore) > 60);
  const province = order.province || 'Toàn quốc';
  const isMajorHub =
    province.includes('Hồ Chí Minh') ||
    province.includes('Hà Nội') ||
    province.includes('Đà Nẵng');
  const deliveryEta = isMajorHub ? '1–2 ngày làm việc' : '2–4 ngày làm việc';
  const amountText = fmtMoney(order.totalValueVnd);
  const discountedVietQrText = fmtMoney(Math.max(0, (Number(order.totalValueVnd) || 0) - 15000));
  const qty = Math.max(1, Number(order.quantity) || 1);
  const carrier = order.carrierName || 'ĐVVC đối tác';
  const miniStampBatch = `MS-2026-${String(order.skuCode || 'SKU').toUpperCase()}`;

  const znsLines = [
    `[Zalo ZNS — Xác nhận đơn hàng ${order.orderCode}]`,
    `Xin chào ${order.customerName || 'Quý khách'},`,
    `DropshipOpsVN xác nhận đơn ${order.orderCode} (${order.channel || 'TMĐT'}):`,
    `- Sản phẩm: ${order.skuCode} · ${order.productName || 'Sản phẩm chính hãng'} (SL: ${qty})`,
    `- Tổng thanh toán: ${amountText} (${order.paymentMethod || 'COD'})`,
    `- Giao qua ${carrier} đến ${province} · Dự kiến: ${deliveryEta}`,
    isHighRiskCod
      ? `🎁 Ưu đãi VietQR -15.000đ: Đơn COD cần xác nhận nhanh — chuyển khoản VietQR chỉ còn ${discountedVietQrText} và được ưu tiên xuất kho hỏa tốc ngay!`
      : `🛡️ Bảo hành điện tử MiniStamp: Vui lòng giữ nguyên tem QR (${miniStampBatch}) khi nhận hàng để kích hoạt bảo hành 12 tháng & đổi mới 7 ngày.`,
    `Vui lòng phản hồi "XÁC NHẬN" để kho đóng gói và bàn giao vận chuyển ngay.`
  ];

  const emailSubject = `[DropshipOpsVN] Xác nhận đơn hàng ${order.orderCode} (${order.skuCode}) — ${amountText}`;
  const emailBody = [
    `Kính chào ${order.customerName || 'Quý khách'},`,
    ``,
    `Cảm ơn Quý khách đã đặt hàng tại DropshipOpsVN. Thông tin chi tiết đơn hàng của Quý khách:`,
    `- Mã đơn hàng (OrderCode): ${order.orderCode}`,
    `- Kênh đặt hàng: ${order.channel || 'TMĐT'}`,
    `- Mã SKU & Sản phẩm: ${order.skuCode} — ${order.productName || 'Sản phẩm'} (Số lượng: ${qty})`,
    `- Tổng giá trị thanh toán (Amount): ${amountText} (${order.paymentMethod || 'COD'})`,
    `- Thời gian giao dự kiến (Delivery ETA): ${deliveryEta} qua ${carrier} tới ${province}`,
    ...(isHighRiskCod
      ? [
          ``,
          `[ƯU ĐÃI CHUYỂN ĐỔI VIETQR -15.000Đ]`,
          `Thanh toán trước qua VietQR cho đơn ${order.orderCode} để được giảm ngay 15.000đ (chỉ còn ${discountedVietQrText}) và xuất kho ưu tiên.`
        ]
      : []),
    ``,
    `[CHÍNH SÁCH BẢO HÀNH & TEM QR MINISTAMP (NĐ 43)]`,
    `- Mã lô tem bảo hành MiniStamp: ${miniStampBatch}`,
    `- Mỗi kiện hàng đều dán tem QR MiniStamp & nhãn phụ NĐ 43 chống tráo hàng.`,
    `- Quét mã QR trên tem để kích hoạt bảo hành điện tử 12 tháng, đổi mới 1-1 trong 7 ngày nếu có lỗi từ nhà sản xuất.`,
    ``,
    `Trân trọng,`,
    `Đội ngũ CSKH & Vận hành DropshipOpsVN`
  ].join('\n');

  return {
    znsMessage: znsLines.join('\n'),
    emailSubject,
    emailBody,
    isHighRiskCod,
    deliveryEta
  };
}

const EMPTY_SUMMARY = {
  totalOrders: 0,
  pendingOrders: 0,
  highRiskOrders: 0,
  codOrdersCount: 0,
  vietQrOrdersCount: 0,
  deliveredOrdersCount: 0,
  returnedOrdersCount: 0,
  codReturnRatePct: 0,
  totalRevenueVnd: 0,
  totalNetProfitVnd: 0
};

function getStatusBadgeClass(status) {
  switch (status) {
    case 'Giao thành công':
      return 'badge success';
    case 'Hoàn COD':
      return 'badge danger';
    case 'Chờ xác nhận ZNS':
      return 'badge warning';
    case 'Đang giao':
      return 'badge info';
    case 'Đã đóng gói':
      return 'badge primary';
    default:
      return 'badge secondary';
  }
}

function getRiskColor(score) {
  if (score > 60) return 'var(--err)';
  if (score > 30) return '#d97706';
  return 'var(--ok)';
}

function getRiskBadgeClass(riskLevel, score) {
  if (riskLevel === 'Cao' || score > 60) return 'badge danger';
  if (riskLevel === 'Trung bình' || score > 30) return 'badge warning';
  return 'badge success';
}

function estimateLocalCodRisk(paymentMethod, priorReturnCount, channel, totalValueVnd) {
  if (paymentMethod === 'VietQR') {
    return { score: 8, level: 'Thấp', hint: 'Đã thanh toán trước qua VietQR — an toàn xuất kho ngay.' };
  }
  let score = 22;
  if (priorReturnCount >= 2) score += 45;
  else if (priorReturnCount === 1) score += 22;
  if (channel === 'Facebook Ads') score += 16;
  else if (channel === 'TikTok Shop') score += 10;
  if (totalValueVnd >= 1000000) score += 12;
  const clamped = Math.min(99, Math.max(5, score));
  if (clamped > 60) {
    return {
      score: clamped,
      level: 'Cao',
      hint: 'Rủi ro bom COD cao — hệ thống sẽ xếp trạng thái Chờ xác nhận ZNS hoặc đề xuất đổi VietQR.'
    };
  }
  if (clamped > 30) {
    return {
      score: clamped,
      level: 'Trung bình',
      hint: 'Nên gửi tin Zalo ZNS xác nhận địa chỉ trước khi bàn giao đơn vị vận chuyển.'
    };
  }
  return {
    score: clamped,
    level: 'Thấp',
    hint: 'Tín nhiệm tốt — có thể đóng gói & bàn giao vận chuyển ngay.'
  };
}

export default function OrdersCodPage({ offers = [], notify }) {
  const notifyRef = useRef(notify);
  notifyRef.current = notify;

  const [orders, setOrders] = useState([]);
  const [summary, setSummary] = useState(EMPTY_SUMMARY);
  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [error, setError] = useState('');

  // Filters & Pagination
  const [q, setQ] = useState('');
  const [channelFilter, setChannelFilter] = useState('Tất cả');
  const [statusFilter, setStatusFilter] = useState('Tất cả');
  const [riskFilter, setRiskFilter] = useState('Tất cả');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);

  useEffect(() => {
    setPage(1);
  }, [q, channelFilter, statusFilter, riskFilter]);

  // Action busy state
  const [busyId, setBusyId] = useState(null);
  const [tt78OrderModal, setTt78OrderModal] = useState(null);

  // Mail & Zalo ZNS confirmation modal state
  const [znsModalOrder, setZnsModalOrder] = useState(null);

  // Order 360° DetailDrawer state
  const [selectedOrderId, setSelectedOrderId] = useState(null);
  const [drawerTab, setDrawerTab] = useState('pnl');

  const manualRefreshAbortRef = useRef(null);
  const manualRefreshTimerRef = useRef(null);
  const znsBackdropDownRef = useRef(false);
  const createBackdropDownRef = useRef(false);

  // Create modal
  const [showCreate, setShowCreate] = useState(false);
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState({
    channel: 'TikTok Shop',
    customerName: '',
    customerPhone: '',
    province: 'TP. Hồ Chí Minh',
    skuCode: '',
    quantity: 1,
    paymentMethod: 'COD',
    priorReturnCount: 0,
    carrierName: 'SPX Express',
    notes: ''
  });

  useEffect(() => {
    if (offers.length > 0 && !form.skuCode) {
      setForm((prev) => ({ ...prev, skuCode: offers[0].skuCode || 'OFF-LIGHTBAR-PRO' }));
    }
  }, [offers, form.skuCode]);

  const loadOrders = useCallback(async (signal) => {
    const res = await api.getOrders(
      {
        q: q.trim() || undefined,
        channel: channelFilter !== 'Tất cả' ? channelFilter : undefined,
        status: statusFilter !== 'Tất cả' ? statusFilter : undefined,
        riskLevel: riskFilter !== 'Tất cả' ? riskFilter : undefined
      },
      { signal }
    );
    return res;
  }, [q, channelFilter, statusFilter, riskFilter]);

  useEffect(() => {
    let cancelled = false;
    let timerId = null;
    const controller = new AbortController();

    async function fetchWithWarmup(attempt = 0, transientAttempt = 0) {
      if (attempt === 0 && transientAttempt === 0) {
        setLoading(true);
        setError('');
      }
      try {
        const res = await loadOrders(controller.signal);
        if (cancelled || controller.signal.aborted) return;

        if (res?.warmingUp === true) {
          setWarmingUp(true);
          setWarmupAttempt(attempt + 1);
          if (attempt < MAX_WARMUP_ATTEMPTS) {
            timerId = setTimeout(() => fetchWithWarmup(attempt + 1, 0), WARMUP_RETRY_MS);
          } else {
            setLoading(false);
            setError('Hệ thống khởi tạo dữ liệu quá thời gian chờ, vui lòng bấm Làm mới.');
            notifyRef.current?.('Máy chủ đang khởi tạo dữ liệu quá lâu.', 'err');
          }
          return;
        }

        setWarmingUp(false);
        setWarmupAttempt(0);
        setSummary(res?.summary || EMPTY_SUMMARY);
        setOrders(Array.isArray(res?.items) ? res.items : []);
        setLoading(false);
      } catch (err) {
        if (cancelled || controller.signal.aborted || err?.name === 'AbortError') return;
        if (isTransientColdStartError(err) && transientAttempt < MAX_TRANSIENT_RETRIES) {
          setWarmingUp(true);
          setWarmupAttempt(transientAttempt + 1);
          timerId = setTimeout(() => fetchWithWarmup(attempt, transientAttempt + 1), WARMUP_RETRY_MS);
          return;
        }
        setWarmingUp(false);
        setLoading(false);
        setError(err?.message || 'Không thể tải danh sách đơn hàng.');
        notifyRef.current?.(err?.message || 'Không thể tải danh sách đơn hàng.', 'err');
      }
    }

    fetchWithWarmup(0, 0);

    return () => {
      cancelled = true;
      controller.abort();
      if (timerId) clearTimeout(timerId);
    };
  }, [loadOrders]);

  useEffect(() => {
    return () => {
      if (manualRefreshAbortRef.current) manualRefreshAbortRef.current.abort();
      if (manualRefreshTimerRef.current) clearTimeout(manualRefreshTimerRef.current);
    };
  }, []);

  const runManualRefresh = useCallback(async (transientAttempt = 0) => {
    if (manualRefreshTimerRef.current) {
      clearTimeout(manualRefreshTimerRef.current);
      manualRefreshTimerRef.current = null;
    }
    if (manualRefreshAbortRef.current) {
      manualRefreshAbortRef.current.abort();
    }
    const controller = new AbortController();
    manualRefreshAbortRef.current = controller;

    if (transientAttempt === 0) {
      setLoading(true);
      setError('');
    }

    try {
      const res = await loadOrders(controller.signal);
      if (controller.signal.aborted) return;
      if (res?.warmingUp) {
        setWarmingUp(true);
        setWarmupAttempt(transientAttempt + 1);
        if (transientAttempt < MAX_TRANSIENT_RETRIES) {
          manualRefreshTimerRef.current = setTimeout(() => runManualRefresh(transientAttempt + 1), WARMUP_RETRY_MS);
          return;
        }
        setLoading(false);
      } else {
        setWarmingUp(false);
        setWarmupAttempt(0);
        setSummary(res?.summary || EMPTY_SUMMARY);
        setOrders(Array.isArray(res?.items) ? res.items : []);
        setLoading(false);
      }
    } catch (err) {
      if (controller.signal.aborted || err?.name === 'AbortError') return;
      if (isTransientColdStartError(err) && transientAttempt < MAX_TRANSIENT_RETRIES) {
        setWarmingUp(true);
        setWarmupAttempt(transientAttempt + 1);
        manualRefreshTimerRef.current = setTimeout(() => runManualRefresh(transientAttempt + 1), WARMUP_RETRY_MS);
        return;
      }
      setWarmingUp(false);
      setLoading(false);
      setError(err?.message || 'Lỗi làm mới dữ liệu.');
      notifyRef.current?.(err?.message || 'Lỗi làm mới dữ liệu.', 'err');
    }
  }, [loadOrders]);

  const manualRefresh = useCallback(() => {
    runManualRefresh(0);
  }, [runManualRefresh]);

  const handleCopyZnsMail = async (templates, orderCode) => {
    const combined = `${templates.znsMessage}\n\n====================\nSubject: ${templates.emailSubject}\n\n${templates.emailBody}`;
    try {
      if (navigator?.clipboard?.writeText) {
        await navigator.clipboard.writeText(combined);
        notifyRef.current?.(`Đã copy mẫu Mail & Zalo ZNS cho đơn ${orderCode}.`, 'ok');
        return;
      }
      notifyRef.current?.('Trình duyệt không hỗ trợ clipboard tự động.', 'err');
    } catch {
      notifyRef.current?.('Không thể copy vào clipboard.', 'err');
    }
  };

  const handleQuickAction = async (order, payload, successMsg) => {
    setBusyId(order.id);
    try {
      await api.updateOrderStatus(order.id, payload);
      notify?.(successMsg, 'ok');
      const res = await loadOrders();
      if (res && !res.warmingUp) {
        setSummary(res.summary || EMPTY_SUMMARY);
        setOrders(Array.isArray(res.items) ? res.items : []);
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể cập nhật đơn hàng.', 'err');
    } finally {
      setBusyId(null);
    }
  };

  const selectedOffer = useMemo(() => {
    const code = form.skuCode || offers[0]?.skuCode;
    return offers.find((o) => o.skuCode === code) || null;
  }, [offers, form.skuCode]);

  const previewOrderEst = useMemo(() => {
    const unitSale = selectedOffer
      ? (selectedOffer.targetSalePriceVnd > 0 ? selectedOffer.targetSalePriceVnd : selectedOffer.marketPriceTikTokVn) || 350000
      : 350000;
    const totalVal = unitSale * Math.max(1, Number(form.quantity) || 1);
    const risk = estimateLocalCodRisk(
      form.paymentMethod,
      Number(form.priorReturnCount) || 0,
      form.channel,
      totalVal
    );
    return { totalVal, ...risk };
  }, [selectedOffer, form.quantity, form.paymentMethod, form.priorReturnCount, form.channel]);

  const handleCreateOrder = async (e) => {
    e.preventDefault();
    if (!form.customerName.trim()) {
      notify?.('Vui lòng nhập tên khách hàng.', 'err');
      return;
    }
    const skuToSubmit = (form.skuCode || offers[0]?.skuCode || 'OFF-LIGHTBAR-PRO').trim();
    setCreating(true);
    try {
      const created = await api.createOrder({
        channel: form.channel,
        customerName: form.customerName.trim(),
        customerPhone: form.customerPhone.trim(),
        province: form.province.trim() || 'TP. Hồ Chí Minh',
        skuCode: skuToSubmit,
        quantity: Math.max(1, Number(form.quantity) || 1),
        paymentMethod: form.paymentMethod,
        priorReturnCount: Math.max(0, Number(form.priorReturnCount) || 0),
        carrierName: form.carrierName,
        notes: form.notes.trim()
      });
      const evalRisk = created?.codRiskEvaluation;
      const newOrder = created?.order;
      notify?.(
        `Đã tạo ${newOrder?.orderCode || 'đơn hàng'} — Điểm rủi ro COD: ${evalRisk?.riskScore ?? newOrder?.riskScore ?? 0}/100 (${evalRisk?.riskLevel ?? newOrder?.riskLevel ?? 'Thấp'})`,
        'ok'
      );
      setShowCreate(false);
      setForm((prev) => ({
        ...prev,
        customerName: '',
        priorReturnCount: 0,
        notes: ''
      }));
      const res = await loadOrders();
      if (res && !res.warmingUp) {
        setSummary(res.summary || EMPTY_SUMMARY);
        setOrders(Array.isArray(res.items) ? res.items : []);
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể tạo đơn hàng mới.', 'err');
    } finally {
      setCreating(false);
    }
  };

  const totalPayOrders = summary.codOrdersCount + summary.vietQrOrdersCount;
  const vietQrRatioPct = totalPayOrders > 0
    ? Math.round((summary.vietQrOrdersCount * 100) / totalPayOrders)
    : 0;

  const selectedOrder = useMemo(
    () => orders.find((o) => o.id === selectedOrderId) || null,
    [orders, selectedOrderId]
  );

  const selectedOrderAnalysis = useMemo(
    () => computeOrderUnitAnalysis(selectedOrder),
    [selectedOrder]
  );

  const openOrderDrawer = (order, initialTab = 'pnl') => {
    setSelectedOrderId(order.id);
    setDrawerTab(initialTab);
  };

  useVinaPageExport(() => ({
    title: 'Đơn hàng Đa kênh & Chống Bom COD',
    onExportExcel: () => downloadBinaryFile(api.export.ordersXlsxUrl(), 'DropshipOpsVN-DonHang-COD.xlsx'),
    onExportPdf: () =>
      api.export.tablePdf(
        {
          title: 'Danh sách Đơn hàng Đa kênh & Điểm Rủi ro Bom COD',
          subtitle: `Tổng đơn: ${orders.length} · Rủi ro cao: ${summary.codHighRiskOrders ?? 0} · Tỷ lệ VietQR: ${vietQrRatioPct}%`,
          fileName: 'DropshipOpsVN-DonHang-COD',
          columns: ['Mã đơn', 'Kênh', 'Khách hàng', 'Tỉnh/TP', 'SKU', 'SL', 'Giá trị', 'Lãi ròng', 'TT', 'Risk', 'Trạng thái'],
          rows: orders.map((o) => [
            o.orderCode || '—',
            o.channel || '—',
            o.customerName || '—',
            o.province || '—',
            o.skuCode || '—',
            String(o.quantity || 1),
            fmtMoney(o.totalValueVnd || 0),
            fmtMoney(o.netProfitVnd || 0),
            o.paymentMethod || 'COD',
            `${o.riskScore ?? 0}/100 (${o.riskLevel || 'Thấp'})`,
            o.status || '—'
          ])
        },
        'DropshipOpsVN-DonHang-COD.pdf'
      )
  }), [orders, summary.codHighRiskOrders, vietQrRatioPct]);

  return (
    <div>
      <div className="view-header">
        <div>
          <h1 className="view-title">
            <Icon name="shoppingBag" size={21} />
            Đơn hàng Đa kênh &amp; Chống Bom COD
          </h1>
          <p className="view-subtitle">
            Chấm điểm rủi ro bom hàng 0–100 theo lịch sử hoàn, xác nhận Zalo ZNS 1 chạm &amp; chuyển đổi thu tiền trước VietQR.
          </p>
        </div>
        <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
          <button type="button" className="btn ghost" onClick={manualRefresh} disabled={loading}>
            <Icon name="refresh" size={15} />
            Làm mới
          </button>
          <button type="button" className="btn" onClick={() => setShowCreate(true)}>
            <Icon name="plus" size={15} />
            + Tạo đơn &amp; Chấm điểm COD
          </button>
        </div>
      </div>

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
            padding: '11px 16px'
          }}
        >
          <span className="row" style={{ gap: 8 }}>
            <Icon name="clock" size={16} />
            <strong>Đang khởi tạo dữ liệu đơn hàng &amp; bộ chấm điểm COD...</strong>
            <span className="muted" style={{ color: 'var(--warn)' }}>
              Tự động thử lại mỗi 2.5s (lần {warmupAttempt}/24)
            </span>
          </span>
        </div>
      )}

      {error && (
        <div
          className="card"
          style={{
            background: 'var(--err-bg)',
            borderColor: 'var(--err-border)',
            color: 'var(--err)',
            padding: '11px 16px',
            display: 'flex',
            alignItems: 'center',
            gap: 8
          }}
        >
          <Icon name="alertTriangle" size={16} />
          <span>{error}</span>
        </div>
      )}

      <div className="kpi-grid" style={{ gridTemplateColumns: 'repeat(5, minmax(0, 1fr))' }}>
        <KpiCard
          label="Tổng đơn & Chờ xử lý"
          value={`${summary.totalOrders} đơn`}
          sub={`${summary.pendingOrders} đơn chờ ZNS / mới tạo`}
          iconName="shoppingBag"
          tone="brand"
        />
        <KpiCard
          label="Đơn rủi ro bom COD cao"
          value={`${summary.highRiskOrders} đơn`}
          sub="Điểm rủi ro > 60/100"
          iconName="alertTriangle"
          tone="warn"
        />
        <KpiCard
          label="Tỷ lệ VietQR vs COD"
          value={`${vietQrRatioPct}% QR`}
          sub={`${summary.vietQrOrdersCount} VietQR · ${summary.codOrdersCount} COD`}
          iconName="shieldCheck"
          tone="info"
        />
        <KpiCard
          label="Tỷ lệ hoàn COD"
          value={`${Number(summary.codReturnRatePct || 0).toFixed(1)}%`}
          sub={`${summary.returnedOrdersCount} hoàn · ${summary.deliveredOrdersCount} giao OK`}
          iconName="trendingUp"
          tone="warn"
        />
        <KpiCard
          label="Doanh thu & Lãi ròng thực"
          value={fmtMoney(summary.totalRevenueVnd)}
          sub={`Lãi ròng: ${fmtMoney(summary.totalNetProfitVnd)}`}
          iconName="wallet"
          tone="ok"
        />
      </div>

      {/* Cross-Channel COD & Fee Benchmark Strip (2025-2026 VN) */}
      <div
        className="card"
        style={{
          padding: '12px 14px',
          marginBottom: 14,
          background: '#fafbfd'
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap', marginBottom: 10 }}>
          <span className="row" style={{ gap: 6, fontSize: 12.5, fontWeight: 700, color: 'var(--brand)' }}>
            <Icon name="barChart" size={15} />
            Đối chiếu Benchmark Phí Sàn &amp; Rủi ro Hoàn COD 2025–2026
          </span>
          <span className="muted" style={{ fontSize: 11.5 }}>
            Bấm vào từng dòng đơn hàng bên dưới để mở Drawer Phân tích 360° (P&amp;L vs Bom COD, Bull/Bear, ZNS)
          </span>
        </div>
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))',
            gap: 10
          }}
        >
          {CHANNEL_BENCHMARKS_2026.map((bm) => (
            <div
              key={bm.key}
              style={{
                border: `1px solid ${bm.toneBorder}`,
                background: bm.toneBg,
                borderRadius: 10,
                padding: '9px 12px',
                display: 'flex',
                flexDirection: 'column',
                gap: 4,
                minWidth: 0
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8 }}>
                <strong style={{ fontSize: 12.5, color: 'var(--text)' }}>{bm.title}</strong>
                <span className={bm.badgeClass} style={{ fontSize: 10.5, padding: '1.5px 7px' }}>
                  {bm.badge}
                </span>
              </div>
              <div style={{ fontSize: 11.8, color: 'var(--text-secondary)', lineHeight: 1.4 }}>
                {bm.line}
              </div>
            </div>
          ))}
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ minWidth: 210, flex: 1.6 }}>
          <label htmlFor="orders-search">Tìm kiếm nhanh</label>
          <div className="input-icon-wrap">
            <Icon name="search" size={14} className="input-icon-left" />
            <input
              id="orders-search"
              type="text"
              placeholder="Mã đơn, tên khách, SKU, tỉnh/thành..."
              value={q}
              onChange={(e) => setQ(e.target.value)}
              style={{ paddingLeft: 30 }}
            />
          </div>
        </div>

        <div className="f-item" style={{ minWidth: 145 }}>
          <label htmlFor="orders-channel">Kênh bán</label>
          <select id="orders-channel" value={channelFilter} onChange={(e) => setChannelFilter(e.target.value)}>
            {CHANNELS.map((c) => (
              <option key={c} value={c}>{c}</option>
            ))}
          </select>
        </div>

        <div className="f-item" style={{ minWidth: 155 }}>
          <label htmlFor="orders-status">Trạng thái</label>
          <select id="orders-status" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            {ORDER_STATUSES.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </select>
        </div>

        <div className="f-item" style={{ minWidth: 125 }}>
          <label htmlFor="orders-risk">Mức rủi ro COD</label>
          <select id="orders-risk" value={riskFilter} onChange={(e) => setRiskFilter(e.target.value)}>
            {RISK_LEVELS.map((r) => (
              <option key={r} value={r}>{r}</option>
            ))}
          </select>
        </div>

        <div style={{ display: 'flex', alignItems: 'flex-end', gap: 8 }}>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => {
              setQ('');
              setChannelFilter('Tất cả');
              setStatusFilter('Tất cả');
              setRiskFilter('Tất cả');
            }}
          >
            Xóa lọc
          </button>
          <button type="button" className="btn sm" onClick={() => setShowCreate(true)}>
            <Icon name="plus" size={14} />
            + Tạo đơn &amp; Chấm điểm COD
          </button>
        </div>
      </div>

      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
          <h2 className="card-title">
            <Icon name="listChecks" size={17} />
            Danh sách đơn hàng ({orders.length})
          </h2>
          <span className="muted">
            Bấm <strong>Xác nhận ZNS</strong> hoặc <strong>Đổi VietQR</strong> ngay trên dòng đơn COD chưa xác nhận để giảm tỷ lệ hoàn.
          </span>
        </div>

        <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
          <table style={{ tableLayout: 'fixed', width: '100%' }}>
            <thead>
              <tr>
                <th style={{ width: '13%' }}>Mã đơn / Kênh</th>
                <th style={{ width: '14%' }}>Khách hàng</th>
                <th style={{ width: '15%' }}>SKU / SL</th>
                <th style={{ width: '12%' }} className="right">Giá trị / Lãi</th>
                <th style={{ width: '19%' }}>TT &amp; Điểm rủi ro COD</th>
                <th style={{ width: '11%' }}>Trạng thái</th>
                <th style={{ width: '16%' }}>Thao tác 1 chạm</th>
              </tr>
            </thead>
            <tbody>
              {loading && orders.length === 0 ? (
                <tr>
                  <td colSpan={7} className="center" style={{ padding: 28 }}>
                    <span className="muted">Đang tải danh sách đơn hàng...</span>
                  </td>
                </tr>
              ) : orders.length === 0 ? (
                <tr>
                  <td colSpan={7} className="center" style={{ padding: 28 }}>
                    <span className="muted">Không có đơn hàng nào khớp bộ lọc hiện tại.</span>
                  </td>
                </tr>
              ) : (
                orders
                  .slice((Math.min(page, Math.max(1, Math.ceil(orders.length / pageSize))) - 1) * pageSize, Math.min(page, Math.max(1, Math.ceil(orders.length / pageSize))) * pageSize)
                  .map((o) => {
                  const score = Number(o.riskScore) || 0;
                  const riskColor = getRiskColor(score);
                  const isBusy = busyId === o.id;
                  const canConfirmCod = o.paymentMethod === 'COD' && !o.znsConfirmed && o.status !== 'Hoàn COD' && o.status !== 'Giao thành công';
                  const canAdvanceToShipping = o.status === 'Mới tạo' || o.status === 'Chờ xác nhận ZNS' || o.status === 'Đã đóng gói';
                  const isShipping = o.status === 'Đang giao';

                  return (
                    <tr
                      key={o.id}
                      className="row-clickable"
                      onClick={() => openOrderDrawer(o, 'pnl')}
                      onDoubleClick={() => openOrderDrawer(o, 'pnl')}
                      title="Bấm để mở Phân tích 360° đơn hàng"
                    >
                      <td style={{ wordBreak: 'break-word' }}>
                        <div className="mono" style={{ fontWeight: 700, fontSize: 12, color: 'var(--brand)' }}>
                          {o.orderCode}
                        </div>
                        <div className="muted" style={{ fontSize: 11.5 }}>{o.channel}</div>
                        <div className="muted" style={{ fontSize: 10.5 }}>{fmtDate(o.createdAtUtc)}</div>
                      </td>

                      <td style={{ wordBreak: 'break-word' }}>
                        <div style={{ fontWeight: 600, fontSize: 12.5 }}>{o.customerName}</div>
                        <div className="mono muted" style={{ fontSize: 11 }}>{o.maskedPhone}</div>
                        <div className="muted" style={{ fontSize: 11 }}>{o.province}</div>
                      </td>

                      <td style={{ wordBreak: 'break-word' }}>
                        <div className="row" style={{ gap: 5 }}>
                          <span className="mono" style={{ fontWeight: 600, fontSize: 11.5 }}>{o.skuCode}</span>
                          <span className="pill" style={{ padding: '1px 6px', fontSize: 10.5 }}>×{o.quantity}</span>
                        </div>
                        <div
                          className="muted"
                          title={o.productName}
                          style={{
                            fontSize: 11.5,
                            maxWidth: 220,
                            overflow: 'hidden',
                            textOverflow: 'ellipsis',
                            whiteSpace: 'nowrap'
                          }}
                        >
                          {o.productName}
                        </div>
                        <div className="muted" style={{ fontSize: 10.5 }}>{o.carrierName}</div>
                      </td>

                      <td className="right tnum">
                        <div style={{ fontWeight: 700, fontSize: 12.5 }}>{fmtMoney(o.totalValueVnd)}</div>
                        <div
                          style={{
                            fontSize: 11.5,
                            fontWeight: 600,
                            color: Number(o.netProfitVnd) >= 0 ? 'var(--ok)' : 'var(--err)'
                          }}
                        >
                          {Number(o.netProfitVnd) >= 0 ? '+' : ''}
                          {fmtMoney(o.netProfitVnd)}
                        </div>
                      </td>

                      <td>
                        <div className="row" style={{ gap: 5, marginBottom: 4 }}>
                          <span className={o.paymentMethod === 'VietQR' ? 'badge success' : 'badge secondary'} style={{ fontSize: 10.8, padding: '1.5px 7px' }}>
                            {o.paymentMethod}
                          </span>
                          {o.paymentMethod === 'COD' && (
                            <span
                              className={o.znsConfirmed ? 'badge primary' : 'badge warning'}
                              style={{ fontSize: 10.5, padding: '1.5px 6px' }}
                            >
                              {o.znsConfirmed ? 'ZNS OK' : 'Chưa ZNS'}
                            </span>
                          )}
                          {o.priorReturnCount > 0 && (
                            <span className="muted" style={{ fontSize: 10.5 }}>
                              ({o.priorReturnCount} lần hoàn)
                            </span>
                          )}
                        </div>

                        <div
                          title={o.recommendedAction || `Rủi ro ${o.riskLevel} (${score}/100)`}
                          style={{ cursor: 'help' }}
                        >
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                            <div
                              style={{
                                flex: 1,
                                height: 7,
                                background: '#e2e8f0',
                                borderRadius: 99,
                                overflow: 'hidden'
                              }}
                            >
                              <div
                                style={{
                                  width: `${Math.min(100, Math.max(0, score))}%`,
                                  height: '100%',
                                  background: riskColor,
                                  borderRadius: 99,
                                  transition: 'width .2s'
                                }}
                              />
                            </div>
                            <span className="mono tnum" style={{ fontSize: 11, fontWeight: 700, color: riskColor, minWidth: 36, textAlign: 'right' }}>
                              {score}/100
                            </span>
                          </div>
                          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginTop: 3, gap: 4 }}>
                            <span className={getRiskBadgeClass(o.riskLevel, score)} style={{ fontSize: 10.2, padding: '1px 6px' }}>
                              {o.riskLevel}
                            </span>
                            {o.recommendedAction && (
                              <span
                                className="muted"
                                style={{
                                  fontSize: 10.5,
                                  maxWidth: 160,
                                  overflow: 'hidden',
                                  textOverflow: 'ellipsis',
                                  whiteSpace: 'nowrap'
                                }}
                              >
                                {o.recommendedAction}
                              </span>
                            )}
                          </div>
                        </div>
                      </td>

                      <td>
                        <span className={getStatusBadgeClass(o.status)} style={{ fontSize: 11 }}>
                          {o.status}
                        </span>
                      </td>

                      <td onClick={(e) => e.stopPropagation()}>
                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                          <button
                            type="button"
                            className="btn xs"
                            onClick={() => openOrderDrawer(o, 'pnl')}
                            title="Mở Drawer Phân tích 360° (P&L, Rủi ro COD, ZNS)"
                            style={{ background: '#0f172a', borderColor: '#0f172a' }}
                          >
                            <Icon name="eye" size={11} />
                            Phân tích 360°
                          </button>

                          <button
                            type="button"
                            className="btn ghost xs"
                            disabled={isBusy}
                            onClick={() => setZnsModalOrder(o)}
                            title="Xem và copy mẫu Email / Zalo ZNS xác nhận đơn"
                          >
                            <Icon name="send" size={11} />
                            Mẫu Mail / ZNS
                          </button>

                          {canConfirmCod && (
                            <>
                              <button
                                type="button"
                                className="btn xs"
                                disabled={isBusy}
                                onClick={() =>
                                  handleQuickAction(
                                    o,
                                    { status: 'Đã đóng gói', confirmZns: true },
                                    `Đã xác nhận ZNS & chuyển ${o.orderCode} sang Đã đóng gói.`
                                  )
                                }
                              >
                                <Icon name="send" size={11} />
                                Xác nhận ZNS
                              </button>
                              <button
                                type="button"
                                className="btn ghost xs"
                                disabled={isBusy}
                                onClick={() =>
                                  handleQuickAction(
                                    o,
                                    { status: 'Đã đóng gói', switchToVietQr: true },
                                    `Đã chuyển ${o.orderCode} sang VietQR & đóng gói.`
                                  )
                                }
                              >
                                <Icon name="shieldCheck" size={11} />
                                Đổi VietQR
                              </button>
                            </>
                          )}

                          {canAdvanceToShipping && (
                            <button
                              type="button"
                              className="btn gray xs"
                              disabled={isBusy}
                              onClick={() =>
                                handleQuickAction(
                                  o,
                                  { status: 'Đang giao' },
                                  `${o.orderCode} đã chuyển sang Đang giao.`
                                )
                              }
                            >
                              <Icon name="arrowRight" size={11} />
                              Đang giao
                            </button>
                          )}

                          {isShipping && (
                            <>
                              <button
                                type="button"
                                className="btn xs"
                                disabled={isBusy}
                                onClick={() =>
                                  handleQuickAction(
                                    o,
                                    { status: 'Giao thành công' },
                                    `${o.orderCode} đã Giao thành công!`
                                  )
                                }
                              >
                                <Icon name="checkCircle" size={11} />
                                Giao thành công
                              </button>
                              <button
                                type="button"
                                className="btn danger-ghost xs"
                                disabled={isBusy}
                                onClick={() =>
                                  handleQuickAction(
                                    o,
                                    { status: 'Hoàn COD' },
                                    `Đã ghi nhận Hoàn COD cho ${o.orderCode}.`
                                  )
                                }
                              >
                                <Icon name="xCircle" size={11} />
                                Hoàn COD
                              </button>
                            </>
                          )}

                          {o.status !== 'Đang giao' && o.status !== 'Giao thành công' && o.status !== 'Hoàn COD' && !canConfirmCod && (
                            <button
                              type="button"
                              className="btn danger-ghost xs"
                              disabled={isBusy}
                              onClick={() =>
                                handleQuickAction(
                                  o,
                                  { status: 'Hoàn COD' },
                                  `Đã ghi nhận Hoàn COD cho ${o.orderCode}.`
                                )
                              }
                            >
                              Hoàn COD
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
        <PaginationBar
          page={Math.min(page, Math.max(1, Math.ceil(orders.length / pageSize)))}
          pageSize={pageSize}
          totalItems={orders.length}
          onPageChange={setPage}
          onPageSizeChange={(sz) => {
            setPageSize(sz);
            setPage(1);
          }}
          itemLabel="đơn hàng"
        />
      </div>

      {znsModalOrder && (() => {
        const templates = buildOrderConfirmationTemplates(znsModalOrder);
        const modalBusy = busyId === znsModalOrder.id;
        return (
          <div
            className="modal-bg"
            role="dialog"
            aria-modal="true"
            aria-labelledby="zns-mail-modal-title"
            onMouseDown={(e) => { znsBackdropDownRef.current = e.target === e.currentTarget; }}
            onClick={(e) => {
              if (!modalBusy && znsBackdropDownRef.current && e.target === e.currentTarget) setZnsModalOrder(null);
              znsBackdropDownRef.current = false;
            }}
          >
            <div className="modal wide">
              <div className="modal-head">
                <h2 id="zns-mail-modal-title">
                  Mẫu Mail &amp; Zalo ZNS Xác Nhận Đơn — {znsModalOrder.orderCode}
                </h2>
                <button
                  type="button"
                  className="btn gray xs"
                  onClick={() => setZnsModalOrder(null)}
                  disabled={modalBusy}
                  aria-label="Đóng hộp thoại"
                >
                  <Icon name="x" size={15} />
                </button>
              </div>

              <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                  <span className="badge primary mono">{znsModalOrder.orderCode}</span>
                  <span className="badge secondary">{znsModalOrder.skuCode}</span>
                  <span className="badge info">{fmtMoney(znsModalOrder.totalValueVnd)}</span>
                  <span className={getRiskBadgeClass(znsModalOrder.riskLevel, znsModalOrder.riskScore)}>
                    Rủi ro {znsModalOrder.riskLevel} ({znsModalOrder.riskScore}/100)
                  </span>
                  {templates.isHighRiskCod && (
                    <span className="badge warning">
                      COD Rủi ro cao · Kèm ưu đãi VietQR -15.000đ
                    </span>
                  )}
                </div>

                <div>
                  <label htmlFor="zns-preview-box">
                    Tin nhắn Zalo ZNS Xác nhận đơn ({znsModalOrder.maskedPhone || znsModalOrder.customerName})
                  </label>
                  <textarea
                    id="zns-preview-box"
                    readOnly
                    rows={7}
                    value={templates.znsMessage}
                    style={{ fontFamily: 'inherit', fontSize: 12.5, lineHeight: 1.5 }}
                  />
                </div>

                <div>
                  <label htmlFor="mail-subject-box">Tiêu đề Email Xác nhận đơn hàng</label>
                  <input
                    id="mail-subject-box"
                    type="text"
                    readOnly
                    value={templates.emailSubject}
                    style={{ marginBottom: 8, fontWeight: 600 }}
                  />
                  <label htmlFor="mail-body-box">
                    Nội dung Email (OrderCode, SKU, Amount, Delivery ETA: {templates.deliveryEta}, Bảo hành MiniStamp)
                  </label>
                  <textarea
                    id="mail-body-box"
                    readOnly
                    rows={10}
                    value={templates.emailBody}
                    style={{ fontFamily: 'inherit', fontSize: 12.5, lineHeight: 1.5 }}
                  />
                </div>
              </div>

              <div className="modal-foot">
                <button
                  type="button"
                  className="btn ghost"
                  onClick={() => handleCopyZnsMail(templates, znsModalOrder.orderCode)}
                >
                  <Icon name="copy" size={14} />
                  Copy mẫu Mail/ZNS
                </button>
                <button
                  type="button"
                  className="btn"
                  disabled={modalBusy}
                  onClick={async () => {
                    const target = znsModalOrder;
                    await handleQuickAction(
                      target,
                      { status: 'Đã đóng gói', confirmZns: true },
                      `Đã ghi nhận bạn đã nhắn khách, chuyển ${target.orderCode} sang Đã đóng gói. App không tự gửi tin.`
                    );
                    setZnsModalOrder(null);
                  }}
                >
                  <Icon name="checkCircle" size={15} />
                  {modalBusy ? 'Đang cập nhật...' : 'Tôi đã nhắn khách, chuyển Đã đóng gói'}
                </button>
              </div>
            </div>
          </div>
        );
      })()}

      {showCreate && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-labelledby="create-order-title"
          onMouseDown={(e) => { createBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!creating && createBackdropDownRef.current && e.target === e.currentTarget) setShowCreate(false);
            createBackdropDownRef.current = false;
          }}
        >
          <div className="modal">
            <div className="modal-head">
              <h2 id="create-order-title">Tạo đơn hàng &amp; Chấm điểm rủi ro COD</h2>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setShowCreate(false)}
                aria-label="Đóng hộp thoại"
              >
                <Icon name="x" size={15} />
              </button>
            </div>

            <form onSubmit={handleCreateOrder}>
              <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                <div className="form-grid">
                  <div>
                    <label htmlFor="ord-sku">SKU sản phẩm</label>
                    {offers.length > 0 ? (
                      <select
                        id="ord-sku"
                        value={form.skuCode}
                        onChange={(e) => setForm((p) => ({ ...p, skuCode: e.target.value }))}
                      >
                        {offers.map((of) => (
                          <option key={of.skuCode} value={of.skuCode}>
                            {of.skuCode} — {of.productName} ({fmtMoney(of.targetSalePriceVnd || of.marketPriceTikTokVn)})
                          </option>
                        ))}
                      </select>
                    ) : (
                      <input
                        id="ord-sku"
                        type="text"
                        required
                        placeholder="VD: OFF-LIGHTBAR-PRO"
                        value={form.skuCode}
                        onChange={(e) => setForm((p) => ({ ...p, skuCode: e.target.value }))}
                      />
                    )}
                  </div>

                  <div>
                    <label htmlFor="ord-channel">Kênh bán hàng</label>
                    <select
                      id="ord-channel"
                      value={form.channel}
                      onChange={(e) => setForm((p) => ({ ...p, channel: e.target.value }))}
                    >
                      {CHANNELS.filter((c) => c !== 'Tất cả').map((c) => (
                        <option key={c} value={c}>{c}</option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ord-customer">Tên khách hàng *</label>
                    <input
                      id="ord-customer"
                      type="text"
                      required
                      placeholder="VD: Nguyễn Minh Anh"
                      value={form.customerName}
                      onChange={(e) => setForm((p) => ({ ...p, customerName: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="ord-phone">Số điện thoại</label>
                    <input
                      id="ord-phone"
                      type="text"
                      required
                      placeholder="0903xxxxxx"
                      value={form.customerPhone}
                      onChange={(e) => setForm((p) => ({ ...p, customerPhone: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="ord-province">Tỉnh / Thành phố</label>
                    <input
                      id="ord-province"
                      type="text"
                      list="vn-provinces"
                      data-allow-datalist="true"
                      value={form.province}
                      onChange={(e) => setForm((p) => ({ ...p, province: e.target.value }))}
                    />
                    <datalist id="vn-provinces">
                      {PROVINCES.map((p) => (
                        <option key={p} value={p} />
                      ))}
                    </datalist>
                  </div>

                  <div>
                    <label htmlFor="ord-qty">Số lượng</label>
                    <input
                      id="ord-qty"
                      type="number"
                      min={1}
                      max={500}
                      value={form.quantity}
                      onChange={(e) => setForm((p) => ({ ...p, quantity: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="ord-pay">Phương thức thanh toán</label>
                    <select
                      id="ord-pay"
                      value={form.paymentMethod}
                      onChange={(e) => setForm((p) => ({ ...p, paymentMethod: e.target.value }))}
                    >
                      <option value="COD">COD (Thu hộ khi giao)</option>
                      <option value="VietQR">VietQR (Chuyển khoản trước)</option>
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ord-prior-return">Số lần từng hoàn/bom hàng trước đó</label>
                    <input
                      id="ord-prior-return"
                      type="number"
                      min={0}
                      max={20}
                      value={form.priorReturnCount}
                      onChange={(e) => setForm((p) => ({ ...p, priorReturnCount: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="ord-carrier">Đơn vị vận chuyển</label>
                    <select
                      id="ord-carrier"
                      value={form.carrierName}
                      onChange={(e) => setForm((p) => ({ ...p, carrierName: e.target.value }))}
                    >
                      {CARRIERS.map((cr) => (
                        <option key={cr} value={cr}>{cr}</option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ord-notes">Ghi chú vận hành</label>
                    <input
                      id="ord-notes"
                      type="text"
                      placeholder="VD: Giao giờ hành chính, kiểm tra tem QR..."
                      value={form.notes}
                      onChange={(e) => setForm((p) => ({ ...p, notes: e.target.value }))}
                    />
                  </div>
                </div>

                <div
                  style={{
                    border: '1px solid var(--brand-border)',
                    background: 'var(--brand-soft)',
                    borderRadius: 10,
                    padding: '11px 14px',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 6
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap' }}>
                    <span className="row" style={{ gap: 6, fontWeight: 700, fontSize: 12.5, color: 'var(--brand)' }}>
                      <Icon name="shieldCheck" size={15} />
                      Dự báo chấm điểm rủi ro COD (nháp trước khi gửi)
                    </span>
                    <span className={getRiskBadgeClass(previewOrderEst.level, previewOrderEst.score)}>
                      {previewOrderEst.score}/100 · Rủi ro {previewOrderEst.level}
                    </span>
                  </div>
                  <div className="muted" style={{ fontSize: 12 }}>
                    Giá trị đơn dự kiến: <strong>{fmtMoney(previewOrderEst.totalVal)}</strong> · {previewOrderEst.hint}
                  </div>
                </div>
              </div>

              <div className="modal-foot">
                <button type="button" className="btn ghost" onClick={() => setShowCreate(false)}>
                  Hủy
                </button>
                <button type="submit" className="btn" disabled={creating}>
                  <Icon name="checkCircle" size={15} />
                  {creating ? 'Đang tạo & chấm điểm...' : 'Tạo đơn & Chấm điểm COD'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Order 360° Analysis Drawer */}
      <DetailDrawer
        open={Boolean(selectedOrder)}
        onClose={() => setSelectedOrderId(null)}
        size="lg"
        eyebrow={selectedOrder ? `${selectedOrder.orderCode} · ${selectedOrder.channel}` : ''}
        title={selectedOrder ? `${selectedOrder.customerName} — ${selectedOrder.skuCode}` : ''}
        subtitle={
          selectedOrder
            ? `${selectedOrder.productName} · SL: ${selectedOrder.quantity} · ${selectedOrder.province} · ${selectedOrder.carrierName}`
            : ''
        }
        badge={
          selectedOrder ? (
            <div className="row" style={{ gap: 5 }}>
              <span className={getStatusBadgeClass(selectedOrder.status)}>{selectedOrder.status}</span>
              <span className={getRiskBadgeClass(selectedOrder.riskLevel, selectedOrder.riskScore)}>
                Rủi ro {selectedOrder.riskScore}/100 ({selectedOrder.riskLevel})
              </span>
            </div>
          ) : null
        }
        subHeader={
          selectedOrder ? (
            <div className="drawer-tabs" role="tablist" aria-label="Phân tích đơn hàng 360 độ">
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'pnl'}
                className={`drawer-tab ${drawerTab === 'pnl' ? 'active' : ''}`}
                onClick={() => setDrawerTab('pnl')}
              >
                <Icon name="calculator" size={14} />
                P&amp;L &amp; Chi phí Thực tế
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'risk'}
                className={`drawer-tab ${drawerTab === 'risk' ? 'active' : ''}`}
                onClick={() => setDrawerTab('risk')}
              >
                <Icon name="shieldCheck" size={14} />
                Phản biện Rủi ro COD (Nên giao vs Nên chặn)
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'actions'}
                className={`drawer-tab ${drawerTab === 'actions' ? 'active' : ''}`}
                onClick={() => setDrawerTab('actions')}
              >
                <Icon name="send" size={14} />
                Hành động CSKH &amp; Mail/ZNS
              </button>
            </div>
          ) : null
        }
        footer={
          selectedOrder ? (
            <>
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => setZnsModalOrder(selectedOrder)}
              >
                <Icon name="mail" size={14} />
                Mở mẫu Mail &amp; ZNS
              </button>
              <ExportButton
                label="Tải Phiếu giao hàng (.pdf)"
                iconName="printer"
                className="btn ghost sm"
                url={() => api.export.orderSlipPdfUrl(selectedOrder.id)}
                fallbackName={`DropshipOpsVN-PhieuGiaoHang-${selectedOrder.orderCode || selectedOrder.id}.pdf`}
                notify={notifyRef.current}
              />
              <button
                type="button"
                className="btn sm"
                onClick={() => setTt78OrderModal(selectedOrder)}
                title="Xem kiểm định 12 tiêu chí TT78 2.1.0, chữ ký XAdES-BES & JSON đẩy Cổng Hilo CQT"
              >
                <Icon name="shieldCheck" size={14} />
                <span>Xem / Tải XML TT78 (Hilo)</span>
              </button>
              {selectedOrder.paymentMethod === 'COD' &&
                !selectedOrder.znsConfirmed &&
                selectedOrder.status !== 'Hoàn COD' &&
                selectedOrder.status !== 'Giao thành công' && (
                  <button
                    type="button"
                    className="btn sm"
                    disabled={busyId === selectedOrder.id}
                    onClick={() =>
                      handleQuickAction(
                        selectedOrder,
                        { status: 'Đã đóng gói', switchToVietQr: true },
                        `Đã chuyển ${selectedOrder.orderCode} sang VietQR & đóng gói.`
                      )
                    }
                  >
                    <Icon name="shieldCheck" size={14} />
                    Đổi VietQR &amp; Đóng gói
                  </button>
                )}
              <button type="button" className="btn gray sm" onClick={() => setSelectedOrderId(null)}>
                Đóng
              </button>
            </>
          ) : null
        }
      >
        {selectedOrder && selectedOrderAnalysis && (
          <>
            {drawerTab === 'pnl' && (
              <>
                <div className="drawer-section">
                  <div className="drawer-section-title">Waterfall Unit Economics Đơn Hàng (2026)</div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 7, fontSize: 12.8 }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12 }}>
                      <span>Doanh thu thu khách ({selectedOrder.quantity} × {fmtMoney(selectedOrder.unitSalePriceVnd)})</span>
                      <strong className="mono tnum">{fmtMoney(selectedOrderAnalysis.totalVal)}</strong>
                    </div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12 }}>
                      <span className="muted">(-) Giá vốn nhập kho (Landed Cost)</span>
                      <span className="mono tnum" style={{ color: 'var(--err)' }}>
                        -{fmtMoney(selectedOrderAnalysis.landedCost)}
                      </span>
                    </div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12 }}>
                      <span className="muted">(-) Phí sàn / Ads / Vận chuyển ({selectedOrder.channel})</span>
                      <span className="mono tnum" style={{ color: 'var(--err)' }}>
                        -{fmtMoney(selectedOrderAnalysis.remainingPlatformAndShip)}
                      </span>
                    </div>
                    {selectedOrderAnalysis.infraFeeVnd > 0 && (
                      <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12 }}>
                        <span className="muted">(-) Phí hạ tầng sàn 2026 (cố định)</span>
                        <span className="mono tnum" style={{ color: 'var(--warn)' }}>
                          -{fmtMoney(selectedOrderAnalysis.infraFeeVnd)}
                        </span>
                      </div>
                    )}
                    <div
                      style={{
                        borderTop: '1px dashed var(--border-strong)',
                        paddingTop: 7,
                        marginTop: 2,
                        display: 'flex',
                        justifyContent: 'space-between',
                        gap: 12
                      }}
                    >
                      <strong>Lãi ròng dự kiến (nếu giao thành công)</strong>
                      <strong
                        className="mono tnum"
                        style={{
                          fontSize: 14,
                          color: selectedOrderAnalysis.deliveredProfitVnd >= 0 ? 'var(--ok)' : 'var(--err)'
                        }}
                      >
                        {selectedOrderAnalysis.deliveredProfitVnd >= 0 ? '+' : ''}
                        {fmtMoney(selectedOrderAnalysis.deliveredProfitVnd)} ({selectedOrderAnalysis.deliveredMarginPct}%)
                      </strong>
                    </div>
                  </div>
                  <div className="muted" style={{ fontSize: 11.5, marginTop: 8 }}>
                    Cấu trúc phí tham chiếu: {selectedOrderAnalysis.channelFeeBreakdown}
                  </div>
                </div>

                <div className="angle-grid-2">
                  <div className="bull-card">
                    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 6 }}>
                      <strong style={{ fontSize: 13, color: 'var(--ok)' }}>Kịch bản Giao thành công</strong>
                      <span className="badge success">Thu tiền 100%</span>
                    </div>
                    <div className="mono tnum" style={{ fontSize: 20, fontWeight: 800, color: 'var(--ok)', marginBottom: 4 }}>
                      {selectedOrderAnalysis.deliveredProfitVnd >= 0 ? '+' : ''}
                      {fmtMoney(selectedOrderAnalysis.deliveredProfitVnd)}
                    </div>
                    <div style={{ fontSize: 12, color: 'var(--text-secondary)', lineHeight: 1.45 }}>
                      Biên ròng: <strong>{selectedOrderAnalysis.deliveredMarginPct}%</strong> trên doanh thu{' '}
                      {fmtMoney(selectedOrderAnalysis.totalVal)}. Hiện tại hệ thống đang ghi nhận Net Profit:{' '}
                      <strong className="mono">{fmtMoney(selectedOrder.netProfitVnd)}</strong> ({selectedOrder.status}).
                    </div>
                  </div>

                  <div className="bear-card">
                    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 6 }}>
                      <strong style={{ fontSize: 13, color: 'var(--err)' }}>Tổn thất thực tế nếu bị Bom COD</strong>
                      <span className="badge danger">Mất tiền mặt</span>
                    </div>
                    <div className="mono tnum" style={{ fontSize: 20, fontWeight: 800, color: 'var(--err)', marginBottom: 4 }}>
                      {fmtMoney(selectedOrderAnalysis.codBombLossVnd)}
                    </div>
                    <div style={{ fontSize: 12, color: 'var(--text-secondary)', lineHeight: 1.45 }}>
                      Gồm <strong>-{fmtMoney(selectedOrderAnalysis.codReturnFeeVnd)}</strong> ship hoàn 2 chiều +{' '}
                      <strong>-{fmtMoney(selectedOrderAnalysis.codReturnWearAndAdsVnd)}</strong> (8% khấu hao đóng gói/Ads).{' '}
                      {selectedOrderAnalysis.ordersToRecoverOneBomb ? (
                        <span>
                          Cần giao thành công <strong>{selectedOrderAnalysis.ordersToRecoverOneBomb} đơn</strong> mới gỡ lại 1 đơn bom!
                        </span>
                      ) : (
                        <span>Đơn biên âm — không thể gỡ lỗ nếu bị hoàn.</span>
                      )}
                    </div>
                  </div>
                </div>

                <div className="drawer-section">
                  <div className="drawer-section-title">Lưu ý Chính sách Hoàn Kênh {selectedOrder.channel}</div>
                  <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>
                    {selectedOrderAnalysis.returnRuleNote}
                  </div>
                </div>
              </>
            )}

            {drawerTab === 'risk' && (
              <>
                <div className="drawer-section">
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap', marginBottom: 8 }}>
                    <div>
                      <div className="drawer-section-title" style={{ marginBottom: 2 }}>
                        Khuyến nghị Quyết định Kho (Go / Hold)
                      </div>
                      <strong style={{ fontSize: 14 }}>{selectedOrderAnalysis.verdictTitle}</strong>
                    </div>
                    <span className={selectedOrderAnalysis.verdictBadge}>
                      Risk {selectedOrder.riskScore}/100 · {selectedOrder.riskLevel}
                    </span>
                  </div>
                  <div
                    style={{
                      height: 8,
                      background: '#e2e8f0',
                      borderRadius: 99,
                      overflow: 'hidden',
                      marginBottom: 8
                    }}
                  >
                    <div
                      style={{
                        width: `${Math.min(100, Math.max(0, Number(selectedOrder.riskScore) || 0))}%`,
                        height: '100%',
                        background: getRiskColor(Number(selectedOrder.riskScore) || 0),
                        borderRadius: 99
                      }}
                    />
                  </div>
                  <div style={{ fontSize: 12.3, color: 'var(--text-secondary)' }}>
                    {selectedOrderAnalysis.verdictDesc}
                  </div>
                  {selectedOrder.recommendedAction && (
                    <div className="muted" style={{ fontSize: 11.8, marginTop: 6 }}>
                      Hệ thống đề xuất: <strong>{selectedOrder.recommendedAction}</strong>
                    </div>
                  )}
                </div>

                <div className="angle-grid-2">
                  <div className="bull-card">
                    <div style={{ fontWeight: 700, fontSize: 13, color: 'var(--ok)', marginBottom: 8, display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Icon name="checkCircle" size={15} />
                      Tín hiệu nên xuất kho ngay (Bull)
                    </div>
                    <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 6, fontSize: 12.3 }}>
                      {selectedOrderAnalysis.bullSignals.length > 0 ? (
                        selectedOrderAnalysis.bullSignals.map((item, idx) => (
                          <li key={idx}>{item}</li>
                        ))
                      ) : (
                        <li>Chưa có tín hiệu xác thực mạnh — nên chuyển qua ZNS hoặc VietQR trước khi xuất kho.</li>
                      )}
                    </ul>
                  </div>

                  <div className="bear-card">
                    <div style={{ fontWeight: 700, fontSize: 13, color: 'var(--err)', marginBottom: 8, display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Icon name="alertTriangle" size={15} />
                      Dấu hiệu rủi ro hoàn hàng (Bear)
                    </div>
                    <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 6, fontSize: 12.3 }}>
                      {selectedOrderAnalysis.bearSignals.map((item, idx) => (
                        <li key={idx}>{item}</li>
                      ))}
                    </ul>
                  </div>
                </div>
              </>
            )}

            {drawerTab === 'actions' && (
              <>
                <div className="drawer-section">
                  <div className="drawer-section-title">Thao tác Nhanh Chống Bom COD &amp; Chốt ZNS</div>
                  <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn ghost sm"
                      onClick={() => setZnsModalOrder(selectedOrder)}
                    >
                      <Icon name="mail" size={14} />
                      Xem mẫu Mail / Zalo ZNS
                    </button>

                    {!selectedOrder.znsConfirmed && selectedOrder.status !== 'Hoàn COD' && (
                      <button
                        type="button"
                        className="btn sm"
                        disabled={busyId === selectedOrder.id}
                        onClick={() =>
                          handleQuickAction(
                            selectedOrder,
                            { status: 'Đã đóng gói', confirmZns: true },
                            `Đã xác nhận ZNS & chuyển ${selectedOrder.orderCode} sang Đã đóng gói.`
                          )
                        }
                      >
                        <Icon name="checkCircle" size={14} />
                        Xác nhận ZNS OK &amp; Đóng gói
                      </button>
                    )}

                    {selectedOrder.paymentMethod === 'COD' && selectedOrder.status !== 'Hoàn COD' && (
                      <button
                        type="button"
                        className="btn sm"
                        disabled={busyId === selectedOrder.id}
                        onClick={() =>
                          handleQuickAction(
                            selectedOrder,
                            { status: 'Đã đóng gói', switchToVietQr: true },
                            `Đã chuyển ${selectedOrder.orderCode} sang VietQR & đóng gói.`
                          )
                        }
                      >
                        <Icon name="shieldCheck" size={14} />
                        Chuyển VietQR (-15k) &amp; Đóng gói
                      </button>
                    )}
                  </div>
                </div>

                <div className="drawer-section">
                  <div className="drawer-section-title">Chuyển Trạng thái Vận hành</div>
                  <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                    {ORDER_STATUSES.filter((st) => st !== 'Tất cả' && st !== 'Hoàn COD').map((st) => {
                      const isCurrent = selectedOrder.status === st;
                      return (
                        <button
                          key={st}
                          type="button"
                          className={`btn xs ${isCurrent ? '' : 'ghost'}`}
                          disabled={busyId === selectedOrder.id || isCurrent}
                          onClick={() =>
                            handleQuickAction(
                              selectedOrder,
                              { status: st },
                              `Đã chuyển ${selectedOrder.orderCode} → ${st}.`
                            )
                          }
                        >
                          {st}
                        </button>
                      );
                    })}
                  </div>
                </div>

                <div
                  className={selectedOrder.status === 'Hoàn COD' ? 'bull-card' : 'bear-card'}
                >
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap', marginBottom: 6 }}>
                    <strong style={{ fontSize: 13 }}>
                      {selectedOrder.status === 'Hoàn COD'
                        ? 'Khôi phục đơn từ Hoàn COD (Reversible P&L)'
                        : 'Ghi nhận Hoàn COD (Xem trước tác động P&L)'}
                    </strong>
                    <span className="mono tnum" style={{ fontWeight: 700, fontSize: 12.5 }}>
                      {selectedOrder.status === 'Hoàn COD'
                        ? `${fmtMoney(selectedOrder.netProfitVnd)} → ${fmtMoney(selectedOrderAnalysis.deliveredProfitVnd)}`
                        : `${fmtMoney(selectedOrder.netProfitVnd)} → ${fmtMoney(selectedOrderAnalysis.codBombLossVnd)}`}
                    </span>
                  </div>
                  <div style={{ fontSize: 12, color: 'var(--text-secondary)', marginBottom: 10 }}>
                    {selectedOrder.status === 'Hoàn COD'
                      ? 'Đơn này đang ghi nhận lỗ hoàn COD. Nếu bưu tá giao lại thành công, có thể khôi phục về Đang giao hoặc Giao thành công để hoàn lại P&L gốc.'
                      : 'Khi chuyển sang Hoàn COD, P&L đơn hàng tự động hạch toán -28.000đ ship hoàn 2 chiều + 8% khấu hao đóng gói/Ads (có thể khôi phục lại nếu giao thành công sau đó).'}
                  </div>
                  {selectedOrder.status === 'Hoàn COD' ? (
                    <div className="row" style={{ gap: 8 }}>
                      <button
                        type="button"
                        className="btn sm"
                        disabled={busyId === selectedOrder.id}
                        onClick={() =>
                          handleQuickAction(
                            selectedOrder,
                            { status: 'Đang giao' },
                            `Đã khôi phục ${selectedOrder.orderCode} sang Đang giao & hoàn P&L.`
                          )
                        }
                      >
                        <Icon name="refresh" size={14} />
                        Khôi phục về Đang giao
                      </button>
                      <button
                        type="button"
                        className="btn ghost sm"
                        disabled={busyId === selectedOrder.id}
                        onClick={() =>
                          handleQuickAction(
                            selectedOrder,
                            { status: 'Giao thành công' },
                            `Đã xác nhận ${selectedOrder.orderCode} Giao thành công & hoàn P&L.`
                          )
                        }
                      >
                        <Icon name="checkCircle" size={14} />
                        Chốt Giao thành công
                      </button>
                    </div>
                  ) : (
                    <button
                      type="button"
                      className="btn danger-ghost sm"
                      disabled={busyId === selectedOrder.id}
                      onClick={() =>
                        handleQuickAction(
                          selectedOrder,
                          { status: 'Hoàn COD' },
                          `Đã ghi nhận Hoàn COD cho ${selectedOrder.orderCode}.`
                        )
                      }
                    >
                      <Icon name="xCircle" size={14} />
                      Xác nhận ghi nhận Hoàn COD ({fmtMoney(selectedOrderAnalysis.codBombLossVnd)})
                    </button>
                  )}
                </div>
              </>
            )}
          </>
        )}
      </DetailDrawer>

      <Tt78XmlPreviewModal
        open={!!tt78OrderModal}
        onClose={() => setTt78OrderModal(null)}
        title={`HĐĐT TT78 2.1.0 & Payload Hilo · Đơn ${tt78OrderModal?.orderCode || ''}`}
        subtitle={tt78OrderModal ? `${tt78OrderModal.skuCode} · ${tt78OrderModal.productName} · ${tt78OrderModal.customerName}` : ''}
        previewKey={tt78OrderModal ? `order-${tt78OrderModal.id}` : 'order-none'}
        loadPreview={() => api.export.orderTt78Preview(tt78OrderModal.id)}
        downloadUrl={() => api.export.orderTt78XmlUrl(tt78OrderModal.id)}
        fallbackFilename={`DropshipOpsVN-TT78-Hilo-${tt78OrderModal?.orderCode || tt78OrderModal?.id || 'order'}.xml`}
        notify={notifyRef.current}
      />
    </div>
  );
}
