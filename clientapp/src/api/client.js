const BASE = '';

async function request(path, options = {}) {
  const res = await fetch(`${BASE}${path}`, {
    headers: {
      'Content-Type': 'application/json',
      ...(options.headers || {})
    },
    ...options
  });

  if (res.status === 204) return null;

  const text = await res.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = { message: text };
    }
  }

  if (!res.ok) {
    const firstFieldError = data?.errors ? Object.values(data.errors).flat().find(Boolean) : null;
    const e = new Error(firstFieldError || data?.message || data?.error || data?.title || `HTTP ${res.status}`);
    e.status = res.status;
    throw e;
  }
  return data;
}

function toQs(params = {}) {
  const qs = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') qs.set(k, String(v));
  });
  const s = qs.toString();
  return s ? `?${s}` : '';
}

function parseContentDispositionFilename(headerValue, fallbackName) {
  if (!headerValue) return fallbackName;
  const utf8Match = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(headerValue);
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1].trim().replace(/^"|"$/g, ''));
    } catch {
      return utf8Match[1].trim().replace(/^"|"$/g, '');
    }
  }
  const plainMatch = /filename\s*=\s*"?([^";]+)"?/i.exec(headerValue);
  if (plainMatch?.[1]) {
    return plainMatch[1].trim();
  }
  return fallbackName;
}

