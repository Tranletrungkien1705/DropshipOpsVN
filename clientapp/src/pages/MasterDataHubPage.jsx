import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../components/Icons';
import PaginationBar from '../components/PaginationBar';
import { api, downloadBinaryFile, fmtMoney } from '../api/client';
import { useVinaPageExport, VinaAvatar, VinaImageUploader } from '../vinacore-ui';

const PAGE_SIZE_OPTIONS = [15, 25, 50];

function formatCellValue(val, col, row) {
  if (col.type === 'image') {
    return <VinaAvatar src={val || ''} name={row?.skuCode || row?.productName || 'SKU'} size={44} shape="rounded" />;
  }
  if (val === null || val === undefined || val === '') return '—';
  if (col.type === 'bool') {
    const isYes = Boolean(val);
    if (col.key === 'isBlacklisted') {
      return (
        <span className={`badge ${isYes ? 'danger' : 'success'}`}>
          {isYes ? 'Blacklist COD' : 'An toàn'}
        </span>
      );
    }
    return (
      <span className={`badge ${isYes ? 'success' : 'secondary'}`}>
        {isYes ? 'Hoạt động' : 'Tạm ngưng'}
      </span>
    );
  }
  if (col.type === 'money') {
    return <span className="mono tnum">{fmtMoney(val)}</span>;
  }
  if (col.type === 'pct') {
    return <span className="mono tnum">{Number(val).toFixed(1)}%</span>;
  }
  if (col.type === 'number') {
    return <span className="mono tnum">{Number(val).toLocaleString('vi-VN')}</span>;
  }
  if (col.type === 'badge') {
    const str = String(val);
    const low = str.toLowerCase();
    const tone = low.includes('blacklist') || low.includes('tạm dừng') || low.includes('cần ghép')
      ? 'danger'
      : low.includes('đạt') || low.includes('đang hợp tác') || low.includes('vip')
        ? 'success'
        : 'primary';
    return <span className={`badge ${tone}`}>{str}</span>;
  }
  return String(val);
}

// min-width (px) theo khóa cột để chữ không bị bóp 1 ký tự/dòng; cột khác dùng mặc định theo type.
const COL_MIN_WIDTH = {
  imageUrl: 64, skuCode: 130, productName: 240, categoryCode: 140,
  baseCostVnd: 120, wholesaleCostVnd: 120, retailPriceVnd: 120, stockQty: 90
};
function colMinWidth(col) {
  if (COL_MIN_WIDTH[col.key]) return COL_MIN_WIDTH[col.key];
  if (col.type === 'money') return 120;
  if (col.type === 'number' || col.type === 'pct' || col.type === 'bool') return 90;
  return 130;
}

function buildInitialForm(columns, existingRow = null) {
  const form = {};
  (columns || []).forEach((col) => {
    if (existingRow && existingRow[col.key] !== undefined && existingRow[col.key] !== null) {
      form[col.key] = existingRow[col.key];
      return;
    }
    if (col.type === 'bool') {
      form[col.key] = col.key !== 'isBlacklisted';
    } else if (col.type === 'money' || col.type === 'pct' || col.type === 'number') {
      form[col.key] = 0;
    } else if (col.optionsCsv) {
      form[col.key] = col.optionsCsv.split(',')[0].trim();
    } else {
      form[col.key] = '';
    }
  });
  return form;
}

