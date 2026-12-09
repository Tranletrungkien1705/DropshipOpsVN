import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon, { getStepActionIcon } from '../components/Icons';
import KpiCard from '../components/KpiCard';
import PaginationBar from '../components/PaginationBar';
import { api, fmtDate, fmtMoney } from '../api/client';
import { useVinaPageExport } from '../vinacore-ui';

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

const ACTION_TYPE_OPTIONS = [
  { value: 'SOURCING_SCAN', label: 'SOURCING_SCAN — Săn nguồn & Landed Cost' },
  { value: 'COD_RISK_GATE', label: 'COD_RISK_GATE — Chống bom COD & ZNS' },
  { value: 'CUSTOMS_CO_CHECK', label: 'CUSTOMS_CO_CHECK — Chính ngạch C/O Form E & NĐ 43' },
  { value: 'PO_REORDER', label: 'PO_REORDER — Cảnh báo tồn & Đặt xưởng PO' },
  { value: 'VIDEO_CONTENT', label: 'VIDEO_CONTENT — Kịch bản & Video 9:16' },
  { value: 'TAX_INVOICE', label: 'TAX_INVOICE — Thuế 2026 & HĐĐT NĐ 70' },
  { value: 'WARRANTY_CSKH', label: 'WARRANTY_CSKH — Bảo hành, Tem QR & Hậu mãi' },
  { value: 'CHECK_KPI', label: 'CHECK_KPI — Kiểm định ngưỡng biên lãi & SLA' }
];

const MONTHLY_ORDER_PRESETS = [50, 150, 300, 1000];

function createEmptyStep(order = 1) {
  return {
    stepOrder: order,
    title: '',
    ownerRole: 'Vận hành',
    actionType: 'CHECK_KPI',
    ruleHint: '',
    slaHours: 4
  };
}

function createEmptyForm(defaultSku = 'OFF-LIGHTBAR-PRO') {
  return {
    code: '',
    name: '',
    triggerEvent: 'Khi phát sinh đơn / SKU mới',
    channel: 'TikTok Shop Affiliate',
    targetSkuCode: defaultSku,
    defaultMonthlyOrders: 200,
    thresholdRule: 'Biên ròng >= 15%; Điểm rủi ro COD <= 60',
    description: '',
    isActive: true,
    steps: [
      {
        stepOrder: 1,
        title: 'Kiểm định SKU, Landed Cost & Biên ròng',
        ownerRole: 'Sourcing',
        actionType: 'SOURCING_SCAN',
        ruleHint: 'Biên ròng >= 15%, Trust >= 4.7★',
        slaHours: 4
      },
      {
        stepOrder: 2,
        title: 'Chấm điểm rủi ro COD & Đối soát thuế',
        ownerRole: 'Vận hành',
        actionType: 'COD_RISK_GATE',
        ruleHint: 'RiskScore > 60 => Đẩy ZNS đổi VietQR',
        slaHours: 2
      }
    ]
  };
}

function statusTagTone(tag = '') {
  const s = String(tag).toLowerCase();
  if (s.includes('bẫy') || s.includes('lỗ') || s.includes('dừng') || s.includes('warning')) return 'danger';
  if (s.includes('cần') || s.includes('zns') || s.includes('theo dõi') || s.includes('combo')) return 'warning';
  if (s.includes('đạt') || s.includes('an toàn') || s.includes('lãi') || s.includes('hoàn tất') || s.includes('đủ') || s.includes('success')) return 'success';
  return 'primary';
}

function verdictTone(verdict = '') {
  const s = String(verdict).toUpperCase();
  if (s.includes('NÊN LÀM')) return 'success';
  if (s.includes('LOẠI')) return 'danger';
  return 'warning';
}

