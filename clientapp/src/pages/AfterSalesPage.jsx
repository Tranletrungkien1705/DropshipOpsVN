import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import DetailDrawer from '../components/DetailDrawer';
import Icon from '../components/Icons';
import ExportButton from '../components/ExportButton';
import KpiCard from '../components/KpiCard';
import PaginationBar from '../components/PaginationBar';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../api/client';
import { safeHttpUrl } from '../utils/safety';
import { useVinaPageExport } from '../vinacore-ui';

const ISSUE_TYPES = [
  'Tất cả',
  'Đổi mới 7 ngày',
  'Bảo hành điện tử 12T',
  'Đối chiếu tráo hàng QR',
  'Tư vấn HDSD',
  'Bồi hoàn xưởng TQ'
];

const TICKET_STATUSES = [
  'Tất cả',
  'Mới tiếp nhận',
  'Đang kiểm tra QC',
  'Chờ gửi đổi mới',
  'Đã hoàn tất',
  'Yêu cầu xưởng đền bù'
];

const PRIORITIES = ['Cao', 'Trung bình', 'Thấp'];

const DEFAULT_IMPORTER_NAME = 'Công ty TNHH Thương mại DropshipOpsVN';
const DEFAULT_IMPORTER_ADDRESS = 'Tầng 5, Khu Công Nghệ Cao, TP. Thủ Đức, TP. Hồ Chí Minh';

const MINISERVICE_URL = safeHttpUrl('https://miniservice-hytf.onrender.com/');
const MINICSKH_URL = safeHttpUrl('https://minicskh-4pir.onrender.com/');

const MAX_WARMUP_ATTEMPTS = 24;
const MAX_TRANSIENT_RETRIES = 6;
const WARMUP_DELAY_MS = 1500;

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

function resolveAfterSalesTab(tab) {
  return tab === 'label' || tab === 'sublabel' ? 'sublabel' : 'tickets';
}

function statusBadgeClass(status) {
  switch (status) {
    case 'Đã hoàn tất':
      return 'badge success';
    case 'Đang kiểm tra QC':
      return 'badge info';
    case 'Chờ gửi đổi mới':
      return 'badge warning';
    case 'Yêu cầu xưởng đền bù':
      return 'badge danger';
    case 'Mới tiếp nhận':
    default:
      return 'badge primary';
  }
}

function priorityBadgeClass(priority) {
  switch (priority) {
    case 'Cao':
      return 'badge danger';
    case 'Thấp':
      return 'badge secondary';
    case 'Trung bình':
    default:
      return 'badge warning';
  }
}

function issueBadgeClass(issueType) {
  if (!issueType) return 'badge secondary';
  if (issueType.includes('QR')) return 'badge danger';
  if (issueType.includes('Bảo hành')) return 'badge info';
  if (issueType.includes('Đổi mới')) return 'badge warning';
  if (issueType.includes('Bồi hoàn')) return 'badge primary';
  return 'badge secondary';
}

function computeElapsedHours(createdAtUtc) {
  if (!createdAtUtc) return 0;
  let normalized = createdAtUtc;
  if (typeof createdAtUtc === 'string') {
    const trimmed = createdAtUtc.trim();
    if (/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/.test(trimmed) && !/[zZ]$|[+-]\d{2}:?\d{2}$/.test(trimmed)) {
      normalized = `${trimmed}Z`;
    }
  }
  const ms = Date.now() - new Date(normalized).getTime();
  if (Number.isNaN(ms) || ms < 0) return 0;
  return Math.max(1, Math.round(ms / 3600000));
}

function buildVerifyStampUrl(code) {
  if (!code || !String(code).trim()) return null;
  return `/verify?code=${encodeURIComponent(String(code).trim())}`;
}

function buildEmpatheticReplyScript(ticket) {
  if (!ticket) return '';
  const customer = ticket.customerName || 'anh/chị';
  const product = ticket.productName || ticket.skuCode || 'sản phẩm';
  const orderCode = ticket.orderCode || ticket.ticketCode;
  const issue = String(ticket.issueType || '');

  if (issue.includes('QR')) {
    return [
      `Dạ em chào ${customer}, em là CSKH trưởng từ DropshipOpsVN (đơn ${orderCode}).`,
      `Em đã tiếp nhận phản hồi về mã tem QR MiniStamp trên ${product}. Để bảo vệ quyền lợi bảo hành 12 tháng cho mình, bên em đang đối chiếu trực tiếp mã lô (${ticket.miniStampCode || 'MiniStamp'}) với video đóng gói tại kho xuất.`,
      `Anh/chị vui lòng gửi giúp em ảnh chụp cận cảnh tem QR trên hộp & sản phẩm để bên em xử lý hoàn tất trong vòng 2 giờ tới mà không làm gián đoạn trải nghiệm của mình ạ.`
    ].join('\n');
  }

  if (issue.includes('HDSD')) {
    return [
      `Dạ em chào ${customer}, cảm ơn anh/chị đã tin tưởng đặt ${product} (đơn ${orderCode}).`,
      `Em xin gửi kèm hướng dẫn sử dụng chi tiết bằng tiếng Việt + video thao tác nhanh 30 giây để anh/chị dùng mượt mà nhất ạ. Nếu sau khi thử vẫn chưa ưng ý, bên em sẵn sàng hỗ trợ đổi mới 1-1 miễn phí hoặc hoàn tiền 100% trong 7 ngày.`,
      `Mong anh/chị phản hồi giúp em để em hỗ trợ ngay nhé!`
    ].join('\n');
  }

  return [
    `Dạ em chào ${customer}, em thành thật xin lỗi anh/chị về trải nghiệm chưa trọn vẹn với ${product} (đơn ${orderCode}).`,
    `Bên em cam kết ĐỔI MỚI 1-1 HỎA TỐC (miễn phí 100% phí vận chuyển 2 chiều) hoặc tặng voucher hỗ trợ ngay hôm nay để anh/chị không phải chờ đợi lâu ạ.`,
    `Anh/chị chỉ cần giữ nguyên tem QR MiniStamp (${ticket.miniStampCode || 'trên hộp'}) và nhắn giúp em địa chỉ thuận tiện nhất, bưu tá bên em sẽ mang sản phẩm mới tới đổi trực tiếp ngay ạ. Rất mong nhận được đánh giá 5★ ghi nhận sự hỗ trợ của đội ngũ CSKH!`
  ].join('\n');
}

function computeTicket360Analysis(ticket, offers = [], topDefectSkus = []) {
  if (!ticket) return null;
  const elapsed = computeElapsedHours(ticket.createdAtUtc);
  const targetHours = Math.max(1, Number(ticket.slaTargetHours) || (ticket.priority === 'Cao' ? 12 : 24));
  const isDone = ticket.status === 'Đã hoàn tất';
  const hoursShown = isDone && ticket.resolutionHours > 0 ? ticket.resolutionHours : elapsed;
  const remainingHours = Math.max(0, targetHours - hoursShown);
  const slaBreached = !isDone && hoursShown > targetHours;
  const slaProgressPct = Math.min(100, Math.round((hoursShown * 100) / targetHours));

  const matchedOffer = offers.find(
    (o) => String(o.skuCode || '').toUpperCase() === String(ticket.skuCode || '').toUpperCase()
  );
  const salePriceVnd = Math.max(
    0,
    Number(matchedOffer?.targetSalePriceVnd || matchedOffer?.marketPriceTikTokVn || ticket.refundOrClaimVnd) || 320000
  );
  const landedCostVnd = Math.max(
    0,
    Number(matchedOffer?.activeLandedCostVnd || matchedOffer?.landedCostRetailVnd) || Math.round(salePriceVnd * 0.42)
  );
  const claimVal = Number(ticket.refundOrClaimVnd) || salePriceVnd;

  // Option A: Full Refund
  const twoWayShipLossVnd = 28000;
  const platformFeeSunkVnd = Math.round(salePriceVnd * 0.08);
  const fullRefundTotalCostVnd = claimVal + twoWayShipLossVnd + platformFeeSunkVnd;

  // Option B: 1-for-1 Replacement + keep order & 5* rating
  const resendShipVnd = 18000;
  const replacementTotalCostVnd = landedCostVnd + resendShipVnd;
  const partialVoucherCostVnd = 25000;
  const savingsVsRefundVnd = fullRefundTotalCostVnd - replacementTotalCostVnd;

  const skuDefectInfo = Array.isArray(topDefectSkus)
    ? topDefectSkus.find((x) => String(x.skuCode || '').toUpperCase() === String(ticket.skuCode || '').toUpperCase())
    : null;
  const skuDefectCount = Number(skuDefectInfo?.ticketCount) || 1;
  const hasMiniStamp = Boolean(ticket.miniStampCode && String(ticket.miniStampCode).trim());
  const isQrMismatch = String(ticket.issueType || '').includes('QR');
  const qualifiesFactoryClaim =
    !isQrMismatch &&
    (String(ticket.issueType || '').includes('Bồi hoàn') ||
      String(ticket.issueType || '').includes('Bảo hành') ||
      String(ticket.issueType || '').includes('Đổi mới') ||
      skuDefectCount >= 2);
  const requiresBatchQuarantine = skuDefectCount >= 3;

  return {
    elapsed,
    targetHours,
    isDone,
    hoursShown,
    remainingHours,
    slaBreached,
    slaProgressPct,
    salePriceVnd,
    landedCostVnd,
    claimVal,
    twoWayShipLossVnd,
    platformFeeSunkVnd,
    fullRefundTotalCostVnd,
    resendShipVnd,
    replacementTotalCostVnd,
    partialVoucherCostVnd,
    savingsVsRefundVnd,
    skuDefectCount,
    hasMiniStamp,
    isQrMismatch,
    qualifiesFactoryClaim,
    requiresBatchQuarantine,
    replyScript: buildEmpatheticReplyScript(ticket)
  };
}

/**
 * Deterministic thermal QR + 1D barcode graphic derived from the MiniStamp batch code.
 */