export default function MasterDataHubPage({ initialMasterKey = 'products', notify }) {
  const [catalog, setCatalog] = useState([]);
  const [sidebarFilter, setSidebarFilter] = useState('');
  const [selectedKey, setSelectedKey] = useState(initialMasterKey || 'products');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  const [listData, setListData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [modalOpen, setModalOpen] = useState(false);
  const [editingRow, setEditingRow] = useState(null);
  const [formState, setFormState] = useState({});
  const [saving, setSaving] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [deleting, setDeleting] = useState(false);
  const formBackdropDownRef = useRef(false);
  const deleteBackdropDownRef = useRef(false);

  const notifyRef = useRef(notify);
  useEffect(() => {
    notifyRef.current = notify;
  }, [notify]);

  useEffect(() => {
    if (initialMasterKey) {
      setSelectedKey(initialMasterKey);
      setPage(1);
    }
  }, [initialMasterKey]);

  useEffect(() => {
    const t = setTimeout(() => {
      setDebouncedSearch(searchInput.trim());
      setPage(1);
    }, 220);
    return () => clearTimeout(t);
  }, [searchInput]);

  const loadCatalog = useCallback(async () => {
    try {
      const res = await api.getMastersCatalog();
      if (Array.isArray(res?.items) && res.items.length > 0) {
        setCatalog(res.items);
      }
    } catch (err) { console.warn('[VinaCore]', err?.message || err); }
  }, []);

  const loadMasterTable = useCallback(async ({ key, q, pg, size, manual = false } = {}) => {
    setLoading(true);
    setError('');
    try {
      const res = await api.getMasterList(key, { q, page: pg, pageSize: size });
      setListData(res);
      setLoading(false);
      if (manual) {
        notifyRef.current?.(`Đã đồng bộ ${res?.shortTitle || key} (${res?.totalItems ?? 0} bản ghi).`, 'ok');
      }
    } catch (err) {
      setLoading(false);
      const msg = err?.message || 'Không tải được dữ liệu Master.';
      setError(msg);
      if (manual) notifyRef.current?.(msg, 'err');
    }
  }, []);

  useEffect(() => {
    loadCatalog();
  }, [loadCatalog]);

  useEffect(() => {
    loadMasterTable({
      key: selectedKey,
      q: debouncedSearch,
      pg: page,
      size: pageSize
    });
  }, [selectedKey, debouncedSearch, page, pageSize, loadMasterTable]);

  const filteredCatalog = useMemo(() => {
    const q = sidebarFilter.trim().toLowerCase();
    if (!q) return catalog;
    return catalog.filter((c) =>
      c.title.toLowerCase().includes(q) ||
      c.shortTitle.toLowerCase().includes(q) ||
      c.key.toLowerCase().includes(q)
    );
  }, [catalog, sidebarFilter]);

  const activeMeta = useMemo(
    () => catalog.find((c) => c.key === selectedKey) || null,
    [catalog, selectedKey]
  );

  const columns = useMemo(
    () => (listData?.columns || activeMeta?.columns || []),
    [listData, activeMeta]
  );

  const visibleColumns = useMemo(
    () => columns.filter((c) => !c.hideInTable),
    [columns]
  );

  const items = Array.isArray(listData?.items) ? listData.items : [];
  const totalItems = listData?.totalItems ?? 0;
  const totalPages = listData?.totalPages ?? 1;
  const currentPage = listData?.page ?? page;

  function handleSelectMaster(key) {
    setSelectedKey(key);
    setPage(1);
    setSearchInput('');
    setDebouncedSearch('');
  }

  function openCreateModal() {
    setEditingRow(null);
    setFormState(buildInitialForm(columns, null));
    setModalOpen(true);
  }

  function openEditModal(row) {
    setEditingRow(row);
    setFormState(buildInitialForm(columns, row));
    setModalOpen(true);
  }

  function handleFieldChange(key, value, type) {
    if (type === 'bool') {
      setFormState((prev) => ({ ...prev, [key]: Boolean(value) }));
      return;
    }
    if (type === 'money' || type === 'pct' || type === 'number') {
      setFormState((prev) => ({ ...prev, [key]: value === '' ? '' : Number(value) }));
      return;
    }
    setFormState((prev) => ({ ...prev, [key]: value }));
  }

  async function handleSaveForm(e) {
    e.preventDefault();
    for (const col of columns) {
      if (col.required && (!formState[col.key] && formState[col.key] !== 0)) {
        notify?.(`Vui lòng nhập trường bắt buộc: ${col.label}`, 'err');
        return;
      }
    }

    const payload = { ...formState };
    columns.forEach((col) => {
      if ((col.type === 'money' || col.type === 'pct' || col.type === 'number') && payload[col.key] === '') {
        payload[col.key] = 0;
      }
    });

    setSaving(true);
    try {
      if (editingRow?.id) {
        await api.updateMasterRecord(selectedKey, editingRow.id, payload);
        notify?.(`Đã cập nhật bản ghi #${editingRow.id} trong ${activeMeta?.shortTitle || selectedKey}.`, 'ok');
      } else {
        await api.createMasterRecord(selectedKey, payload);
        notify?.(`Đã thêm mới bản ghi vào ${activeMeta?.shortTitle || selectedKey}.`, 'ok');
      }
      setModalOpen(false);
      await Promise.all([
        loadCatalog(),
        loadMasterTable({ key: selectedKey, q: debouncedSearch, pg: currentPage, size: pageSize })
      ]);
    } catch (err) {
      notify?.(err?.message || 'Lưu dữ liệu thất bại.', 'err');
    } finally {
      setSaving(false);
    }
  }

  async function handleConfirmDelete() {
    if (!deleteTarget?.id) return;
    setDeleting(true);
    try {
      await api.deleteMasterRecord(selectedKey, deleteTarget.id);
      notify?.(`Đã xóa bản ghi #${deleteTarget.id} thành công.`, 'ok');
      setDeleteTarget(null);
      await Promise.all([
        loadCatalog(),
        loadMasterTable({ key: selectedKey, q: debouncedSearch, pg: currentPage, size: pageSize })
      ]);
    } catch (err) {
      notify?.(err?.message || 'Không thể xóa bản ghi.', 'err');
    } finally {
      setDeleting(false);
    }
  }

  useVinaPageExport(() => ({
    title: listData?.title || activeMeta?.title || `Danh mục Master ${selectedKey}`,
    onExportExcel: () =>
      downloadBinaryFile(
        api.export.masterXlsxUrl(selectedKey, { q: debouncedSearch }),
        `DropshipOpsVN-Master-${selectedKey}.xlsx`
      ),
    onExportPdf: () =>
      downloadBinaryFile(
        api.export.masterPdfUrl(selectedKey, { q: debouncedSearch }),
        `DropshipOpsVN-Master-${selectedKey}.pdf`
      )
  }), [listData?.title, activeMeta?.title, selectedKey, debouncedSearch]);

  return (
    <div className="hub-workspace">
      {/* Main Workspace (10 Masters are unified directly in left Sidebar) */}
      <div className="hub-main" style={{ width: '100%' }}>
        <div className="view-header" style={{ marginBottom: 0 }}>
          <div>
            <h1 className="view-title">
              <Icon name="layers" size={20} />
              <span>{listData?.title || activeMeta?.title || 'Danh mục Master Data'}</span>
            </h1>
            <p className="view-subtitle">
              {listData?.description || activeMeta?.description || 'Quản lý CRUD chuẩn hóa xuống CSDL thực (PostgreSQL / SQLite).'}
            </p>
          </div>

          <div className="row" style={{ gap: 7, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm" onClick={openCreateModal}>
              <Icon name="plus" size={14} />
              <span>+ Thêm mới</span>
            </button>

            <button
              type="button"
              className="btn gray sm"
              onClick={() => loadMasterTable({ key: selectedKey, q: debouncedSearch, pg: currentPage, size: pageSize, manual: true })}
              disabled={loading}
            >
              <Icon name="refresh" size={14} />
              <span>Làm mới</span>
            </button>
          </div>
        </div>

        {/* Search & Page Info Bar */}
        <div className="filter-bar" style={{ marginBottom: 0 }}>
          <div className="f-item" style={{ flex: '2 1 280px' }}>
            <label htmlFor="master-search-input">Tìm kiếm nhanh trong bảng</label>
            <div className="input-icon-wrap">
              <Icon name="search" size={14} className="input-icon-left" />
              <input
                id="master-search-input"
                type="text"
                placeholder="Nhập mã, tên, nền tảng, khu vực, từ khóa..."
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                style={{ paddingLeft: 30 }}
              />
            </div>
          </div>

          <div className="f-item" style={{ flex: '0 0 150px', minWidth: 140 }}>
            <label htmlFor="master-pagesize-select">Số dòng / trang</label>
            <select
              id="master-pagesize-select"
              value={pageSize}
              onChange={(e) => {
                setPageSize(Number(e.target.value));
                setPage(1);
              }}
            >
              {PAGE_SIZE_OPTIONS.map((opt) => (
                <option key={opt} value={opt}>{opt} dòng / trang</option>
              ))}
            </select>
          </div>

          <div className="row" style={{ alignItems: 'center', paddingBottom: 4 }}>
            <span className="badge info tnum">
              Trang {currentPage} / {totalPages} · Tổng {totalItems.toLocaleString('vi-VN')} bản ghi
            </span>
          </div>
        </div>

        {error && (
          <div className="login-error-alert" role="alert">
            <Icon name="alertTriangle" size={16} />
            <span>{error}</span>
          </div>
        )}

        {/* Data Table Card */}
        <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table className="master-table">
              <thead>
                <tr>
                  <th style={{ width: 44, minWidth: 44 }} className="center">#</th>
                  {visibleColumns.map((col) => (
                    <th
                      key={col.key}
                      style={{ minWidth: colMinWidth(col) }}
                      className={col.type === 'money' || col.type === 'pct' || col.type === 'number' ? 'right' : ''}
                    >
                      {col.label}
                    </th>
                  ))}
                  <th className="center" style={{ width: 130, minWidth: 130 }}>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan={visibleColumns.length + 2} className="center muted" style={{ padding: 28 }}>
                      Đang tải dữ liệu Master...
                    </td>
                  </tr>
                ) : items.length === 0 ? (
                  <tr>
                    <td colSpan={visibleColumns.length + 2} className="center muted" style={{ padding: 28 }}>
                      Không tìm thấy bản ghi nào khớp với bộ lọc hiện tại.
                    </td>
                  </tr>
                ) : (
                  items.map((row, idx) => (
                    <tr key={row.id || idx} onDoubleClick={() => openEditModal(row)} title="Nhấp đúp để xem/sửa chi tiết" style={{ cursor: 'pointer' }}>
                      <td className="center mono muted">
                        {(currentPage - 1) * pageSize + idx + 1}
                      </td>
                      {visibleColumns.map((col) => (
                        <td
                          key={col.key}
                          className={col.type === 'money' || col.type === 'pct' || col.type === 'number' ? 'right' : ''}
                          style={{ minWidth: colMinWidth(col), maxWidth: 320 }}
                        >
                          {formatCellValue(row[col.key], col, row)}
                        </td>
                      ))}
                      <td className="center">
                        <div className="row" style={{ justifyContent: 'center', gap: 5, flexWrap: 'nowrap' }}>
                          <button
                            type="button"
                            className="btn ghost xs"
                            onClick={() => openEditModal(row)}
                            title="Sửa bản ghi"
                          >
                            <Icon name="edit" size={12} />
                            <span>Sửa</span>
                          </button>
                          <button
                            type="button"
                            className="btn danger-ghost xs"
                            onClick={() => setDeleteTarget(row)}
                            title="Xóa bản ghi"
                          >
                            <Icon name="trash" size={12} />
                            <span>Xóa</span>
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
            page={currentPage}
            pageSize={pageSize}
            totalItems={totalItems}
            onPageChange={(next) => setPage(next)}
            onPageSizeChange={(nextSize) => {
              setPageSize(nextSize);
              setPage(1);
            }}
            pageSizeOptions={PAGE_SIZE_OPTIONS}
            itemLabel="bản ghi"
          />
        </div>
      </div>

      {/* Create / Edit Modal */}
      {modalOpen && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-label={editingRow ? 'Sửa bản ghi Master' : 'Thêm mới bản ghi Master'}
          onMouseDown={(e) => { formBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!saving && formBackdropDownRef.current && e.target === e.currentTarget) setModalOpen(false);
            formBackdropDownRef.current = false;
          }}
        >
          <div className="modal wide">
            <div className="modal-head">
              <h2>
                {editingRow ? `Cập nhật bản ghi #${editingRow.id}` : `Thêm mới · ${activeMeta?.shortTitle || selectedKey}`}
              </h2>
              <button type="button" className="btn gray xs" onClick={() => setModalOpen(false)}>
                <Icon name="x" size={14} />
              </button>
            </div>

            <form onSubmit={handleSaveForm}>
              <div className="modal-body">
                <div className="form-grid">
                  {columns.map((col) => {
                    const isReadOnly = Boolean(editingRow && col.readOnlyOnEdit);
                    const val = formState[col.key];

                    if (col.type === 'image') {
                      return (
                        <div key={col.key} style={{ gridColumn: '1 / -1' }}>
                          <VinaImageUploader
                            label={col.label}
                            value={val || ''}
                            shape="rounded"
                            uploadEndpoint="/api/v1/media/upload"
                            ownerType="sku"
                            ownerId={formState.skuCode || ''}
                            onChange={(url) => handleFieldChange(col.key, url || '', 'text')}
                          />
                        </div>
                      );
                    }

                    if (col.type === 'bool') {
                      return (
                        <div key={col.key} style={{ display: 'flex', alignItems: 'center', gap: 8, paddingTop: 18 }}>
                          <input
                            id={`fld-${col.key}`}
                            type="checkbox"
                            checked={Boolean(val)}
                            onChange={(e) => handleFieldChange(col.key, e.target.checked, 'bool')}
                          />
                          <label htmlFor={`fld-${col.key}`} style={{ marginBottom: 0, cursor: 'pointer' }}>
                            {col.label}
                          </label>
                        </div>
                      );
                    }

                    if (col.optionsCsv) {
                      const opts = col.optionsCsv.split(',').map((s) => s.trim()).filter(Boolean);
                      return (
                        <div key={col.key}>
                          <label htmlFor={`fld-${col.key}`}>
                            {col.label} {col.required ? '*' : ''}
                          </label>
                          <select
                            id={`fld-${col.key}`}
                            value={val ?? opts[0]}
                            disabled={isReadOnly}
                            onChange={(e) => handleFieldChange(col.key, e.target.value, 'text')}
                          >
                            {opts.map((o) => (
                              <option key={o} value={o}>{o}</option>
                            ))}
                          </select>
                        </div>
                      );
                    }

                    const isNumeric = col.type === 'money' || col.type === 'pct' || col.type === 'number';
                    return (
                      <div key={col.key}>
                        <label htmlFor={`fld-${col.key}`}>
                          {col.label} {col.required ? '*' : ''}
                        </label>
                        <input
                          id={`fld-${col.key}`}
                          type={isNumeric ? 'number' : 'text'}
                          step={col.type === 'number' || col.type === 'pct' ? 'any' : '1'}
                          value={val ?? ''}
                          readOnly={isReadOnly}
                          required={col.required}
                          onChange={(e) => handleFieldChange(col.key, e.target.value, col.type)}
                        />
                      </div>
                    );
                  })}
                </div>
              </div>

              <div className="modal-foot">
                <button type="button" className="btn gray sm" onClick={() => setModalOpen(false)}>
                  Hủy
                </button>
                <button type="submit" className="btn sm" disabled={saving}>
                  <Icon name="checkCircle" size={14} />
                  <span>{saving ? 'Đang lưu...' : (editingRow ? 'Lưu cập nhật' : 'Tạo bản ghi')}</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete Confirm Modal */}
      {deleteTarget && (
        <div
          className="modal-bg"
          role="dialog"
          aria-modal="true"
          aria-label="Xác nhận xóa bản ghi"
          onMouseDown={(e) => { deleteBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (!deleting && deleteBackdropDownRef.current && e.target === e.currentTarget) setDeleteTarget(null);
            deleteBackdropDownRef.current = false;
          }}
        >
          <div className="modal" style={{ width: 'min(440px, 100%)' }}>
            <div className="modal-head">
              <h2>Xác nhận xóa bản ghi</h2>
              <button type="button" className="btn gray xs" onClick={() => setDeleteTarget(null)}>
                <Icon name="x" size={14} />
              </button>
            </div>
            <div className="modal-body">
              <p style={{ margin: 0 }}>
                Bạn có chắc chắn muốn xóa bản ghi{' '}
                <strong className="mono">{deleteTarget[listData?.codeField || 'id'] || `#${deleteTarget.id}`}</strong>{' '}
                khỏi danh mục <strong>{activeMeta?.shortTitle || selectedKey}</strong>?
              </p>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn gray sm" onClick={() => setDeleteTarget(null)}>
                Đóng
              </button>
              <button type="button" className="btn danger-ghost sm" onClick={handleConfirmDelete} disabled={deleting}>
                <Icon name="trash" size={14} />
                <span>{deleting ? 'Đang xóa...' : 'Xóa vĩnh viễn'}</span>
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