export default function WorkflowBuilderPage({ offers = [], notify, onNavigate }) {
  const [workflows, setWorkflows] = useState([]);
  const [recentLogs, setRecentLogs] = useState([]);
  const [fallbackOffers, setFallbackOffers] = useState([]);
  const [selectedId, setSelectedId] = useState(null);

  const [loading, setLoading] = useState(true);
  const [warmingUp, setWarmingUp] = useState(false);
  const [warmupAttempt, setWarmupAttempt] = useState(0);
  const [error, setError] = useState('');

  // Live Runner state
  const [runSku, setRunSku] = useState('OFF-LIGHTBAR-PRO');
  const [runOrders, setRunOrders] = useState(200);
  const [runMode, setRunMode] = useState('retail');
  const [runChannel, setRunChannel] = useState('tiktok_affiliate');
  const [runReturnRate, setRunReturnRate] = useState(12);
  const [running, setRunning] = useState(false);
  const [runResult, setRunResult] = useState(null);
  const [inspectedLog, setInspectedLog] = useState(null);

  // Create/Edit modal state
  const [modalOpen, setModalOpen] = useState(false);
  const [editingWorkflow, setEditingWorkflow] = useState(null);
  const [form, setForm] = useState(() => createEmptyForm());
  const [saving, setSaving] = useState(false);

  // Delete confirm modal state
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [deleting, setDeleting] = useState(false);
  const modalBackdropDownRef = useRef(false);
  const deleteBackdropDownRef = useRef(false);

  // Search filter in left list & logs pagination
  const [listFilter, setListFilter] = useState('');
  const [logsPage, setLogsPage] = useState(1);
  const [logsPageSize, setLogsPageSize] = useState(10);

  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  const timerRef = useRef(null);
  const workflowsAbortRef = useRef(null);
  const cancelledRef = useRef(false);

  const skuCatalog = useMemo(() => {
    return Array.isArray(offers) && offers.length > 0 ? offers : fallbackOffers;
  }, [offers, fallbackOffers]);

  const loadWorkflows = useCallback(async (attempt = 1, manual = false, transientAttempt = 0) => {
    if (cancelledRef.current) return;
    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    if (workflowsAbortRef.current) {
      workflowsAbortRef.current.abort();
    }
    const controller = new AbortController();
    workflowsAbortRef.current = controller;

    if (attempt === 1 && transientAttempt === 0) {
      setLoading(true);
      setError('');
    }

    try {
      const res = await api.getWorkflows({ signal: controller.signal });
      if (cancelledRef.current || controller.signal.aborted) return;

      if (res?.warmingUp === true) {
        setWarmingUp(true);
        setWarmupAttempt(attempt);
        setLoading(false);

        if (attempt < MAX_WARMUP_ATTEMPTS) {
          timerRef.current = setTimeout(() => {
            loadWorkflows(attempt + 1, false, 0);
          }, WARMUP_RETRY_MS);
        } else {
          const msg = res?.lastError || 'Cơ sở dữ liệu khởi tạo quá thời gian chờ. Vui lòng thử lại.';
          setError(msg);
          notifyRef.current?.(msg, 'err');
        }
        return;
      }

      const list = Array.isArray(res?.workflows) ? res.workflows : [];
      const logs = Array.isArray(res?.recentLogs) ? res.recentLogs : [];
      setWorkflows(list);
      setRecentLogs(logs);
      setWarmingUp(false);
      setWarmupAttempt(0);
      setError('');
      setLoading(false);

      setSelectedId((prev) => {
        if (prev && list.some((w) => w.id === prev)) return prev;
        return list[0]?.id ?? null;
      });

      if (manual) {
        notifyRef.current?.(`Đã đồng bộ ${list.length} quy trình Dropshipping.`, 'ok');
      }
    } catch (err) {
      if (cancelledRef.current || controller.signal.aborted || err?.name === 'AbortError') return;
      if (isTransientColdStartError(err) && transientAttempt < MAX_TRANSIENT_RETRIES) {
        setWarmingUp(true);
        setWarmupAttempt(transientAttempt + 1);
        setLoading(false);
        timerRef.current = setTimeout(() => {
          loadWorkflows(attempt, manual, transientAttempt + 1);
        }, WARMUP_RETRY_MS);
        return;
      }
      setLoading(false);
      setWarmingUp(false);
      const msg = err?.message || 'Không tải được danh sách quy trình.';
      setError(msg);
      if (manual) {
        notifyRef.current?.(msg, 'err');
      }
    }
  }, []);

  useEffect(() => {
    cancelledRef.current = false;
    loadWorkflows(1, false, 0);
    return () => {
      cancelledRef.current = true;
      if (workflowsAbortRef.current) workflowsAbortRef.current.abort();
      if (timerRef.current) clearTimeout(timerRef.current);
    };
  }, [loadWorkflows]);

  // Ensure SKU picker still has all 120 SKUs if parent didn't pass offers
  useEffect(() => {
    if (Array.isArray(offers) && offers.length > 0) return;
    let cancelled = false;
    let retryTimer = null;
    const controller = new AbortController();

    async function loadFallbackOffers(transientAttempt = 0) {
      if (cancelled || controller.signal.aborted) return;
      try {
        const res = await api.getSourcingSuppliers({ pageSize: 150 }, { signal: controller.signal });
        if (cancelled || controller.signal.aborted) return;
        if (res?.warmingUp) {
          if (transientAttempt < MAX_TRANSIENT_RETRIES) {
            retryTimer = setTimeout(() => loadFallbackOffers(transientAttempt + 1), WARMUP_RETRY_MS);
          }
          return;
        }
        const items = Array.isArray(res?.items)
          ? res.items
          : (Array.isArray(res?.offers) ? res.offers : []);
        if (items.length > 0) setFallbackOffers(items);
      } catch (err) {
        if (cancelled || controller.signal.aborted || err?.name === 'AbortError') return;
        if (isTransientColdStartError(err) && transientAttempt < MAX_TRANSIENT_RETRIES) {
          retryTimer = setTimeout(() => loadFallbackOffers(transientAttempt + 1), WARMUP_RETRY_MS);
        }
      }
    }

    loadFallbackOffers(0);
    return () => {
      cancelled = true;
      controller.abort();
      if (retryTimer) clearTimeout(retryTimer);
    };
  }, [offers]);

  const selectedWorkflow = useMemo(
    () => workflows.find((w) => w.id === selectedId) || workflows[0] || null,
    [workflows, selectedId]
  );

  // Sync runner defaults when selected workflow changes
  useEffect(() => {
    if (!selectedWorkflow) return;
    setRunSku(selectedWorkflow.targetSkuCode || skuCatalog[0]?.skuCode || 'OFF-LIGHTBAR-PRO');
    setRunOrders(selectedWorkflow.defaultMonthlyOrders || 200);
    setRunMode(selectedWorkflow.code === 'DS-WF-03' ? 'bulk' : 'retail');
    setRunChannel(
      String(selectedWorkflow.channel || '').toLowerCase().includes('ads')
        ? 'ads_landing'
        : 'tiktok_affiliate'
    );
    setRunResult(null);
  }, [selectedWorkflow?.id]);

  const activeCount = useMemo(
    () => workflows.filter((w) => w.isActive).length,
    [workflows]
  );

  const totalRuns = useMemo(
    () => workflows.reduce((acc, w) => acc + Number(w.totalRuns || 0), 0),
    [workflows]
  );

  const filteredWorkflows = useMemo(() => {
    const q = listFilter.trim().toLowerCase();
    if (!q) return workflows;
    return workflows.filter((w) =>
      String(w.code || '').toLowerCase().includes(q) ||
      String(w.name || '').toLowerCase().includes(q) ||
      String(w.channel || '').toLowerCase().includes(q) ||
      String(w.targetSkuCode || '').toLowerCase().includes(q)
    );
  }, [workflows, listFilter]);

  const handleToggle = async (wf, e) => {
    if (e) e.stopPropagation();
    try {
      const updated = await api.toggleWorkflow(wf.id);
      setWorkflows((prev) => prev.map((item) => (item.id === updated.id ? updated : item)));
      notifyRef.current?.(
        `${updated.code} đã ${updated.isActive ? 'kích hoạt' : 'tạm dừng'}.`,
        'ok'
      );
    } catch (err) {
      notifyRef.current?.(err?.message || 'Không đổi được trạng thái quy trình.', 'err');
    }
  };

  const openCreateModal = () => {
    setEditingWorkflow(null);
    setForm(createEmptyForm(skuCatalog[0]?.skuCode || 'OFF-LIGHTBAR-PRO'));
    setModalOpen(true);
  };

  const openEditModal = (wf, e) => {
    if (e) e.stopPropagation();
    setEditingWorkflow(wf);
    const steps = Array.isArray(wf.steps) && wf.steps.length > 0
      ? wf.steps.map((s, idx) => ({
          stepOrder: idx + 1,
          title: s.title || '',
          ownerRole: s.ownerRole || 'Vận hành',
          actionType: s.actionType || 'CHECK_KPI',
          ruleHint: s.ruleHint || '',
          slaHours: Number(s.slaHours ?? 4)
        }))
      : [createEmptyStep(1)];

    setForm({
      code: wf.code || '',
      name: wf.name || '',
      triggerEvent: wf.triggerEvent || '',
      channel: wf.channel || '',
      targetSkuCode: wf.targetSkuCode || 'OFF-LIGHTBAR-PRO',
      defaultMonthlyOrders: Number(wf.defaultMonthlyOrders || 200),
      thresholdRule: wf.thresholdRule || '',
      description: wf.description || '',
      isActive: Boolean(wf.isActive),
      steps
    });
    setModalOpen(true);
  };

  const handleSaveModal = async (e) => {
    e.preventDefault();
    if (!form.name.trim()) {
      notifyRef.current?.('Vui lòng nhập tên quy trình Dropshipping.', 'err');
      return;
    }
    if (!form.triggerEvent.trim() || !form.channel.trim()) {
      notifyRef.current?.('Vui lòng nhập Sự kiện kích hoạt và Kênh áp dụng.', 'err');
      return;
    }

    const cleanSteps = form.steps
      .filter((s) => s.title.trim())
      .map((s, idx) => ({
        stepOrder: idx + 1,
        title: s.title.trim(),
        ownerRole: s.ownerRole.trim() || 'Vận hành',
        actionType: s.actionType.trim() || 'CHECK_KPI',
        ruleHint: s.ruleHint.trim(),
        slaHours: Math.max(0, Math.min(720, Number(s.slaHours || 0)))
      }));

    if (cleanSteps.length === 0) {
      notifyRef.current?.('Quy trình cần ít nhất 1 bước có tiêu đề.', 'err');
      return;
    }

    const payload = {
      code: form.code.trim() || null,
      name: form.name.trim(),
      triggerEvent: form.triggerEvent.trim(),
      channel: form.channel.trim(),
      targetSkuCode: form.targetSkuCode.trim() || 'OFF-LIGHTBAR-PRO',
      defaultMonthlyOrders: Math.max(1, Math.min(100000, Number(form.defaultMonthlyOrders || 200))),
      thresholdRule: form.thresholdRule.trim(),
      description: form.description.trim(),
      isActive: Boolean(form.isActive),
      steps: cleanSteps
    };

    setSaving(true);
    try {
      if (editingWorkflow) {
        const updated = await api.updateWorkflow(editingWorkflow.id, payload);
        setWorkflows((prev) => prev.map((w) => (w.id === updated.id ? updated : w)));
        setSelectedId(updated.id);
        notifyRef.current?.(`Đã cập nhật quy trình ${updated.code}.`, 'ok');
      } else {
        const created = await api.createWorkflow(payload);
        setWorkflows((prev) => [...prev, created]);
        setSelectedId(created.id);
        notifyRef.current?.(`Đã tạo quy trình mới ${created.code}.`, 'ok');
      }
      setModalOpen(false);
    } catch (err) {
      notifyRef.current?.(err?.message || 'Lưu quy trình thất bại.', 'err');
    } finally {
      setSaving(false);
    }
  };

  const handleConfirmDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await api.deleteWorkflow(deleteTarget.id);
      setWorkflows((prev) => {
        const next = prev.filter((w) => w.id !== deleteTarget.id);
        if (selectedId === deleteTarget.id) {
          setSelectedId(next[0]?.id ?? null);
        }
        return next;
      });
      notifyRef.current?.(`Đã xóa quy trình ${deleteTarget.code}.`, 'ok');
      setDeleteTarget(null);
    } catch (err) {
      notifyRef.current?.(err?.message || 'Xóa quy trình thất bại.', 'err');
    } finally {
      setDeleting(false);
    }
  };

  const handleRunWorkflow = async () => {
    if (!selectedWorkflow) return;
    setRunning(true);
    try {
      const payload = {
        skuCode: runSku,
        monthlyOrders: Math.max(1, Math.min(100000, Number(runOrders || 200))),
        mode: runMode,
        channel: runChannel,
        returnRatePct: Math.max(0, Math.min(50, Number(runReturnRate || 0)))
      };
      const res = await api.runWorkflow(selectedWorkflow.id, payload);
      setRunResult(res);
      setInspectedLog(null);

      if (res?.workflow) {
        setWorkflows((prev) => prev.map((w) => (w.id === res.workflow.id ? res.workflow : w)));
      }
      if (res?.runLog) {
        setRecentLogs((prev) => [res.runLog, ...prev].slice(0, 20));
        setLogsPage(1);
      }
      notifyRef.current?.(
        `Đã chạy ${selectedWorkflow.code} trên ${res?.runLog?.skuCode || runSku} (${res?.verdict || 'Hoàn tất'}).`,
        'ok'
      );
    } catch (err) {
      notifyRef.current?.(err?.message || 'Thực thi quy trình thất bại.', 'err');
    } finally {
      setRunning(false);
    }
  };

  // Dynamic Step Editor helpers
  const updateStepField = (idx, field, val) => {
    setForm((prev) => ({
      ...prev,
      steps: prev.steps.map((s, i) => (i === idx ? { ...s, [field]: val } : s))
    }));
  };

  const moveStep = (idx, dir) => {
    setForm((prev) => {
      const target = idx + dir;
      if (target < 0 || target >= prev.steps.length) return prev;
      const next = [...prev.steps];
      const temp = next[idx];
      next[idx] = next[target];
      next[target] = temp;
      return {
        ...prev,
        steps: next.map((s, i) => ({ ...s, stepOrder: i + 1 }))
      };
    });
  };

  const addStep = () => {
    setForm((prev) => ({
      ...prev,
      steps: [...prev.steps, createEmptyStep(prev.steps.length + 1)]
    }));
  };

  const removeStep = (idx) => {
    setForm((prev) => {
      if (prev.steps.length <= 1) return prev;
      return {
        ...prev,
        steps: prev.steps
          .filter((_, i) => i !== idx)
          .map((s, i) => ({ ...s, stepOrder: i + 1 }))
      };
    });
  };

  const activeTrace = inspectedLog
    ? inspectedLog.stepTrace || []
    : (runResult?.runLog?.stepTrace || []);

  useVinaPageExport(() => {
    const buildPayload = () => ({
      title: 'Studio Quy trình Tự động Dropshipping',
      subtitle: `Tổng ${filteredWorkflows.length} luồng cấu hình (${activeCount} đang bật · ${totalRuns} lượt chạy)`,
      sheetName: 'WorkflowDropship',
      fileName: 'DropshipOpsVN-Workflow-Studio',
      columns: ['Mã', 'Tên quy trình', 'Kênh', 'SKU mục tiêu', 'Sự kiện kích hoạt', 'Ngưỡng', 'Số bước', 'Lượt chạy', 'Trạng thái'],
      rows: filteredWorkflows.map((wf) => [
        wf.code || '—',
        wf.name || '—',
        wf.channel || '—',
        wf.targetSkuCode || '—',
        wf.triggerEvent || '—',
        wf.thresholdRule || '—',
        String(wf.steps?.length || 0),
        String(wf.totalRuns || 0),
        wf.isActive ? 'Đang bật' : 'Tạm dừng'
      ])
    });
    return {
      title: 'Studio Quy trình Dropshipping',
      onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-Workflow-Studio.xlsx'),
      onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-Workflow-Studio.pdf')
    };
  }, [filteredWorkflows, activeCount, totalRuns]);

  return (
    <div>
      <style>{`
        .wf-studio-layout {
          display: grid;
          grid-template-columns: 340px minmax(0, 1fr);
          gap: 16px;
          align-items: start;
        }
        @media (max-width: 1080px) {
          .wf-studio-layout {
            grid-template-columns: 1fr;
          }
        }
        .wf-list-item {
          border: 1px solid var(--border);
          border-radius: var(--radius);
          padding: 11px 12px;
          background: var(--surface);
          cursor: pointer;
          transition: border-color .14s, background .14s, box-shadow .14s;
          display: flex;
          flex-direction: column;
          gap: 7px;
        }
        .wf-list-item:hover {
          border-color: var(--brand-border);
          background: var(--surface-subtle);
        }
        .wf-list-item.active {
          border-color: var(--brand);
          background: var(--brand-soft);
          box-shadow: inset 3px 0 0 var(--brand);
        }
        .wf-switch {
          position: relative;
          display: inline-flex;
          align-items: center;
          width: 36px;
          height: 20px;
          border-radius: 999px;
          border: 1px solid var(--border-strong);
          background: #cbd5e1;
          cursor: pointer;
          padding: 2px;
          transition: background .15s, border-color .15s;
          flex-shrink: 0;
        }
        .wf-switch.on {
          background: var(--brand);
          border-color: var(--brand);
        }
        .wf-switch-knob {
          width: 14px;
          height: 14px;
          border-radius: 50%;
          background: #fff;
          transform: translateX(0);
          transition: transform .15s;
          box-shadow: 0 1px 2px rgba(0,0,0,0.2);
        }
        .wf-switch.on .wf-switch-knob {
          transform: translateX(16px);
        }
      `}</style>

      {/* Header */}
      <div className="view-header">
        <div>
          <h1 className="view-title">
            <Icon name="gitBranch" size={21} />
            <span>Studio Cấu hình Workflow Dropshipping</span>
            <span className="badge primary">100% Public</span>
          </h1>
          <p className="view-subtitle">
            Tạo mới, tùy biến từng bước vận hành, bật/tắt tự động hóa và chạy thử trực tiếp trên 120 SKU để đo P&amp;L thực.
          </p>
        </div>

        <div className="row" style={{ gap: 8 }}>
          {typeof onNavigate === 'function' && (
            <button
              type="button"
              className="btn ghost sm"
              onClick={() => onNavigate('sourcing', 'suppliers')}
            >
              <Icon name="store" size={14} />
              <span>Xem 120 SKU nguồn</span>
            </button>
          )}
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => loadWorkflows(1, true)}
            disabled={loading}
          >
            <Icon name="refresh" size={14} />
            <span>Làm mới</span>
          </button>
          <button type="button" className="btn" onClick={openCreateModal}>
            <Icon name="plus" size={15} />
            <span>+ Tạo Workflow Dropshipping mới</span>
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
            padding: '11px 16px'
          }}
        >
          <div className="row" style={{ gap: 9 }}>
            <Icon name="clock" size={17} />
            <div>
              <strong>Đang khởi tạo Studio Workflow Dropshipping...</strong>
              <span className="muted" style={{ marginLeft: 8, color: 'var(--warn)' }}>
                Tự động tải lại sau 2,5 giây (lần thử {warmupAttempt}/{MAX_WARMUP_ATTEMPTS})
              </span>
            </div>
          </div>
          <button type="button" className="btn ghost xs" onClick={() => loadWorkflows(1, true)}>
            Thử ngay
          </button>
        </div>
      )}

      {/* Error Banner */}
      {error && !warmingUp && (
        <div className="login-error-alert" style={{ marginBottom: 14, justifyContent: 'space-between' }}>
          <span className="row" style={{ gap: 8 }}>
            <Icon name="alertTriangle" size={16} />
            <span>{error}</span>
          </span>
          <button type="button" className="btn ghost xs" onClick={() => loadWorkflows(1, true)}>
            Tải lại
          </button>
        </div>
      )}

      {/* Top KPI Bar */}
      <div className="kpi-grid">
        <KpiCard
          label="Tổng luồng cấu hình"
          value={workflows.length}
          sub="Bao gồm 6 luồng chuẩn + tùy biến"
          iconName="gitBranch"
          tone="brand"
        />
        <KpiCard
          label="Đang kích hoạt"
          value={activeCount}
          sub={`${workflows.length - activeCount} luồng đang tạm dừng`}
          delta={workflows.length > 0 ? `${Math.round((activeCount * 100) / workflows.length)}%` : '0%'}
          iconName="checkCircle"
          tone="ok"
        />
        <KpiCard
          label="Tổng lượt chạy live"
          value={totalRuns}
          sub={`${recentLogs.length} nhật ký gần nhất`}
          iconName="play"
          tone="info"
        />
        <KpiCard
          label="Trạng thái công khai 100%"
          value="Mở toàn phần"
          sub="Không cần đăng nhập · Chạy mọi SKU"
          delta="Live Engine"
          iconName="globe"
          tone="brand"
        />
      </div>

      {/* 2-Column Studio Workspace */}
      <div className="wf-studio-layout">
        {/* Left Column (340px): Workflow List */}
        <aside className="card" style={{ padding: 14, marginBottom: 0 }}>
          <div className="card-header" style={{ marginBottom: 10, paddingBottom: 8 }}>
            <h2 className="card-title" style={{ fontSize: 14 }}>
              <Icon name="layers" size={16} />
              <span>Danh sách Luồng ({filteredWorkflows.length})</span>
            </h2>
            <button type="button" className="btn xs" onClick={openCreateModal}>
              <Icon name="plus" size={12} />
              <span>Mới</span>
            </button>
          </div>

          <div className="input-icon-wrap" style={{ marginBottom: 10 }}>
            <Icon name="search" size={14} className="input-icon-left" />
            <input
              type="text"
              placeholder="Lọc mã, tên, kênh hoặc SKU..."
              value={listFilter}
              onChange={(e) => setListFilter(e.target.value)}
              style={{ paddingLeft: 30, fontSize: 12.5 }}
            />
          </div>

          {loading && workflows.length === 0 ? (
            <div className="muted" style={{ padding: 14 }}>Đang tải danh sách Workflow...</div>
          ) : filteredWorkflows.length === 0 ? (
            <div className="muted" style={{ padding: 14 }}>
              Không có Workflow phù hợp bộ lọc.
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 9 }}>
              {filteredWorkflows.map((wf) => {
                const isSelected = selectedWorkflow?.id === wf.id;
                return (
                  <div
                    key={wf.id}
                    role="button"
                    tabIndex={0}
                    onClick={() => setSelectedId(wf.id)}
                    onKeyDown={(e) => {
                      if (e.key === 'Enter' || e.key === ' ') {
                        e.preventDefault();
                        setSelectedId(wf.id);
                      }
                    }}
                    className={`wf-list-item ${isSelected ? 'active' : ''}`}
                  >
                    <div className="row" style={{ justifyContent: 'space-between', alignItems: 'center' }}>
                      <div className="row" style={{ gap: 6 }}>
                        <span className="badge primary mono">{wf.code}</span>
                        <span className={`badge ${wf.isActive ? 'success' : 'secondary'}`}>
                          {wf.isActive ? 'Đang bật' : 'Tạm dừng'}
                        </span>
                      </div>

                      <button
                        type="button"
                        role="switch"
                        aria-checked={wf.isActive}
                        aria-label={`Bật hoặc tắt ${wf.code}`}
                        className={`wf-switch ${wf.isActive ? 'on' : ''}`}
                        onClick={(e) => handleToggle(wf, e)}
                        title={wf.isActive ? 'Nhấn để tạm dừng' : 'Nhấn để kích hoạt'}
                      >
                        <span className="wf-switch-knob" />
                      </button>
                    </div>

                    <div style={{ fontWeight: 700, fontSize: 13, color: 'var(--text)', lineHeight: 1.35 }}>
                      {wf.name}
                    </div>

                    <div className="row" style={{ gap: 5 }}>
                      <span className="badge info" style={{ fontSize: 10.8 }}>{wf.channel}</span>
                      <span className="badge secondary mono" style={{ fontSize: 10.8 }}>{wf.targetSkuCode}</span>
                    </div>

                    <div className="muted" style={{ fontSize: 11.5 }}>
                      Kích hoạt: {wf.triggerEvent}
                    </div>

                    <div
                      className="row"
                      style={{
                        justifyContent: 'space-between',
                        paddingTop: 6,
                        borderTop: '1px solid #f1f5f9',
                        fontSize: 11.5
                      }}
                    >
                      <span className="muted tnum">
                        <strong>{wf.steps?.length || 0}</strong> bước · <strong>{wf.totalRuns || 0}</strong> lượt chạy
                      </span>
                      <div className="row" style={{ gap: 4 }}>
                        <button
                          type="button"
                          className="btn ghost xs"
                          onClick={(e) => openEditModal(wf, e)}
                          title="Sửa quy trình"
                        >
                          <Icon name="edit" size={12} />
                          <span>Sửa</span>
                        </button>
                        <button
                          type="button"
                          className="btn danger-ghost xs"
                          onClick={(e) => {
                            e.stopPropagation();
                            setDeleteTarget(wf);
                          }}
                          title="Xóa quy trình"
                        >
                          <Icon name="trash" size={12} />
                        </button>
                      </div>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </aside>

        {/* Right Column: Selected Workflow Workbench */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16, minWidth: 0 }}>
          {!selectedWorkflow ? (
            <div className="card">
              <div className="muted" style={{ padding: 20, textAlign: 'center' }}>
                Chọn một quy trình bên trái hoặc bấm &ldquo;+ Tạo Workflow Dropshipping mới&rdquo; để bắt đầu.
              </div>
            </div>
          ) : (
            <>
              {/* Section 1: Visual Step Pipeline Diagram */}
              <section className="card" style={{ marginBottom: 0 }}>
                <div className="card-header">
                  <div style={{ minWidth: 0, flex: 1 }}>
                    <div className="row" style={{ gap: 8, marginBottom: 4 }}>
                      <span className="badge primary mono">{selectedWorkflow.code}</span>
                      <span className={`badge ${selectedWorkflow.isActive ? 'success' : 'secondary'}`}>
                        {selectedWorkflow.isActive ? 'Đang kích hoạt' : 'Tạm dừng'}
                      </span>
                      <span className="badge info">{selectedWorkflow.channel}</span>
                      <span className="muted tnum" style={{ fontSize: 12 }}>
                        {selectedWorkflow.totalRuns || 0} lượt chạy · Cập nhật {fmtDate(selectedWorkflow.lastRunAtUtc || selectedWorkflow.updatedAtUtc)}
                      </span>
                    </div>
                    <h2 className="card-title" style={{ fontSize: 16 }}>{selectedWorkflow.name}</h2>
                    {selectedWorkflow.description && (
                      <p className="muted" style={{ margin: '4px 0 0', fontSize: 12.5 }}>
                        {selectedWorkflow.description}
                      </p>
                    )}
                  </div>

                  <div className="row" style={{ gap: 6, flexShrink: 0 }}>
                    <button
                      type="button"
                      className="btn ghost sm"
                      onClick={(e) => handleToggle(selectedWorkflow, e)}
                    >
                      <Icon name="power" size={14} />
                      <span>{selectedWorkflow.isActive ? 'Tạm dừng' : 'Kích hoạt'}</span>
                    </button>
                    <button
                      type="button"
                      className="btn sm"
                      onClick={(e) => openEditModal(selectedWorkflow, e)}
                    >
                      <Icon name="sliders" size={14} />
                      <span>Sửa cấu hình &amp; Bước</span>
                    </button>
                  </div>
                </div>

                {/* Metadata strip */}
                <div className="econ-bar" style={{ marginBottom: 12 }}>
                  <div className="econ-bar-item">
                    <span className="econ-bar-label">Sự kiện kích hoạt</span>
                    <span style={{ fontWeight: 600, fontSize: 12.5 }}>{selectedWorkflow.triggerEvent}</span>
                  </div>
                  <div className="econ-bar-item">
                    <span className="econ-bar-label">SKU mặc định &amp; Quy mô</span>
                    <span className="mono tnum" style={{ fontWeight: 700, fontSize: 12.5 }}>
                      {selectedWorkflow.targetSkuCode} · {selectedWorkflow.defaultMonthlyOrders} đơn/tháng
                    </span>
                  </div>
                  <div className="econ-bar-item">
                    <span className="econ-bar-label">Ngưỡng kiểm soát (Rule)</span>
                    <span style={{ fontWeight: 600, fontSize: 12.5, color: 'var(--brand-hover)' }}>
                      {selectedWorkflow.thresholdRule || 'Chưa đặt ngưỡng'}
                    </span>
                  </div>
                </div>

                {/* Pipeline Steps */}
                <div className="wf-pipeline">
                  {(selectedWorkflow.steps || []).map((step, idx, arr) => (
                    <React.Fragment key={`${step.stepOrder}-${idx}`}>
                      <div className={`wf-step ${idx === 0 ? 'trigger' : ''}`}>
                        <div className="wf-node-head">
                          <span className="wf-step-num">
                            <Icon name={getStepActionIcon(step.actionType)} size={12} />
                            <span>Bước {step.stepOrder || idx + 1}</span>
                          </span>
                          <span className="badge secondary tnum" style={{ fontSize: 10.5 }}>
                            SLA {step.slaHours ?? 4}h
                          </span>
                        </div>
                        <div className="wf-node-title">{step.title}</div>
                        <div className="row" style={{ gap: 5, marginTop: 2 }}>
                          <span className="badge primary" style={{ fontSize: 10.5 }}>{step.ownerRole || 'Vận hành'}</span>
                          <span className="wf-action-badge">{step.actionType || 'CHECK_KPI'}</span>
                        </div>
                        {step.ruleHint && (
                          <div className="wf-node-desc" style={{ marginTop: 3 }}>
                            {step.ruleHint}
                          </div>
                        )}
                      </div>
                      {idx < arr.length - 1 && (
                        <div className="wf-arrow" aria-hidden="true">
                          <Icon name="arrowRight" size={18} />
                        </div>
                      )}
                    </React.Fragment>
                  ))}
                </div>
              </section>

              {/* Section 2: Live Execution Runner */}
              <section className="card" style={{ marginBottom: 0 }}>
                <div className="card-header">
                  <h2 className="card-title">
                    <Icon name="terminal" size={17} />
                    <span>Chạy thử &amp; Đo số liệu thực theo SKU</span>
                  </h2>
                  <span className="badge info">Tính toán tỷ giá Live &amp; Tồn kho thật</span>
                </div>

                <div className="filter-bar" style={{ marginBottom: 12 }}>
                  <div className="f-item" style={{ minWidth: 230, flex: 1.6 }}>
                    <label htmlFor="wf-run-sku">Chọn SKU nguồn (120 SKU)</label>
                    <select
                      id="wf-run-sku"
                      value={runSku}
                      onChange={(e) => setRunSku(e.target.value)}
                    >
                      {!skuCatalog.some((o) => o.skuCode === runSku) && runSku && (
                        <option value={runSku}>{runSku} (Mặc định của luồng)</option>
                      )}
                      {skuCatalog.map((o) => (
                        <option key={o.skuCode} value={o.skuCode}>
                          {o.skuCode} — {o.productName} ({o.verdict || o.category})
                        </option>
                      ))}
                    </select>
                  </div>

                  <div className="f-item" style={{ minWidth: 165 }}>
                    <label htmlFor="wf-run-orders">Sản lượng (đơn/tháng)</label>
                    <div className="row" style={{ gap: 4, flexWrap: 'nowrap' }}>
                      <input
                        id="wf-run-orders"
                        type="number"
                        min={1}
                        max={100000}
                        value={runOrders}
                        onChange={(e) => setRunOrders(Number(e.target.value || 1))}
                        className="mono tnum"
                      />
                    </div>
                  </div>

                  <div className="f-item" style={{ minWidth: 145 }}>
                    <label htmlFor="wf-run-mode">Chế độ nhập hàng</label>
                    <select
                      id="wf-run-mode"
                      value={runMode}
                      onChange={(e) => setRunMode(e.target.value)}
                    >
                      <option value="retail">Lẻ / Test mẫu (Retail)</option>
                      <option value="bulk">Gom lô &gt;500kg (Bulk)</option>
                      <option value="vn_warehouse">Kho sẵn VN (Local)</option>
                    </select>
                  </div>

                  <div className="f-item" style={{ minWidth: 160 }}>
                    <label htmlFor="wf-run-channel">Kênh bán hàng</label>
                    <select
                      id="wf-run-channel"
                      value={runChannel}
                      onChange={(e) => setRunChannel(e.target.value)}
                    >
                      <option value="tiktok_affiliate">TikTok Shop Affiliate</option>
                      <option value="ads_landing">Ads / Landing Page</option>
                    </select>
                  </div>

                  <div className="f-item" style={{ minWidth: 110, maxWidth: 130 }}>
                    <label htmlFor="wf-run-return">Hoàn COD (%)</label>
                    <input
                      id="wf-run-return"
                      type="number"
                      min={0}
                      max={50}
                      step={1}
                      value={runReturnRate}
                      onChange={(e) => setRunReturnRate(Number(e.target.value || 0))}
                      className="mono tnum"
                    />
                  </div>

                  <div style={{ display: 'flex', alignItems: 'flex-end' }}>
                    <button
                      type="button"
                      className="btn"
                      onClick={handleRunWorkflow}
                      disabled={running}
                      style={{ height: 36 }}
                    >
                      <Icon name="play" size={14} />
                      <span>{running ? 'Đang thực thi...' : 'Chạy luồng ngay'}</span>
                    </button>
                  </div>
                </div>

                {/* Monthly Order Presets */}
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
                  <div className="row" style={{ gap: 6 }}>
                    <span className="muted" style={{ fontSize: 12 }}>Mốc đơn nhanh:</span>
                    {MONTHLY_ORDER_PRESETS.map((preset) => (
                      <button
                        key={preset}
                        type="button"
                        className={`pill-tab ${Number(runOrders) === preset ? 'active' : ''}`}
                        onClick={() => setRunOrders(preset)}
                        style={{ padding: '3px 10px', fontSize: 11.5 }}
                      >
                        {preset.toLocaleString('vi-VN')} đơn
                      </button>
                    ))}
                  </div>
                  {inspectedLog && (
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={() => setInspectedLog(null)}
                    >
                      <Icon name="x" size={12} />
                      <span>Đang xem nhật ký #{inspectedLog.id} · Quay lại kết quả mới</span>
                    </button>
                  )}
                </div>

                {/* Execution KPI Result & Step Trace */}
                {(runResult || inspectedLog) && (
                  <div
                    style={{
                      border: '1px solid var(--brand-border)',
                      borderRadius: 'var(--radius)',
                      background: 'var(--brand-soft)',
                      padding: 14,
                      display: 'flex',
                      flexDirection: 'column',
                      gap: 12
                    }}
                  >
                    {runResult && !inspectedLog && (
                      <>
                        <div className="row" style={{ justifyContent: 'space-between', gap: 8 }}>
                          <div className="row" style={{ gap: 8 }}>
                            <span className={`badge ${verdictTone(runResult.verdict)}`}>
                              Kết luận SKU: {runResult.verdict}
                            </span>
                            <span className="badge primary mono">
                              Biên ròng {Number(runResult.netMarginPct || 0).toFixed(1)}%
                            </span>
                            <span className="badge secondary mono">
                              Tỷ giá: {Math.round(Number(runResult.cnyRateUsed || 3550)).toLocaleString('vi-VN')}đ/CNY
                            </span>
                          </div>
                          <span className="muted mono tnum" style={{ fontSize: 11.5 }}>
                            Giá vốn {fmtMoney(runResult.unitLandedCostVnd)} · Giá bán {fmtMoney(runResult.unitSalePriceVnd)} · Lãi/sp {fmtMoney(runResult.unitNetProfitVnd)}
                          </span>
                        </div>

                        <div className="kpi-grid" style={{ marginBottom: 0 }}>
                          <KpiCard
                            label="Doanh thu dự kiến"
                            value={fmtMoney(runResult.runLog?.estimatedRevenueVnd)}
                            sub={`${runResult.runLog?.monthlyOrders || runOrders} đơn/tháng`}
                            iconName="trendingUp"
                            tone="brand"
                          />
                          <KpiCard
                            label="Lãi ròng tháng"
                            value={fmtMoney(runResult.runLog?.estimatedNetProfitVnd)}
                            sub={`Biên ${Number(runResult.netMarginPct || 0).toFixed(1)}%`}
                            iconName="wallet"
                            tone={Number(runResult.runLog?.estimatedNetProfitVnd || 0) >= 0 ? 'ok' : 'warn'}
                          />
                          <KpiCard
                            label="Ngân sách đặt xưởng PO"
                            value={fmtMoney(runResult.runLog?.poBudgetVnd)}
                            sub={`SKU ${runResult.runLog?.skuCode || runSku}`}
                            iconName="package"
                            tone="info"
                          />
                          <KpiCard
                            label="Thuế / Tiết kiệm ước tính"
                            value={fmtMoney(runResult.runLog?.estimatedTaxOrSavingsVnd)}
                            sub={`Thực thi ${runResult.runLog?.durationMs || 1}ms`}
                            iconName="calculator"
                            tone="warn"
                          />
                        </div>
                      </>
                    )}

                    {inspectedLog && (
                      <div className="row" style={{ justifyContent: 'space-between', gap: 8 }}>
                        <div className="row" style={{ gap: 8 }}>
                          <span className="badge primary mono">{inspectedLog.workflowCode}</span>
                          <span className="badge secondary mono">{inspectedLog.skuCode}</span>
                          <span className={`badge ${statusTagTone(inspectedLog.status)}`}>{inspectedLog.status}</span>
                        </div>
                        <span className="muted tnum" style={{ fontSize: 12 }}>
                          {fmtDate(inspectedLog.executedAtUtc)} · Doanh thu {fmtMoney(inspectedLog.estimatedRevenueVnd)} · Lãi {fmtMoney(inspectedLog.estimatedNetProfitVnd)}
                        </span>
                      </div>
                    )}

                    {/* Step-by-step live trace */}
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      <div style={{ fontWeight: 700, fontSize: 12.5, color: 'var(--brand-hover)' }}>
                        Truy vết thực thi từng bước ({activeTrace.length} bước):
                      </div>
                      {activeTrace.map((tr, i) => (
                        <div
                          key={`${tr.stepOrder}-${i}`}
                          style={{
                            background: '#fff',
                            border: '1px solid var(--border)',
                            borderRadius: 8,
                            padding: '10px 12px',
                            display: 'flex',
                            flexDirection: 'column',
                            gap: 4
                          }}
                        >
                          <div className="row" style={{ justifyContent: 'space-between', gap: 8 }}>
                            <div className="row" style={{ gap: 6 }}>
                              <span className="badge primary mono">B{tr.stepOrder}</span>
                              <strong style={{ fontSize: 13 }}>{tr.title}</strong>
                              <span className="badge secondary" style={{ fontSize: 10.5 }}>{tr.ownerRole}</span>
                              <span className="wf-action-badge">{tr.actionType}</span>
                            </div>
                            <span className={`badge ${statusTagTone(tr.statusTag)}`}>{tr.statusTag}</span>
                          </div>
                          <div style={{ fontSize: 12.5, color: 'var(--text)' }}>{tr.liveOutput}</div>
                          {tr.ruleApplied && (
                            <div className="muted" style={{ fontSize: 11.5 }}>
                              Quy tắc áp dụng: <span className="mono">{tr.ruleApplied}</span>
                            </div>
                          )}
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </section>

              {/* Section 3: Recent Logs Table */}
              <section className="card" style={{ marginBottom: 0 }}>
                <div className="card-header">
                  <h2 className="card-title">
                    <Icon name="history" size={17} />
                    <span>Lịch sử Thực thi Workflow</span>
                    <span className="badge secondary tnum">{recentLogs.length}</span>
                  </h2>
                  <span className="muted" style={{ fontSize: 12 }}>
                    Nhấp vào một dòng để xem lại truy vết từng bước
                  </span>
                </div>

                {recentLogs.length === 0 ? (
                  <div className="muted" style={{ padding: 14 }}>
                    Chưa có lịch sử chạy. Nhấn &ldquo;Chạy luồng ngay&rdquo; ở trên để tạo log thực thi đầu tiên.
                  </div>
                ) : (
                  <div style={{ border: '1px solid var(--border)', borderRadius: 'var(--radius)', overflow: 'hidden', background: '#fff' }}>
                    <div className="table-wrap" style={{ overflowX: 'hidden', border: 'none', borderRadius: 0 }}>
                      <table className="data-table" style={{ width: '100%', tableLayout: 'fixed' }}>
                        <colgroup>
                          <col style={{ width: '15%' }} />
                          <col style={{ width: '34%' }} />
                          <col style={{ width: '21%' }} />
                          <col style={{ width: '15%' }} />
                          <col style={{ width: '15%' }} />
                        </colgroup>
                        <thead>
                          <tr>
                            <th>Thời gian</th>
                            <th>Luồng / SKU &amp; SL</th>
                            <th className="right">Doanh thu / Lãi ròng</th>
                            <th className="right">Ngân sách PO</th>
                            <th>Trạng thái</th>
                          </tr>
                        </thead>
                        <tbody>
                          {recentLogs
                            .slice((Math.min(logsPage, Math.max(1, Math.ceil(recentLogs.length / logsPageSize))) - 1) * logsPageSize, Math.min(logsPage, Math.max(1, Math.ceil(recentLogs.length / logsPageSize))) * logsPageSize)
                            .map((log) => (
                            <tr
                              key={log.id}
                              className="row-clickable"
                              onClick={() => setInspectedLog(log)}
                              title={log.summary}
                            >
                              <td className="mono tnum" style={{ fontSize: 11.5, wordBreak: 'break-word' }}>
                                {fmtDate(log.executedAtUtc)}
                              </td>
                              <td style={{ minWidth: 0 }}>
                                <div className="row" style={{ gap: 5, flexWrap: 'wrap' }}>
                                  <span className="badge primary mono" style={{ fontSize: 10.2 }}>{log.workflowCode}</span>
                                  <span className="mono" style={{ fontWeight: 700, fontSize: 11.5 }}>{log.skuCode}</span>
                                  <span className="pill" style={{ padding: '1px 6px', fontSize: 10.2 }}>
                                    ×{Number(log.monthlyOrders || 0).toLocaleString('vi-VN')}
                                  </span>
                                </div>
                                <div className="muted" style={{ fontSize: 11.2, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', marginTop: 2 }}>
                                  {log.workflowName}
                                </div>
                              </td>
                              <td className="right mono tnum" style={{ wordBreak: 'break-word' }}>
                                <div style={{ fontSize: 12, fontWeight: 600 }}>{fmtMoney(log.estimatedRevenueVnd)}</div>
                                <div
                                  style={{
                                    fontSize: 11.2,
                                    fontWeight: 700,
                                    color: Number(log.estimatedNetProfitVnd || 0) >= 0 ? 'var(--ok)' : 'var(--err)'
                                  }}
                                >
                                  Lãi: {fmtMoney(log.estimatedNetProfitVnd)}
                                </div>
                              </td>
                              <td className="right mono tnum" style={{ fontSize: 12, wordBreak: 'break-word' }}>
                                {fmtMoney(log.poBudgetVnd)}
                              </td>
                              <td>
                                <span className={`badge ${statusTagTone(log.status)}`} style={{ fontSize: 10.8, whiteSpace: 'nowrap' }}>
                                  {log.status || 'Success'}
                                </span>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                    <PaginationBar
                      page={Math.min(logsPage, Math.max(1, Math.ceil(recentLogs.length / logsPageSize)))}
                      pageSize={logsPageSize}
                      totalItems={recentLogs.length}
                      onPageChange={setLogsPage}
                      onPageSizeChange={(sz) => {
                        setLogsPageSize(sz);
                        setLogsPage(1);
                      }}
                      itemLabel="lượt chạy"
                    />
                  </div>
                )}
              </section>
            </>
          )}
        </div>
      </div>

      {/* Create / Edit Workflow Modal */}
      {modalOpen && (
        <div
          className="modal-bg"
          onMouseDown={(e) => { modalBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!saving && modalBackdropDownRef.current && e.target === e.currentTarget) setModalOpen(false);
            modalBackdropDownRef.current = false;
          }}
        >
          <div
            className="modal wide"
            role="dialog"
            aria-modal="true"
            aria-label={editingWorkflow ? 'Cấu hình Workflow' : 'Tạo Workflow Dropshipping mới'}
          >
            <div className="modal-head">
              <h2>
                {editingWorkflow
                  ? `Cấu hình Quy trình ${editingWorkflow.code}`
                  : 'Tạo Workflow Dropshipping mới'}
              </h2>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setModalOpen(false)}
                disabled={saving}
                aria-label="Đóng"
              >
                <Icon name="x" size={14} />
              </button>
            </div>

            <form onSubmit={handleSaveModal} style={{ display: 'flex', flexDirection: 'column', flex: 1, minHeight: 0 }}>
              <div className="modal-body">
                <div className="form-grid" style={{ marginBottom: 14 }}>
                  <div>
                    <label htmlFor="wf-code">Mã quy trình (tùy chọn)</label>
                    <input
                      id="wf-code"
                      type="text"
                      placeholder="VD: DS-WF-07 (để trống tự sinh)"
                      value={form.code}
                      onChange={(e) => setForm((p) => ({ ...p, code: e.target.value }))}
                      className="mono"
                    />
                  </div>
                  <div style={{ gridColumn: 'span 2' }}>
                    <label htmlFor="wf-name">Tên quy trình Dropshipping *</label>
                    <input
                      id="wf-name"
                      type="text"
                      required
                      placeholder="VD: Lọc Winner TikTok & Chống bom COD > 60 điểm"
                      value={form.name}
                      onChange={(e) => setForm((p) => ({ ...p, name: e.target.value }))}
                    />
                  </div>
                  <div>
                    <label htmlFor="wf-trigger">Sự kiện kích hoạt (TriggerEvent) *</label>
                    <input
                      id="wf-trigger"
                      type="text"
                      required
                      value={form.triggerEvent}
                      onChange={(e) => setForm((p) => ({ ...p, triggerEvent: e.target.value }))}
                    />
                  </div>
                  <div>
                    <label htmlFor="wf-channel">Kênh áp dụng (Channel) *</label>
                    <input
                      id="wf-channel"
                      type="text"
                      required
                      value={form.channel}
                      onChange={(e) => setForm((p) => ({ ...p, channel: e.target.value }))}
                    />
                  </div>
                  <div>
                    <label htmlFor="wf-sku">SKU mục tiêu (TargetSkuCode)</label>
                    <select
                      id="wf-sku"
                      value={form.targetSkuCode}
                      onChange={(e) => setForm((p) => ({ ...p, targetSkuCode: e.target.value }))}
                    >
                      {!skuCatalog.some((o) => o.skuCode === form.targetSkuCode) && form.targetSkuCode && (
                        <option value={form.targetSkuCode}>{form.targetSkuCode}</option>
                      )}
                      {skuCatalog.map((o) => (
                        <option key={o.skuCode} value={o.skuCode}>
                          {o.skuCode} — {o.productName}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label htmlFor="wf-orders">Số đơn mặc định / tháng</label>
                    <input
                      id="wf-orders"
                      type="number"
                      min={1}
                      max={100000}
                      value={form.defaultMonthlyOrders}
                      onChange={(e) => setForm((p) => ({ ...p, defaultMonthlyOrders: Number(e.target.value || 1) }))}
                      className="mono tnum"
                    />
                  </div>
                  <div>
                    <label htmlFor="wf-rule">Ngưỡng kiểm soát (ThresholdRule)</label>
                    <input
                      id="wf-rule"
                      type="text"
                      value={form.thresholdRule}
                      onChange={(e) => setForm((p) => ({ ...p, thresholdRule: e.target.value }))}
                    />
                  </div>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8, paddingTop: 18 }}>
                    <input
                      id="wf-active"
                      type="checkbox"
                      checked={form.isActive}
                      onChange={(e) => setForm((p) => ({ ...p, isActive: e.target.checked }))}
                    />
                    <label htmlFor="wf-active" style={{ marginBottom: 0, cursor: 'pointer' }}>
                      Kích hoạt chạy tự động ngay sau khi lưu
                    </label>
                  </div>
                </div>

                <div style={{ marginBottom: 16 }}>
                  <label htmlFor="wf-desc">Mô tả mục tiêu nghiệp vụ</label>
                  <textarea
                    id="wf-desc"
                    rows={2}
                    value={form.description}
                    onChange={(e) => setForm((p) => ({ ...p, description: e.target.value }))}
                    placeholder="Ghi chú phạm vi vận hành, điều kiện scale lô hoặc ngưỡng dừng lỗ..."
                  />
                </div>

                {/* Dynamic Step Editor */}
                <div
                  style={{
                    border: '1px solid var(--border)',
                    borderRadius: 'var(--radius)',
                    padding: 12,
                    background: 'var(--surface-subtle)'
                  }}
                >
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
                    <strong style={{ fontSize: 13.5 }}>
                      Trình chỉnh sửa các bước thực thi ({form.steps.length} bước)
                    </strong>
                    <button type="button" className="btn xs" onClick={addStep}>
                      <Icon name="plus" size={12} />
                      <span>+ Thêm bước</span>
                    </button>
                  </div>

                  <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                    {form.steps.map((step, idx) => {
                      const hasKnownAction = ACTION_TYPE_OPTIONS.some((opt) => opt.value === step.actionType);
                      return (
                        <div
                          key={idx}
                          style={{
                            background: '#fff',
                            border: '1px solid var(--border)',
                            borderRadius: 8,
                            padding: 10,
                            display: 'flex',
                            flexDirection: 'column',
                            gap: 8
                          }}
                        >
                          <div className="row" style={{ justifyContent: 'space-between' }}>
                            <span className="badge primary mono">Bước {idx + 1}</span>
                            <div className="row" style={{ gap: 4 }}>
                              <button
                                type="button"
                                className="btn gray xs"
                                onClick={() => moveStep(idx, -1)}
                                disabled={idx === 0}
                                title="Di chuyển lên"
                              >
                                ↑
                              </button>
                              <button
                                type="button"
                                className="btn gray xs"
                                onClick={() => moveStep(idx, 1)}
                                disabled={idx === form.steps.length - 1}
                                title="Di chuyển xuống"
                              >
                                ↓
                              </button>
                              <button
                                type="button"
                                className="btn danger-ghost xs"
                                onClick={() => removeStep(idx)}
                                disabled={form.steps.length <= 1}
                                title="Xóa bước"
                              >
                                <Icon name="trash" size={12} />
                              </button>
                            </div>
                          </div>

                          <div className="form-grid">
                            <div>
                              <label>Tên bước (Title) *</label>
                              <input
                                type="text"
                                required
                                placeholder="VD: Kiểm tra HS Code & C/O Form E"
                                value={step.title}
                                onChange={(e) => updateStepField(idx, 'title', e.target.value)}
                              />
                            </div>
                            <div>
                              <label>Bộ phận phụ trách (OwnerRole)</label>
                              <input
                                type="text"
                                placeholder="Sourcing / Kho vận / CSKH..."
                                value={step.ownerRole}
                                onChange={(e) => updateStepField(idx, 'ownerRole', e.target.value)}
                              />
                            </div>
                            <div>
                              <label>Loại hành động (ActionType)</label>
                              <select
                                value={step.actionType}
                                onChange={(e) => updateStepField(idx, 'actionType', e.target.value)}
                              >
                                {!hasKnownAction && step.actionType && (
                                  <option value={step.actionType}>{step.actionType}</option>
                                )}
                                {ACTION_TYPE_OPTIONS.map((opt) => (
                                  <option key={opt.value} value={opt.value}>
                                    {opt.label}
                                  </option>
                                ))}
                              </select>
                            </div>
                            <div>
                              <label>Quy tắc / Gợi ý (RuleHint)</label>
                              <input
                                type="text"
                                placeholder="VD: RiskScore > 60 => gửi ZNS"
                                value={step.ruleHint}
                                onChange={(e) => updateStepField(idx, 'ruleHint', e.target.value)}
                              />
                            </div>
                            <div style={{ maxWidth: 140 }}>
                              <label>SLA (giờ)</label>
                              <input
                                type="number"
                                min={0}
                                max={720}
                                value={step.slaHours}
                                onChange={(e) => updateStepField(idx, 'slaHours', Number(e.target.value || 0))}
                                className="mono tnum"
                              />
                            </div>
                          </div>
                        </div>
                      );
                    })}
                  </div>
                </div>
              </div>

              <div className="modal-foot">
                <button
                  type="button"
                  className="btn ghost"
                  onClick={() => setModalOpen(false)}
                  disabled={saving}
                >
                  Hủy
                </button>
                <button type="submit" className="btn" disabled={saving}>
                  <Icon name="checkCircle" size={15} />
                  <span>{saving ? 'Đang lưu...' : (editingWorkflow ? 'Lưu cập nhật' : 'Tạo Workflow')}</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete Confirmation Modal */}
      {deleteTarget && (
        <div
          className="modal-bg"
          onMouseDown={(e) => { deleteBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!deleting && deleteBackdropDownRef.current && e.target === e.currentTarget) setDeleteTarget(null);
            deleteBackdropDownRef.current = false;
          }}
        >
          <div
            className="modal"
            style={{ width: 'min(440px, 100%)' }}
            role="dialog"
            aria-modal="true"
            aria-label="Xác nhận xóa Workflow"
          >
            <div className="modal-head">
              <h2>Xóa quy trình {deleteTarget.code}?</h2>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setDeleteTarget(null)}
                disabled={deleting}
                aria-label="Đóng"
              >
                <Icon name="x" size={14} />
              </button>
            </div>
            <div className="modal-body">
              <p style={{ margin: 0, fontSize: 13.5 }}>
                Bạn có chắc muốn xóa quy trình <strong>{deleteTarget.name}</strong>? Hành động này sẽ gỡ cấu hình luồng khỏi Studio.
              </p>
            </div>
            <div className="modal-foot">
              <button
                type="button"
                className="btn ghost"
                onClick={() => setDeleteTarget(null)}
                disabled={deleting}
              >
                Giữ lại
              </button>
              <button
                type="button"
                className="btn danger-ghost"
                onClick={handleConfirmDelete}
                disabled={deleting}
              >
                <Icon name="trash" size={14} />
                <span>{deleting ? 'Đang xóa...' : 'Xác nhận xóa'}</span>
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