function MiniStampVectorGraphic({ code = 'MS-2026-SKU' }) {
  const seedStr = String(code || 'MS-2026');
  const size = 9;
  const cells = [];

  const isFinder = (r, c) => {
    const topLeft = r < 3 && c < 3;
    const topRight = r < 3 && c >= size - 3;
    const bottomLeft = r >= size - 3 && c < 3;
    return topLeft || topRight || bottomLeft;
  };

  for (let r = 0; r < size; r += 1) {
    for (let c = 0; c < size; c += 1) {
      let filled = false;
      if (isFinder(r, c)) {
        const lr = r >= size - 3 ? r - (size - 3) : r;
        const lc = c >= size - 3 ? c - (size - 3) : c;
        filled = lr === 0 || lr === 2 || lc === 0 || lc === 2 || (lr === 1 && lc === 1);
      } else {
        const ch = seedStr.charCodeAt((r * size + c) % seedStr.length);
        filled = ((ch + r * 7 + c * 13) % 3) !== 0;
      }
      if (filled) {
        cells.push(<rect key={`${r}-${c}`} x={c * 5 + 2} y={r * 5 + 2} width={4.4} height={4.4} rx={0.4} fill="#0f172a" />);
      }
    }
  }

  const bars = [];
  let bx = 2;
  for (let i = 0; i < 18; i += 1) {
    const ch = seedStr.charCodeAt(i % seedStr.length);
    const w = (ch + i) % 2 === 0 ? 2.2 : 1.2;
    if (bx + w <= 78) {
      bars.push(<rect key={i} x={bx} y={1} width={w} height={14} fill="#0f172a" />);
    }
    bx += w + (((ch >> 1) + i) % 2 === 0 ? 1.6 : 2.3);
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 4 }}>
      <svg
        width="54"
        height="54"
        viewBox="0 0 49 49"
        role="img"
        aria-label={`Mã QR MiniStamp ${seedStr}`}
        style={{ background: '#fff', border: '1.5px solid #0f172a', borderRadius: 4, display: 'block' }}
      >
        {cells}
      </svg>
      <svg
        width="80"
        height="16"
        viewBox="0 0 80 16"
        role="img"
        aria-label={`Barcode ${seedStr}`}
        style={{ background: '#fff', display: 'block' }}
      >
        {bars}
      </svg>
    </div>
  );
}

