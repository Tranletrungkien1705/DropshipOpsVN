import React, { useMemo, useState } from 'react';
import {
  Award,
  BarChart3,
  Calculator,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  FileText,
  GitBranch,
  Globe,
  Layers,
  ListChecks,
  Mail,
  Package,
  PlayCircle,
  Search,
  ShieldCheck,
  ShoppingBag,
  SlidersHorizontal,
  Star,
  Store,
  Tag,
  TrendingUp,
  Users,
  Wallet,
  X,
  Zap
} from 'lucide-react';

const NAV_ICONS = {
  gitBranch: GitBranch,
  layers: Layers,
  tag: Tag,
  store: Store,
  package: Package,
  globe: Globe,
  users: Users,
  star: Star,
  calculator: Calculator,
  shieldCheck: ShieldCheck,
  mail: Mail,
  barChart: BarChart3,
  trendingUp: TrendingUp,
  shoppingBag: ShoppingBag,
  wallet: Wallet,
  play: PlayCircle,
  award: Award,
  zap: Zap,
  listChecks: ListChecks,
  stickyNote: FileText,
  search: Search,
  sliders: SlidersHorizontal
};

function NavIcon({ name, size = 18, strokeWidth = 1.85 }) {
  const Comp = NAV_ICONS[name] || Zap;
  return <Comp size={size} strokeWidth={strokeWidth} aria-hidden="true" className="ops-svg" />;
}

