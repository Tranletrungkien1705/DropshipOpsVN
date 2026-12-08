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
    throw new Error(firstFieldError || data?.message || data?.title || `HTTP ${res.status}`);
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
    } catch {
      // Ignore secondary parse failure
    }
    throw new Error(errMsg);
  }

  const blob = await res.blob();
  const filename = parseContentDispositionFilename(
    res.headers.get('content-disposition'),
    fallbackName
  );
  const blobUrl = URL.createObjectURL(blob);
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
    reportPdfUrl: (reportKey, params = {}) => `/api/v1/export/reports/${encodeURIComponent(reportKey)}.pdf${toQs(params)}`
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
