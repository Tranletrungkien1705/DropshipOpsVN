import React, { useState } from 'react';
import Icon from './Icons';
import { downloadBinaryFile } from '../api/client';

export default function ExportButton({
  label,
  loadingLabel = 'Đang xuất...',
  iconName = 'download',
  className = 'btn ghost sm',
  url,
  fallbackName,
  notify,
  disabled = false,
  title
}) {
  const [busy, setBusy] = useState(false);

  async function handleClick() {
    if (busy || disabled || !url) return;
    setBusy(true);
    try {
      const targetUrl = typeof url === 'function' ? url() : url;
      const result = await downloadBinaryFile(targetUrl, fallbackName);
      notify?.(`Đã tải xuống ${result.filename}`, 'ok');
    } catch (err) {
      notify?.(err?.message || 'Không thể xuất báo cáo.', 'err');
    } finally {
      setBusy(false);
    }
  }

  return (
    <button
      type="button"
      className={className}
      onClick={handleClick}
      disabled={disabled || busy}
      title={title || label}
      style={{ whiteSpace: 'nowrap' }}
    >
      <Icon name={busy ? 'refresh' : iconName} size={14} />
      <span>{busy ? loadingLabel : label}</span>
    </button>
  );
}
