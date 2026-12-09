import React, { useState } from 'react';
import Icon from './Icons';
import { useVinaPageExportContext } from '../vinacore-ui';

export const TOP_TABS = [
  { id: 'overview', label: 'Luồng 12 Khối', iconName: 'gitBranch' },
  { id: 'masters', label: 'Master (10)', iconName: 'layers' },
  { id: 'reports', label: 'Báo cáo (8)', iconName: 'barChart' },
  { id: 'sourcing', label: 'Nguồn 1688', iconName: 'store' },
  { id: 'workflows', label: 'Workflow', iconName: 'sliders' },
  { id: 'orders-fulfill', label: 'Đơn & Kho', iconName: 'shoppingBag' },
  { id: 'content-koc', label: 'Video & KOC', iconName: 'play' },
  { id: 'finance-law', label: 'Thuế & CSKH', iconName: 'shieldCheck' }
];

export default function Topbar({
  activeTabLabel = 'Luồng 12 Khối',
  activeSubLabel = '',
  onSelectTab,
  onOpenCmd,
  onOpenAccess,
  onOpenTt78,
  onToggleMobileNav,
  mobileNavOpen,
  dbProvider,
  notify
}) {
  const { exportConfig } = useVinaPageExportContext();
  const [busyType, setBusyType] = useState(null);

  async function triggerExport(kind) {
    const fn = kind === 'excel' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf;
    if (!fn || busyType) return;
    setBusyType(kind);
    try {
      const res = await fn();
      if (res?.filename) {
        notify?.(`Đã tải xuống ${res.filename}`, 'ok');
      }
    } catch (err) {
      notify?.(err?.message || 'Không thể xuất báo cáo.', 'err');
    } finally {
      setBusyType(null);
    }
  }

  return (
    <header className="ops-topbar">
      <div className="ops-topbar-left">
        <button
          type="button"
          className="ops-hamburger-btn"
          onClick={onToggleMobileNav}
          aria-label="Mở menu"
          aria-expanded={Boolean(mobileNavOpen)}
          title="Mở menu điều hướng"
        >
          ☰
        </button>

        <button
          type="button"
          className="ops-brand"
          onClick={() => onSelectTab?.('overview', 'command-center')}
          title="Về Bản đồ Luồng Nghiệp vụ DropshipOps VN"
        >
          <div className="ops-brand-mark">DS</div>
          <div style={{ textAlign: 'left', minWidth: 0 }}>
            <div className="ops-brand-name">DropshipOps VN</div>
            <div className="ops-brand-sub">
              Hệ điều hành Công khai · {dbProvider === 'PostgreSQL (Neon)' ? 'Neon Live' : 'SQLite Local'}
            </div>
          </div>
        </button>

        <div className="ops-top-context" aria-label="Vị trí màn hình hiện tại">
          <span className="ops-top-context-mod">{activeTabLabel}</span>
          {activeSubLabel && (
            <>
              <span className="ops-top-context-sep">/</span>
              <strong className="ops-top-context-sub">{activeSubLabel}</strong>
            </>
          )}
        </div>
      </div>

      <div className="ops-top-right">
        <div className="ops-top-exports" role="group" aria-label="Xuất dữ liệu màn hình hiện tại">
          <button
            type="button"
            className="ops-top-btn ops-export-btn"
            disabled={!exportConfig?.onExportExcel || Boolean(busyType)}
            onClick={() => triggerExport('excel')}
            title={
              exportConfig?.title
                ? `Xuất Excel (.xlsx): ${exportConfig.title}`
                : 'Xuất Excel (.xlsx) màn hình hiện tại'
            }
          >
            <Icon name={busyType === 'excel' ? 'refresh' : 'fileSpreadsheet'} size={14} />
            <span>{busyType === 'excel' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}</span>
          </button>

          <button
            type="button"
            className="ops-top-btn ops-export-btn"
            disabled={!exportConfig?.onExportPdf || Boolean(busyType)}
            onClick={() => triggerExport('pdf')}
            title={
              exportConfig?.title
                ? `In / Tải PDF: ${exportConfig.title}`
                : 'In / Tải PDF màn hình hiện tại'
            }
          >
            <Icon name={busyType === 'pdf' ? 'refresh' : 'printer'} size={14} />
            <span>{busyType === 'pdf' ? 'Đang xuất...' : 'In / Tải PDF'}</span>
          </button>

          <button
            type="button"
            className="ops-top-btn ops-export-btn"
            onClick={onOpenTt78}
            title="Xem kiểm định 12 tiêu chí TT78 2.1.0, chữ ký XAdES-BES & Payload Hilo CQT"
          >
            <Icon name="shieldCheck" size={14} />
            <span>XML TT78 / Hilo</span>
          </button>
        </div>

        <span className="ops-admin-pill" title="Cổng mở công khai — không cần đăng nhập">
          <Icon name="globe" size={13} />
          <span>100% Public</span>
        </span>

        <button
          type="button"
          className="ops-top-btn ops-login-cta"
          onClick={onOpenAccess}
          title="Đăng ký Workspace Public & Quản lý Đồng thuận NĐ 13/2023"
        >
          <Icon name="shieldCheck" size={14} />
          <span>Đăng ký Shop</span>
        </button>

        <button
          type="button"
          className="ops-top-btn"
          onClick={onOpenCmd}
          title="Mở bảng lệnh nhanh (Ctrl+K)"
        >
          <Icon name="search" size={14} />
          <span className="ops-hide-xs">Tìm nhanh</span>
          <span className="ops-kbd">Ctrl+K</span>
        </button>
      </div>
    </header>
  );
}
