import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  AlertTriangle,
  Calculator,
  CheckCircle2,
  FileCheck2,
  History,
  Percent,
  RefreshCw,
  Scale,
  ShieldCheck,
  TrendingUp,
  Wallet
} from 'lucide-react';
import { api, fmtDate, fmtMoney } from '../api/client';
import {
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaFloatingBulkBar,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
  useVinaPageExport
} from '../vinacore-ui/index.js';

const STATUTORY_RATES_FALLBACK = [
  {
    code: 'GOODS',
    businessType: 'GOODS',
    isNonResident: false,
    labelVi: 'Hàng hóa (Cá nhân cư trú)',
    residencyLabelVi: 'Cá nhân cư trú VN',
    vatRatePct: 1.0,
    pitRatePct: 0.5,
    totalRatePct: 1.5,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 1,0% + TNCN 0,5%)',
    examples: 'Bán lẻ gia dụng, phụ kiện công nghệ, thời trang, mỹ phẩm trên Shopee/TikTok Shop/Lazada'
  },
  {
    code: 'MANUFACTURING_TRANSPORT',
    businessType: 'MANUFACTURING_TRANSPORT',
    isNonResident: false,
    labelVi: 'Sản xuất, Vận tải, Dịch vụ gắn hàng hóa (Cư trú)',
    residencyLabelVi: 'Cá nhân cư trú VN',
    vatRatePct: 3.0,
    pitRatePct: 1.5,
    totalRatePct: 4.5,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 3,0% + TNCN 1,5%)',
    examples: 'Gia công OEM theo đơn, lắp đặt kèm vật tư, đóng gói vận tải tích hợp'
  },
  {
    code: 'SERVICES',
    businessType: 'SERVICES',
    isNonResident: false,
    labelVi: 'Dịch vụ (Cá nhân cư trú)',
    residencyLabelVi: 'Cá nhân cư trú VN',
    vatRatePct: 5.0,
    pitRatePct: 2.0,
    totalRatePct: 7.0,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 5,0% + TNCN 2,0%)',
    examples: 'Voucher dịch vụ, tư vấn, đào tạo số, gói bảo hành mở rộng không gắn hàng hóa'
  },
  {
    code: 'GOODS_NON_RESIDENT',
    businessType: 'GOODS',
    isNonResident: true,
    labelVi: 'Hàng hóa (Cá nhân không cư trú)',
    residencyLabelVi: 'Cá nhân không cư trú',
    vatRatePct: 1.0,
    pitRatePct: 1.0,
    totalRatePct: 2.0,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 1,0% + TNCN 1,0%)',
    examples: 'Cá nhân nước ngoài không cư trú bán hàng xuyên biên giới qua sàn TMĐT VN'
  },
  {
    code: 'MANUFACTURING_TRANSPORT_NON_RESIDENT',
    businessType: 'MANUFACTURING_TRANSPORT',
    isNonResident: true,
    labelVi: 'Sản xuất, Vận tải, Dịch vụ gắn hàng hóa (Không cư trú)',
    residencyLabelVi: 'Cá nhân không cư trú',
    vatRatePct: 3.0,
    pitRatePct: 2.0,
    totalRatePct: 5.0,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 3,0% + TNCN 2,0%)',
    examples: 'Cung ứng sản xuất, logistics, lắp đặt kèm hàng bởi cá nhân không cư trú'
  },
  {
    code: 'SERVICES_NON_RESIDENT',
    businessType: 'SERVICES',
    isNonResident: true,
    labelVi: 'Dịch vụ (Cá nhân không cư trú)',
    residencyLabelVi: 'Cá nhân không cư trú',
    vatRatePct: 5.0,
    pitRatePct: 5.0,
    totalRatePct: 10.0,
    legalBasis: 'Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 5,0% + TNCN 5,0%)',
    examples: 'Dịch vụ số, quảng cáo, tư vấn từ cá nhân không cư trú thu qua sàn TMĐT'
  }
];

const AUDIT_FIELD_LABELS = {
  settlementCode: 'Mã kỳ quyết toán',
  platform: 'Sàn TMĐT',
  period: 'Kỳ kê khai',
  certificateNo: 'Chứng từ CTKT điện tử',
  reconcileStatus: 'Trạng thái đối soát',
  platformWithheldVatVnd: 'Thuế GTGT sàn khấu trừ (đ)',
  platformWithheldPitVnd: 'Thuế TNCN sàn khấu trừ (đ)',
  platformWithheldTotalVnd: 'Tổng thuế sàn khấu trừ (đ)',
  taxVarianceVnd: 'Chênh lệch đối soát (đ)',
  netProfitAfterTaxVnd: 'Lãi ròng thực nhận (đ)',
  netMarginPct: 'Biên lãi ròng (%)',
  reconciledBy: 'Người đối soát',
  note: 'Ghi chú kiểm toán'
};

const STATUS_META = {
  MATCHED: { label: 'Đã khớp CTKT', badge: 'success' },
  PENDING: { label: 'Chờ đối soát', badge: 'info' },
  VARIANCE: { label: 'Lệch khấu trừ', badge: 'danger' },
  MISSING_CERT: { label: 'Thiếu chứng từ', badge: 'warning' }
};

const PLATFORM_DEFAULT_FEE = {
  Shopee: 11.5,
  'TikTok Shop': 10.5,
  Lazada: 9.5
};

