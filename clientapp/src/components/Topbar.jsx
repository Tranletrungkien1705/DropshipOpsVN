import React from 'react';
import Icon from './Icons';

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
  activeTab,
  onSelectTab,
  onOpenCmd,
  onOpenAccess,
  onToggleMobileNav,
  mobileNavOpen,
  dbProvider
}) {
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
          onClick={() => onSelectTab('overview')}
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
      </div>

      <nav className="ops-top-tabs" aria-label="Phân hệ Dropshipping">
        {TOP_TABS.map((t) => (
          <button
            key={t.id}
            type="button"
            data-toptab={t.id}
            className={`ops-top-tab ${activeTab === t.id ? 'active' : ''}`}
            onClick={() => onSelectTab(t.id)}
          >
            <Icon name={t.iconName} size={15} strokeWidth={1.9} />
            <span>{t.label}</span>
          </button>
        ))}
      </nav>

      <div className="ops-top-right">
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
