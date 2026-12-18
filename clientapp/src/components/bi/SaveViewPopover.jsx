import React, { useCallback, useEffect, useRef, useState } from 'react';
import Icon from '../Icons';
import { api } from '../../api/client';

export default function SaveViewPopover({
  screenKey = 'reports',
  reportKey = 'revenue-pnl',
  currentFilters = {},
  crossFilters = [],
  onApplyView,
  notify
}) {
  const [open, setOpen] = useState(false);
  const [views, setViews] = useState([]);
  const [loading, setLoading] = useState(false);
  const [name, setName] = useState('');
  const [isPinned, setIsPinned] = useState(true);
  const [saving, setSaving] = useState(false);
  const wrapRef = useRef(null);

  const loadViews = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api.bi.listViews({ screenKey });
      setViews(Array.isArray(res?.items) ? res.items : []);
    } catch (err) {
      notify?.(err?.message || 'Không tải được danh sách Chế độ xem đã lưu.', 'err');
    } finally {
      setLoading(false);
    }
  }, [screenKey, notify]);

  useEffect(() => {
    loadViews();
  }, [loadViews]);

  useEffect(() => {
    if (!open) return undefined;
    function onDocClick(e) {
      if (wrapRef.current && !wrapRef.current.contains(e.target)) {
        setOpen(false);
      }
    }
    document.addEventListener('mousedown', onDocClick);
    return () => document.removeEventListener('mousedown', onDocClick);
  }, [open]);

  async function handleSave(e) {
    e.preventDefault();
    if (!name.trim()) {
      notify?.('Vui lòng nhập tên Chế độ xem cần lưu.', 'err');
      return;
    }
    setSaving(true);
    try {
      const saved = await api.bi.saveView({
        name: name.trim(),
        screenKey,
        reportKey,
        filtersJson: JSON.stringify(currentFilters || {}),
        crossFiltersJson: JSON.stringify(crossFilters || []),
        isPinned
      });
      setName('');
      notify?.(`Đã lưu Chế độ xem "${saved.name}".`, 'ok');
      await loadViews();
    } catch (err) {
      notify?.(err?.message || 'Không lưu được Chế độ xem.', 'err');
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete(view) {
    try {
      await api.bi.deleteView(view.id);
      notify?.(`Đã xóa Chế độ xem "${view.name}".`, 'ok');
      await loadViews();
    } catch (err) {
      notify?.(err?.message || 'Không xóa được Chế độ xem.', 'err');
    }
  }

  function handleSelectView(view) {
    let parsedFilters = {};
    let parsedCross = [];
    try { parsedFilters = JSON.parse(view.filtersJson || '{}'); } catch (err) { console.warn('[SaveView]', err?.message); }
    try { parsedCross = JSON.parse(view.crossFiltersJson || '[]'); } catch (err) { console.warn('[SaveView]', err?.message); }
    onApplyView?.({
      ...view,
      filters: parsedFilters,
      crossFilters: Array.isArray(parsedCross) ? parsedCross : []
    });
    setOpen(false);
    notify?.(`Đã áp dụng Chế độ xem "${view.name}".`, 'ok');
  }

  return (
    <div ref={wrapRef} style={{ position: 'relative', display: 'inline-block' }}>
      <button
        type="button"
        className="btn ghost sm"
        onClick={() => {
          setOpen((v) => !v);
          if (!open) loadViews();
        }}
        aria-expanded={open}
      >
        <Icon name="pin" size={14} />
        <span>Chế độ xem ({views.length})</span>
        <Icon name="chevronDown" size={13} />
      </button>

      {open && (
        <div
          className="card"
          role="dialog"
          aria-label="Quản lý Chế độ xem BI đã lưu"
          style={{
            position: 'absolute',
            top: 'calc(100% + 6px)',
            right: 0,
            width: 'min(360px, calc(100vw - 24px))',
            zIndex: 80,
            boxShadow: 'var(--shadow-lg)',
            padding: 12,
            marginBottom: 0,
            display: 'flex',
            flexDirection: 'column',
            gap: 10
          }}
        >
          <div className="row" style={{ justifyContent: 'space-between' }}>
            <strong style={{ fontSize: 13 }}>Chế độ xem đã lưu (Saved Views)</strong>
            <button type="button" className="btn gray xs" onClick={() => setOpen(false)} aria-label="Đóng">
              <Icon name="x" size={12} />
            </button>
          </div>

          <form onSubmit={handleSave} style={{ display: 'flex', flexDirection: 'column', gap: 7 }}>
            <div className="row" style={{ gap: 6 }}>
              <input
                type="text"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Tên chế độ xem hiện tại..."
                style={{ flex: 1, minWidth: 0 }}
              />
              <button type="submit" className="btn primary xs" disabled={saving}>
                {saving ? '...' : 'Lưu'}
              </button>
            </div>
            <label className="row" style={{ gap: 6, fontSize: 11.5, cursor: 'pointer', color: 'var(--text-secondary)' }}>
              <input
                type="checkbox"
                checked={isPinned}
                onChange={(e) => setIsPinned(e.target.checked)}
              />
              <span>Ghim lên đầu danh sách</span>
            </label>
          </form>

          <div style={{ borderTop: '1px solid var(--border)', paddingTop: 8, maxHeight: 230, overflowY: 'auto', display: 'flex', flexDirection: 'column', gap: 6 }}>
            {loading ? (
              <div className="muted center" style={{ fontSize: 12, padding: 10 }}>Đang tải...</div>
            ) : views.length === 0 ? (
              <div className="muted center" style={{ fontSize: 12, padding: 10 }}>Chưa có Chế độ xem nào được lưu.</div>
            ) : (
              views.map((v) => (
                <div
                  key={v.id}
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: 6,
                    padding: '6px 8px',
                    borderRadius: 8,
                    border: '1px solid var(--border)',
                    background: 'var(--surface-subtle)'
                  }}
                >
                  <button
                    type="button"
                    onClick={() => handleSelectView(v)}
                    style={{
                      border: 'none',
                      background: 'transparent',
                      textAlign: 'left',
                      cursor: 'pointer',
                      flex: 1,
                      minWidth: 0,
                      padding: 0,
                      fontFamily: 'inherit'
                    }}
                  >
                    <div className="row" style={{ gap: 5 }}>
                      {v.isPinned && <Icon name="pin" size={11} />}
                      <span style={{ fontWeight: 600, fontSize: 12.2, color: 'var(--text)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                        {v.name}
                      </span>
                    </div>
                    <div className="muted" style={{ fontSize: 10.8 }}>
                      {v.reportKey || v.screenKey} · {v.viewCode}
                    </div>
                  </button>
                  <button
                    type="button"
                    className="btn gray xs"
                    onClick={() => handleDelete(v)}
                    aria-label={`Xóa ${v.name}`}
                    title="Xóa chế độ xem"
                  >
                    <Icon name="trash" size={12} />
                  </button>
                </div>
              ))
            )}
          </div>
        </div>
      )}
    </div>
  );
}
