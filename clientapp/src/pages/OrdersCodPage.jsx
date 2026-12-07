import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import KpiCard from '../components/KpiCard';
import { api, fmtDate, fmtMoney } from '../api/client';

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

  // Filters
  const [q, setQ] = useState('');
  const [channelFilter, setChannelFilter] = useState('Tất cả');
  const [statusFilter, setStatusFilter] = useState('Tất cả');
  const [riskFilter, setRiskFilter] = useState('Tất cả');

  // Action busy state
  const [busyId, setBusyId] = useState(null);

  // Mail & Zalo ZNS confirmation modal state
  const [znsModalOrder, setZnsModalOrder] = useState(null);
  const manualRefreshAbortRef = useRef(null);
  const manualRefreshTimerRef = useRef(null);

  // Create modal
  const [showCreate, setShowCreate] = useState(false);
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState({
    channel: 'TikTok Shop',
    customerName: '',
    customerPhone: '0903123456',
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
        customerPhone: form.customerPhone.trim() || '0903000111',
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
        <div className="row">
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
                orders.map((o) => {
                  const score = Number(o.riskScore) || 0;
                  const riskColor = getRiskColor(score);
                  const isBusy = busyId === o.id;
                  const canConfirmCod = o.paymentMethod === 'COD' && !o.znsConfirmed && o.status !== 'Hoàn COD' && o.status !== 'Giao thành công';
                  const canAdvanceToShipping = o.status === 'Mới tạo' || o.status === 'Chờ xác nhận ZNS' || o.status === 'Đã đóng gói';
                  const isShipping = o.status === 'Đang giao';

                  return (
                    <tr key={o.id}>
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

                      <td>
                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                          <button
                            type="button"
                            className="btn ghost xs"
                            disabled={isBusy}
                            onClick={() => setZnsModalOrder(o)}
                            title="Xem trước & gửi Email / Zalo ZNS xác nhận đơn"
                          >
                            <Icon name="send" size={11} />
                            Gửi Mail / ZNS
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
            onClick={() => !modalBusy && setZnsModalOrder(null)}
          >
            <div className="modal wide" onClick={(e) => e.stopPropagation()}>
              <div className="modal-head">
                <h2 id="zns-mail-modal-title">
                  Gửi Mail &amp; Zalo ZNS Xác Nhận Đơn — {znsModalOrder.orderCode}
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
                      `Đã gửi Mail/ZNS & chuyển ${target.orderCode} sang Đã đóng gói (ZNS OK).`
                    );
                    setZnsModalOrder(null);
                  }}
                >
                  <Icon name="checkCircle" size={15} />
                  {modalBusy ? 'Đang gửi & cập nhật...' : 'Gửi & Chuyển Đã đóng gói (ZNS OK)'}
                </button>
              </div>
            </div>
          </div>
        );
      })()}

      {showCreate && (
        <div className="modal-bg" role="dialog" aria-modal="true" aria-labelledby="create-order-title">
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
    </div>
  );
}
