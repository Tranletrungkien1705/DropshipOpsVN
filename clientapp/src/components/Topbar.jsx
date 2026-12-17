import React from 'react';
import {
  Globe,
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
  Search,
  ShieldCheck
} from 'lucide-react';
import {
  VinaAppSwitcherButton,
  VinaLanguageSwitcher,
  VinaNotifBell
} from '../vinacore-ui/index.js';

export const TOP_TABS = [
  { id: 'overview', label: 'Luồng 6 Bước', iconName: 'gitBranch' },
  { id: 'masters', label: 'Master (10)', iconName: 'layers' },
  { id: 'reports', label: 'Báo cáo (8)', iconName: 'barChart' },
  { id: 'sourcing', label: 'Nguồn 1688', iconName: 'store' },
  { id: 'workflows', label: 'Workflow', iconName: 'sliders' },
  { id: 'orders-fulfill', label: 'Đơn & Kho', iconName: 'shoppingBag' },
  { id: 'content-koc', label: 'Video & KOC', iconName: 'play' },
  { id: 'finance-law', label: 'Thuế & CSKH', iconName: 'shieldCheck' },
  { id: 'nd117-tax', label: 'Thuế TMĐT NĐ 117', iconName: 'calculator' }
];

export default function Topbar({
  activeTabLabel = 'Luồng 6 Bước',
  activeSubLabel = '',
  onSelectTab,
  onOpenCmd,
  onOpenAccess,
  onToggleMobileNav,
  mobileNavOpen,
  sidebarCollapsed = false,
  onToggleSidebar,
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
          <Menu size={18} strokeWidth={1.85} aria-hidden="true" />
        </button>

        <button
          type="button"
          className="ops-top-btn ops-desktop-toggle"
          onClick={onToggleSidebar}
          aria-label={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
          title={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
        >
          {sidebarCollapsed
            ? <PanelLeftOpen size={18} strokeWidth={1.85} aria-hidden="true" />
            : <PanelLeftClose size={18} strokeWidth={1.85} aria-hidden="true" />}
        </button>

        <VinaAppSwitcherButton />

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
        <VinaNotifBell />
        <VinaLanguageSwitcher />

        <span className="ops-admin-pill" title="Cổng mở công khai — không cần đăng nhập">
          <Globe size={15} strokeWidth={1.85} aria-hidden="true" />
          <span>100% Public</span>
        </span>

        <button
          type="button"
          className="ops-top-btn ops-login-cta"
          onClick={onOpenAccess}
          title="Đăng ký Workspace Public & Quản lý Đồng thuận NĐ 13/2023"
        >
          <ShieldCheck size={16} strokeWidth={1.85} aria-hidden="true" />
          <span>Đăng ký Shop</span>
        </button>

        <button
          type="button"
          className="ops-top-btn"
          onClick={onOpenCmd}
          title="Mở bảng lệnh nhanh (Ctrl+K)"
        >
          <Search size={16} strokeWidth={1.85} aria-hidden="true" />
          <span className="ops-hide-xs">Tìm nhanh</span>
          <span className="ops-kbd">Ctrl+K</span>
        </button>
      </div>
    </header>
  );
}