function computeLocalSimulation(form, ratesList) {
  const rates = Array.isArray(ratesList) && ratesList.length > 0 ? ratesList : STATUTORY_RATES_FALLBACK;
  const gross = Math.max(0, Number(form.grossRevenueVnd) || 0);
  const cogs = Math.max(0, Number(form.cogsVnd) || 0);
  const platformFeePct = Math.min(50, Math.max(0, Number(form.platformFeePct) || 0));
  const ads = Math.max(0, Number(form.adsCostVnd) || 0);
  const packShip = Math.max(0, Number(form.packagingAndShipVnd) || 0);
  const returnPct = Math.min(60, Math.max(0, Number(form.returnRatePct) || 0));

  const rule =
    rates.find((r) => r.businessType === form.businessType && Boolean(r.isNonResident) === Boolean(form.isNonResident)) ||
    rates[0];

  const vatWithheldVnd = Math.round((gross * rule.vatRatePct) / 100);
  const pitWithheldVnd = Math.round((gross * rule.pitRatePct) / 100);
  const totalPlatformWithheldTaxVnd = vatWithheldVnd + pitWithheldVnd;
  const platformFeeVnd = Math.round((gross * platformFeePct) / 100);
  const returnLossVnd = Math.round((gross * returnPct) / 100);

  const platformPayoutVnd = gross - platformFeeVnd - totalPlatformWithheldTaxVnd;
  const netProfitAfterTaxVnd = gross - cogs - platformFeeVnd - totalPlatformWithheldTaxVnd - ads - packShip - returnLossVnd;
  const netMarginPct = gross > 0 ? Math.round((netProfitAfterTaxVnd / gross) * 10000) / 100 : 0;

  const fixedCosts = cogs + ads + packShip;
  const variableRatio = (platformFeePct + rule.totalRatePct + returnPct) / 100;
  const contributionRatio = 1 - variableRatio;
  const breakEvenRevenueVnd = contributionRatio > 0.001 ? Math.ceil(fixedCosts / contributionRatio) : 0;
  const target15PctMarginRevenueVnd = contributionRatio > 0.151 ? Math.ceil(fixedCosts / (contributionRatio - 0.15)) : 0;

  const warnings = [];
  if (netProfitAfterTaxVnd < 0) {
    warnings.push(
      `Lãi ròng đang âm ${fmtMoney(Math.abs(netProfitAfterTaxVnd))} sau phí sàn (${platformFeePct}%) và thuế NĐ 117 (${rule.totalRatePct}%). Cần doanh thu tối thiểu ${fmtMoney(breakEvenRevenueVnd)} để hòa vốn.`
    );
  } else if (netMarginPct < 10) {
    warnings.push(
      `Biên lãi ròng (${netMarginPct}%) thấp hơn ngưỡng an toàn 10%. Cân nhắc tối ưu giá vốn 1688 hoặc bán combo nâng AOV.`
    );
  }
  if (rule.isNonResident) {
    warnings.push(`Đang áp dụng biểu thuế Cá nhân không cư trú (${rule.vatRatePct}% GTGT + ${rule.pitRatePct}% TNCN = ${rule.totalRatePct}%).`);
  }
  warnings.push('Lưu chứng từ khấu trừ thuế điện tử (CTKT) từ sàn tối thiểu 10 năm; doanh thu sàn đã khấu trừ thay không phải kê khai nộp trùng.');

  const comparisonAllRates = rates.map((r) => {
    const cVat = Math.round((gross * r.vatRatePct) / 100);
    const cPit = Math.round((gross * r.pitRatePct) / 100);
    const cTot = cVat + cPit;
    const cNet = gross - cogs - platformFeeVnd - cTot - ads - packShip - returnLossVnd;
    const cMargin = gross > 0 ? Math.round((cNet / gross) * 10000) / 100 : 0;
    return {
      code: r.code,
      labelVi: r.labelVi,
      residencyLabelVi: r.residencyLabelVi,
      vatRatePct: r.vatRatePct,
      pitRatePct: r.pitRatePct,
      totalRatePct: r.totalRatePct,
      vatWithheldVnd: cVat,
      pitWithheldVnd: cPit,
      totalTaxWithheldVnd: cTot,
      netProfitAfterTaxVnd: cNet,
      netMarginPct: cMargin
    };
  });

  return {
    decree: 'Nghị định 117/2025/NĐ-CP',
    effectiveDate: '2025-07-01',
    platform: form.platform,
    businessType: rule.businessType,
    isNonResident: rule.isNonResident,
    rateLabelVi: rule.labelVi,
    legalBasis: rule.legalBasis,
    grossRevenueVnd: gross,
    cogsVnd: cogs,
    platformFeePct,
    platformFeeVnd,
    adsCostVnd: ads,
    packagingAndShipVnd: packShip,
    returnRatePct: returnPct,
    returnLossVnd,
    vatRatePct: rule.vatRatePct,
    pitRatePct: rule.pitRatePct,
    totalTaxRatePct: rule.totalRatePct,
    vatWithheldVnd,
    pitWithheldVnd,
    totalPlatformWithheldTaxVnd,
    platformPayoutVnd,
    netProfitAfterTaxVnd,
    netMarginPct,
    breakEvenRevenueVnd,
    target15PctMarginRevenueVnd,
    isProfitable: netProfitAfterTaxVnd >= 0,
    warnings,
    comparisonAllRates
  };
}

function getPlatformPillStyle(platform) {
  const p = String(platform || '').toLowerCase();
  if (p.includes('shopee')) {
    return { background: '#fff7ed', color: '#c2410c', border: '1px solid #fed7aa' };
  }
  if (p.includes('tiktok')) {
    return { background: '#f8fafc', color: '#0f172a', border: '1px solid #cbd5e1' };
  }
  return { background: '#eff6ff', color: '#1d4ed8', border: '1px solid #bfdbfe' };
}

