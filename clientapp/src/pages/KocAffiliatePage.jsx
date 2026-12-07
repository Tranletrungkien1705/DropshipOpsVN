import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import KpiCard from '../components/KpiCard';
import { api, fmtMoney } from '../api/client';

const PLATFORMS = [
  'Tất cả',
  'TikTok Shop',
  'Shopee Live',
  'YouTube Shorts',
  'Facebook Reels',
  'B2B Reviewer'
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

const KOC_STATUSES = [
  'Tất cả',
  'Đã gửi mẫu',
  'Đang lên video',
  'Đang chạy Ads',
  'Đã đối soát'
];

const PIT_THRESHOLD_VND = 2_000_000;

const EMPTY_SUMMARY = {
  totalCampaigns: 0,
  activeCampaigns: 0,
  totalGmvVnd: 0,
  totalCommissionVnd: 0,
  totalAffiliateTax7PctVnd: 0,
  totalBookingPit10PctVnd: 0,
  totalNetPayoutVnd: 0,
  avgRoiPct: 0
};

function computeKocTaxes({ bookingFeeVnd, sampleCostVnd, commissionPct, gmvVnd }) {
  const booking = Math.max(0, Number(bookingFeeVnd) || 0);
  const sample = Math.max(0, Number(sampleCostVnd) || 0);
  const commPct = Math.min(100, Math.max(0, Number(commissionPct) || 0));
  const gmv = Math.max(0, Number(gmvVnd) || 0);

  const commissionVnd = Math.round(gmv * (commPct / 100));
  const totalCostVnd = booking + sample + commissionVnd;
  const roiPct = totalCostVnd > 0
    ? Math.round((((gmv - totalCostVnd) * 100) / totalCostVnd) * 10) / 10
    : 0;

  // NĐ 117/2025/NĐ-CP: 5% GTGT + 2% TNCN = 7% trên hoa hồng Affiliate
  const affiliateTax7PctVnd = Math.round(commissionVnd * 0.07);

  // Điều 25 TT 111/2013/TT-BTC: Khấu trừ 10% TNCN khi chi phí booking cá nhân >= 2.000.000đ/lần
  const bookingPit10PctVnd = booking >= PIT_THRESHOLD_VND ? Math.round(booking * 0.1) : 0;

  const netPayoutToKocVnd = Math.max(
    0,
    (booking - bookingPit10PctVnd) + (commissionVnd - affiliateTax7PctVnd)
  );

  return {
    booking,
    sample,
    commPct,
    gmv,
    commissionVnd,
    totalCostVnd,
    roiPct,
    affiliateTax7PctVnd,
    bookingPit10PctVnd,
    netPayoutToKocVnd,
    requiresPitWithholding: booking >= PIT_THRESHOLD_VND
  };
}

function getStatusBadgeClass(status) {
  switch (status) {
    case 'Đã đối soát':
      return 'badge success';
    case 'Đang chạy Ads':
      return 'badge primary';
    case 'Đang lên video':
      return 'badge info';
    default:
      return 'badge warning';
  }
}

export default function KocAffiliatePage({ offers = [], notify }) {
  const notifyRef = useRef(notify);
  notifyRef.current = notify;

  const [campaigns, setCampaigns] = useState([]);
  const [summary, setSummary] = useState(EMPTY_SUMMARY);
  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [error, setError] = useState('');

  // Filters
  const [q, setQ] = useState('');
  const [platformFilter, setPlatformFilter] = useState('Tất cả');
  const [statusFilter, setStatusFilter] = useState('Tất cả');

  // Create modal
  const [showCreate, setShowCreate] = useState(false);
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState({
    kocName: '',
    kocHandle: '',
    platform: 'TikTok Shop',
    skuCode: '',
    bookingFeeVnd: 2000000,
    sampleCostVnd: 150000,
    commissionPct: 15,
    gmvVnd: 0,
    ordersGenerated: 0,
    status: 'Đã gửi mẫu',
    notes: ''
  });

  // Inline update modal (GMV / Orders / Status / Notes)
  const [editingRow, setEditingRow] = useState(null);
  const [editForm, setEditForm] = useState({
    status: 'Đang lên video',
    gmvVnd: 0,
    ordersGenerated: 0,
    notes: ''
  });
  const [savingEdit, setSavingEdit] = useState(false);

  // Two-step delete confirm
  const [confirmDeleteId, setConfirmDeleteId] = useState(null);
  const [deletingId, setDeletingId] = useState(null);

  const manualRefreshAbortRef = useRef(null);
  const manualRefreshTimerRef = useRef(null);

  useEffect(() => {
    if (offers.length > 0 && !form.skuCode) {
      setForm((prev) => ({ ...prev, skuCode: offers[0].skuCode || 'OFF-LIGHTBAR-PRO' }));
    }
  }, [offers, form.skuCode]);

  const loadCampaigns = useCallback(async (signal) => {
    const res = await api.getKocCampaigns(
      {
        q: q.trim() || undefined,
        platform: platformFilter !== 'Tất cả' ? platformFilter : undefined,
        status: statusFilter !== 'Tất cả' ? statusFilter : undefined
      },
      { signal }
    );
    return res;
  }, [q, platformFilter, statusFilter]);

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
        const res = await loadCampaigns(controller.signal);
        if (cancelled || controller.signal.aborted) return;

        if (res?.warmingUp === true) {
          setWarmingUp(true);
          setWarmupAttempt(attempt + 1);
          if (attempt < MAX_WARMUP_ATTEMPTS) {
            timerId = setTimeout(() => fetchWithWarmup(attempt + 1, 0), WARMUP_RETRY_MS);
          } else {
            setLoading(false);
            setError('Hệ thống khởi tạo dữ liệu KOC quá thời gian chờ, vui lòng bấm Làm mới.');
            notifyRef.current?.('Máy chủ đang khởi tạo dữ liệu KOC quá lâu.', 'err');
          }
          return;
        }

        setWarmingUp(false);
        setWarmupAttempt(0);
        setSummary(res?.summary || EMPTY_SUMMARY);
        setCampaigns(Array.isArray(res?.items) ? res.items : []);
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
        setError(err?.message || 'Không thể tải danh sách chiến dịch KOC.');
        notifyRef.current?.(err?.message || 'Không thể tải danh sách chiến dịch KOC.', 'err');
      }
    }

    fetchWithWarmup(0, 0);

    return () => {
      cancelled = true;
      controller.abort();
      if (timerId) clearTimeout(timerId);
    };
  }, [loadCampaigns]);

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
      const res = await loadCampaigns(controller.signal);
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
        setCampaigns(Array.isArray(res?.items) ? res.items : []);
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
      setError(err?.message || 'Lỗi làm mới dữ liệu KOC.');
      notifyRef.current?.(err?.message || 'Lỗi làm mới dữ liệu KOC.', 'err');
    }
  }, [loadCampaigns]);

  const manualRefresh = useCallback(() => {
    runManualRefresh(0);
  }, [runManualRefresh]);

  const createTaxPreview = useMemo(() => computeKocTaxes(form), [form]);

  const editTaxPreview = useMemo(() => {
    if (!editingRow) return null;
    return computeKocTaxes({
      bookingFeeVnd: editingRow.bookingFeeVnd,
      sampleCostVnd: editingRow.sampleCostVnd,
      commissionPct: editingRow.commissionPct,
      gmvVnd: editForm.gmvVnd
    });
  }, [editingRow, editForm.gmvVnd]);

  const handleCreateKoc = async (e) => {
    e.preventDefault();
    if (!form.kocName.trim() || !form.kocHandle.trim()) {
      notify?.('Vui lòng nhập đầy đủ tên KOC và kênh handle.', 'err');
      return;
    }
    const skuToSubmit = (form.skuCode || offers[0]?.skuCode || 'OFF-LIGHTBAR-PRO').trim();
    setCreating(true);
    try {
      const created = await api.createKocCampaign({
        kocName: form.kocName.trim(),
        kocHandle: form.kocHandle.trim(),
        platform: form.platform,
        skuCode: skuToSubmit,
        bookingFeeVnd: Math.max(0, Number(form.bookingFeeVnd) || 0),
        sampleCostVnd: Math.max(0, Number(form.sampleCostVnd) || 0),
        commissionPct: Math.min(100, Math.max(0, Number(form.commissionPct) || 0)),
        gmvVnd: Math.max(0, Number(form.gmvVnd) || 0),
        ordersGenerated: Math.max(0, Number(form.ordersGenerated) || 0),
        status: form.status,
        notes: form.notes.trim()
      });
      notify?.(
        `Đã tạo chiến dịch ${created?.campaignCode || ''} cho ${created?.kocName || form.kocName}.`,
        'ok'
      );
      setShowCreate(false);
      setForm((prev) => ({
        ...prev,
        kocName: '',
        kocHandle: '',
        gmvVnd: 0,
        ordersGenerated: 0,
        notes: ''
      }));
      const res = await loadCampaigns();
      if (res && !res.warmingUp) {
        setSummary(res.summary || EMPTY_SUMMARY);
        setCampaigns(Array.isArray(res.items) ? res.items : []);
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể tạo chiến dịch KOC.', 'err');
    } finally {
      setCreating(false);
    }
  };

  const openEditModal = (row) => {
    setEditingRow(row);
    setEditForm({
      status: row.status || 'Đang lên video',
      gmvVnd: Number(row.gmvVnd) || 0,
      ordersGenerated: Number(row.ordersGenerated) || 0,
      notes: row.notes || ''
    });
  };

  const handleSaveEdit = async (e) => {
    e.preventDefault();
    if (!editingRow) return;
    setSavingEdit(true);
    try {
      await api.updateKocStatus(editingRow.id, {
        status: editForm.status,
        gmvVnd: Math.max(0, Number(editForm.gmvVnd) || 0),
        ordersGenerated: Math.max(0, Number(editForm.ordersGenerated) || 0),
        notes: editForm.notes.trim()
      });
      notify?.(`Đã cập nhật GMV & trạng thái cho ${editingRow.campaignCode}.`, 'ok');
      setEditingRow(null);
      const res = await loadCampaigns();
      if (res && !res.warmingUp) {
        setSummary(res.summary || EMPTY_SUMMARY);
        setCampaigns(Array.isArray(res.items) ? res.items : []);
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể cập nhật chiến dịch KOC.', 'err');
    } finally {
      setSavingEdit(false);
    }
  };

  const handleDelete = async (row) => {
    setDeletingId(row.id);
    try {
      await api.deleteKocCampaign(row.id);
      notify?.(`Đã xóa chiến dịch ${row.campaignCode}.`, 'ok');
      setConfirmDeleteId(null);
      const res = await loadCampaigns();
      if (res && !res.warmingUp) {
        setSummary(res.summary || EMPTY_SUMMARY);
        setCampaigns(Array.isArray(res.items) ? res.items : []);
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể xóa chiến dịch KOC.', 'err');
    } finally {
      setDeletingId(null);
    }
  };

  const totalTaxWithheld =
    (Number(summary.totalAffiliateTax7PctVnd) || 0) +
    (Number(summary.totalBookingPit10PctVnd) || 0);

  return (
    <div>
      <div className="view-header">
        <div>
          <h1 className="view-title">
            <Icon name="users" size={21} />
            KOC / Affiliate Seeding &amp; Khấu trừ Thuế
          </h1>
          <p className="view-subtitle">
            Theo dõi GMV, ROI chiến dịch booking KOC &amp; tự động tính thuế Affiliate 7% + khấu trừ 10% TNCN tại nguồn.
          </p>
        </div>
        <div className="row">
          <button type="button" className="btn ghost" onClick={manualRefresh} disabled={loading}>
            <Icon name="refresh" size={15} />
            Làm mới
          </button>
          <button type="button" className="btn" onClick={() => setShowCreate(true)}>
            <Icon name="plus" size={15} />
            + Tạo chiến dịch KOC
          </button>
        </div>
      </div>

      {/* Law Callout Banner */}
      <div
        className="card"
        style={{
          background: 'linear-gradient(135deg, #f0fdfa 0%, #eff6ff 100%)',
          borderColor: 'var(--brand-border)',
          padding: '13px 16px',
          marginBottom: 16
        }}
      >
        <div className="row" style={{ alignItems: 'flex-start', gap: 12, flexWrap: 'nowrap' }}>
          <div
            style={{
              width: 36,
              height: 36,
              borderRadius: 10,
              background: '#fff',
              border: '1px solid var(--brand-border)',
              color: 'var(--brand)',
              display: 'grid',
              placeItems: 'center',
              flexShrink: 0
            }}
          >
            <Icon name="shieldCheck" size={18} />
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 12.6 }}>
            <div style={{ fontWeight: 800, color: 'var(--brand)', fontSize: 13 }}>
              Quy chuẩn Thuế KOC / Affiliate 2025–2026 (Tự động khấu trừ trước khi chi trả)
            </div>
            <div>
              <strong>• NĐ 117/2025/NĐ-CP:</strong> Hoa hồng Affiliate chịu <strong>7% thuế</strong> (
              <span className="mono">5% GTGT + 2% TNCN</span>, khác với bán hàng hóa thông thường <span className="mono">1.5%</span>!).
            </div>
            <div>
              <strong>• Điều 25 TT 111/2013/TT-BTC:</strong> Phí booking cá nhân{' '}
              <span className="mono" style={{ fontWeight: 700, color: 'var(--warn)' }}>
                &gt;= 2.000.000đ/lần
              </span>{' '}
              <strong>bắt buộc khấu trừ tại nguồn 10% TNCN</strong> trước khi chuyển khoản!
            </div>
          </div>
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
            gap: 10,
            padding: '11px 16px'
          }}
        >
          <Icon name="clock" size={16} />
          <strong>Đang khởi tạo dữ liệu chiến dịch KOC &amp; bảng thuế...</strong>
          <span className="muted" style={{ color: 'var(--warn)' }}>
            Tự động thử lại mỗi 2.5s (lần {warmupAttempt}/24)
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
          label="Chiến dịch KOC"
          value={`${summary.totalCampaigns} KOC`}
          sub={`${summary.activeCampaigns} đang triển khai`}
          iconName="users"
          tone="brand"
        />
        <KpiCard
          label="Tổng GMV tạo ra"
          value={fmtMoney(summary.totalGmvVnd)}
          sub="Doanh số ghi nhận từ KOC"
          iconName="trendingUp"
          tone="info"
        />
        <KpiCard
          label="Hoa hồng & ROI TB"
          value={fmtMoney(summary.totalCommissionVnd)}
          sub={`ROI TB: ${Number(summary.avgRoiPct || 0).toFixed(1)}%`}
          iconName="award"
          tone="ok"
        />
        <KpiCard
          label="Thuế Aff 7% + Khấu trừ 10%"
          value={fmtMoney(totalTaxWithheld)}
          sub={`7%: ${fmtMoney(summary.totalAffiliateTax7PctVnd)} · 10%: ${fmtMoney(summary.totalBookingPit10PctVnd)}`}
          iconName="calculator"
          tone="warn"
        />
        <KpiCard
          label="Thực chi KOC sau thuế"
          value={fmtMoney(summary.totalNetPayoutVnd)}
          sub="Số tiền chuyển khoản ròng"
          iconName="wallet"
          tone="brand"
        />
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ minWidth: 220, flex: 1.6 }}>
          <label htmlFor="koc-search">Tìm kiếm KOC / SKU</label>
          <div className="input-icon-wrap">
            <Icon name="search" size={14} className="input-icon-left" />
            <input
              id="koc-search"
              type="text"
              placeholder="Mã chiến dịch, tên KOC, @handle, SKU..."
              value={q}
              onChange={(e) => setQ(e.target.value)}
              style={{ paddingLeft: 30 }}
            />
          </div>
        </div>

        <div className="f-item" style={{ minWidth: 165 }}>
          <label htmlFor="koc-platform">Nền tảng</label>
          <select id="koc-platform" value={platformFilter} onChange={(e) => setPlatformFilter(e.target.value)}>
            {PLATFORMS.map((pl) => (
              <option key={pl} value={pl}>{pl}</option>
            ))}
          </select>
        </div>

        <div className="f-item" style={{ minWidth: 165 }}>
          <label htmlFor="koc-status">Trạng thái</label>
          <select id="koc-status" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            {KOC_STATUSES.map((st) => (
              <option key={st} value={st}>{st}</option>
            ))}
          </select>
        </div>

        <div style={{ display: 'flex', alignItems: 'flex-end', gap: 8 }}>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => {
              setQ('');
              setPlatformFilter('Tất cả');
              setStatusFilter('Tất cả');
            }}
          >
            Xóa lọc
          </button>
          <button type="button" className="btn sm" onClick={() => setShowCreate(true)}>
            <Icon name="plus" size={14} />
            + Tạo chiến dịch KOC
          </button>
        </div>
      </div>

      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
          <h2 className="card-title">
            <Icon name="layers" size={17} />
            Bảng đối soát KOC &amp; Thuế khấu trừ ({campaigns.length})
          </h2>
          <span className="muted">
            Bấm <strong>Cập nhật</strong> để sửa nhanh GMV / Số đơn / Trạng thái và tự tính lại thuế 7% &amp; 10%.
          </span>
        </div>

        <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
          <table style={{ tableLayout: 'fixed', width: '100%' }}>
            <thead>
              <tr>
                <th style={{ width: '15%' }}>KOC / Kênh</th>
                <th style={{ width: '13%' }}>SKU sản phẩm</th>
                <th style={{ width: '13%' }} className="right">Booking / Mẫu / %HH</th>
                <th style={{ width: '13%' }} className="right">GMV / Đơn / ROI%</th>
                <th style={{ width: '19%' }}>Thuế 7% Aff &amp; 10% TNCN</th>
                <th style={{ width: '10%' }} className="right">Thực chi KOC</th>
                <th style={{ width: '9%' }}>Trạng thái</th>
                <th style={{ width: '8%' }} className="center">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && campaigns.length === 0 ? (
                <tr>
                  <td colSpan={8} className="center" style={{ padding: 28 }}>
                    <span className="muted">Đang tải danh sách chiến dịch KOC...</span>
                  </td>
                </tr>
              ) : campaigns.length === 0 ? (
                <tr>
                  <td colSpan={8} className="center" style={{ padding: 28 }}>
                    <span className="muted">Không có chiến dịch KOC nào khớp bộ lọc.</span>
                  </td>
                </tr>
              ) : (
                campaigns.map((c) => {
                  const hasPit10 = Number(c.bookingFeeVnd) >= PIT_THRESHOLD_VND;
                  const isConfirmDelete = confirmDeleteId === c.id;
                  const isDeleting = deletingId === c.id;
                  const roiVal = Number(c.roiPct) || 0;

                  return (
                    <tr key={c.id}>
                      <td style={{ wordBreak: 'break-word' }}>
                        <div style={{ fontWeight: 700, fontSize: 12.5 }}>{c.kocName}</div>
                        <div className="mono muted" style={{ fontSize: 11 }}>{c.kocHandle}</div>
                        <div className="row" style={{ gap: 4, marginTop: 3 }}>
                          <span className="badge info" style={{ fontSize: 10.2, padding: '1px 6px' }}>
                            {c.platform}
                          </span>
                          <span className="mono muted" style={{ fontSize: 10 }}>{c.campaignCode}</span>
                        </div>
                      </td>

                      <td style={{ wordBreak: 'break-word' }}>
                        <div className="mono" style={{ fontWeight: 600, fontSize: 11.5, color: 'var(--brand)' }}>
                          {c.skuCode}
                        </div>
                        <div
                          className="muted"
                          title={c.productName}
                          style={{
                            fontSize: 11.2,
                            overflow: 'hidden',
                            textOverflow: 'ellipsis',
                            whiteSpace: 'nowrap'
                          }}
                        >
                          {c.productName || c.skuCode}
                        </div>
                      </td>

                      <td className="right tnum">
                        <div style={{ fontSize: 12, fontWeight: 600 }}>
                          Book: {fmtMoney(c.bookingFeeVnd)}
                        </div>
                        <div className="muted" style={{ fontSize: 11 }}>
                          Mẫu: {fmtMoney(c.sampleCostVnd)}
                        </div>
                        <div className="mono" style={{ fontSize: 11, color: 'var(--brand)', fontWeight: 600 }}>
                          HH: {Number(c.commissionPct || 0)}% ({fmtMoney(c.commissionVnd)})
                        </div>
                      </td>

                      <td className="right tnum">
                        <div style={{ fontWeight: 700, fontSize: 12.5 }}>{fmtMoney(c.gmvVnd)}</div>
                        <div className="muted" style={{ fontSize: 11 }}>{c.ordersGenerated} đơn</div>
                        <span
                          className={roiVal >= 100 ? 'badge success' : roiVal >= 0 ? 'badge primary' : 'badge danger'}
                          style={{ fontSize: 10.5, padding: '1px 6px', marginTop: 2 }}
                        >
                          ROI {roiVal.toFixed(1)}%
                        </span>
                      </td>

                      <td>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                          <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11.5 }}>
                            <span className="muted">Aff 7% (NĐ 117):</span>
                            <strong className="tnum" style={{ color: 'var(--warn)' }}>
                              -{fmtMoney(c.affiliateTax7PctVnd)}
                            </strong>
                          </div>
                          <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11.5 }}>
                            <span className="muted">TNCN 10% (TT 111):</span>
                            <strong className="tnum" style={{ color: hasPit10 ? 'var(--err)' : 'var(--text-muted)' }}>
                              {hasPit10 ? `-${fmtMoney(c.bookingPit10PctVnd)}` : '0đ'}
                            </strong>
                          </div>
                          <div>
                            {hasPit10 ? (
                              <span className="badge danger" style={{ fontSize: 10.2, padding: '1.5px 6px' }}>
                                Khấu trừ 10% TNCN (&gt;= 2tr)
                              </span>
                            ) : (
                              <span className="badge secondary" style={{ fontSize: 10.2, padding: '1.5px 6px' }}>
                                Booking &lt; 2tr (0% TNCN)
                              </span>
                            )}
                          </div>
                        </div>
                      </td>

                      <td className="right tnum">
                        <div style={{ fontWeight: 800, fontSize: 13, color: 'var(--brand)' }}>
                          {fmtMoney(c.netPayoutToKocVnd)}
                        </div>
                        <div className="muted" style={{ fontSize: 10.5 }}>Sau thuế</div>
                      </td>

                      <td>
                        <button
                          type="button"
                          onClick={() => openEditModal(c)}
                          title="Bấm để cập nhật GMV / Số đơn / Trạng thái"
                          style={{
                            border: 'none',
                            background: 'transparent',
                            padding: 0,
                            cursor: 'pointer',
                            textAlign: 'left'
                          }}
                        >
                          <span className={getStatusBadgeClass(c.status)} style={{ fontSize: 10.8 }}>
                            {c.status}
                          </span>
                        </button>
                      </td>

                      <td className="center">
                        {isConfirmDelete ? (
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'center' }}>
                            <button
                              type="button"
                              className="btn danger-ghost xs"
                              disabled={isDeleting}
                              onClick={() => handleDelete(c)}
                            >
                              {isDeleting ? '...' : 'Xác nhận'}
                            </button>
                            <button
                              type="button"
                              className="btn gray xs"
                              disabled={isDeleting}
                              onClick={() => setConfirmDeleteId(null)}
                            >
                              Hủy
                            </button>
                          </div>
                        ) : (
                          <div style={{ display: 'flex', justifyContent: 'center', gap: 4 }}>
                            <button
                              type="button"
                              className="btn ghost xs"
                              title="Cập nhật GMV / Số đơn / Trạng thái"
                              onClick={() => openEditModal(c)}
                            >
                              <Icon name="edit" size={12} />
                            </button>
                            <button
                              type="button"
                              className="btn danger-ghost xs"
                              title="Xóa chiến dịch"
                              onClick={() => setConfirmDeleteId(c.id)}
                            >
                              <Icon name="trash" size={12} />
                            </button>
                          </div>
                        )}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Create KOC Modal */}
      {showCreate && (
        <div className="modal-bg" role="dialog" aria-modal="true" aria-labelledby="create-koc-title">
          <div className="modal">
            <div className="modal-head">
              <h2 id="create-koc-title">Tạo chiến dịch KOC / Affiliate &amp; Dự toán thuế</h2>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setShowCreate(false)}
                aria-label="Đóng hộp thoại"
              >
                <Icon name="x" size={15} />
              </button>
            </div>

            <form onSubmit={handleCreateKoc}>
              <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                <div className="form-grid">
                  <div>
                    <label htmlFor="koc-name">Tên KOC / Creator *</label>
                    <input
                      id="koc-name"
                      type="text"
                      required
                      placeholder="VD: Linh Setup Góc Làm Việc"
                      value={form.kocName}
                      onChange={(e) => setForm((p) => ({ ...p, kocName: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-handle">Handle kênh *</label>
                    <input
                      id="koc-handle"
                      type="text"
                      required
                      placeholder="VD: @linhsetup.vn"
                      value={form.kocHandle}
                      onChange={(e) => setForm((p) => ({ ...p, kocHandle: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-plat">Nền tảng</label>
                    <select
                      id="koc-plat"
                      value={form.platform}
                      onChange={(e) => setForm((p) => ({ ...p, platform: e.target.value }))}
                    >
                      {PLATFORMS.filter((pl) => pl !== 'Tất cả').map((pl) => (
                        <option key={pl} value={pl}>{pl}</option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="koc-sku">SKU sản phẩm</label>
                    {offers.length > 0 ? (
                      <select
                        id="koc-sku"
                        value={form.skuCode}
                        onChange={(e) => setForm((p) => ({ ...p, skuCode: e.target.value }))}
                      >
                        {offers.map((of) => (
                          <option key={of.skuCode} value={of.skuCode}>
                            {of.skuCode} — {of.productName}
                          </option>
                        ))}
                      </select>
                    ) : (
                      <input
                        id="koc-sku"
                        type="text"
                        required
                        placeholder="VD: OFF-LIGHTBAR-PRO"
                        value={form.skuCode}
                        onChange={(e) => setForm((p) => ({ ...p, skuCode: e.target.value }))}
                      />
                    )}
                  </div>

                  <div>
                    <label htmlFor="koc-booking">Phí Booking (VNĐ)</label>
                    <input
                      id="koc-booking"
                      type="number"
                      min={0}
                      step={100000}
                      value={form.bookingFeeVnd}
                      onChange={(e) => setForm((p) => ({ ...p, bookingFeeVnd: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-sample">Chi phí hàng mẫu (VNĐ)</label>
                    <input
                      id="koc-sample"
                      type="number"
                      min={0}
                      step={10000}
                      value={form.sampleCostVnd}
                      onChange={(e) => setForm((p) => ({ ...p, sampleCostVnd: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-comm">% Hoa hồng Affiliate</label>
                    <input
                      id="koc-comm"
                      type="number"
                      min={0}
                      max={100}
                      step={0.5}
                      value={form.commissionPct}
                      onChange={(e) => setForm((p) => ({ ...p, commissionPct: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-gmv">GMV kỳ vọng / phát sinh (VNĐ)</label>
                    <input
                      id="koc-gmv"
                      type="number"
                      min={0}
                      step={100000}
                      value={form.gmvVnd}
                      onChange={(e) => setForm((p) => ({ ...p, gmvVnd: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-orders">Số đơn phát sinh</label>
                    <input
                      id="koc-orders"
                      type="number"
                      min={0}
                      value={form.ordersGenerated}
                      onChange={(e) => setForm((p) => ({ ...p, ordersGenerated: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="koc-st">Trạng thái ban đầu</label>
                    <select
                      id="koc-st"
                      value={form.status}
                      onChange={(e) => setForm((p) => ({ ...p, status: e.target.value }))}
                    >
                      {KOC_STATUSES.filter((st) => st !== 'Tất cả').map((st) => (
                        <option key={st} value={st}>{st}</option>
                      ))}
                    </select>
                  </div>
                </div>

                <div>
                  <label htmlFor="koc-notes">Ghi chú hợp đồng / chứng từ</label>
                  <input
                    id="koc-notes"
                    type="text"
                    placeholder="VD: Đã ký thỏa thuận khấu trừ thuế tại nguồn trước thanh toán..."
                    value={form.notes}
                    onChange={(e) => setForm((p) => ({ ...p, notes: e.target.value }))}
                  />
                </div>

                {/* Live Tax Preview */}
                <div
                  style={{
                    border: '1px solid var(--brand-border)',
                    background: 'var(--brand-soft)',
                    borderRadius: 10,
                    padding: '12px 14px',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 8
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                    <span className="row" style={{ gap: 6, fontWeight: 700, fontSize: 12.5, color: 'var(--brand)' }}>
                      <Icon name="calculator" size={15} />
                      Xem trước Thuế 7% Affiliate &amp; 10% TNCN
                    </span>
                    <span className={createTaxPreview.requiresPitWithholding ? 'badge danger' : 'badge success'}>
                      {createTaxPreview.requiresPitWithholding
                        ? 'Booking >= 2.000.000đ: Bắt buộc khấu trừ 10% TNCN'
                        : 'Booking < 2.000.000đ: Miễn khấu trừ 10% TNCN'}
                    </span>
                  </div>

                  <div className="kv-grid" style={{ gridTemplateColumns: 'repeat(4, minmax(0, 1fr))' }}>
                    <div>
                      <div className="kv-label">Hoa hồng ({createTaxPreview.commPct}%)</div>
                      <div className="kv-val tnum">{fmtMoney(createTaxPreview.commissionVnd)}</div>
                    </div>
                    <div>
                      <div className="kv-label">Thuế Aff 7% (NĐ 117)</div>
                      <div className="kv-val tnum" style={{ color: 'var(--warn)' }}>
                        -{fmtMoney(createTaxPreview.affiliateTax7PctVnd)}
                      </div>
                    </div>
                    <div>
                      <div className="kv-label">Khấu trừ 10% TNCN</div>
                      <div className="kv-val tnum" style={{ color: createTaxPreview.requiresPitWithholding ? 'var(--err)' : 'var(--text-muted)' }}>
                        -{fmtMoney(createTaxPreview.bookingPit10PctVnd)}
                      </div>
                    </div>
                    <div>
                      <div className="kv-label">Thực chi KOC sau thuế</div>
                      <div className="kv-val tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>
                        {fmtMoney(createTaxPreview.netPayoutToKocVnd)}
                      </div>
                    </div>
                  </div>
                </div>
              </div>

              <div className="modal-foot">
                <button type="button" className="btn ghost" onClick={() => setShowCreate(false)}>
                  Hủy
                </button>
                <button type="submit" className="btn" disabled={creating}>
                  <Icon name="checkCircle" size={15} />
                  {creating ? 'Đang lưu...' : 'Tạo chiến dịch KOC'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Inline Update GMV / Orders / Status Modal */}
      {editingRow && (
        <div className="modal-bg" role="dialog" aria-modal="true" aria-labelledby="edit-koc-title">
          <div className="modal" style={{ width: 'min(540px, 100%)' }}>
            <div className="modal-head">
              <h2 id="edit-koc-title">
                Cập nhật {editingRow.campaignCode} — {editingRow.kocName}
              </h2>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setEditingRow(null)}
                aria-label="Đóng hộp thoại"
              >
                <Icon name="x" size={15} />
              </button>
            </div>

            <form onSubmit={handleSaveEdit}>
              <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                <div className="form-grid">
                  <div>
                    <label htmlFor="edit-koc-status">Trạng thái chiến dịch</label>
                    <select
                      id="edit-koc-status"
                      value={editForm.status}
                      onChange={(e) => setEditForm((p) => ({ ...p, status: e.target.value }))}
                    >
                      {KOC_STATUSES.filter((st) => st !== 'Tất cả').map((st) => (
                        <option key={st} value={st}>{st}</option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="edit-koc-orders">Số đơn hàng tạo ra</label>
                    <input
                      id="edit-koc-orders"
                      type="number"
                      min={0}
                      value={editForm.ordersGenerated}
                      onChange={(e) => setEditForm((p) => ({ ...p, ordersGenerated: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="edit-koc-gmv">Tổng GMV cập nhật (VNĐ)</label>
                    <input
                      id="edit-koc-gmv"
                      type="number"
                      min={0}
                      step={100000}
                      value={editForm.gmvVnd}
                      onChange={(e) => setEditForm((p) => ({ ...p, gmvVnd: e.target.value }))}
                    />
                  </div>

                  <div>
                    <label htmlFor="edit-koc-notes">Ghi chú đối soát</label>
                    <input
                      id="edit-koc-notes"
                      type="text"
                      value={editForm.notes}
                      onChange={(e) => setEditForm((p) => ({ ...p, notes: e.target.value }))}
                    />
                  </div>
                </div>

                {editTaxPreview && (
                  <div
                    style={{
                      border: '1px solid var(--border)',
                      background: 'var(--surface-subtle)',
                      borderRadius: 10,
                      padding: '10px 13px'
                    }}
                  >
                    <div className="kv-grid" style={{ gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' }}>
                      <div>
                        <div className="kv-label">ROI dự kiến</div>
                        <div className="kv-val tnum">{editTaxPreview.roiPct.toFixed(1)}%</div>
                      </div>
                      <div>
                        <div className="kv-label">Thuế Aff 7% + TNCN 10%</div>
                        <div className="kv-val tnum" style={{ color: 'var(--warn)' }}>
                          -{fmtMoney(editTaxPreview.affiliateTax7PctVnd + editTaxPreview.bookingPit10PctVnd)}
                        </div>
                      </div>
                      <div>
                        <div className="kv-label">Thực chi KOC</div>
                        <div className="kv-val tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>
                          {fmtMoney(editTaxPreview.netPayoutToKocVnd)}
                        </div>
                      </div>
                    </div>
                  </div>
                )}
              </div>

              <div className="modal-foot">
                <button type="button" className="btn ghost" onClick={() => setEditingRow(null)}>
                  Hủy
                </button>
                <button type="submit" className="btn" disabled={savingEdit}>
                  <Icon name="checkCircle" size={15} />
                  {savingEdit ? 'Đang lưu...' : 'Lưu cập nhật'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