export default function AfterSalesPage({ offers = [], notify, initialTab = 'tickets' }) {
  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  const [activeTab, setActiveTab] = useState(() => resolveAfterSalesTab(initialTab));
  useEffect(() => {
    if (initialTab) {
      setActiveTab(resolveAfterSalesTab(initialTab));
    }
  }, [initialTab]);

  // ── Tab 1: Tickets state ──────────────────────────────────────────────────
  const [tickets, setTickets] = useState([]);
  const [summary, setSummary] = useState({
    totalTickets: 0,
    openTickets: 0,
    resolvedTickets: 0,
    exchange7DaysCount: 0,
    warrantyCount: 0,
    fraudQrMismatchCount: 0,
    avgResolutionHours: 0,
    totalClaimVnd: 0,
    topDefectSkus: []
  });
  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [loadError, setLoadError] = useState('');

  const [searchInput, setSearchInput] = useState('');
  const [queryText, setQueryText] = useState('');
  const [issueFilter, setIssueFilter] = useState('Tất cả');
  const [statusFilter, setStatusFilter] = useState('Tất cả');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);

  useEffect(() => {
    setPage(1);
  }, [queryText, issueFilter, statusFilter]);

  const [updatingId, setUpdatingId] = useState(null);
  const [editTicket, setEditTicket] = useState(null);
  const [editForm, setEditForm] = useState({ status: 'Đã hoàn tất', resolutionHours: '', resolutionNote: '' });
  const [savingEdit, setSavingEdit] = useState(false);

  // Ticket 360° DetailDrawer state
  const [selectedTicketId, setSelectedTicketId] = useState(null);
  const [drawerTab, setDrawerTab] = useState('customer');

  const [createOpen, setCreateOpen] = useState(false);
  const [creating, setCreating] = useState(false);
  const [createForm, setCreateForm] = useState({
    orderCode: '',
    skuCode: '',
    customerName: '',
    issueType: 'Đổi mới 7 ngày',
    miniStampCode: '',
    priority: 'Trung bình',
    refundOrClaimVnd: '0',
    description: ''
  });

  // ── Tab 2: NĐ 43 Sub-Label state ──────────────────────────────────────────
  const [skuSearch, setSkuSearch] = useState('');
  const [labelForm, setLabelForm] = useState({
    skuCode: '',
    importerName: DEFAULT_IMPORTER_NAME,
    importerAddress: DEFAULT_IMPORTER_ADDRESS,
    hsCode: '',
    miniStampBatchCode: '',
    manufactureYear: 2026
  });
  const [subLabel, setSubLabel] = useState(null);
  const [subLabelLoading, setSubLabelLoading] = useState(false);
  const [subLabelError, setSubLabelError] = useState('');
  const autoGeneratedRef = useRef(false);
  const createBackdropDownRef = useRef(false);
  const editBackdropDownRef = useRef(false);

  useVinaPageExport(() => ({
    title: 'Hậu mãi CSKH, Bảo hành & Nhãn phụ NĐ 43',
    onExportExcel: () =>
      downloadBinaryFile(api.export.afterSalesXlsxUrl(), 'DropshipOpsVN-HauMai-CSKH.xlsx'),
    onExportPdf: () =>
      api.export.tablePdf(
        {
          title: 'Hậu mãi CSKH, Bảo hành 12T & Kiểm định MiniStamp',
          subtitle: `Tổng phiếu: ${tickets.length} · Đang mở: ${summary.openTickets ?? 0} · Tổng claim: ${fmtMoney(summary.totalClaimVnd || 0)}`,
          fileName: 'DropshipOpsVN-HauMai-CSKH',
          columns: ['Mã phiếu', 'Đơn hàng', 'SKU', 'Khách hàng', 'Phân loại', 'Ưu tiên', 'MiniStamp', 'Giá trị Claim', 'Trạng thái'],
          rows: tickets.map((t) => [
            t.ticketCode || '—',
            t.orderCode || '—',
            t.skuCode || '—',
            t.customerName || '—',
            t.issueType || '—',
            t.priority || 'Trung bình',
            t.miniStampCode || '—',
            fmtMoney(t.refundOrClaimVnd || 0),
            t.status || '—'
          ])
        },
        'DropshipOpsVN-HauMai-CSKH.pdf'
      )
  }), [tickets, summary.openTickets, summary.totalClaimVnd]);

  const normalizedOffers = useMemo(() => {
    if (!Array.isArray(offers)) return [];
    return offers.filter((o) => o && o.skuCode);
  }, [offers]);

  const filteredOffersForLabel = useMemo(() => {
    const q = skuSearch.trim().toLowerCase();
    if (!q) return normalizedOffers;
    return normalizedOffers.filter(
      (o) =>
        String(o.skuCode).toLowerCase().includes(q) ||
        String(o.productName || '').toLowerCase().includes(q) ||
        String(o.category || '').toLowerCase().includes(q)
    );
  }, [normalizedOffers, skuSearch]);

  // Seed default SKU when offers arrive
  useEffect(() => {
    const fallbackSku = normalizedOffers[0]?.skuCode || 'OFF-LIGHTBAR-PRO';
    setCreateForm((prev) => (prev.skuCode ? prev : { ...prev, skuCode: fallbackSku }));
    setLabelForm((prev) => (prev.skuCode ? prev : { ...prev, skuCode: fallbackSku }));
  }, [normalizedOffers]);

  // Debounce search query
  useEffect(() => {
    const t = setTimeout(() => setQueryText(searchInput.trim()), 260);
    return () => clearTimeout(t);
  }, [searchInput]);

  const manualRefreshAbortRef = useRef(null);
  const manualRefreshTimerRef = useRef(null);

  // Load tickets with 24x warmup retry + 6x transient cold-start retry
  const loadTickets = useCallback(
    async (attempt = 0, signal, transientAttempt = 0) => {
      if (attempt === 0 && transientAttempt === 0) {
        setLoading(true);
        setLoadError('');
      }
      try {
        const res = await api.getAfterSalesTickets(
          {
            status: statusFilter !== 'Tất cả' ? statusFilter : undefined,
            issueType: issueFilter !== 'Tất cả' ? issueFilter : undefined,
            q: queryText || undefined
          },
          signal ? { signal } : {}
        );

        if (signal?.aborted) return null;

        if (res?.warmingUp) {
          setWarmingUp(true);
          setWarmupAttempt(attempt + 1);
          if (attempt + 1 < MAX_WARMUP_ATTEMPTS) {
            return { retry: true, nextAttempt: attempt + 1, nextTransientAttempt: 0 };
          }
          setWarmingUp(false);
          setLoading(false);
          setLoadError('Hệ thống cơ sở dữ liệu đang khởi động lâu hơn dự kiến. Vui lòng bấm Tải lại.');
          return { retry: false };
        }

        setWarmingUp(false);
        setWarmupAttempt(0);
        setSummary(
          res?.summary || {
            totalTickets: 0,
            openTickets: 0,
            resolvedTickets: 0,
            exchange7DaysCount: 0,
            warrantyCount: 0,
            fraudQrMismatchCount: 0,
            avgResolutionHours: 0,
            totalClaimVnd: 0,
            topDefectSkus: []
          }
        );
        setTickets(Array.isArray(res?.items) ? res.items : []);
        setLoading(false);
        setLoadError('');
        return { retry: false };
      } catch (err) {
        if (signal?.aborted || err?.name === 'AbortError') return null;
        if (isTransientColdStartError(err) && transientAttempt < MAX_TRANSIENT_RETRIES) {
          setWarmingUp(true);
          setWarmupAttempt(transientAttempt + 1);
          return { retry: true, nextAttempt: attempt, nextTransientAttempt: transientAttempt + 1 };
        }
        setWarmingUp(false);
        setLoading(false);
        setLoadError(err?.message || 'Không thể tải danh sách phiếu CSKH.');
        return { retry: false };
      }
    },
    [statusFilter, issueFilter, queryText]
  );

  useEffect(() => {
    const controller = new AbortController();
    let timerId = null;

    const run = async (attempt, transientAttempt = 0) => {
      const outcome = await loadTickets(attempt, controller.signal, transientAttempt);
      if (!controller.signal.aborted && outcome?.retry) {
        timerId = setTimeout(
          () => run(outcome.nextAttempt, outcome.nextTransientAttempt ?? 0),
          WARMUP_DELAY_MS
        );
      }
    };

    run(0, 0);

    return () => {
      controller.abort();
      if (timerId) clearTimeout(timerId);
    };
  }, [loadTickets]);

  useEffect(() => {
    return () => {
      if (manualRefreshAbortRef.current) manualRefreshAbortRef.current.abort();
      if (manualRefreshTimerRef.current) clearTimeout(manualRefreshTimerRef.current);
    };
  }, []);

  const handleManualRefresh = () => {
    if (manualRefreshTimerRef.current) {
      clearTimeout(manualRefreshTimerRef.current);
      manualRefreshTimerRef.current = null;
    }
    if (manualRefreshAbortRef.current) {
      manualRefreshAbortRef.current.abort();
    }
    const controller = new AbortController();
    manualRefreshAbortRef.current = controller;

    const runManual = async (attempt, transientAttempt = 0) => {
      const outcome = await loadTickets(attempt, controller.signal, transientAttempt);
      if (!controller.signal.aborted && outcome?.retry) {
        manualRefreshTimerRef.current = setTimeout(
          () => runManual(outcome.nextAttempt, outcome.nextTransientAttempt ?? 0),
          WARMUP_DELAY_MS
        );
      }
    };

    runManual(0, 0);
  };

  // Quick status transition
  const handleQuickStatus = async (ticket, nextStatus) => {
    setUpdatingId(ticket.id);
    try {
      const elapsed = computeElapsedHours(ticket.createdAtUtc);
      const noteMap = {
        'Đã hoàn tất': 'Đã hoàn tất xử lý & đối soát tem QR MiniStamp.',
        'Đang kiểm tra QC': 'Đang kiểm tra QC ngoại quan & đối chiếu seal MiniStamp.',
        'Yêu cầu xưởng đền bù': 'Đã lập hồ sơ lỗi & gửi yêu cầu bù trừ công nợ xưởng TQ.'
      };
      await api.updateAfterSalesTicketStatus(ticket.id, {
        status: nextStatus,
        resolutionHours: nextStatus === 'Đã hoàn tất' ? Math.max(1, ticket.resolutionHours || elapsed) : undefined,
        resolutionNote: ticket.resolutionNote || noteMap[nextStatus] || ''
      });
      notifyRef.current?.(`Đã cập nhật phiếu ${ticket.ticketCode} → ${nextStatus}`, 'ok');
      await loadTickets(0);
    } catch (err) {
      notifyRef.current?.(err?.message || 'Cập nhật trạng thái thất bại', 'err');
    } finally {
      setUpdatingId(null);
    }
  };

  const openEditModal = (ticket) => {
    setEditTicket(ticket);
    setEditForm({
      status: ticket.status || 'Đang kiểm tra QC',
      resolutionHours: ticket.resolutionHours > 0 ? String(ticket.resolutionHours) : String(computeElapsedHours(ticket.createdAtUtc)),
      resolutionNote: ticket.resolutionNote || ''
    });
  };

  const handleSaveEdit = async (e) => {
    e.preventDefault();
    if (!editTicket) return;
    setSavingEdit(true);
    try {
      const parsedHours = editForm.resolutionHours === '' ? undefined : Math.max(0, Math.min(720, Number(editForm.resolutionHours) || 0));
      await api.updateAfterSalesTicketStatus(editTicket.id, {
        status: editForm.status,
        resolutionHours: parsedHours,
        resolutionNote: editForm.resolutionNote.trim()
      });
      notifyRef.current?.(`Đã lưu cập nhật phiếu ${editTicket.ticketCode}`, 'ok');
      setEditTicket(null);
      await loadTickets(0);
    } catch (err) {
      notifyRef.current?.(err?.message || 'Không thể lưu cập nhật phiếu', 'err');
    } finally {
      setSavingEdit(false);
    }
  };

  const handleCreateTicket = async (e) => {
    e.preventDefault();
    if (!createForm.customerName.trim() || !createForm.skuCode.trim()) {
      notifyRef.current?.('Vui lòng chọn SKU và nhập tên khách hàng.', 'err');
      return;
    }
    setCreating(true);
    try {
      const created = await api.createAfterSalesTicket({
        orderCode: createForm.orderCode.trim() || `DH-${new Date().toISOString().slice(2, 10).replace(/-/g, '')}`,
        skuCode: createForm.skuCode.trim(),
        customerName: createForm.customerName.trim(),
        issueType: createForm.issueType,
        miniStampCode: createForm.miniStampCode.trim(),
        priority: createForm.priority,
        refundOrClaimVnd: Math.max(0, Number(createForm.refundOrClaimVnd) || 0),
        description: createForm.description.trim() || 'Tiếp nhận xử lý hậu mãi CSKH.'
      });
      notifyRef.current?.(`Đã mở phiếu ${created?.ticketCode || 'CSKH mới'} thành công`, 'ok');
      setCreateOpen(false);
      setCreateForm((prev) => ({
        ...prev,
        orderCode: '',
        customerName: '',
        miniStampCode: '',
        refundOrClaimVnd: '0',
        description: ''
      }));
      await loadTickets(0);
    } catch (err) {
      notifyRef.current?.(err?.message || 'Không thể tạo phiếu CSKH', 'err');
    } finally {
      setCreating(false);
    }
  };

  // ── Tab 2: Generate NĐ 43 Sub-Label ───────────────────────────────────────
  const handleGenerateSubLabel = useCallback(
    async (overrideForm) => {
      const f = overrideForm || labelForm;
      const targetSku = (f.skuCode || normalizedOffers[0]?.skuCode || 'OFF-LIGHTBAR-PRO').trim();
      setSubLabelLoading(true);
      setSubLabelError('');
      try {
        const res = await api.generateNd43SubLabel({
          skuCode: targetSku,
          importerName: (f.importerName || DEFAULT_IMPORTER_NAME).trim(),
          importerAddress: (f.importerAddress || DEFAULT_IMPORTER_ADDRESS).trim(),
          hsCode: f.hsCode?.trim() ? f.hsCode.trim() : null,
          miniStampBatchCode: f.miniStampBatchCode?.trim() ? f.miniStampBatchCode.trim() : null,
          manufactureYear: Number(f.manufactureYear) || 2026
        });
        setSubLabel(res);
      } catch (err) {
        const msg = err?.message || 'Không thể sinh nhãn phụ NĐ 43.';
        setSubLabelError(msg);
        notifyRef.current?.(msg, 'err');
      } finally {
        setSubLabelLoading(false);
      }
    },
    [labelForm, normalizedOffers]
  );

  // Auto-generate once when opening Tab 2
  useEffect(() => {
    if (activeTab === 'sublabel' && !autoGeneratedRef.current && !subLabel && !subLabelLoading) {
      autoGeneratedRef.current = true;
      const initialSku = labelForm.skuCode || normalizedOffers[0]?.skuCode || 'OFF-LIGHTBAR-PRO';
      handleGenerateSubLabel({ ...labelForm, skuCode: initialSku });
    }
  }, [activeTab, subLabel, subLabelLoading, labelForm, normalizedOffers, handleGenerateSubLabel]);

  const handleCopyLabelText = async () => {
    if (!subLabel?.printableText) return;
    try {
      await navigator.clipboard.writeText(subLabel.printableText);
      notifyRef.current?.('Đã sao chép văn bản nhãn phụ NĐ 43 vào clipboard', 'ok');
    } catch {
      notifyRef.current?.('Trình duyệt không cho phép sao chép tự động', 'err');
    }
  };

  const handlePrintLabel = () => {
    if (!subLabel) return;
    window.print();
  };

  const verifyLabelUrl = safeHttpUrl(subLabel?.verifyUrl || '');

  const selectedTicket = useMemo(
    () => tickets.find((t) => t.id === selectedTicketId) || null,
    [tickets, selectedTicketId]
  );

  const selectedTicketAnalysis = useMemo(
    () => computeTicket360Analysis(selectedTicket, normalizedOffers, summary?.topDefectSkus),
    [selectedTicket, normalizedOffers, summary?.topDefectSkus]
  );

  const openTicketDrawer = (ticket, initialTab = 'customer') => {
    setSelectedTicketId(ticket.id);
    setDrawerTab(initialTab);
  };

  const handleCopyReplyScript = async (scriptText, ticketCode) => {
    if (!scriptText) return;
    try {
      await navigator.clipboard.writeText(scriptText);
      notifyRef.current?.(`Đã copy kịch bản CSKH 5★ cho phiếu ${ticketCode}.`, 'ok');
    } catch {
      notifyRef.current?.('Trình duyệt không hỗ trợ copy tự động.', 'err');
    }
  };

  const handleOpenSubLabelForSku = (skuCode) => {
    const nextSku = skuCode || labelForm.skuCode || normalizedOffers[0]?.skuCode || 'OFF-LIGHTBAR-PRO';
    const nextForm = { ...labelForm, skuCode: nextSku };
    setLabelForm(nextForm);
    setSelectedTicketId(null);
    setActiveTab('sublabel');
    autoGeneratedRef.current = true;
    handleGenerateSubLabel(nextForm);
  };

  return (
    <div style={{ maxWidth: '100%', overflowX: 'hidden' }}>
      {/* Print stylesheet for clean 100mm x 75mm thermal label output */}
      <style>{`
        @media print {
          body * { visibility: hidden !important; }
          #nd43-print-label, #nd43-print-label * { visibility: visible !important; }
          #nd43-print-label {
            position: fixed !important;
            left: 0 !important;
            top: 0 !important;
            width: 100mm !important;
            min-height: 75mm !important;
            margin: 0 !important;
            box-shadow: none !important;
            border: 2px solid #000 !important;
            background: #fff !important;
          }
        }
      `}</style>

      {/* Top Page Header + Segmented Mode Bar */}
      <div className="view-header" style={{ marginBottom: 14 }}>
        <div>
          <h1 className="view-title">
            <Icon name="shieldCheck" size={21} />
            Hậu mãi CSKH, Đổi trả 7 ngày &amp; Nhãn phụ NĐ 43
          </h1>
          <p className="view-subtitle">
            Trung tâm vận hành sau bán hàng MiniService / MiniStamp — chống tráo hàng hoàn COD, kiểm soát tỷ lệ lỗi xưởng &amp; in tem phụ chuẩn pháp lý Việt Nam.
          </p>
        </div>

        <div className="row" style={{ gap: 8 }}>
          {MINISERVICE_URL && (
            <a className="btn ghost sm" href={MINISERVICE_URL} target="_blank" rel="noopener noreferrer">
              <Icon name="externalLink" size={14} />
              Mở MiniService (Xưởng/BH)
            </a>
          )}
          {MINICSKH_URL && (
            <a className="btn ghost sm" href={MINICSKH_URL} target="_blank" rel="noopener noreferrer">
              <Icon name="externalLink" size={14} />
              Mở MiniCSKH
            </a>
          )}
        </div>
      </div>

      {/* Segmented Tab Bar */}
      <div
        role="tablist"
        aria-label="Chế độ vận hành hậu mãi"
        style={{
          display: 'inline-flex',
          flexWrap: 'wrap',
          gap: 6,
          padding: 5,
          background: '#e2e8f0',
          borderRadius: 12,
          marginBottom: 16,
          maxWidth: '100%'
        }}
      >
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'tickets'}
          onClick={() => setActiveTab('tickets')}
          style={{
            border: 'none',
            borderRadius: 9,
            padding: '8px 14px',
            fontFamily: 'inherit',
            fontSize: 12.8,
            fontWeight: 700,
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            gap: 7,
            background: activeTab === 'tickets' ? '#0f766e' : 'transparent',
            color: activeTab === 'tickets' ? '#ffffff' : '#334155',
            boxShadow: activeTab === 'tickets' ? '0 2px 6px rgba(15, 118, 110, 0.25)' : 'none',
            transition: 'all .14s'
          }}
        >
          <Icon name="listChecks" size={15} />
          Phiếu CSKH, Đổi trả 7 Ngày &amp; Bảo hành (MiniService / MiniStamp)
        </button>

        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'sublabel'}
          onClick={() => setActiveTab('sublabel')}
          style={{
            border: 'none',
            borderRadius: 9,
            padding: '8px 14px',
            fontFamily: 'inherit',
            fontSize: 12.8,
            fontWeight: 700,
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            gap: 7,
            background: activeTab === 'sublabel' ? '#0f766e' : 'transparent',
            color: activeTab === 'sublabel' ? '#ffffff' : '#334155',
            boxShadow: activeTab === 'sublabel' ? '0 2px 6px rgba(15, 118, 110, 0.25)' : 'none',
            transition: 'all .14s'
          }}
        >
          <Icon name="tag" size={15} />
          Tạo Nhãn Phụ Tiếng Việt Chuẩn Luật (NĐ 43/2017 &amp; NĐ 111/2021)
        </button>
      </div>

      {/* ═══════════════════════════════════════════════════════════════════════
          TAB 1: TICKETS, 7-DAY EXCHANGE, WARRANTY & MINISTAMP
      ════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'tickets' && (
        <div>
          {warmingUp && (
            <div className="login-info-banner" style={{ marginBottom: 14 }}>
              <Icon name="refresh" size={16} />
              <span>
                Đang đồng bộ dữ liệu CSKH &amp; MiniStamp (lần thử {warmupAttempt}/{MAX_WARMUP_ATTEMPTS})... Vui lòng chờ trong giây lát.
              </span>
            </div>
          )}

          {loadError && !warmingUp && (
            <div className="login-error-alert" style={{ marginBottom: 14, justifyContent: 'space-between' }}>
              <span className="row">
                <Icon name="alertTriangle" size={16} />
                {loadError}
              </span>
              <button type="button" className="btn xs ghost" onClick={handleManualRefresh}>
                <Icon name="refresh" size={13} />
                Thử lại
              </button>
            </div>
          )}

          {/* 5 KPI Cards */}
          <div className="kpi-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))' }}>
            <KpiCard
              label="Tổng phiếu hậu mãi"
              value={summary.totalTickets ?? 0}
              sub={`${summary.resolvedTickets ?? 0} phiếu đã hoàn tất`}
              delta={summary.totalTickets > 0 ? `${Math.round(((summary.resolvedTickets || 0) / summary.totalTickets) * 100)}% đóng` : undefined}
              iconName="listChecks"
              tone="brand"
            />
            <KpiCard
              label="Đang xử lý"
              value={summary.openTickets ?? 0}
              sub="Cần theo dõi cam kết SLA"
              iconName="clock"
              tone="info"
            />
            <KpiCard
              label="Đổi mới 7 ngày / Bảo hành"
              value={`${summary.exchange7DaysCount ?? 0} / ${summary.warrantyCount ?? 0}`}
              sub="Đổi 1-1 / BH điện tử 12T"
              iconName="shieldCheck"
              tone="ok"
            />
            <KpiCard
              label="Phát hiện tráo hàng QR"
              value={summary.fraudQrMismatchCount ?? 0}
              sub="Đối chiếu MiniStamp hoàn COD"
              iconName="alertTriangle"
              tone="warn"
            />
            <KpiCard
              label="SLA xử lý TB & Tổng bồi hoàn"
              value={`${summary.avgResolutionHours ?? 0}h`}
              sub={`Tổng bồi hoàn: ${fmtMoney(summary.totalClaimVnd)}`}
              iconName="wallet"
              tone="brand"
            />
          </div>

          {/* Top Defect SKUs Insight Strip */}
          {Array.isArray(summary.topDefectSkus) && summary.topDefectSkus.length > 0 && (
            <div
              className="card"
              style={{
                padding: '11px 15px',
                marginBottom: 14,
                background: 'linear-gradient(135deg, #fffbeb 0%, #ffffff 55%, #f0fdfa 100%)',
                borderColor: '#fde68a'
              }}
            >
              <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                <div className="row" style={{ gap: 7 }}>
                  <Icon name="alertTriangle" size={16} />
                  <strong style={{ fontSize: 13, color: '#92400e' }}>
                    Cảnh báo SKU phát sinh lỗi / hậu mãi nhiều nhất (đối chiếu chất lượng xưởng TQ)
                  </strong>
                </div>
                {queryText && (
                  <button
                    type="button"
                    className="btn xs ghost"
                    onClick={() => {
                      setSearchInput('');
                      setQueryText('');
                    }}
                  >
                    Xóa lọc SKU
                  </button>
                )}
              </div>
              <div className="row" style={{ gap: 8 }}>
                {summary.topDefectSkus.map((item) => {
                  const activeSku = queryText.toUpperCase() === String(item.skuCode || '').toUpperCase();
                  return (
                    <button
                      key={item.skuCode}
                      type="button"
                      onClick={() => {
                        if (activeSku) {
                          setSearchInput('');
                          setQueryText('');
                        } else {
                          setSearchInput(item.skuCode);
                          setQueryText(item.skuCode);
                        }
                      }}
                      style={{
                        border: activeSku ? '1px solid #0f766e' : '1px solid #fcd34d',
                        background: activeSku ? '#f0fdfa' : '#ffffff',
                        borderRadius: 9,
                        padding: '6px 10px',
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: 8,
                        cursor: 'pointer',
                        fontFamily: 'inherit',
                        fontSize: 12,
                        color: '#0f172a'
                      }}
                      title={`Bấm để lọc phiếu theo SKU ${item.skuCode}`}
                    >
                      <span className="mono" style={{ fontWeight: 700, color: '#0f766e' }}>
                        {item.skuCode}
                      </span>
                      <span style={{ color: '#475569', maxWidth: 180, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                        {item.productName}
                      </span>
                      <span className="badge danger">{item.ticketCount} phiếu</span>
                    </button>
                  );
                })}
              </div>
            </div>
          )}

          {/* Filter Bar */}
          <div className="filter-bar">
            <div className="f-item" style={{ minWidth: 220, flex: 1.5 }}>
              <label htmlFor="aftersales-search">Tìm mã phiếu, đơn hàng, SKU, khách hàng</label>
              <div className="input-icon-wrap">
                <span className="input-icon-left">
                  <Icon name="search" size={14} />
                </span>
                <input
                  id="aftersales-search"
                  type="text"
                  value={searchInput}
                  onChange={(e) => setSearchInput(e.target.value)}
                  placeholder="VD: TK-2612, DH-2612, OFF-LIGHTBAR-PRO..."
                  style={{ paddingLeft: 30 }}
                />
              </div>
            </div>

            <div className="f-item" style={{ minWidth: 185 }}>
              <label htmlFor="aftersales-issuetype">Phân loại yêu cầu</label>
              <select
                id="aftersales-issuetype"
                value={issueFilter}
                onChange={(e) => setIssueFilter(e.target.value)}
              >
                {ISSUE_TYPES.map((t) => (
                  <option key={t} value={t}>
                    {t}
                  </option>
                ))}
              </select>
            </div>

            <div className="f-item" style={{ minWidth: 185 }}>
              <label htmlFor="aftersales-status">Trạng thái xử lý</label>
              <select
                id="aftersales-status"
                value={statusFilter}
                onChange={(e) => setStatusFilter(e.target.value)}
              >
                {TICKET_STATUSES.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </select>
            </div>

            <div className="row" style={{ gap: 8, flexShrink: 0, flexWrap: 'wrap' }}>
              <button type="button" className="btn ghost" onClick={handleManualRefresh} disabled={loading}>
                <Icon name="refresh" size={14} />
                Tải lại
              </button>
              <button type="button" className="btn" onClick={() => setCreateOpen(true)}>
                <Icon name="plus" size={15} />
                Mở phiếu CSKH / Bảo hành
              </button>
            </div>
          </div>

          {/* Ticket Table */}
          <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
            <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
              <h2 className="card-title">
                <Icon name="stickyNote" size={16} />
                Danh sách phiếu CSKH &amp; Đối soát MiniStamp ({tickets.length})
              </h2>
              <span className="muted">
                Bấm mã QR MiniStamp để xác thực nguồn gốc tem hoặc cập nhật tiến độ xử lý nhanh.
              </span>
            </div>

            <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
              <table style={{ tableLayout: 'fixed', width: '100%' }}>
                <thead>
                  <tr>
                    <th style={{ width: '13%' }}>Mã phiếu / Đơn</th>
                    <th style={{ width: '17%' }}>SKU &amp; Sản phẩm</th>
                    <th style={{ width: '21%' }}>Khách hàng &amp; Nội dung</th>
                    <th style={{ width: '13%' }}>Loại / Ưu tiên</th>
                    <th style={{ width: '12%' }}>Tem QR MiniStamp</th>
                    <th style={{ width: '11%' }} className="right">SLA / Bồi hoàn</th>
                    <th style={{ width: '13%' }}>Trạng thái &amp; Xử lý</th>
                  </tr>
                </thead>
                <tbody>
                  {loading && tickets.length === 0 ? (
                    <tr>
                      <td colSpan={7} className="center muted" style={{ padding: 28 }}>
                        Đang tải dữ liệu phiếu CSKH...
                      </td>
                    </tr>
                  ) : tickets.length === 0 ? (
                    <tr>
                      <td colSpan={7} className="center muted" style={{ padding: 28 }}>
                        Không có phiếu CSKH nào phù hợp với bộ lọc hiện tại.
                      </td>
                    </tr>
                  ) : (
                    tickets
                      .slice((Math.min(page, Math.max(1, Math.ceil(tickets.length / pageSize))) - 1) * pageSize, Math.min(page, Math.max(1, Math.ceil(tickets.length / pageSize))) * pageSize)
                      .map((t) => {
                      const stampUrl = buildVerifyStampUrl(t.miniStampCode);
                      const elapsed = computeElapsedHours(t.createdAtUtc);
                      const isDone = t.status === 'Đã hoàn tất';
                      const hoursShown = isDone && t.resolutionHours > 0 ? t.resolutionHours : elapsed;
                      const slaBreached = !isDone && t.slaTargetHours > 0 && elapsed > t.slaTargetHours;
                      const isBusy = updatingId === t.id;

                      return (
                        <tr
                          key={t.id}
                          className="row-clickable"
                          onClick={() => openTicketDrawer(t, 'customer')}
                      onDoubleClick={() => openTicketDrawer(t, 'customer')}
                          title="Bấm để mở Phân tích Hậu mãi 360°"
                        >
                          <td style={{ verticalAlign: 'top' }}>
                            <div className="mono" style={{ fontWeight: 700, fontSize: 12, color: '#0f766e' }}>
                              {t.ticketCode}
                            </div>
                            <div className="mono muted" style={{ fontSize: 11 }}>
                              {t.orderCode || '—'}
                            </div>
                            <div className="muted" style={{ fontSize: 10.8, marginTop: 2 }}>
                              {fmtDate(t.createdAtUtc)}
                            </div>
                          </td>

                          <td style={{ verticalAlign: 'top' }}>
                            <div className="mono" style={{ fontWeight: 700, fontSize: 11.5, color: '#0f172a', wordBreak: 'break-word' }}>
                              {t.skuCode}
                            </div>
                            <div
                              title={t.productName}
                              style={{
                                fontSize: 12,
                                color: '#475569',
                                display: '-webkit-box',
                                WebkitLineClamp: 2,
                                WebkitBoxOrient: 'vertical',
                                overflow: 'hidden'
                              }}
                            >
                              {t.productName || '—'}
                            </div>
                          </td>

                          <td style={{ verticalAlign: 'top' }}>
                            <div style={{ fontWeight: 700, fontSize: 12.3, color: '#0f172a' }}>
                              {t.customerName}
                            </div>
                            <div
                              title={t.description}
                              style={{
                                fontSize: 11.6,
                                color: '#475569',
                                display: '-webkit-box',
                                WebkitLineClamp: 2,
                                WebkitBoxOrient: 'vertical',
                                overflow: 'hidden',
                                marginTop: 2
                              }}
                            >
                              {t.description || '—'}
                            </div>
                            {t.resolutionNote && (
                              <div
                                title={t.resolutionNote}
                                style={{
                                  fontSize: 11,
                                  color: '#059669',
                                  marginTop: 3,
                                  whiteSpace: 'nowrap',
                                  overflow: 'hidden',
                                  textOverflow: 'ellipsis'
                                }}
                              >
                                XL: {t.resolutionNote}
                              </div>
                            )}
                          </td>

                          <td style={{ verticalAlign: 'top' }}>
                            <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                              <span className={issueBadgeClass(t.issueType)} style={{ fontSize: 10.8, whiteSpace: 'normal', lineHeight: 1.25 }}>
                                {t.issueType}
                              </span>
                              <span className={priorityBadgeClass(t.priority)} style={{ fontSize: 10.8 }}>
                                Ưu tiên: {t.priority || 'Trung bình'}
                              </span>
                            </div>
                          </td>

                          <td style={{ verticalAlign: 'top' }} onClick={(e) => e.stopPropagation()}>
                            {stampUrl ? (
                              <a
                                href={stampUrl}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="badge primary"
                                title="Mở trang xác thực QR MiniStamp"
                                style={{
                                  textDecoration: 'none',
                                  fontSize: 10.8,
                                  maxWidth: '100%',
                                  overflow: 'hidden',
                                  textOverflow: 'ellipsis'
                                }}
                              >
                                <Icon name="externalLink" size={11} />
                                <span className="mono" style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>
                                  {t.miniStampCode}
                                </span>
                              </a>
                            ) : (
                              <span className="muted">—</span>
                            )}
                          </td>

                          <td className="right" style={{ verticalAlign: 'top' }}>
                            <div
                              className="tnum"
                              style={{
                                fontSize: 11.8,
                                fontWeight: 700,
                                color: isDone ? '#059669' : slaBreached ? '#dc2626' : '#0f172a'
                              }}
                            >
                              {hoursShown}h / {t.slaTargetHours || 24}h
                            </div>
                            <div className="muted" style={{ fontSize: 10.5 }}>
                              {isDone ? 'Thời gian xử lý' : slaBreached ? 'Quá hạn SLA' : 'Trong hạn SLA'}
                            </div>
                            <div className="tnum" style={{ fontWeight: 700, fontSize: 12, marginTop: 3, color: t.refundOrClaimVnd > 0 ? '#b45309' : '#64748b' }}>
                              {fmtMoney(t.refundOrClaimVnd)}
                            </div>
                          </td>

                          <td style={{ verticalAlign: 'top' }} onClick={(e) => e.stopPropagation()}>
                            <div style={{ display: 'flex', flexDirection: 'column', gap: 5, alignItems: 'flex-start' }}>
                              <span className={statusBadgeClass(t.status)} style={{ fontSize: 10.8, whiteSpace: 'normal', lineHeight: 1.25 }}>
                                {t.status}
                              </span>
                              <div className="row" style={{ gap: 4 }}>
                                <button
                                  type="button"
                                  className="btn xs"
                                  onClick={() => openTicketDrawer(t, 'customer')}
                                  title="Mở Drawer Phân tích 360° (SLA 5★, Tài chính, NĐ 43 & Xưởng TQ)"
                                  style={{ padding: '3px 6px', fontSize: 10.5, background: '#0f172a', borderColor: '#0f172a' }}
                                >
                                  <Icon name="eye" size={11} />
                                  Phân tích 360°
                                </button>
                                {!isDone && (
                                  <button
                                    type="button"
                                    className="btn xs"
                                    disabled={isBusy}
                                    onClick={() => handleQuickStatus(t, 'Đã hoàn tất')}
                                    title="Đánh dấu Hoàn tất"
                                    style={{ padding: '3px 6px', fontSize: 10.5 }}
                                  >
                                    Hoàn tất
                                  </button>
                                )}
                                {t.status !== 'Đang kiểm tra QC' && !isDone && (
                                  <button
                                    type="button"
                                    className="btn xs ghost"
                                    disabled={isBusy}
                                    onClick={() => handleQuickStatus(t, 'Đang kiểm tra QC')}
                                    title="Chuyển sang Đang kiểm tra QC"
                                    style={{ padding: '3px 6px', fontSize: 10.5 }}
                                  >
                                    Đang QC
                                  </button>
                                )}
                                {t.status !== 'Yêu cầu xưởng đền bù' && (
                                  <button
                                    type="button"
                                    className="btn xs danger-ghost"
                                    disabled={isBusy}
                                    onClick={() => handleQuickStatus(t, 'Yêu cầu xưởng đền bù')}
                                    title="Chuyển trạng thái Đòi bồi thường xưởng TQ"
                                    style={{ padding: '3px 6px', fontSize: 10.5 }}
                                  >
                                    Đòi bồi thường xưởng
                                  </button>
                                )}
                                <button
                                  type="button"
                                  className="btn xs gray"
                                  disabled={isBusy}
                                  onClick={() => openEditModal(t)}
                                  title="Cập nhật chi tiết ghi chú & giờ xử lý"
                                  style={{ padding: '3px 6px', fontSize: 10.5 }}
                                >
                                  <Icon name="edit" size={11} />
                                </button>
                              </div>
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
              page={Math.min(page, Math.max(1, Math.ceil(tickets.length / pageSize)))}
              pageSize={pageSize}
              totalItems={tickets.length}
              onPageChange={setPage}
              onPageSizeChange={(sz) => {
                setPageSize(sz);
                setPage(1);
              }}
              itemLabel="phiếu CSKH"
            />
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          TAB 2: NĐ 43/2017 & NĐ 111/2021 SUB-LABEL GENERATOR
      ════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'sublabel' && (
        <div className="dash-grid-2" style={{ gridTemplateColumns: '1fr 1.15fr', alignItems: 'start' }}>
          {/* Left Form */}
          <form
            className="card"
            onSubmit={(e) => {
              e.preventDefault();
              handleGenerateSubLabel();
            }}
          >
            <div className="card-header">
              <h2 className="card-title">
                <Icon name="sliders" size={16} />
                Thông số Nhãn Phụ Tiếng Việt (120 SKU)
              </h2>
              <span className="badge primary">NĐ 43/2017 &amp; NĐ 111/2021</span>
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div>
                <label htmlFor="nd43-sku-search">Lọc nhanh trong {normalizedOffers.length || 120} SKU</label>
                <div className="input-icon-wrap">
                  <span className="input-icon-left">
                    <Icon name="search" size={14} />
                  </span>
                  <input
                    id="nd43-sku-search"
                    type="text"
                    value={skuSearch}
                    onChange={(e) => setSkuSearch(e.target.value)}
                    placeholder="Nhập mã SKU, tên hàng hoặc ngành hàng để lọc..."
                    style={{ paddingLeft: 30 }}
                  />
                </div>
              </div>

              <div>
                <label htmlFor="nd43-sku-select">
                  Chọn sản phẩm / Mã SKU ({filteredOffersForLabel.length} khớp)
                </label>
                <select
                  id="nd43-sku-select"
                  value={labelForm.skuCode}
                  onChange={(e) => setLabelForm((prev) => ({ ...prev, skuCode: e.target.value }))}
                >
                  {filteredOffersForLabel.length > 0 ? (
                    filteredOffersForLabel.map((o) => (
                      <option key={o.skuCode} value={o.skuCode}>
                        {o.skuCode} — {o.productName} ({o.category})
                      </option>
                    ))
                  ) : (
                    <option value={labelForm.skuCode || 'OFF-LIGHTBAR-PRO'}>
                      {labelForm.skuCode || 'OFF-LIGHTBAR-PRO'}
                    </option>
                  )}
                </select>
              </div>

              <div>
                <label htmlFor="nd43-importer-name">Đơn vị nhập khẩu &amp; phân phối</label>
                <input
                  id="nd43-importer-name"
                  type="text"
                  required
                  value={labelForm.importerName}
                  onChange={(e) => setLabelForm((prev) => ({ ...prev, importerName: e.target.value }))}
                />
              </div>

              <div>
                <label htmlFor="nd43-importer-addr">Địa chỉ đơn vị nhập khẩu</label>
                <textarea
                  id="nd43-importer-addr"
                  rows={2}
                  required
                  value={labelForm.importerAddress}
                  onChange={(e) => setLabelForm((prev) => ({ ...prev, importerAddress: e.target.value }))}
                />
              </div>

              <div className="form-grid" style={{ gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' }}>
                <div>
                  <label htmlFor="nd43-hs-code">Mã HS (tự nhận nếu trống)</label>
                  <input
                    id="nd43-hs-code"
                    type="text"
                    value={labelForm.hsCode}
                    onChange={(e) => setLabelForm((prev) => ({ ...prev, hsCode: e.target.value }))}
                    placeholder="VD: 8504.40.90"
                  />
                </div>
                <div>
                  <label htmlFor="nd43-stamp-code">Mã lô QR MiniStamp</label>
                  <input
                    id="nd43-stamp-code"
                    type="text"
                    value={labelForm.miniStampBatchCode}
                    onChange={(e) => setLabelForm((prev) => ({ ...prev, miniStampBatchCode: e.target.value }))}
                    placeholder="Tự sinh nếu trống"
                  />
                </div>
                <div>
                  <label htmlFor="nd43-year">Năm sản xuất</label>
                  <input
                    id="nd43-year"
                    type="number"
                    min={2020}
                    max={2035}
                    value={labelForm.manufactureYear}
                    onChange={(e) => setLabelForm((prev) => ({ ...prev, manufactureYear: e.target.value }))}
                  />
                </div>
              </div>

              {subLabelError && (
                <div className="login-error-alert">
                  <Icon name="alertTriangle" size={15} />
                  <span>{subLabelError}</span>
                </div>
              )}

              <div className="row" style={{ justifyContent: 'space-between', marginTop: 4 }}>
                <span className="muted" style={{ fontSize: 11.8 }}>
                  Tự động kéo thông số kỹ thuật, HDSD &amp; cảnh báo an toàn theo ngành hàng.
                </span>
                <button type="submit" className="btn" disabled={subLabelLoading}>
                  <Icon name="zap" size={15} />
                  {subLabelLoading ? 'Đang tạo nhãn...' : 'Tạo Nhãn Phụ NĐ 43'}
                </button>
              </div>
            </div>
          </form>

          {/* Right Thermal Sticker Preview Card (100mm x 75mm proportion) */}
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">
                <Icon name="eye" size={16} />
                Bản xem trước tem nhiệt (Tỷ lệ 100mm × 75mm)
              </h2>
              <div className="row" style={{ gap: 8 }}>
                <button
                  type="button"
                  className="btn sm ghost"
                  disabled={!subLabel?.printableText}
                  onClick={handleCopyLabelText}
                >
                  <Icon name="copy" size={14} />
                  Copy văn bản nhãn
                </button>
                <button
                  type="button"
                  className="btn sm"
                  disabled={!subLabel}
                  onClick={handlePrintLabel}
                >
                  <Icon name="download" size={14} />
                  In tem nhãn (Print)
                </button>
              </div>
            </div>

            {subLabelLoading && !subLabel ? (
              <div className="center muted" style={{ padding: 48 }}>
                Đang khởi tạo nhãn phụ NĐ 43/2017...
              </div>
            ) : subLabel ? (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12, alignItems: 'center' }}>
                {/* Real thermal sticker container */}
                <div
                  id="nd43-print-label"
                  style={{
                    width: '100%',
                    maxWidth: 540,
                    minHeight: 390,
                    aspectRatio: '100 / 75',
                    border: '2.5px solid #0f172a',
                    borderRadius: 6,
                    background: '#ffffff',
                    color: '#0f172a',
                    padding: '12px 14px',
                    display: 'flex',
                    flexDirection: 'column',
                    justifyContent: 'space-between',
                    gap: 8,
                    boxShadow: '0 6px 18px rgba(15, 23, 42, 0.08)'
                  }}
                >
                  {/* Top Header Strip */}
                  <div
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: 8,
                      borderBottom: '2px solid #0f172a',
                      paddingBottom: 6
                    }}
                  >
                    <div>
                      <div style={{ fontSize: 11, fontWeight: 800, letterSpacing: '0.04em', textTransform: 'uppercase' }}>
                        NHÃN PHỤ HÀNG HÓA NHẬP KHẨU (NĐ 43/2017 &amp; NĐ 111/2021)
                      </div>
                      <div style={{ fontSize: 14.5, fontWeight: 800, lineHeight: 1.25, marginTop: 2 }}>
                        {subLabel.tenHangHoa}
                      </div>
                    </div>
                    <span
                      className="mono"
                      style={{
                        border: '1.5px solid #0f172a',
                        padding: '3px 7px',
                        fontSize: 11,
                        fontWeight: 800,
                        borderRadius: 4,
                        whiteSpace: 'nowrap',
                        flexShrink: 0
                      }}
                    >
                      100×75mm
                    </span>
                  </div>

                  {/* Main Body: Left Legal Fields + Right MiniStamp QR */}
                  <div
                    style={{
                      display: 'grid',
                      gridTemplateColumns: '1fr auto',
                      gap: 12,
                      alignItems: 'start',
                      flex: 1
                    }}
                  >
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4.5, fontSize: 11.4, lineHeight: 1.38 }}>
                      <div>
                        <strong>Xuất xứ:</strong> {subLabel.xuatXu}
                      </div>
                      <div>
                        <strong>Đơn vị NK &amp; PP:</strong> {subLabel.donViNhapKhau}
                      </div>
                      <div>
                        <strong>Địa chỉ NK:</strong> {subLabel.diaChiNhapKhau}
                      </div>
                      <div className="mono" style={{ fontSize: 11, background: '#f8fafc', border: '1px solid #cbd5e1', padding: '3px 6px', borderRadius: 4 }}>
                        SKU: <strong>{subLabel.maSku}</strong> | HS: <strong>{subLabel.hsCode}</strong> | Năm SX: <strong>{subLabel.namSanXuat}</strong>
                      </div>
                      <div>
                        <strong>Thông số kỹ thuật:</strong> {subLabel.thanhPhanThongSo}
                      </div>
                      <div>
                        <strong>Hướng dẫn sử dụng:</strong> {subLabel.huongDanSuDung}
                      </div>
                      <div style={{ background: '#fffbeb', border: '1px solid #fde68a', padding: '4px 6px', borderRadius: 4 }}>
                        <strong>Cảnh báo an toàn:</strong> {subLabel.canhBaoAnToan}
                      </div>
                    </div>

                    {/* Right QR MiniStamp Box */}
                    <div
                      style={{
                        border: '1.5px solid #0f172a',
                        borderRadius: 6,
                        padding: '7px 8px',
                        display: 'flex',
                        flexDirection: 'column',
                        alignItems: 'center',
                        gap: 4,
                        width: 108,
                        background: '#ffffff'
                      }}
                    >
                      <span style={{ fontSize: 9.5, fontWeight: 800, textTransform: 'uppercase', letterSpacing: '0.03em' }}>
                        QR MiniStamp
                      </span>
                      <MiniStampVectorGraphic code={subLabel.maXacThucQrMiniStamp} />
                      <span className="mono" style={{ fontSize: 9.5, fontWeight: 700, textAlign: 'center', wordBreak: 'break-all' }}>
                        {subLabel.maXacThucQrMiniStamp}
                      </span>
                      {verifyLabelUrl && (
                        <a
                          href={verifyLabelUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          style={{
                            fontSize: 9.5,
                            fontWeight: 700,
                            color: '#0f766e',
                            textDecoration: 'underline',
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 2
                          }}
                        >
                          Xác thực QR
                          <Icon name="externalLink" size={9} />
                        </a>
                      )}
                    </div>
                  </div>

                  {/* Bottom Compliance Footer */}
                  <div
                    style={{
                      borderTop: '1px dashed #64748b',
                      paddingTop: 5,
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: 8,
                      fontSize: 10.2,
                      color: '#334155'
                    }}
                  >
                    <span>Quét QR MiniStamp kích hoạt bảo hành điện tử 12T &amp; kiểm tra nguồn gốc.</span>
                    <span className="mono" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>
                      {subLabel.maSku}
                    </span>
                  </div>
                </div>

                {/* Legal Compliance Badge */}
                {subLabel.legalComplianceNote && (
                  <div
                    className="login-info-banner"
                    style={{ width: '100%', maxWidth: 540, alignItems: 'center' }}
                  >
                    <Icon name="checkCircle" size={16} />
                    <span>{subLabel.legalComplianceNote}</span>
                  </div>
                )}
              </div>
            ) : (
              <div className="center muted" style={{ padding: 40 }}>
                Chọn SKU bên trái và bấm &ldquo;Tạo Nhãn Phụ NĐ 43&rdquo; để xem bản tem nhiệt.
              </div>
            )}
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          MODAL: CREATE NEW AFTER-SALES TICKET
      ════════════════════════════════════════════════════════════════════════ */}
      {createOpen && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-labelledby="create-ticket-title"
          onMouseDown={(e) => { createBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!creating && createBackdropDownRef.current && e.target === e.currentTarget) setCreateOpen(false);
            createBackdropDownRef.current = false;
          }}
        >
          <div className="modal">
            <div className="modal-head">
              <h2 id="create-ticket-title" className="row" style={{ gap: 8 }}>
                <Icon name="plus" size={17} />
                Mở phiếu CSKH / Đổi trả 7 ngày / Bảo hành
              </h2>
              <button
                type="button"
                className="btn xs gray"
                onClick={() => setCreateOpen(false)}
                aria-label="Đóng"
              >
                <Icon name="x" size={15} />
              </button>
            </div>

            <form onSubmit={handleCreateTicket}>
              <div className="modal-body">
                <div className="form-grid">
                  <div>
                    <label htmlFor="ct-sku">Mã SKU sản phẩm *</label>
                    <select
                      id="ct-sku"
                      required
                      value={createForm.skuCode}
                      onChange={(e) => setCreateForm((p) => ({ ...p, skuCode: e.target.value }))}
                    >
                      {normalizedOffers.length > 0 ? (
                        normalizedOffers.map((o) => (
                          <option key={o.skuCode} value={o.skuCode}>
                            {o.skuCode} — {o.productName}
                          </option>
                        ))
                      ) : (
                        <option value="OFF-LIGHTBAR-PRO">OFF-LIGHTBAR-PRO</option>
                      )}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ct-order">Mã đơn hàng</label>
                    <input
                      id="ct-order"
                      type="text"
                      value={createForm.orderCode}
                      onChange={(e) => setCreateForm((p) => ({ ...p, orderCode: e.target.value }))}
                      placeholder="VD: DH-2612-030"
                    />
                  </div>

                  <div>
                    <label htmlFor="ct-customer">Tên khách hàng *</label>
                    <input
                      id="ct-customer"
                      type="text"
                      required
                      value={createForm.customerName}
                      onChange={(e) => setCreateForm((p) => ({ ...p, customerName: e.target.value }))}
                      placeholder="VD: Trần Minh Quân"
                    />
                  </div>

                  <div>
                    <label htmlFor="ct-issue">Phân loại yêu cầu</label>
                    <select
                      id="ct-issue"
                      value={createForm.issueType}
                      onChange={(e) => setCreateForm((p) => ({ ...p, issueType: e.target.value }))}
                    >
                      {ISSUE_TYPES.filter((x) => x !== 'Tất cả').map((t) => (
                        <option key={t} value={t}>
                          {t}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ct-priority">Mức độ ưu tiên (SLA)</label>
                    <select
                      id="ct-priority"
                      value={createForm.priority}
                      onChange={(e) => setCreateForm((p) => ({ ...p, priority: e.target.value }))}
                    >
                      {PRIORITIES.map((p) => (
                        <option key={p} value={p}>
                          {p} ({p === 'Cao' ? 'SLA 12h' : 'SLA 24h'})
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="ct-stamp">Mã tem QR MiniStamp (để trống = tự sinh)</label>
                    <input
                      id="ct-stamp"
                      type="text"
                      value={createForm.miniStampCode}
                      onChange={(e) => setCreateForm((p) => ({ ...p, miniStampCode: e.target.value }))}
                      placeholder="VD: MS-2026-LB01-099"
                    />
                  </div>

                  <div>
                    <label htmlFor="ct-claim">Giá trị hoàn / đòi bồi thường (VNĐ)</label>
                    <input
                      id="ct-claim"
                      type="number"
                      min={0}
                      step={1000}
                      value={createForm.refundOrClaimVnd}
                      onChange={(e) => setCreateForm((p) => ({ ...p, refundOrClaimVnd: e.target.value }))}
                    />
                  </div>
                </div>

                <div style={{ marginTop: 12 }}>
                  <label htmlFor="ct-desc">Mô tả chi tiết &amp; bằng chứng QC / bưu tá</label>
                  <textarea
                    id="ct-desc"
                    rows={3}
                    value={createForm.description}
                    onChange={(e) => setCreateForm((p) => ({ ...p, description: e.target.value }))}
                    placeholder="Ghi rõ tình trạng video mở hộp, đối chiếu seal QR MiniStamp..."
                  />
                </div>
              </div>

              <div className="modal-foot">
                <button type="button" className="btn ghost" onClick={() => setCreateOpen(false)}>
                  Hủy
                </button>
                <button type="submit" className="btn" disabled={creating}>
                  <Icon name="checkCircle" size={14} />
                  {creating ? 'Đang lưu...' : 'Tạo phiếu CSKH'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          MODAL: UPDATE TICKET STATUS & RESOLUTION NOTE
      ════════════════════════════════════════════════════════════════════════ */}
      {editTicket && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-labelledby="edit-ticket-title"
          onMouseDown={(e) => { editBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!savingEdit && editBackdropDownRef.current && e.target === e.currentTarget) setEditTicket(null);
            editBackdropDownRef.current = false;
          }}
        >
          <div className="modal">
            <div className="modal-head">
              <h2 id="edit-ticket-title" className="row" style={{ gap: 8 }}>
                <Icon name="edit" size={16} />
                Cập nhật phiếu {editTicket.ticketCode}
              </h2>
              <button
                type="button"
                className="btn xs gray"
                onClick={() => setEditTicket(null)}
                aria-label="Đóng"
              >
                <Icon name="x" size={15} />
              </button>
            </div>

            <form onSubmit={handleSaveEdit}>
              <div className="modal-body">
                <div className="drawer-section" style={{ marginBottom: 12 }}>
                  <div className="kv-grid">
                    <div>
                      <div className="kv-label">SKU &amp; Sản phẩm</div>
                      <div className="kv-val">{editTicket.skuCode} — {editTicket.productName}</div>
                    </div>
                    <div>
                      <div className="kv-label">Khách hàng &amp; Đơn hàng</div>
                      <div className="kv-val">{editTicket.customerName} ({editTicket.orderCode || '—'})</div>
                    </div>
                  </div>
                </div>

                <div className="form-grid">
                  <div>
                    <label htmlFor="et-status">Trạng thái mới</label>
                    <select
                      id="et-status"
                      value={editForm.status}
                      onChange={(e) => setEditForm((p) => ({ ...p, status: e.target.value }))}
                    >
                      {TICKET_STATUSES.filter((s) => s !== 'Tất cả').map((s) => (
                        <option key={s} value={s}>
                          {s}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="et-hours">Thời gian xử lý thực tế (giờ)</label>
                    <input
                      id="et-hours"
                      type="number"
                      min={0}
                      max={720}
                      value={editForm.resolutionHours}
                      onChange={(e) => setEditForm((p) => ({ ...p, resolutionHours: e.target.value }))}
                    />
                  </div>
                </div>

                <div style={{ marginTop: 12 }}>
                  <label htmlFor="et-note">Ghi chú kết quả xử lý / đối soát xưởng TQ</label>
                  <textarea
                    id="et-note"
                    rows={3}
                    value={editForm.resolutionNote}
                    onChange={(e) => setEditForm((p) => ({ ...p, resolutionNote: e.target.value }))}
                    placeholder="VD: Đã xác minh QR MiniStamp hợp lệ, gửi bù 1-1 hỏa tốc hoặc trừ công nợ xưởng."
                  />
                </div>
              </div>

              <div className="modal-foot">
                <button type="button" className="btn ghost" onClick={() => setEditTicket(null)}>
                  Đóng
                </button>
                <button type="submit" className="btn" disabled={savingEdit}>
                  <Icon name="checkCircle" size={14} />
                  {savingEdit ? 'Đang cập nhật...' : 'Lưu trạng thái'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* After-Sales 360° DetailDrawer */}
      <DetailDrawer
        open={Boolean(selectedTicket)}
        onClose={() => setSelectedTicketId(null)}
        size="lg"
        eyebrow={selectedTicket ? `${selectedTicket.ticketCode} · ${selectedTicket.orderCode || 'Không mã đơn'}` : ''}
        title={selectedTicket ? `${selectedTicket.customerName} — ${selectedTicket.skuCode}` : ''}
        subtitle={
          selectedTicket
            ? `${selectedTicket.productName || selectedTicket.skuCode} · ${selectedTicket.issueType}`
            : ''
        }
        badge={
          selectedTicket ? (
            <div className="row" style={{ gap: 5 }}>
              <span className={statusBadgeClass(selectedTicket.status)}>{selectedTicket.status}</span>
              <span className={priorityBadgeClass(selectedTicket.priority)}>
                Ưu tiên: {selectedTicket.priority || 'Trung bình'}
              </span>
            </div>
          ) : null
        }
        subHeader={
          selectedTicket ? (
            <div className="drawer-tabs" role="tablist" aria-label="Phân tích Hậu mãi 360 độ">
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'customer'}
                className={`drawer-tab ${drawerTab === 'customer' ? 'active' : ''}`}
                onClick={() => setDrawerTab('customer')}
              >
                <Icon name="clock" size={14} />
                Khách hàng &amp; SLA 5★
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'finance'}
                className={`drawer-tab ${drawerTab === 'finance' ? 'active' : ''}`}
                onClick={() => setDrawerTab('finance')}
              >
                <Icon name="wallet" size={14} />
                Tài chính (Hoàn vs Đổi 1-1)
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={drawerTab === 'legal'}
                className={`drawer-tab ${drawerTab === 'legal' ? 'active' : ''}`}
                onClick={() => setDrawerTab('legal')}
              >
                <Icon name="shieldCheck" size={14} />
                NĐ 43 &amp; Tem MiniStamp
              </button>
            </div>
          ) : null
        }
        footer={
          selectedTicket ? (
            <>
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => openEditModal(selectedTicket)}
              >
                <Icon name="edit" size={14} />
                Cập nhật ghi chú &amp; giờ SLA
              </button>
              <ExportButton
                label="Tải Phiếu Bảo hành (.pdf)"
                iconName="printer"
                className="btn ghost sm"
                url={() => api.export.afterSalesWarrantyPdfUrl(selectedTicket.id)}
                fallbackName={`DropshipOpsVN-PhieuBaoHanh-${selectedTicket.ticketCode || selectedTicket.id}.pdf`}
                notify={notifyRef.current}
              />
              {selectedTicket.status !== 'Đã hoàn tất' && (
                <button
                  type="button"
                  className="btn sm"
                  disabled={updatingId === selectedTicket.id}
                  onClick={() => handleQuickStatus(selectedTicket, 'Đã hoàn tất')}
                >
                  <Icon name="checkCircle" size={14} />
                  Chốt Đã hoàn tất
                </button>
              )}
              <button type="button" className="btn gray sm" onClick={() => setSelectedTicketId(null)}>
                Đóng
              </button>
            </>
          ) : null
        }
      >
        {selectedTicket && selectedTicketAnalysis && (
          <>
            {drawerTab === 'customer' && (
              <>
                <div className="drawer-section">
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap', marginBottom: 8 }}>
                    <div>
                      <div className="drawer-section-title" style={{ marginBottom: 2 }}>
                        Đếm ngược SLA Xử lý &amp; Bảo vệ Rating 5★
                      </div>
                      <strong
                        className="tnum"
                        style={{
                          fontSize: 15,
                          color: selectedTicketAnalysis.isDone
                            ? 'var(--ok)'
                            : selectedTicketAnalysis.slaBreached
                              ? 'var(--err)'
                              : 'var(--brand)'
                        }}
                      >
                        {selectedTicketAnalysis.hoursShown}h / {selectedTicketAnalysis.targetHours}h mục tiêu
                      </strong>
                    </div>
                    <span
                      className={
                        selectedTicketAnalysis.isDone
                          ? 'badge success'
                          : selectedTicketAnalysis.slaBreached
                            ? 'badge danger'
                            : 'badge info'
                      }
                    >
                      {selectedTicketAnalysis.isDone
                        ? 'Đã đóng trong SLA'
                        : selectedTicketAnalysis.slaBreached
                          ? `Quá hạn ${selectedTicketAnalysis.hoursShown - selectedTicketAnalysis.targetHours}h`
                          : `Còn ${selectedTicketAnalysis.remainingHours}h trước hạn SLA`}
                    </span>
                  </div>

                  <div
                    style={{
                      height: 8,
                      background: '#e2e8f0',
                      borderRadius: 99,
                      overflow: 'hidden',
                      marginBottom: 10
                    }}
                  >
                    <div
                      style={{
                        width: `${selectedTicketAnalysis.slaProgressPct}%`,
                        height: '100%',
                        background: selectedTicketAnalysis.isDone
                          ? 'var(--ok)'
                          : selectedTicketAnalysis.slaBreached
                            ? 'var(--err)'
                            : 'var(--brand)',
                        borderRadius: 99
                      }}
                    />
                  </div>

                  <div className="kv-grid">
                    <div>
                      <div className="kv-label">Phân loại yêu cầu</div>
                      <div className="kv-val">{selectedTicket.issueType}</div>
                    </div>
                    <div>
                      <div className="kv-label">Thời điểm tiếp nhận</div>
                      <div className="kv-val">{fmtDate(selectedTicket.createdAtUtc)}</div>
                    </div>
                  </div>

                  <div style={{ marginTop: 10, fontSize: 12.5, color: 'var(--text-secondary)', lineHeight: 1.5 }}>
                    <strong>Mô tả sự cố:</strong> {selectedTicket.description || 'Chưa có mô tả chi tiết.'}
                  </div>
                  {selectedTicket.resolutionNote && (
                    <div style={{ marginTop: 6, fontSize: 12.3, color: 'var(--ok)', lineHeight: 1.45 }}>
                      <strong>Ghi chú xử lý hiện tại:</strong> {selectedTicket.resolutionNote}
                    </div>
                  )}
                </div>

                <div className="drawer-section">
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 8, flexWrap: 'wrap' }}>
                    <div className="drawer-section-title" style={{ marginBottom: 0 }}>
                      Kịch bản Phản hồi CSKH Chuẩn 5★ (Chống 1–2★ Shopee / TikTok)
                    </div>
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={() => handleCopyReplyScript(selectedTicketAnalysis.replyScript, selectedTicket.ticketCode)}
                    >
                      <Icon name="copy" size={12} />
                      Copy kịch bản CSKH
                    </button>
                  </div>
                  <textarea
                    readOnly
                    rows={6}
                    value={selectedTicketAnalysis.replyScript}
                    style={{ fontFamily: 'inherit', fontSize: 12.5, lineHeight: 1.5, background: '#fff' }}
                  />
                </div>
              </>
            )}

            {drawerTab === 'finance' && (
              <>
                <div className="angle-grid-2">
                  <div className="bear-card">
                    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 6 }}>
                      <strong style={{ fontSize: 13, color: 'var(--err)' }}>Phương án A: Hoàn tiền 100%</strong>
                      <span className="badge danger">Tổn thất lớn</span>
                    </div>
                    <div className="mono tnum" style={{ fontSize: 20, fontWeight: 800, color: 'var(--err)', marginBottom: 6 }}>
                      -{fmtMoney(selectedTicketAnalysis.fullRefundTotalCostVnd)}
                    </div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 12, color: 'var(--text-secondary)' }}>
                      <div>• Giá trị hoàn khách: <strong className="mono">{fmtMoney(selectedTicketAnalysis.claimVal)}</strong></div>
                      <div>• Ship hoàn 2 chiều: <strong className="mono">{fmtMoney(selectedTicketAnalysis.twoWayShipLossVnd)}</strong></div>
                      <div>• Phí sàn / đóng gói chìm (~8%): <strong className="mono">{fmtMoney(selectedTicketAnalysis.platformFeeSunkVnd)}</strong></div>
                      <div>• Nguy cơ tụt điểm uy tín gian hàng nếu khách đánh giá 1–2★.</div>
                    </div>
                  </div>

                  <div className="bull-card">
                    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 6 }}>
                      <strong style={{ fontSize: 13, color: 'var(--ok)' }}>Phương án B: Đổi mới 1-1 / Voucher</strong>
                      <span className="badge success">
                        {selectedTicketAnalysis.savingsVsRefundVnd > 0
                          ? `Tiết kiệm ${fmtMoney(selectedTicketAnalysis.savingsVsRefundVnd)}`
                          : 'Giữ đơn & 5★'}
                      </span>
                    </div>
                    <div className="mono tnum" style={{ fontSize: 20, fontWeight: 800, color: 'var(--ok)', marginBottom: 6 }}>
                      -{fmtMoney(selectedTicketAnalysis.replacementTotalCostVnd)}
                    </div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 12, color: 'var(--text-secondary)' }}>
                      <div>• Giá vốn 1 SP đổi mới (Landed Cost): <strong className="mono">{fmtMoney(selectedTicketAnalysis.landedCostVnd)}</strong></div>
                      <div>• Cước gửi bù 1 chiều hỏa tốc: <strong className="mono">{fmtMoney(selectedTicketAnalysis.resendShipVnd)}</strong></div>
                      <div>• Hoặc tặng voucher giữ chân nhẹ: <strong className="mono">{fmtMoney(selectedTicketAnalysis.partialVoucherCostVnd)}</strong> (nếu lỗi ngoại quan nhẹ).</div>
                      <div>• Giữ trọn doanh thu gốc &amp; tỷ lệ chuyển đổi 4.9★ trên sàn.</div>
                    </div>
                  </div>
                </div>

                <div className="angle-grid-2">
                  <div className="bull-card">
                    <div style={{ fontWeight: 700, fontSize: 13, color: 'var(--ok)', marginBottom: 6, display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Icon name="checkCircle" size={15} />
                      Khi nào nên Đổi 1-1 ngay (Bull)
                    </div>
                    <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 5, fontSize: 12.2 }}>
                      <li>Tem QR MiniStamp nguyên vẹn, trùng mã lô xuất kho.</li>
                      <li>Khách có video mở hộp / lỗi kỹ thuật rõ ràng từ nhà sản xuất.</li>
                      <li>Giá vốn Landed Cost thấp hơn nhiều so với thiệt hại mất 5★ của SKU chủ lực.</li>
                    </ul>
                  </div>

                  <div className="bear-card">
                    <div style={{ fontWeight: 700, fontSize: 13, color: 'var(--err)', marginBottom: 6, display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Icon name="alertTriangle" size={15} />
                      Khi nào nên Siết QC / Từ chối (Bear)
                    </div>
                    <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 5, fontSize: 12.2 }}>
                      <li>Nghi vấn tráo hàng (mã QR MiniStamp không khớp hệ thống hoặc tem rách).</li>
                      <li>Sản phẩm hư hỏng do người dùng làm rơi vỡ, vào nước hoặc sai nguồn điện.</li>
                      <li>Không có video đồng kiểm đối với đơn giá trị cao &gt; 500.000đ.</li>
                    </ul>
                  </div>
                </div>
              </>
            )}

            {drawerTab === 'legal' && (
              <>
                <div className="drawer-section">
                  <div className="drawer-section-title">Truy xuất Tem QR MiniStamp &amp; Chống tráo hàng</div>
                  <div className="kv-grid" style={{ marginBottom: 10 }}>
                    <div>
                      <div className="kv-label">Mã Tem QR MiniStamp</div>
                      <div className="kv-val mono" style={{ color: 'var(--brand)' }}>
                        {selectedTicket.miniStampCode || 'Chưa gắn mã tem'}
                      </div>
                    </div>
                    <div>
                      <div className="kv-label">Trạng thái Đối chiếu Seal</div>
                      <div className="kv-val">
                        {selectedTicketAnalysis.isQrMismatch ? (
                          <span className="badge danger">Cảnh báo sai lệch / Nghi tráo hàng QR</span>
                        ) : selectedTicketAnalysis.hasMiniStamp ? (
                          <span className="badge success">Hợp lệ · Truy xuất theo lô xuất kho</span>
                        ) : (
                          <span className="badge warning">Thiếu mã MiniStamp</span>
                        )}
                      </div>
                    </div>
                  </div>
                  <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                    {buildVerifyStampUrl(selectedTicket.miniStampCode) && (
                      <a
                        href={buildVerifyStampUrl(selectedTicket.miniStampCode)}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="btn ghost sm"
                      >
                        <Icon name="externalLink" size={14} />
                        Xác thực trên MiniStamp Portal
                      </a>
                    )}
                    <button
                      type="button"
                      className="btn sm"
                      onClick={() => handleOpenSubLabelForSku(selectedTicket.skuCode)}
                    >
                      <Icon name="tag" size={14} />
                      Mở Studio Nhãn phụ NĐ 43 cho {selectedTicket.skuCode}
                    </button>
                  </div>
                </div>

                <div className="angle-grid-2">
                  <div className="drawer-section" style={{ margin: 0 }}>
                    <div className="drawer-section-title">Kiểm tra Tuân thủ NĐ 43/2017 &amp; NĐ 111/2021</div>
                    <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 5, fontSize: 12.2, color: 'var(--text-secondary)' }}>
                      <li>Đủ 7 trường bắt buộc tiếng Việt: Tên hàng, Xuất xứ, Đơn vị NK &amp; PP, Mã HS, Thông số KT, HDSD, Cảnh báo.</li>
                      <li>Tem nhiệt <strong>100×75mm</strong> đính kèm mã QR MiniStamp kích hoạt bảo hành 12T.</li>
                      <li>Tránh phạt hành chính QLTT khi lưu thông hàng nhập khẩu tiểu ngạch/chính ngạch.</li>
                    </ul>
                  </div>

                  <div className={selectedTicketAnalysis.requiresBatchQuarantine ? 'bear-card' : 'bull-card'}>
                    <div className="drawer-section-title" style={{ color: selectedTicketAnalysis.requiresBatchQuarantine ? 'var(--err)' : 'var(--ok)' }}>
                      Đánh giá Khiếu nại Xưởng 1688 &amp; Cách ly Lô
                    </div>
                    <div style={{ fontSize: 12.3, color: 'var(--text-secondary)', lineHeight: 1.5 }}>
                      <div>
                        • Tần suất lỗi SKU <strong className="mono">{selectedTicket.skuCode}</strong>:{' '}
                        <strong>{selectedTicketAnalysis.skuDefectCount} phiếu</strong>.
                      </div>
                      <div>
                        • Điều kiện Claim xưởng TQ:{' '}
                        <strong>
                          {selectedTicketAnalysis.qualifiesFactoryClaim
                            ? 'ĐỦ ĐIỀU KIỆN lập biên bản ảnh/video đòi trừ công nợ xưởng 1688.'
                            : 'Chưa đủ chứng từ lỗi NSX (cần đối chiếu QR hoặc hướng dẫn sử dụng).'}
                        </strong>
                      </div>
                      {selectedTicketAnalysis.requiresBatchQuarantine && (
                        <div style={{ color: 'var(--err)', fontWeight: 700, marginTop: 4 }}>
                          ⚠ Đề xuất Batch Quarantine: Tạm dừng xuất lô {selectedTicket.skuCode} hiện tại để QC 100% trước khi giao tiếp!
                        </div>
                      )}
                    </div>
                  </div>
                </div>

                <div className="drawer-section">
                  <div className="drawer-section-title">Chuyển Trạng thái Xử lý Nhanh</div>
                  <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                    {TICKET_STATUSES.filter((st) => st !== 'Tất cả').map((st) => {
                      const isCurrent = selectedTicket.status === st;
                      return (
                        <button
                          key={st}
                          type="button"
                          className={`btn xs ${isCurrent ? '' : 'ghost'}`}
                          disabled={updatingId === selectedTicket.id || isCurrent}
                          onClick={() => handleQuickStatus(selectedTicket, st)}
                        >
                          {st}
                        </button>
                      );
                    })}
                  </div>
                </div>
              </>
            )}
          </>
        )}
      </DetailDrawer>
    </div>
  );
}