export default function Nd117TaxPage({ notify }) {
  const [summary, setSummary] = useState(null);
  const [ledgers, setLedgers] = useState([]);
  const [statusCounts, setStatusCounts] = useState({ ALL: 0, MATCHED: 0, PENDING: 0, VARIANCE: 0, MISSING_CERT: 0 });
  const [periods, setPeriods] = useState([]);
  const [loading, setLoading] = useState(true);
  const [busyBatch, setBusyBatch] = useState(false);

  // Filters
  const [q, setQ] = useState('');
  const [platform, setPlatform] = useState('all');
  const [status, setStatus] = useState('all');
  const [period, setPeriod] = useState('all');

  // Pagination
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);

  // Selection for VinaFloatingBulkBar
  const [selectedIds, setSelectedIds] = useState([]);

  // Calculator state
  const [showRatesTable, setShowRatesTable] = useState(false);
  const [simForm, setSimForm] = useState({
    platform: 'Shopee',
    businessType: 'GOODS',
    isNonResident: false,
    grossRevenueVnd: 150000000,
    cogsVnd: 76000000,
    platformFeePct: 11.5,
    adsCostVnd: 12000000,
    packagingAndShipVnd: 4500000,
    returnRatePct: 4
  });
  const [serverSim, setServerSim] = useState(null);
  const [simBusy, setSimBusy] = useState(false);

  // Reconcile modal state
  const [reconcileTarget, setReconcileTarget] = useState(null);
  const [reconcileForm, setReconcileForm] = useState({
    certificateNo: '',
    actualWithheldVatVnd: '',
    actualWithheldPitVnd: '',
    resolveVariance: true,
    note: ''
  });
  const [reconcileBusy, setReconcileBusy] = useState(false);

  // Audit Diff Drawer state
  const [auditDrawer, setAuditDrawer] = useState({
    open: false,
    title: '',
    subtitle: '',
    entries: []
  });

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [sumRes, listRes] = await Promise.all([
        api.nd117Tax.summary(),
        api.nd117Tax.ledgers({
          q: q || undefined,
          platform: platform === 'all' ? undefined : platform,
          status: status === 'all' ? undefined : status,
          period: period === 'all' ? undefined : period
        })
      ]);
      setSummary(sumRes || null);
      setLedgers(Array.isArray(listRes?.items) ? listRes.items : []);
      if (listRes?.statusCounts) setStatusCounts(listRes.statusCounts);
      if (Array.isArray(listRes?.periods)) setPeriods(listRes.periods);
      setPage(1);
    } catch (err) {
      notify?.(err?.message || 'Không tải được dữ liệu Thuế TMĐT NĐ 117/2025.', 'err');
    } finally {
      setLoading(false);
    }
  }, [q, platform, status, period, notify]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  // Clear selection when filter list changes so selectedIds stay valid
  useEffect(() => {
    const validSet = new Set(ledgers.map((x) => x.id));
    setSelectedIds((prev) => prev.filter((id) => validSet.has(id)));
  }, [ledgers]);

  const rates = summary?.rates || STATUTORY_RATES_FALLBACK;
  const liveSim = useMemo(() => computeLocalSimulation(simForm, rates), [simForm, rates]);
  const activeSim = serverSim && serverSim.__sig === JSON.stringify(simForm) ? serverSim : liveSim;

  const handleServerSimulate = async () => {
    setSimBusy(true);
    try {
      const res = await api.nd117Tax.simulate({
        platform: simForm.platform,
        businessType: simForm.businessType,
        isNonResident: simForm.isNonResident,
        grossRevenueVnd: Number(simForm.grossRevenueVnd) || 0,
        cogsVnd: Number(simForm.cogsVnd) || 0,
        platformFeePct: Number(simForm.platformFeePct) || 0,
        adsCostVnd: Number(simForm.adsCostVnd) || 0,
        packagingAndShipVnd: Number(simForm.packagingAndShipVnd) || 0,
        returnRatePct: Number(simForm.returnRatePct) || 0
      });
      setServerSim({ ...res, __sig: JSON.stringify(simForm) });
      notify?.('Đã xác thực kết quả tính Thuế TMĐT NĐ 117/2025 trên máy chủ.', 'ok');
    } catch (err) {
      if (err?.status === 401) {
        notify?.('Đã tính tức thì theo biểu pháp định NĐ 117/2025 (đăng nhập MiniSSO để gọi API xác thực máy chủ).', 'warn');
      } else {
        notify?.(err?.message || 'Không thể gọi API tính thuế NĐ 117.', 'err');
      }
    } finally {
      setSimBusy(false);
    }
  };

  const openReconcileModal = (row) => {
    setReconcileTarget(row);
    const certDefault =
      row.certificateNo && row.certificateNo !== 'Chưa cấp'
        ? row.certificateNo
        : `CTKT-${row.platform.toLowerCase().includes('tiktok') ? 'TTS' : row.platform.toLowerCase().includes('lazada') ? 'LAZ' : 'SHP'}-${row.period.replace('-', '')}-${String(row.id).padStart(5, '0')}`;
    setReconcileForm({
      certificateNo: certDefault,
      actualWithheldVatVnd: String(row.expectedVatVnd ?? row.platformWithheldVatVnd ?? 0),
      actualWithheldPitVnd: String(row.expectedPitVnd ?? row.platformWithheldPitVnd ?? 0),
      resolveVariance: true,
      note: row.taxVarianceVnd !== 0
        ? `Đã kiểm tra tra soát chênh lệch ${fmtMoney(row.taxVarianceVnd)} và khớp chứng từ ${certDefault}.`
        : `Đã đối chiếu khớp chứng từ khấu trừ thuế điện tử ${certDefault}.`
    });
  };

  const handleSubmitReconcile = async (e) => {
    e.preventDefault();
    if (!reconcileTarget) return;
    setReconcileBusy(true);
    try {
      const payload = {
        certificateNo: reconcileForm.certificateNo.trim(),
        actualWithheldVatVnd: reconcileForm.resolveVariance ? undefined : Number(reconcileForm.actualWithheldVatVnd),
        actualWithheldPitVnd: reconcileForm.resolveVariance ? undefined : Number(reconcileForm.actualWithheldPitVnd),
        resolveVariance: Boolean(reconcileForm.resolveVariance),
        note: reconcileForm.note.trim()
      };
      const res = await api.nd117Tax.reconcile(reconcileTarget.id, payload);
      notify?.(`Đã đối soát kỳ ${reconcileTarget.settlementCode} (${res?.ledger?.certificateNo || reconcileForm.certificateNo}).`, 'ok');
      setReconcileTarget(null);
      await loadData();
      if (res?.ledger) {
        setAuditDrawer({
          open: true,
          title: `Audit Diff · ${res.ledger.settlementCode}`,
          subtitle: `${res.ledger.platform} · Kỳ ${res.ledger.period} · Chứng từ ${res.ledger.certificateNo}`,
          entries: res.ledger.auditTrail || [res.auditEntry]
        });
      }
    } catch (err) {
      if (err?.status === 401) {
        notify?.('Vui lòng đăng nhập MiniSSO để ghi nhận đối soát chứng từ NĐ 117.', 'warn');
      } else {
        notify?.(err?.message || 'Không thể đối soát kỳ quyết toán.', 'err');
      }
    } finally {
      setReconcileBusy(false);
    }
  };

  const handleBatchReconcile = async () => {
    if (selectedIds.length === 0 || busyBatch) return;
    setBusyBatch(true);
    try {
      const res = await api.nd117Tax.batchReconcile({
        ids: selectedIds,
        resolveVariance: true,
        note: `Đối soát chứng từ hàng loạt (${selectedIds.length} kỳ quyết toán NĐ 117/2025)`
      });
      notify?.(`Đã đối soát thành công ${res?.reconciledCount ?? selectedIds.length} kỳ quyết toán NĐ 117/2025.`, 'ok');
      setSelectedIds([]);
      await loadData();
    } catch (err) {
      if (err?.status === 401) {
        notify?.('Vui lòng đăng nhập MiniSSO để thực hiện đối soát hàng loạt.', 'warn');
      } else {
        notify?.(err?.message || 'Không thể đối soát hàng loạt.', 'err');
      }
    } finally {
      setBusyBatch(false);
    }
  };

  const openAuditForRow = (row) => {
    const entries = Array.isArray(row.auditTrail) && row.auditTrail.length > 0
      ? row.auditTrail
      : [
          {
            id: `snap_${row.id}`,
            actionLabel: 'Bản ghi hiện tại',
            actor: row.reconciledBy || 'Hệ thống',
            actorRole: 'Accountant',
            timestamp: row.updatedAtUtc,
            note: row.note,
            before: {},
            after: {
              settlementCode: row.settlementCode,
              certificateNo: row.certificateNo,
              reconcileStatus: row.reconcileStatus,
              platformWithheldTotalVnd: row.platformWithheldTotalVnd,
              taxVarianceVnd: row.taxVarianceVnd,
              netProfitAfterTaxVnd: row.netProfitAfterTaxVnd
            }
          }
        ];

    setAuditDrawer({
      open: true,
      title: `Nhật ký Đối soát · ${row.settlementCode}`,
      subtitle: `${row.platform} (${row.shopHandle}) · Kỳ ${row.period} · ${row.certificateNo}`,
      entries
    });
  };

  const exportRowsPayload = useCallback(
    (rows) => ({
      title: 'Báo cáo Đối soát Thuế TMĐT NĐ 117/2025/NĐ-CP (Sàn Khấu trừ Thay)',
      subtitle: `Hiệu lực 01/07/2025 · Shopee / TikTok Shop / Lazada · Tổng ${rows.length} kỳ quyết toán`,
      fileName: 'DropshipOpsVN-Thue-TMDT-ND117-2025',
      columns: [
        'Mã kỳ',
        'Sàn TMĐT',
        'Kỳ',
        'Loại hình & Thuế suất',
        'Doanh thu GMV',
        'Phí sàn',
        'GTGT khấu trừ',
        'TNCN khấu trừ',
        'Chứng từ CTKT',
        'Chênh lệch',
        'Lãi ròng sau thuế',
        'Trạng thái'
      ],
      rows: rows.map((r) => [
        r.settlementCode,
        r.platform,
        r.period,
        `${r.businessTypeLabel} (${r.vatRatePct}% + ${r.pitRatePct}%)`,
        fmtMoney(r.grossGmvVnd),
        fmtMoney(r.platformFeeVnd),
        fmtMoney(r.platformWithheldVatVnd),
        fmtMoney(r.platformWithheldPitVnd),
        r.certificateNo,
        fmtMoney(r.taxVarianceVnd),
        fmtMoney(r.netProfitAfterTaxVnd),
        STATUS_META[r.reconcileStatus]?.label || r.reconcileStatus
      ])
    }),
    []
  );

  useVinaPageExport(
    () => ({
      title: 'Thuế TMĐT NĐ 117/2025/NĐ-CP',
      onExportExcel: () => api.export.tableXlsx(exportRowsPayload(ledgers), 'DropshipOpsVN-Thue-TMDT-ND117-2025.xlsx'),
      onExportPdf: () => api.export.tablePdf(exportRowsPayload(ledgers), 'DropshipOpsVN-Thue-TMDT-ND117-2025.pdf')
    }),
    [ledgers, exportRowsPayload]
  );

  // Pagination slice
  const totalPages = Math.max(1, Math.ceil(ledgers.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedLedgers = useMemo(() => {
    const start = (safePage - 1) * pageSize;
    return ledgers.slice(start, start + pageSize);
  }, [ledgers, safePage, pageSize]);

  const allOnPageSelected = pagedLedgers.length > 0 && pagedLedgers.every((r) => selectedIds.includes(r.id));

  const toggleSelectRow = (id) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const toggleSelectPage = () => {
    if (allOnPageSelected) {
      const pageSet = new Set(pagedLedgers.map((r) => r.id));
      setSelectedIds((prev) => prev.filter((id) => !pageSet.has(id)));
    } else {
      const merged = new Set([...selectedIds, ...pagedLedgers.map((r) => r.id)]);
      setSelectedIds(Array.from(merged));
    }
  };

  // VinaKpiStrip items
  const kpiItems = useMemo(() => {
    const s = summary || {};
    return [
      {
        key: 'all',
        label: 'Tổng doanh thu chịu thuế NĐ 117',
        value: fmtMoney(s.totalTaxableGmvVnd || 0),
        delta: `${s.totalOrders || 0} đơn`,
        deltaType: 'up',
        subtext: `${s.totalBatches || 0} kỳ Shopee · TikTok · Lazada`,
        tone: 'brand',
        icon: <TrendingUp size={15} />
      },
      {
        key: 'vat',
        label: 'Thuế GTGT sàn khấu trừ',
        value: fmtMoney(s.totalVatWithheldVnd || 0),
        subtext: '1,0% hàng hóa · 3,0% SX/VT · 5,0% DV',
        tone: 'info',
        icon: <Percent size={15} />
      },
      {
        key: 'pit',
        label: 'Thuế TNCN sàn khấu trừ',
        value: fmtMoney(s.totalPitWithheldVnd || 0),
        subtext: '0,5%–2,0% cư trú · đến 5,0% không cư trú',
        tone: 'warn',
        icon: <Scale size={15} />
      },
      {
        key: 'MATCHED',
        label: 'Tỷ lệ chứng từ CTKT khớp',
        value: `${s.certificateMatchRatePct ?? 0}%`,
        delta: `${s.matchedCount ?? 0}/${s.totalBatches ?? 0} kỳ`,
        deltaType: (s.varianceCount || 0) + (s.missingCertCount || 0) > 0 ? 'down' : 'up',
        subtext: `${s.varianceCount ?? 0} lệch · ${s.missingCertCount ?? 0} thiếu CTKT`,
        tone: (s.varianceCount || 0) > 0 ? 'danger' : 'brand',
        icon: <FileCheck2 size={15} />
      },
      {
        key: 'net',
        label: 'Lãi ròng thực nhận sau thuế',
        value: fmtMoney(s.totalNetProfitAfterTaxVnd || 0),
        delta: `Biên ${s.avgNetMarginPct ?? 0}%`,
        deltaType: (s.avgNetMarginPct ?? 0) >= 12 ? 'up' : 'down',
        subtext: 'Sau COGS + Phí sàn + NĐ 117',
        tone: 'brand',
        icon: <Wallet size={15} />
      }
    ];
  }, [summary]);

  const savedViewsCurrentFilters = useMemo(
    () => ({ q, platform, status, period }),
    [q, platform, status, period]
  );

  const builtInSavedViews = useMemo(
    () => [
      { id: 'v_variance', name: 'Lệch khấu trừ', filters: { status: 'VARIANCE', platform: 'all', period: 'all', q: '' }, count: statusCounts.VARIANCE ?? 0 },
      { id: 'v_missing', name: 'Thiếu chứng từ CTKT', filters: { status: 'MISSING_CERT', platform: 'all', period: 'all', q: '' }, count: statusCounts.MISSING_CERT ?? 0 },
      { id: 'v_pending', name: 'Chờ đối soát', filters: { status: 'PENDING', platform: 'all', period: 'all', q: '' }, count: statusCounts.PENDING ?? 0 },
      { id: 'v_matched', name: 'Đã khớp CTKT', filters: { status: 'MATCHED', platform: 'all', period: 'all', q: '' }, count: statusCounts.MATCHED ?? 0 },
      { id: 'v_shopee', name: 'Shopee', filters: { platform: 'Shopee', status: 'all', period: 'all', q: '' } },
      { id: 'v_tiktok', name: 'TikTok Shop', filters: { platform: 'TikTok Shop', status: 'all', period: 'all', q: '' } },
      { id: 'v_lazada', name: 'Lazada', filters: { platform: 'Lazada', status: 'all', period: 'all', q: '' } }
    ],
    [statusCounts]
  );

  const handleApplySavedView = (filters) => {
    setQ(filters?.q ?? '');
    setPlatform(filters?.platform || 'all');
    setStatus(filters?.status || 'all');
    setPeriod(filters?.period || 'all');
  };

  const handleResetFilters = () => {
    setQ('');
    setPlatform('all');
    setStatus('all');
    setPeriod('all');
  };

  const toolbarFilters = useMemo(
    () => [
      { key: 'all', label: 'Tất cả sàn', active: platform === 'all', count: statusCounts.ALL ?? ledgers.length, onClick: () => setPlatform('all') },
      { key: 'Shopee', label: 'Shopee', active: platform === 'Shopee', onClick: () => setPlatform('Shopee') },
      { key: 'TikTok Shop', label: 'TikTok Shop', active: platform === 'TikTok Shop', onClick: () => setPlatform('TikTok Shop') },
      { key: 'Lazada', label: 'Lazada', active: platform === 'Lazada', onClick: () => setPlatform('Lazada') }
    ],
    [platform, statusCounts.ALL, ledgers.length]
  );

  return (
    <div style={{ display: 'grid', gap: 16, minWidth: 0, maxWidth: '100%' }} data-no-row-detail="true">
      {/* Header Banner */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div
          style={{
            display: 'flex',
            flexWrap: 'wrap',
            alignItems: 'flex-start',
            justifyContent: 'space-between',
            gap: 12
          }}
        >
          <div style={{ minWidth: 0, flex: '1 1 320px' }}>
            <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 8, marginBottom: 6 }}>
              <span className="badge primary">
                <ShieldCheck size={13} /> Nghị định 117/2025/NĐ-CP
              </span>
              <span className="badge info">Hiệu lực 01/07/2025</span>
              <span className="badge success">Sàn TMĐT khấu trừ &amp; nộp thay</span>
            </div>
            <h1 style={{ margin: 0, fontSize: 20, lineHeight: 1.3, letterSpacing: '-0.015em' }}>
              Thuế TMĐT Sàn Khấu trừ Thay — Đối soát CTKT &amp; Tính Lãi Ròng Thực Nhận
            </h1>
            <p className="muted" style={{ margin: '6px 0 0', fontSize: 13 }}>
              Đối chiếu tự động thuế GTGT + TNCN sàn Shopee, TikTok Shop, Lazada đã khấu trừ theo biểu pháp định NĐ 117/2025/NĐ-CP, quản lý chứng từ khấu trừ thuế điện tử (CTKT) và kiểm toán chênh lệch.
            </p>
          </div>
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
            <button
              type="button"
              className="btn ghost sm"
              onClick={() => setShowRatesTable((v) => !v)}
            >
              <Scale size={14} />
              <span>{showRatesTable ? 'Ẩn Biểu thuế NĐ 117' : 'Xem Biểu thuế NĐ 117'}</span>
            </button>
            <button type="button" className="btn ghost sm" onClick={loadData}>
              <RefreshCw size={14} />
              <span>Làm mới dữ liệu</span>
            </button>
          </div>
        </div>
      </div>

      {/* 1. VinaKpiStrip */}
      <VinaKpiStrip
        items={kpiItems}
        loading={loading && !summary}
        activeKey={status === 'MATCHED' ? 'MATCHED' : status === 'all' ? 'all' : null}
        onSelect={(key) => {
          if (key === 'all') handleResetFilters();
          else if (key === 'MATCHED') setStatus((prev) => (prev === 'MATCHED' ? 'all' : 'MATCHED'));
        }}
      />

      {/* Statutory Tax Rate Table (toggleable) */}
      {showRatesTable && (
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <h2 className="card-title" style={{ margin: 0, fontSize: 15 }}>
              <Scale size={15} /> Biểu thuế suất khấu trừ tại nguồn theo Điều 5 Nghị định 117/2025/NĐ-CP (Hiệu lực 01/07/2025)
            </h2>
          </div>
          <div className="table-wrap" style={{ overflowX: 'auto', maxWidth: '100%' }}>
            <table className="ops-table" data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Nhóm ngành / Loại hình</th>
                  <th>Đối tượng cư trú</th>
                  <th className="right">GTGT (%)</th>
                  <th className="right">TNCN (%)</th>
                  <th className="right">Tổng khấu trừ (%)</th>
                  <th>Căn cứ &amp; Ví dụ áp dụng</th>
                </tr>
              </thead>
              <tbody>
                {rates.map((r) => (
                  <tr key={r.code}>
                    <td><strong>{r.labelVi}</strong></td>
                    <td>
                      <span className={`badge ${r.isNonResident ? 'warning' : 'info'}`}>
                        {r.residencyLabelVi}
                      </span>
                    </td>
                    <td className="right tnum">{r.vatRatePct.toFixed(1)}%</td>
                    <td className="right tnum">{r.pitRatePct.toFixed(1)}%</td>
                    <td className="right tnum"><strong>{r.totalRatePct.toFixed(1)}%</strong></td>
                    <td style={{ fontSize: 12.5 }}>
                      <div>{r.legalBasis}</div>
                      <div className="muted" style={{ fontSize: 11.5 }}>{r.examples}</div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Platform Breakdown Strip */}
      {Array.isArray(summary?.byPlatform) && summary.byPlatform.length > 0 && (
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(min(260px, 100%), 1fr))',
            gap: 12
          }}
        >
          {summary.byPlatform.map((bp) => (
            <div
              key={bp.platform}
              className="card"
              style={{ marginBottom: 0, padding: 14, display: 'grid', gap: 8 }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                <span
                  style={{
                    ...getPlatformPillStyle(bp.platform),
                    padding: '3px 10px',
                    borderRadius: 999,
                    fontSize: 12.5,
                    fontWeight: 700
                  }}
                >
                  {bp.platform}
                </span>
                <span className="muted tnum" style={{ fontSize: 12 }}>
                  {bp.batchCount} kỳ · {bp.ordersCount} đơn · Khớp {bp.matchRatePct}%
                </span>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 8, fontSize: 12.5 }}>
                <div>
                  <div className="muted" style={{ fontSize: 11 }}>Doanh thu GMV</div>
                  <strong className="tnum">{fmtMoney(bp.grossGmvVnd)}</strong>
                </div>
                <div>
                  <div className="muted" style={{ fontSize: 11 }}>Sàn khấu trừ NĐ 117</div>
                  <strong className="tnum" style={{ color: '#b45309' }}>{fmtMoney(bp.totalTaxWithheldVnd)}</strong>
                </div>
                <div>
                  <div className="muted" style={{ fontSize: 11 }}>Chênh lệch đối soát</div>
                  <strong className="tnum" style={{ color: bp.taxVarianceVnd === 0 ? '#059669' : '#dc2626' }}>
                    {bp.taxVarianceVnd > 0 ? `+${fmtMoney(bp.taxVarianceVnd)}` : fmtMoney(bp.taxVarianceVnd)}
                  </strong>
                </div>
                <div>
                  <div className="muted" style={{ fontSize: 11 }}>Lãi ròng sau thuế</div>
                  <strong className="tnum" style={{ color: '#00703c' }}>{fmtMoney(bp.netProfitAfterTaxVnd)}</strong>
                </div>
              </div>
            </div>
          ))}
        </div>
      )}

      {/* 2. Interactive Máy tính Thuế TMĐT NĐ 117/2025 */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div className="card-header" style={{ flexWrap: 'wrap', gap: 8 }}>
          <div>
            <h2 className="card-title" style={{ margin: 0, fontSize: 16 }}>
              <Calculator size={16} /> Máy tính Thuế TMĐT NĐ 117/2025 &amp; Điểm Hòa Vốn Thực Nhận
            </h2>
            <p className="muted" style={{ margin: '3px 0 0', fontSize: 12.5 }}>
              Nhập doanh thu, loại hình, giá vốn &amp; phí sàn để tính tức thì GTGT, TNCN sàn giữ hộ, lãi ròng thật sau thuế và điểm hòa vốn.
            </p>
          </div>
          <button
            type="button"
            className="btn primary sm"
            disabled={simBusy}
            onClick={handleServerSimulate}
          >
            <Calculator size={14} />
            <span>{simBusy ? 'Đang tính máy chủ...' : 'Xác thực trên Server'}</span>
          </button>
        </div>

        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(min(300px, 100%), 1fr))',
            gap: 16,
            alignItems: 'start'
          }}
        >
          {/* Left: Simulator Form */}
          <div style={{ display: 'grid', gap: 12, minWidth: 0 }}>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(150px, 100%), 1fr))', gap: 10 }}>
              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Sàn TMĐT</span>
                <select
                  className="input"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.platform}
                  onChange={(e) => {
                    const nextP = e.target.value;
                    setSimForm((prev) => ({
                      ...prev,
                      platform: nextP,
                      platformFeePct: PLATFORM_DEFAULT_FEE[nextP] ?? prev.platformFeePct
                    }));
                  }}
                >
                  <option value="Shopee">Shopee (mặc định 11,5%)</option>
                  <option value="TikTok Shop">TikTok Shop (mặc định 10,5%)</option>
                  <option value="Lazada">Lazada (mặc định 9,5%)</option>
                </select>
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Loại hình kinh doanh (NĐ 117)</span>
                <select
                  className="input"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.businessType}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, businessType: e.target.value }))}
                >
                  <option value="GOODS">Hàng hóa (GTGT 1,0% + TNCN 0,5%)</option>
                  <option value="MANUFACTURING_TRANSPORT">Sản xuất / Vận tải (GTGT 3,0% + TNCN 1,5%)</option>
                  <option value="SERVICES">Dịch vụ (GTGT 5,0% + TNCN 2,0%)</option>
                </select>
              </label>
            </div>

            <label
              style={{
                display: 'flex',
                alignItems: 'center',
                gap: 8,
                padding: '8px 10px',
                borderRadius: 8,
                background: '#f8fafc',
                border: '1px solid #e2e8f0',
                fontSize: 13,
                cursor: 'pointer'
              }}
            >
              <input
                type="checkbox"
                checked={simForm.isNonResident}
                onChange={(e) => setSimForm((prev) => ({ ...prev, isNonResident: e.target.checked }))}
              />
              <span>
                <strong>Cá nhân không cư trú</strong> (TNCN 1,0% hàng hóa · 2,0% SX/VT · 5,0% dịch vụ)
              </span>
            </label>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(150px, 100%), 1fr))', gap: 10 }}>
              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Doanh thu chịu thuế (VNĐ)</span>
                <input
                  type="number"
                  min={0}
                  step={100000}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.grossRevenueVnd}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, grossRevenueVnd: Number(e.target.value) }))}
                />
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Giá vốn COGS (VNĐ)</span>
                <input
                  type="number"
                  min={0}
                  step={100000}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.cogsVnd}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, cogsVnd: Number(e.target.value) }))}
                />
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Phí sàn tổng hợp (%)</span>
                <input
                  type="number"
                  min={0}
                  max={50}
                  step={0.5}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.platformFeePct}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, platformFeePct: Number(e.target.value) }))}
                />
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Chi phí Ads / KOC (VNĐ)</span>
                <input
                  type="number"
                  min={0}
                  step={100000}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.adsCostVnd}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, adsCostVnd: Number(e.target.value) }))}
                />
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Đóng gói &amp; Ship (VNĐ)</span>
                <input
                  type="number"
                  min={0}
                  step={100000}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.packagingAndShipVnd}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, packagingAndShipVnd: Number(e.target.value) }))}
                />
              </label>

              <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                <span>Tỷ lệ hoàn / hủy COD (%)</span>
                <input
                  type="number"
                  min={0}
                  max={60}
                  step={0.5}
                  className="input tnum"
                  style={{ fontSize: 15, minHeight: 38 }}
                  value={simForm.returnRatePct}
                  onChange={(e) => setSimForm((prev) => ({ ...prev, returnRatePct: Number(e.target.value) }))}
                />
              </label>
            </div>
          </div>

          {/* Right: Live Result Breakdown */}
          <div
            style={{
              display: 'grid',
              gap: 10,
              padding: 14,
              borderRadius: 12,
              background: '#f8fafc',
              border: '1px solid #e2e8f0',
              minWidth: 0
            }}
          >
            <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
              <strong style={{ fontSize: 13.5 }}>{activeSim.rateLabelVi}</strong>
              <span className="badge primary tnum">
                GTGT {activeSim.vatRatePct}% + TNCN {activeSim.pitRatePct}% = {activeSim.totalTaxRatePct}%
              </span>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(135px, 100%), 1fr))', gap: 8 }}>
              <div style={{ background: '#fff', border: '1px solid #e2e8f0', borderRadius: 8, padding: 10 }}>
                <div className="muted" style={{ fontSize: 11 }}>Thuế GTGT ({activeSim.vatRatePct}%)</div>
                <div className="tnum" style={{ fontSize: 16, fontWeight: 700, color: '#0369a1' }}>
                  {fmtMoney(activeSim.vatWithheldVnd)}
                </div>
              </div>
              <div style={{ background: '#fff', border: '1px solid #e2e8f0', borderRadius: 8, padding: 10 }}>
                <div className="muted" style={{ fontSize: 11 }}>Thuế TNCN ({activeSim.pitRatePct}%)</div>
                <div className="tnum" style={{ fontSize: 16, fontWeight: 700, color: '#b45309' }}>
                  {fmtMoney(activeSim.pitWithheldVnd)}
                </div>
              </div>
              <div style={{ background: '#fffbeb', border: '1px solid #fde68a', borderRadius: 8, padding: 10 }}>
                <div className="muted" style={{ fontSize: 11 }}>Tổng sàn giữ hộ NĐ 117</div>
                <div className="tnum" style={{ fontSize: 16, fontWeight: 800, color: '#b45309' }}>
                  {fmtMoney(activeSim.totalPlatformWithheldTaxVnd)}
                </div>
              </div>
              <div style={{ background: '#fff', border: '1px solid #e2e8f0', borderRadius: 8, padding: 10 }}>
                <div className="muted" style={{ fontSize: 11 }}>Phí sàn ({activeSim.platformFeePct}%)</div>
                <div className="tnum" style={{ fontSize: 16, fontWeight: 700 }}>
                  {fmtMoney(activeSim.platformFeeVnd)}
                </div>
              </div>
            </div>

            <div
              style={{
                display: 'grid',
                gridTemplateColumns: 'repeat(auto-fit, minmax(min(155px, 100%), 1fr))',
                gap: 8
              }}
            >
              <div
                style={{
                  background: activeSim.isProfitable ? '#ecfdf5' : '#fef2f2',
                  border: `1px solid ${activeSim.isProfitable ? '#a7f3d0' : '#fecaca'}`,
                  borderRadius: 10,
                  padding: 12
                }}
              >
                <div className="muted" style={{ fontSize: 11.5 }}>Lãi ròng thật sau thuế NĐ 117</div>
                <div
                  className="tnum"
                  style={{
                    fontSize: 20,
                    fontWeight: 800,
                    color: activeSim.isProfitable ? '#00703c' : '#dc2626',
                    marginTop: 2
                  }}
                >
                  {fmtMoney(activeSim.netProfitAfterTaxVnd)}
                </div>
                <div className="muted tnum" style={{ fontSize: 11.5 }}>
                  Biên ròng: <strong>{activeSim.netMarginPct}%</strong> · Tiền sàn về ví: {fmtMoney(activeSim.platformPayoutVnd)}
                </div>
              </div>

              <div style={{ background: '#fff', border: '1px solid #e2e8f0', borderRadius: 10, padding: 12 }}>
                <div className="muted" style={{ fontSize: 11.5 }}>Điểm hòa vốn doanh thu</div>
                <div className="tnum" style={{ fontSize: 18, fontWeight: 800, color: '#0f172a', marginTop: 2 }}>
                  {activeSim.breakEvenRevenueVnd > 0 ? fmtMoney(activeSim.breakEvenRevenueVnd) : 'Không đạt hòa vốn'}
                </div>
                <div className="muted tnum" style={{ fontSize: 11.5 }}>
                  Mục tiêu biên 15%: <strong>{activeSim.target15PctMarginRevenueVnd > 0 ? fmtMoney(activeSim.target15PctMarginRevenueVnd) : '—'}</strong>
                </div>
              </div>
            </div>

            {Array.isArray(activeSim.warnings) && activeSim.warnings.length > 0 && (
              <div style={{ display: 'grid', gap: 4 }}>
                {activeSim.warnings.map((w, i) => (
                  <div
                    key={i}
                    style={{
                      display: 'flex',
                      alignItems: 'flex-start',
                      gap: 6,
                      fontSize: 12,
                      color: '#475569',
                      background: '#fff',
                      padding: '6px 8px',
                      borderRadius: 6,
                      border: '1px solid #e2e8f0'
                    }}
                  >
                    <AlertTriangle size={14} style={{ flexShrink: 0, marginTop: 2, color: '#d97706' }} />
                    <span>{w}</span>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </div>

      {/* 3. Bảng Đối soát Chứng từ Khấu trừ Thuế NĐ 117 */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div className="card-header" style={{ flexWrap: 'wrap', gap: 8 }}>
          <div>
            <h2 className="card-title" style={{ margin: 0, fontSize: 16 }}>
              <FileCheck2 size={16} /> Bảng Đối soát Chứng từ Khấu trừ Thuế NĐ 117/2025 ({ledgers.length} kỳ quyết toán)
            </h2>
            <p className="muted" style={{ margin: '3px 0 0', fontSize: 12.5 }}>
              Chọn nhiều kỳ để dùng thanh <strong>Đối soát chứng từ hàng loạt</strong> phía dưới, hoặc mở <strong>Audit Diff</strong> để kiểm tra thay đổi từng trường.
            </p>
          </div>
        </div>

        {/* VinaSavedViewsBar */}
        <div style={{ marginBottom: 10 }}>
          <VinaSavedViewsBar
            appCode="dropshipopsvn"
            screenKey="nd117-tax-ledgers"
            currentFilters={savedViewsCurrentFilters}
            defaultViews={builtInSavedViews}
            onApplyView={handleApplySavedView}
            onResetFilters={handleResetFilters}
            allLabel="Tất cả kỳ"
            saveButtonLabel="Lưu bộ lọc"
          />
        </div>

        {/* VinaListToolbar */}
        <VinaListToolbar
          searchValue={q}
          onSearchChange={setQ}
          searchPlaceholder="Tìm mã kỳ, chứng từ CTKT-..., gian hàng Shopee/TikTok/Lazada..."
          filters={toolbarFilters}
          extra={
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, alignItems: 'center' }}>
              <select
                className="input"
                aria-label="Lọc theo kỳ kê khai"
                style={{ minHeight: 34, fontSize: 13, width: 'auto' }}
                value={period}
                onChange={(e) => setPeriod(e.target.value)}
              >
                <option value="all">Tất cả kỳ ({periods.length})</option>
                {periods.map((p) => (
                  <option key={p} value={p}>Kỳ {p}</option>
                ))}
              </select>
              <select
                className="input"
                aria-label="Lọc theo trạng thái đối soát"
                style={{ minHeight: 34, fontSize: 13, width: 'auto' }}
                value={status}
                onChange={(e) => setStatus(e.target.value)}
              >
                <option value="all">Mọi trạng thái</option>
                <option value="MATCHED">Đã khớp CTKT ({statusCounts.MATCHED ?? 0})</option>
                <option value="PENDING">Chờ đối soát ({statusCounts.PENDING ?? 0})</option>
                <option value="VARIANCE">Lệch khấu trừ ({statusCounts.VARIANCE ?? 0})</option>
                <option value="MISSING_CERT">Thiếu chứng từ ({statusCounts.MISSING_CERT ?? 0})</option>
              </select>
            </div>
          }
          primaryAction={{
            label: selectedIds.length > 0 ? `Đối soát (${selectedIds.length})` : 'Chọn các kỳ chưa khớp',
            icon: <CheckCircle2 size={14} />,
            onClick: () => {
              if (selectedIds.length > 0) {
                handleBatchReconcile();
              } else {
                const pendingIds = ledgers.filter((r) => r.reconcileStatus !== 'MATCHED').map((r) => r.id);
                if (pendingIds.length === 0) {
                  notify?.('Tất cả kỳ đang hiển thị đã được đối soát khớp chứng từ CTKT!', 'ok');
                } else {
                  setSelectedIds(pendingIds);
                  notify?.(`Đã chọn ${pendingIds.length} kỳ chưa đối soát — nhấn "Đối soát chứng từ hàng loạt" ở thanh phía dưới.`, 'ok');
                }
              }
            }
          }}
        />

        {/* Table */}
        {loading ? (
          <VinaSkeletonTable rows={6} columns={8} />
        ) : pagedLedgers.length === 0 ? (
          <VinaEmptyState
            title="Không tìm thấy kỳ đối soát NĐ 117 phù hợp"
            description="Thử xóa từ khóa tìm kiếm hoặc đặt lại bộ lọc sàn/trạng thái để xem toàn bộ kỳ quyết toán."
            action={{ label: 'Đặt lại bộ lọc', onClick: handleResetFilters }}
          />
        ) : (
          <>
            <div className="table-wrap" style={{ overflowX: 'auto', maxWidth: '100%' }}>
              <table className="ops-table" data-no-row-detail="true">
                <thead>
                  <tr>
                    <th style={{ width: 34 }}>
                      <input
                        type="checkbox"
                        aria-label="Chọn tất cả kỳ trên trang"
                        checked={allOnPageSelected}
                        onChange={toggleSelectPage}
                      />
                    </th>
                    <th>Mã kỳ &amp; Gian hàng</th>
                    <th>Sàn &amp; Thuế suất NĐ 117</th>
                    <th className="right">GMV &amp; Phí sàn</th>
                    <th className="right">Sàn khấu trừ (GTGT / TNCN)</th>
                    <th>Chứng từ CTKT</th>
                    <th className="right">Chênh lệch</th>
                    <th className="right">Lãi ròng sau thuế</th>
                    <th>Trạng thái</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLedgers.map((r) => {
                    const st = STATUS_META[r.reconcileStatus] || { label: r.reconcileStatus, badge: 'info' };
                    const checked = selectedIds.includes(r.id);
                    const hasCert = r.certificateNo && r.certificateNo !== 'Chưa cấp';
                    return (
                      <tr key={r.id} style={checked ? { background: '#f0fdf4' } : undefined}>
                        <td>
                          <input
                            type="checkbox"
                            aria-label={`Chọn kỳ ${r.settlementCode}`}
                            checked={checked}
                            onChange={() => toggleSelectRow(r.id)}
                          />
                        </td>
                        <td>
                          <div className="mono" style={{ fontWeight: 700, fontSize: 12.5 }}>{r.settlementCode}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            Kỳ <strong>{r.period}</strong> · {r.shopHandle} · {r.ordersCount} đơn
                          </div>
                        </td>
                        <td>
                          <span
                            style={{
                              ...getPlatformPillStyle(r.platform),
                              display: 'inline-block',
                              padding: '2px 8px',
                              borderRadius: 999,
                              fontSize: 11.5,
                              fontWeight: 700,
                              marginBottom: 3
                            }}
                          >
                            {r.platform}
                          </span>
                          <div style={{ fontSize: 11.5 }} className="muted tnum">
                            {r.businessTypeLabel} ({r.vatRatePct}% + {r.pitRatePct}% = <strong>{r.totalTaxRatePct}%</strong>)
                          </div>
                        </td>
                        <td className="right tnum">
                          <div style={{ fontWeight: 700 }}>{fmtMoney(r.grossGmvVnd)}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>Phí sàn: {fmtMoney(r.platformFeeVnd)}</div>
                        </td>
                        <td className="right tnum">
                          <div style={{ fontWeight: 700, color: '#b45309' }}>{fmtMoney(r.platformWithheldTotalVnd)}</div>
                          <div className="muted" style={{ fontSize: 11 }}>
                            GTGT {fmtMoney(r.platformWithheldVatVnd)} · TNCN {fmtMoney(r.platformWithheldPitVnd)}
                          </div>
                        </td>
                        <td>
                          {hasCert ? (
                            <span className="mono" style={{ fontSize: 12, fontWeight: 600, color: '#0f172a' }}>
                              {r.certificateNo}
                            </span>
                          ) : (
                            <span className="badge warning">Chưa cấp CTKT</span>
                          )}
                          {r.reconciledBy && (
                            <div className="muted" style={{ fontSize: 11 }}>
                              {r.reconciledBy} · {fmtDate(r.reconciledAtUtc)}
                            </div>
                          )}
                        </td>
                        <td className="right tnum">
                          <strong style={{ color: r.taxVarianceVnd === 0 ? '#059669' : '#dc2626' }}>
                            {r.taxVarianceVnd > 0 ? `+${fmtMoney(r.taxVarianceVnd)}` : fmtMoney(r.taxVarianceVnd)}
                          </strong>
                          {r.taxVarianceVnd !== 0 && (
                            <div className="muted" style={{ fontSize: 11 }}>
                              Chuẩn: {fmtMoney(r.expectedTaxTotalVnd)}
                            </div>
                          )}
                        </td>
                        <td className="right tnum">
                          <div style={{ fontWeight: 700, color: r.netProfitAfterTaxVnd >= 0 ? '#00703c' : '#dc2626' }}>
                            {fmtMoney(r.netProfitAfterTaxVnd)}
                          </div>
                          <div className="muted" style={{ fontSize: 11 }}>Biên {r.netMarginPct}%</div>
                        </td>
                        <td>
                          <span className={`badge ${st.badge}`}>{st.label}</span>
                        </td>
                        <td>
                          <div style={{ display: 'flex', gap: 6, flexWrap: 'nowrap' }}>
                            <button
                              type="button"
                              className={`btn ${r.reconcileStatus === 'MATCHED' ? 'ghost' : 'primary'} xs`}
                              onClick={() => openReconcileModal(r)}
                            >
                              <CheckCircle2 size={12} />
                              <span>{r.reconcileStatus === 'MATCHED' ? 'Cập nhật' : 'Đối soát'}</span>
                            </button>
                            <button
                              type="button"
                              className="btn ghost xs"
                              onClick={() => openAuditForRow(r)}
                              title="Xem lịch sử đối chiếu trước/sau (Audit Diff)"
                            >
                              <History size={12} />
                              <span>Audit</span>
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            {/* Pagination Footer */}
            <div
              style={{
                display: 'flex',
                flexWrap: 'wrap',
                justifyContent: 'space-between',
                alignItems: 'center',
                gap: 10,
                marginTop: 12,
                paddingTop: 10,
                borderTop: '1px solid #e2e8f0',
                fontSize: 12.5
              }}
            >
              <div className="muted tnum">
                Trang <strong>{safePage} / {totalPages}</strong> · Tổng <strong>{ledgers.length}</strong> kỳ quyết toán
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                <select
                  className="input"
                  aria-label="Số dòng mỗi trang"
                  style={{ padding: '4px 8px', fontSize: 12.5, width: 'auto' }}
                  value={pageSize}
                  onChange={(e) => {
                    setPageSize(Number(e.target.value));
                    setPage(1);
                  }}
                >
                  <option value={10}>10 dòng/trang</option>
                  <option value={15}>15 dòng/trang</option>
                  <option value={25}>25 dòng/trang</option>
                </select>
                <button
                  type="button"
                  className="btn ghost xs"
                  disabled={safePage <= 1}
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                >
                  Trước
                </button>
                <button
                  type="button"
                  className="btn ghost xs"
                  disabled={safePage >= totalPages}
                  onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                >
                  Sau
                </button>
              </div>
            </div>
          </>
        )}
      </div>

      {/* 4. VinaFloatingBulkBar */}
      <VinaFloatingBulkBar
        selectedCount={selectedIds.length}
        totalCount={ledgers.length}
        unitLabel="kỳ quyết toán"
        onSelectAll={() => setSelectedIds(ledgers.map((r) => r.id))}
        onClearSelection={() => setSelectedIds([])}
        actions={[
          {
            key: 'batch-reconcile',
            label: 'Đối soát chứng từ hàng loạt',
            variant: 'primary',
            loading: busyBatch,
            loadingLabel: 'Đang đối soát...',
            icon: <CheckCircle2 size={14} />,
            onClick: handleBatchReconcile
          },
          {
            key: 'export-selected',
            label: 'Xuất Excel kỳ đã chọn',
            onClick: async () => {
              const subset = ledgers.filter((r) => selectedIds.includes(r.id));
              try {
                await api.export.tableXlsx(exportRowsPayload(subset), 'DropshipOpsVN-ND117-Selected.xlsx');
                notify?.(`Đã xuất Excel cho ${subset.length} kỳ quyết toán đã chọn.`, 'ok');
              } catch (err) {
                notify?.(err?.message || 'Không xuất được Excel.', 'err');
              }
            }
          }
        ]}
      />

      {/* Single Reconcile Modal */}
      {reconcileTarget && (
        <div
          className="modal-backdrop"
          style={{
            position: 'fixed',
            inset: 0,
            background: 'rgba(15, 23, 42, 0.48)',
            display: 'grid',
            placeItems: 'center',
            zIndex: 90,
            padding: 12
          }}
          onClick={() => !reconcileBusy && setReconcileTarget(null)}
        >
          <form
            onSubmit={handleSubmitReconcile}
            onClick={(e) => e.stopPropagation()}
            style={{
              width: '100%',
              maxWidth: 'min(520px, calc(100vw - 24px))',
              maxHeight: '90dvh',
              overflowY: 'auto',
              background: '#fff',
              borderRadius: 14,
              padding: 18,
              boxShadow: '0 22px 48px -12px rgba(15, 23, 42, 0.25)',
              display: 'grid',
              gap: 12
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
              <div>
                <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, textTransform: 'uppercase' }}>
                  Đối soát Chứng từ Khấu trừ NĐ 117/2025
                </div>
                <h3 style={{ margin: '2px 0 0', fontSize: 16 }}>
                  {reconcileTarget.settlementCode} · {reconcileTarget.platform}
                </h3>
              </div>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() => setReconcileTarget(null)}
                aria-label="Đóng hộp thoại đối soát"
              >
                ✕
              </button>
            </div>

            <div style={{ background: '#f8fafc', border: '1px solid #e2e8f0', borderRadius: 8, padding: 10, fontSize: 12.5 }}>
              <div>Doanh thu chịu thuế: <strong className="tnum">{fmtMoney(reconcileTarget.grossGmvVnd)}</strong></div>
              <div>Thuế pháp định NĐ 117 ({reconcileTarget.totalTaxRatePct}%): <strong className="tnum">{fmtMoney(reconcileTarget.expectedTaxTotalVnd)}</strong> (GTGT {fmtMoney(reconcileTarget.expectedVatVnd)} + TNCN {fmtMoney(reconcileTarget.expectedPitVnd)})</div>
              <div>Sàn đã khấu trừ hiện tại: <strong className="tnum">{fmtMoney(reconcileTarget.platformWithheldTotalVnd)}</strong> · Chênh lệch: <strong className="tnum">{fmtMoney(reconcileTarget.taxVarianceVnd)}</strong></div>
            </div>

            <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
              <span>Mã chứng từ khấu trừ thuế điện tử (CTKT)</span>
              <input
                type="text"
                required
                className="input mono"
                style={{ fontSize: 15 }}
                value={reconcileForm.certificateNo}
                onChange={(e) => setReconcileForm((prev) => ({ ...prev, certificateNo: e.target.value }))}
              />
            </label>

            <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={reconcileForm.resolveVariance}
                onChange={(e) => setReconcileForm((prev) => ({ ...prev, resolveVariance: e.target.checked }))}
              />
              <span>Tự động chốt khớp đúng số thuế pháp định NĐ 117 (xử lý chênh lệch về 0đ)</span>
            </label>

            {!reconcileForm.resolveVariance && (
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                  <span>GTGT sàn khấu trừ thực tế (VNĐ)</span>
                  <input
                    type="number"
                    min={0}
                    className="input tnum"
                    style={{ fontSize: 15 }}
                    value={reconcileForm.actualWithheldVatVnd}
                    onChange={(e) => setReconcileForm((prev) => ({ ...prev, actualWithheldVatVnd: e.target.value }))}
                  />
                </label>
                <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
                  <span>TNCN sàn khấu trừ thực tế (VNĐ)</span>
                  <input
                    type="number"
                    min={0}
                    className="input tnum"
                    style={{ fontSize: 15 }}
                    value={reconcileForm.actualWithheldPitVnd}
                    onChange={(e) => setReconcileForm((prev) => ({ ...prev, actualWithheldPitVnd: e.target.value }))}
                  />
                </label>
              </div>
            )}

            <label style={{ display: 'grid', gap: 4, fontSize: 12.5, fontWeight: 600 }}>
              <span>Ghi chú đối soát (lưu nhật ký Audit Diff)</span>
              <textarea
                rows={3}
                className="input"
                style={{ fontSize: 15 }}
                value={reconcileForm.note}
                onChange={(e) => setReconcileForm((prev) => ({ ...prev, note: e.target.value }))}
              />
            </label>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              <button
                type="button"
                className="btn ghost sm"
                disabled={reconcileBusy}
                onClick={() => setReconcileTarget(null)}
              >
                Hủy
              </button>
              <button type="submit" className="btn primary sm" disabled={reconcileBusy}>
                <CheckCircle2 size={14} />
                <span>{reconcileBusy ? 'Đang lưu...' : 'Xác nhận Đối soát'}</span>
              </button>
            </div>
          </form>
        </div>
      )}

      {/* 5. VinaAuditDiffDrawer */}
      <VinaAuditDiffDrawer
        open={auditDrawer.open}
        onClose={() => setAuditDrawer((prev) => ({ ...prev, open: false }))}
        title={auditDrawer.title}
        subtitle={auditDrawer.subtitle}
        entries={auditDrawer.entries}
        fieldLabels={AUDIT_FIELD_LABELS}
        initialChangedOnly={false}
      />
    </div>
  );
}