export async function downloadPostBinaryFile(url, body, fallbackName = 'dropshipopsvn-export') {
  const res = await fetch(`${BASE}${url}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body || {})
  });
  if (!res.ok) {
    let errMsg = `Không thể xuất tệp (HTTP ${res.status}).`;
    try {
      const text = await res.text();
      if (text) {
        try {
          const json = JSON.parse(text);
          errMsg = json?.message || json?.title || errMsg;
        } catch {
          errMsg = text;
        }
      }
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
    throw new Error(errMsg);
  }

  const blob = await res.blob();
  const filename = parseContentDispositionFilename(
    res.headers.get('content-disposition'),
    fallbackName
  );
  const blobUrl = URL.createObjectURL(blob);
  const isPdf = /\.pdf(\?|$)/i.test(filename || '') || /\.pdf(\?|$)/i.test(url || '') || blob.type === 'application/pdf';
  if (isPdf && typeof window !== 'undefined' && typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
    window.__VINACORE_OPEN_PDF_PREVIEW__({ url: blobUrl, title: body?.title || filename, fileName: filename, revokeOnClose: true });
    return { filename, size: blob.size };
  }
  const link = document.createElement('a');
  link.href = blobUrl;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  setTimeout(() => URL.revokeObjectURL(blobUrl), 1500);
  return { filename, size: blob.size };
}

export async function downloadBinaryFile(url, fallbackName = 'dropshipopsvn-export') {
  const res = await fetch(`${BASE}${url}`, { method: 'GET' });
  if (!res.ok) {
    let errMsg = `Không thể xuất tệp (HTTP ${res.status}).`;
    try {
      const text = await res.text();
      if (text) {
        try {
          const json = JSON.parse(text);
          errMsg = json?.message || json?.title || errMsg;
        } catch {
          errMsg = text;
        }
      }
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
    throw new Error(errMsg);
  }

  const blob = await res.blob();
  const filename = parseContentDispositionFilename(
    res.headers.get('content-disposition'),
    fallbackName
  );
  const blobUrl = URL.createObjectURL(blob);
  const isPdf = /\.pdf(\?|$)/i.test(filename || '') || /\.pdf(\?|$)/i.test(url || '') || blob.type === 'application/pdf';
  if (isPdf && typeof window !== 'undefined' && typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
    window.__VINACORE_OPEN_PDF_PREVIEW__({ url: blobUrl, title: filename, fileName: filename, revokeOnClose: true });
    return { filename, size: blob.size };
  }
  const link = document.createElement('a');
  link.href = blobUrl;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  setTimeout(() => URL.revokeObjectURL(blobUrl), 1500);
  return { filename, size: blob.size };
}

export const api = {
  auth: {
    me: () => request('/api/v1/auth/me'),
    login: (body) => request('/api/v1/auth/login', { method: 'POST', body: JSON.stringify(body) }),
    register: (body) => request('/api/v1/auth/register', { method: 'POST', body: JSON.stringify(body) }),
    logout: () => request('/api/v1/auth/logout', { method: 'POST' })
  },
  health: () => request('/api/v1/health'),
  getOverview: (options = {}) => request('/api/v1/overview', options),

  // Sourcing, 120 SKUs, Live Crawler, Bulk Import & Video Script
  getSourcingSuppliers: (params = {}, options = {}) =>
    request(`/api/v1/sourcing/suppliers${toQs(params)}`, options),
  getSourcingSummary: (params = {}, options = {}) =>
    request(`/api/v1/sourcing/summary${toQs(params)}`, options),
  createSupplierOffer: (body, params = {}) =>
    request(`/api/v1/sourcing/suppliers${toQs(params)}`, { method: 'POST', body: JSON.stringify(body) }),
  updateSupplierOffer: (id, body, params = {}) =>
    request(`/api/v1/sourcing/suppliers/${id}${toQs(params)}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteSupplierOffer: (id) =>
    request(`/api/v1/sourcing/suppliers/${id}`, { method: 'DELETE' }),
  bulkImportSuppliers: (body, params = {}) =>
    request(`/api/v1/sourcing/suppliers/bulk-import${toQs(params)}`, { method: 'POST', body: JSON.stringify(body) }),
  getLiveFx: () => request('/api/v1/sourcing/fx-live'),
  getSourcingScanner: (options = {}) => request('/api/v1/sourcing/scanner', options),
  runSourcingScanner: () => request('/api/v1/sourcing/scanner/run', { method: 'POST' }),
  probeCompetitors: ({ q, category } = {}, opts = {}) =>
    request(`/api/v1/sourcing/competitor-probe${toQs({ q, category })}`, opts),
  generateVideoScript: (body) =>
    request('/api/v1/sourcing/video/script', { method: 'POST', body: JSON.stringify(body) }),
  getRenderedVideos: (options = {}) =>
    request('/api/v1/videos/rendered', options),
  uploadRenderedVideo: async (formData) => {
    const res = await fetch(`${BASE}/api/v1/videos/rendered`, {
      method: 'POST',
      body: formData
    });
    const text = await res.text();
    let data = null;
    if (text) {
      try { data = JSON.parse(text); } catch { data = { message: text }; }
    }
    if (!res.ok) {
      throw new Error(data?.message || data?.error || `HTTP ${res.status}`);
    }
    return data;
  },
  deleteRenderedVideo: (id) =>
    request(`/api/v1/videos/rendered/${id}`, { method: 'DELETE' }),

  // Full Configurable Dropshipping Workflow Studio
  getWorkflows: (options = {}) => request('/api/v1/workflows', options),
  createWorkflow: (body) => request('/api/v1/workflows', { method: 'POST', body: JSON.stringify(body) }),
  updateWorkflow: (id, body) => request(`/api/v1/workflows/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  toggleWorkflow: (id) => request(`/api/v1/workflows/${id}/toggle`, { method: 'POST' }),
  deleteWorkflow: (id) => request(`/api/v1/workflows/${id}`, { method: 'DELETE' }),
  runWorkflow: (id, body = {}) => request(`/api/v1/workflows/${id}/run`, { method: 'POST', body: JSON.stringify(body) }),

  // Multi-Channel Orders & Anti-COD-Bomb Engine
  getOrders: (params = {}, options = {}) => request(`/api/v1/orders${toQs(params)}`, options),
  createOrder: (body) => request('/api/v1/orders', { method: 'POST', body: JSON.stringify(body) }),
  updateOrderStatus: (id, body) =>
    request(`/api/v1/orders/${id}/status`, { method: 'PATCH', body: JSON.stringify(body) }),

  // KOC / Affiliate Seeding & Legal Tax Withholding (7% / 10%)
  getKocCampaigns: (params = {}, options = {}) => request(`/api/v1/koc${toQs(params)}`, options),
  createKocCampaign: (body) => request('/api/v1/koc', { method: 'POST', body: JSON.stringify(body) }),
  updateKocStatus: (id, body) =>
    request(`/api/v1/koc/${id}/status`, { method: 'PATCH', body: JSON.stringify(body) }),
  deleteKocCampaign: (id) => request(`/api/v1/koc/${id}`, { method: 'DELETE' }),

  // After-Sales CSKH, Warranty & Printable NĐ 43 Sub-Label
  getAfterSalesTickets: (params = {}, options = {}) =>
    request(`/api/v1/after-sales/tickets${toQs(params)}`, options),
  createAfterSalesTicket: (body) =>
    request('/api/v1/after-sales/tickets', { method: 'POST', body: JSON.stringify(body) }),
  updateAfterSalesTicketStatus: (id, body) =>
    request(`/api/v1/after-sales/tickets/${id}/status`, { method: 'PATCH', body: JSON.stringify(body) }),
  generateNd43SubLabel: (body) =>
    request('/api/v1/after-sales/sub-label', { method: 'POST', body: JSON.stringify(body) }),

  // Shipment Ledger, 7 Vietnam 2026 Tax Regimes, GPS Map, 12 Playbooks & 35-App Blueprint
  getLedgerBatches: (params = {}, options = {}) =>
    request(`/api/v1/ledger/batches${toQs(params)}`, options),
  getLedgerBatch: (id, options = {}) => request(`/api/v1/ledger/batches/${id}`, options),
  simulateTaxPnl: (body) =>
    request('/api/v1/ledger/simulate-tax-pnl', { method: 'POST', body: JSON.stringify(body) }),
  compareTaxRegimes: (body) =>
    request('/api/v1/ledger/compare-regimes', { method: 'POST', body: JSON.stringify(body) }),
  getTaxPlaybooks: (options = {}) => request('/api/v1/ledger/tax-playbooks', options),
  getEcosystemBlueprint: (options = {}) => request('/api/v1/ledger/ecosystem-blueprint', options),
  createLedgerBatch: (body) =>
    request('/api/v1/ledger/batches', { method: 'POST', body: JSON.stringify(body) }),
  addLedgerExpense: (batchId, body) =>
    request(`/api/v1/ledger/batches/${batchId}/expenses`, { method: 'POST', body: JSON.stringify(body) }),
  deleteLedgerExpense: (expenseId) =>
    request(`/api/v1/ledger/expenses/${expenseId}`, { method: 'DELETE' }),
  addLedgerMovement: (batchId, body) =>
    request(`/api/v1/ledger/batches/${batchId}/movements`, { method: 'POST', body: JSON.stringify(body) }),
  advanceLedgerStage: (batchId, body = {}) =>
    request(`/api/v1/ledger/batches/${batchId}/advance-stage`, { method: 'POST', body: JSON.stringify(body) }),

  // 10 Master Data Catalog & Full CRUD
  getMastersCatalog: (options = {}) => request('/api/v1/masters/catalog', options),
  getMasterList: (key, params = {}, options = {}) =>
    request(`/api/v1/masters/${encodeURIComponent(key)}${toQs(params)}`, options),
  createMasterRecord: (key, body) =>
    request(`/api/v1/masters/${encodeURIComponent(key)}`, { method: 'POST', body: JSON.stringify(body) }),
  updateMasterRecord: (key, id, body) =>
    request(`/api/v1/masters/${encodeURIComponent(key)}/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteMasterRecord: (key, id) =>
    request(`/api/v1/masters/${encodeURIComponent(key)}/${id}`, { method: 'DELETE' }),

  // 8 Real Revenue & Operational BI Reports
  getReportsCatalog: (options = {}) => request('/api/v1/reports/catalog', options),
  getBiReport: (reportKey, params = {}, options = {}) =>
    request(`/api/v1/reports/${encodeURIComponent(reportKey)}${toQs(params)}`, options),

  // Export Excel (.xlsx) & PDF (.pdf)
  export: {
    sourcingXlsxUrl: (params = {}) => `/api/v1/export/sourcing.xlsx${toQs(params)}`,
    skuReportPdfUrl: (id, params = {}) => `/api/v1/export/sku/${id}/report.pdf${toQs(params)}`,
    ledgerXlsxUrl: () => '/api/v1/export/ledger.xlsx',
    batchPnlPdfUrl: (id) => `/api/v1/export/batches/${id}/pnl.pdf`,
    batchTt78XmlUrl: (id) => `/api/v1/export/batches/${id}/tt78-hilo.xml`,
    batchTt78Preview: (id) => request(`/api/v1/export/batches/${id}/tt78-hilo-preview`),
    ordersXlsxUrl: () => '/api/v1/export/orders.xlsx',
    orderSlipPdfUrl: (id) => `/api/v1/export/orders/${id}/slip.pdf`,
    orderTt78XmlUrl: (id) => `/api/v1/export/orders/${id}/tt78-hilo.xml`,
    orderTt78Preview: (id) => request(`/api/v1/export/orders/${id}/tt78-hilo-preview`),
    kocXlsxUrl: () => '/api/v1/export/koc.xlsx',
    kocTaxPdfUrl: () => '/api/v1/export/koc/tax-statement.pdf',
    afterSalesXlsxUrl: () => '/api/v1/export/after-sales.xlsx',
    afterSalesWarrantyPdfUrl: (id) => `/api/v1/export/after-sales/${id}/warranty.pdf`,
    masterXlsxUrl: (key, params = {}) => `/api/v1/export/masters/${encodeURIComponent(key)}.xlsx${toQs(params)}`,
    masterPdfUrl: (key, params = {}) => `/api/v1/export/masters/${encodeURIComponent(key)}.pdf${toQs(params)}`,
    reportXlsxUrl: (reportKey, params = {}) => `/api/v1/export/reports/${encodeURIComponent(reportKey)}.xlsx${toQs(params)}`,
    reportPdfUrl: (reportKey, params = {}) => `/api/v1/export/reports/${encodeURIComponent(reportKey)}.pdf${toQs(params)}`,
    opsDeepXlsxUrl: (section) => `/api/v1/export/ops-deep/${encodeURIComponent(section)}.xlsx`,
    opsDeepPdfUrl: (section) => `/api/v1/export/ops-deep/${encodeURIComponent(section)}.pdf`,
    tableXlsx: (payload, fallbackName = 'DropshipOpsVN-BaoCao.xlsx') =>
      downloadPostBinaryFile('/api/v1/export/table.xlsx', payload, fallbackName),
    tablePdf: (payload, fallbackName = 'DropshipOpsVN-BaoCao.pdf') =>
      downloadPostBinaryFile('/api/v1/export/table.pdf', payload, fallbackName)
  },

  // Wave 3 — Deep Operational Core (OMS 15-State, PO/Consolidation, WMS, RMA, /verify)
  getOmsDeep: (params = {}) => request(`/api/v1/ops-deep/orders${toQs(params)}`),
  createMultiLineOrder: (body) =>
    request('/api/v1/ops-deep/orders', { method: 'POST', body: JSON.stringify(body) }),
  updateOrderLines: (orderCode, lines) =>
    request(`/api/v1/ops-deep/orders/${encodeURIComponent(orderCode)}/lines`, { method: 'PUT', body: JSON.stringify(lines) }),
  transitionOrderState: (orderCode, body) =>
    request(`/api/v1/ops-deep/orders/${encodeURIComponent(orderCode)}/transition`, { method: 'POST', body: JSON.stringify(body) }),
  splitOrder: (orderCode) =>
    request(`/api/v1/ops-deep/orders/${encodeURIComponent(orderCode)}/split`, { method: 'POST' }),
  mergeOrders: (body) =>
    request('/api/v1/ops-deep/orders/merge', { method: 'POST', body: JSON.stringify(body) }),
  vietQrDeposit: (orderCode, body) =>
    request(`/api/v1/ops-deep/orders/${encodeURIComponent(orderCode)}/vietqr-deposit`, { method: 'POST', body: JSON.stringify(body) }),
  rescueDelivery: (orderCode, body) =>
    request(`/api/v1/ops-deep/orders/${encodeURIComponent(orderCode)}/rescue`, { method: 'POST', body: JSON.stringify(body) }),

  getProcurementDeep: () => request('/api/v1/ops-deep/procurement'),
  createPurchaseOrder: (body) =>
    request('/api/v1/ops-deep/procurement/po', { method: 'POST', body: JSON.stringify(body) }),
  advancePurchaseOrder: (id, body = {}) =>
    request(`/api/v1/ops-deep/procurement/po/${id}/advance`, { method: 'POST', body: JSON.stringify(body) }),
  recordRmbPayment: (poId, body) =>
    request(`/api/v1/ops-deep/procurement/po/${poId}/rmb-payment`, { method: 'POST', body: JSON.stringify(body) }),
  createConsolidationParcel: (body) =>
    request('/api/v1/ops-deep/procurement/parcels', { method: 'POST', body: JSON.stringify(body) }),

  getWmsDeep: () => request('/api/v1/ops-deep/wms'),
  createPickingWave: (body) =>
    request('/api/v1/ops-deep/wms/waves', { method: 'POST', body: JSON.stringify(body) }),
  verifyScanToPack: (waveId, body) =>
    request(`/api/v1/ops-deep/wms/waves/${waveId}/scan-to-pack`, { method: 'POST', body: JSON.stringify(body) }),
  recordReturnQc: (body) =>
    request('/api/v1/ops-deep/wms/return-qc', { method: 'POST', body: JSON.stringify(body) }),

  getRmaDeep: () => request('/api/v1/ops-deep/rma'),
  createRmaCase: (body) =>
    request('/api/v1/ops-deep/rma', { method: 'POST', body: JSON.stringify(body) }),
  transitionRmaCase: (id, body) =>
    request(`/api/v1/ops-deep/rma/${id}/transition`, { method: 'POST', body: JSON.stringify(body) }),
  updateDebitNoteStatus: (id, body) =>
    request(`/api/v1/ops-deep/rma/debit-notes/${id}/status`, { method: 'POST', body: JSON.stringify(body) }),
  verifyPublicQr: (code) =>
    request(`/api/v1/public/verify/${encodeURIComponent(code)}`),
  activatePublicQr: (code, body) =>
    request(`/api/v1/public/verify/${encodeURIComponent(code)}/activate`, { method: 'POST', body: JSON.stringify(body) }),

  // Wave 4 — Margin Guard, 3-Way Reconciliation, 6-Jar Cashflow, TT78 04/SS
  getChannelListings: (params = {}) => request(`/api/v1/finance-ops/listings${toQs(params)}`),
  upsertChannelListing: (body) =>
    request('/api/v1/finance-ops/listings', { method: 'POST', body: JSON.stringify(body) }),
  recalculateMarginGuard: (body = {}) =>
    request('/api/v1/finance-ops/margin-guard/recalculate', { method: 'POST', body: JSON.stringify(body) }),
  applyMarginGuardAction: (alertId, body) =>
    request(`/api/v1/finance-ops/margin-guard/${alertId}/action`, { method: 'POST', body: JSON.stringify(body) }),

  getReconciliation: (params = {}) => request(`/api/v1/finance-ops/reconciliation${toQs(params)}`),
  run3WayReconciliation: () =>
    request('/api/v1/finance-ops/reconciliation/run', { method: 'POST' }),
  openReconcileDispute: (batchId) =>
    request(`/api/v1/finance-ops/reconciliation/${batchId}/dispute`, { method: 'POST' }),
  updateDisputeStatus: (id, body) =>
    request(`/api/v1/finance-ops/disputes/${id}/status`, { method: 'POST', body: JSON.stringify(body) }),

  getCashflow6Jars: () => request('/api/v1/finance-ops/cashflow-6jars'),
  getTt78Queue: () => request('/api/v1/finance-ops/tt78-queue'),
  runTt78AutoQueue: () => request('/api/v1/finance-ops/tt78-auto-queue', { method: 'POST' }),
  issueTt78Document: (id, buyerTaxCode) => request(`/api/v1/finance-ops/tt78/${id}/issue`, { method: 'POST', body: JSON.stringify({ buyerTaxCode }) }),
  getPaymentAccount: () => request('/api/v1/workspace/payment-account'),
  savePaymentAccount: (body) => request('/api/v1/workspace/payment-account', { method: 'PUT', body: JSON.stringify(body) }),
  preview04SsXml: (id, reason = '') =>
    request(`/api/v1/finance-ops/tt78/${id}/04ss-preview${toQs({ reason })}`),
  download04SsXmlUrl: (id, reason = '') =>
    `/api/v1/finance-ops/tt78/${id}/04ss.xml${toQs({ reason })}`,

  // Wave 5 — Onboarding, 6-Role RBAC, Audit Log, Rules If-Then & Exception Inbox
  getWorkspaceOnboarding: () => request('/api/v1/workspace/onboarding'),
  saveWorkspaceOnboarding: (body) =>
    request('/api/v1/workspace/onboarding', { method: 'POST', body: JSON.stringify(body) }),
  getWorkspaceRoles: () => request('/api/v1/workspace/roles'),
  upsertWorkspaceMember: (body) =>
    request('/api/v1/workspace/members', { method: 'POST', body: JSON.stringify(body) }),
  getWorkspaceRules: () => request('/api/v1/workspace/rules'),
  createWorkspaceRule: (body) =>
    request('/api/v1/workspace/rules', { method: 'POST', body: JSON.stringify(body) }),
  toggleWorkspaceRule: (id) =>
    request(`/api/v1/workspace/rules/${id}/toggle`, { method: 'POST' }),
  runWorkspaceRule: (id) =>
    request(`/api/v1/workspace/rules/${id}/run`, { method: 'POST' }),
  resolveWorkspaceInbox: (id, body = { status: 'RESOLVED' }) =>
    request(`/api/v1/workspace/inbox/${id}/resolve`, { method: 'POST', body: JSON.stringify(body) }),

  // Nghị định 13/2023/NĐ-CP 2-Tier Personal Data Consent
  consent: {
    policy: () => request('/api/v1/consent/policy'),
    me: (params = {}) => request(`/api/v1/consent/me${toQs(params)}`),
    accept: (body) => request('/api/v1/consent/accept', { method: 'POST', body: JSON.stringify(body) }),
    revoke: (body) => request('/api/v1/consent/revoke', { method: 'POST', body: JSON.stringify(body) }),
    exportUrl: (params = {}) => `/api/v1/consent/export${toQs({ ...params, download: 1 })}`
  },

  // Nghị định 117/2025/NĐ-CP — Thuế TMĐT Sàn Khấu trừ Thay (Shopee / TikTok Shop / Lazada)
  nd117Tax: {
    summary: (options = {}) => request('/api/v1/nd117-tax/summary', options),
    ledgers: (params = {}, options = {}) => request(`/api/v1/nd117-tax/ledgers${toQs(params)}`, options),
    simulate: (body) => request('/api/v1/nd117-tax/simulate', { method: 'POST', body: JSON.stringify(body) }),
    reconcile: (id, body = {}) =>
      request(`/api/v1/nd117-tax/ledgers/${id}/reconcile`, { method: 'POST', body: JSON.stringify(body) }),
    batchReconcile: (body) =>
      request('/api/v1/nd117-tax/ledgers/batch-reconcile', { method: 'POST', body: JSON.stringify(body) })
  },

  // BI Scheduled Pulses, Threshold Alerts, Saved Views, Cross-Drilldown & HMAC Signed Snapshots
  bi: {
    listPulses: (options = {}) => request('/api/v1/bi/pulses', options),
    createPulse: (body) => request('/api/v1/bi/pulses', { method: 'POST', body: JSON.stringify(body) }),
    updatePulse: (id, body) => request(`/api/v1/bi/pulses/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
    deletePulse: (id) => request(`/api/v1/bi/pulses/${id}`, { method: 'DELETE' }),
    sendTestPulse: (id) => request(`/api/v1/bi/pulses/${id}/send-test`, { method: 'POST' }),

    listAlertRules: (options = {}) => request('/api/v1/bi/alert-rules', options),
    createAlertRule: (body) => request('/api/v1/bi/alert-rules', { method: 'POST', body: JSON.stringify(body) }),
    updateAlertRule: (id, body) => request(`/api/v1/bi/alert-rules/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
    evaluateAlertRules: () => request('/api/v1/bi/alert-rules/evaluate', { method: 'POST' }),
    listAlertEvents: (params = {}, options = {}) => request(`/api/v1/bi/alert-rules/events${toQs(params)}`, options),
    ackAlertEvent: (id, body = { status: 'RESOLVED' }) =>
      request(`/api/v1/bi/alert-rules/events/${id}/ack`, { method: 'POST', body: JSON.stringify(body) }),

    listViews: (params = {}, options = {}) => request(`/api/v1/views${toQs(params)}`, options),
    saveView: (body) => request('/api/v1/views', { method: 'POST', body: JSON.stringify(body) }),
    deleteView: (id) => request(`/api/v1/views/${id}`, { method: 'DELETE' }),

    drilldown: (params = {}, options = {}) => request(`/api/v1/bi/drilldown${toQs(params)}`, options),
    createSnapshot: (body) => request('/api/v1/bi/snapshots', { method: 'POST', body: JSON.stringify(body) }),
    getSnapshot: (token, options = {}) =>
      request(`/api/v1/bi/snapshots/${encodeURIComponent(token)}`, options)
  }
};

export function fmtMoney(val) {
  if (val === null || val === undefined || Number.isNaN(Number(val))) return '0đ';
  return `${Math.round(Number(val)).toLocaleString('vi-VN')}đ`;
}

export function fmtDate(iso) {
  if (!iso) return '—';
  let normalized = iso;
  if (typeof iso === 'string') {
    const trimmed = iso.trim();
    if (/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/.test(trimmed) && !/[zZ]$|[+-]\d{2}:?\d{2}$/.test(trimmed)) {
      normalized = `${trimmed}Z`;
    }
  }
  const d = new Date(normalized);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit'
  });
}