export default function Sidebar({
  groups = [],
  activeTab,
  activeSub,
  onSelectRoute,
  collapsed,
  onToggleCollapse,
  footerText,
  mobileOpen = false,
  onCloseMobile
}) {
  const [filter, setFilter] = useState('');
  const [openGroups, setOpenGroups] = useState({});

  const normalizedFilter = filter.trim().toLowerCase();

  const visibleGroups = useMemo(() => {
    if (!normalizedFilter) return groups;
    return groups
      .map((grp) => {
        const grpMatches = grp.title.toLowerCase().includes(normalizedFilter);
        const matchedItems = grpMatches
          ? grp.items
          : grp.items.filter(
              (item) =>
                item.label.toLowerCase().includes(normalizedFilter) ||
                (item.fullLabel || '').toLowerCase().includes(normalizedFilter)
            );
        if (matchedItems.length === 0) return null;
        return { ...grp, items: matchedItems };
      })
      .filter(Boolean);
  }, [groups, normalizedFilter]);

  function toggleGroup(groupId) {
    setOpenGroups((prev) => ({
      ...prev,
      [groupId]: !prev[groupId]
    }));
  }

  const classes = [
    'ops-sidebar',
    collapsed ? 'collapsed' : '',
    mobileOpen ? 'mobile-open' : ''
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <aside className={classes} aria-label="Điều hướng hệ thống DropshipOpsVN">
      <div className="ops-sidebar-head">
        <span className="ops-sidebar-title">Điều hướng Vận hành</span>
        <div className="row" style={{ gap: 4 }}>
          <button
            type="button"
            className="ops-collapse-btn"
            onClick={onToggleCollapse}
            aria-label={collapsed ? 'Mở rộng thanh điều hướng' : 'Thu gọn thanh điều hướng'}
            title={collapsed ? 'Mở rộng menu' : 'Thu gọn menu'}
          >
            {collapsed
              ? <ChevronRight size={16} strokeWidth={1.85} aria-hidden="true" />
              : <ChevronLeft size={16} strokeWidth={1.85} aria-hidden="true" />}
          </button>
          <button
            type="button"
            className="ops-mobile-close"
            onClick={onCloseMobile}
            aria-label="Đóng menu"
            title="Đóng menu"
          >
            <X size={18} strokeWidth={1.85} aria-hidden="true" />
          </button>
        </div>
      </div>

      {!collapsed && (
        <div className="ops-sidebar-search">
          <div className="input-icon-wrap">
            <Search size={15} strokeWidth={1.85} className="input-icon-left" aria-hidden="true" />
            <input
              type="text"
              placeholder="Lọc nhanh 40+ màn hình, 10 Master..."
              value={filter}
              onChange={(e) => setFilter(e.target.value)}
            />
          </div>
        </div>
      )}

      <nav className="ops-subnav" aria-label="Menu chính DropshipOps VN">
        {visibleGroups.length === 0 ? (
          <div className="muted" style={{ padding: '12px 10px', fontSize: 12 }}>
            Không tìm thấy màn hình phù hợp.
          </div>
        ) : (
          visibleGroups.map((grp) => {
            const isGroupActive = activeTab === grp.id;
            // Mặc định đóng hết các nhóm; người dùng bấm nhóm nào mở nhóm đó
            const isGroupExpanded = normalizedFilter ? true : !!openGroups[grp.id];

            if (collapsed) {
              return (
                <div key={grp.id} className="ops-nav-group-collapsed">
                  {grp.items.map((item) => {
                    const active = activeTab === grp.id && activeSub === item.id;
                    return (
                      <button
                        key={`${grp.id}:${item.id}`}
                        type="button"
                        data-subview={item.id}
                        className={`ops-sublink ${active ? 'active' : ''}`}
                        onClick={() => {
                          onSelectRoute?.(grp.id, item.id);
                          onCloseMobile?.();
                        }}
                        title={`${grp.title}: ${item.fullLabel || item.label}`}
                      >
                        <div className="ops-sublink-left">
                          <span className="ops-sublink-ico" aria-hidden="true">
                            <NavIcon name={item.iconName || grp.iconName || 'zap'} size={18} strokeWidth={1.85} />
                          </span>
                          <span className="ops-sublink-label">{item.label}</span>
                        </div>
                      </button>
                    );
                  })}
                </div>
              );
            }

            return (
              <div key={grp.id} className="ops-nav-group">
                <button
                  type="button"
                  className={`ops-nav-group-btn ${isGroupActive ? 'active' : ''}`}
                  onClick={() => toggleGroup(grp.id)}
                  aria-expanded={isGroupExpanded}
                >
                  <span className="ops-nav-group-left">
                    <span className="ops-nav-group-ico" aria-hidden="true">
                      <NavIcon name={grp.iconName || 'layers'} size={18} strokeWidth={1.85} />
                    </span>
                    <span className="ops-nav-group-text">{grp.title}</span>
                  </span>
                  <span className="ops-nav-group-chev" aria-hidden="true">
                    {isGroupExpanded
                      ? <ChevronDown size={16} strokeWidth={1.85} />
                      : <ChevronRight size={16} strokeWidth={1.85} />}
                  </span>
                </button>

                {isGroupExpanded && (
                  <div className="ops-nav-group-items">
                    {grp.items.map((item) => {
                      const active = activeTab === grp.id && activeSub === item.id;
                      return (
                        <button
                          key={`${grp.id}:${item.id}`}
                          type="button"
                          data-subview={item.id}
                          className={`ops-sublink ${active ? 'active' : ''}`}
                          onClick={() => {
                            onSelectRoute?.(grp.id, item.id);
                            onCloseMobile?.();
                          }}
                          title={item.fullLabel || item.label}
                        >
                          <div className="ops-sublink-left">
                            <span className="ops-sublink-ico" aria-hidden="true">
                              <NavIcon name={item.iconName || 'zap'} size={18} strokeWidth={1.85} />
                            </span>
                            <span className="ops-sublink-label">{item.label}</span>
                          </div>
                          {item.count !== undefined && (
                            <span className="ops-sublink-count">{item.count}</span>
                          )}
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>
            );
          })
        )}
      </nav>

      {!collapsed && (
        <div className="ops-sidebar-foot">
          <span className="row" style={{ gap: 6 }}>
            <span className="dot-live" />
            <span>{footerText || 'Sẵn sàng'}</span>
          </span>
          <span className="mono">v2.3</span>
        </div>
      )}
    </aside>
  );
}
