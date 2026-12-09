import React, { useMemo, useState } from 'react';
import Icon from './Icons';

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
  const [collapsedGroups, setCollapsedGroups] = useState({});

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
    setCollapsedGroups((prev) => ({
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
            <Icon name={collapsed ? 'chevronRight' : 'chevronLeft'} size={15} />
          </button>
          <button
            type="button"
            className="ops-mobile-close"
            onClick={onCloseMobile}
            aria-label="Đóng menu"
            title="Đóng menu"
          >
            ✕
          </button>
        </div>
      </div>

      {!collapsed && (
        <div className="ops-sidebar-search">
          <div className="input-icon-wrap">
            <Icon name="search" size={14} className="input-icon-left" />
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
            const isGroupExpanded = normalizedFilter
              ? true
              : isGroupActive || !collapsedGroups[grp.id];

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
                            <Icon name={item.iconName || grp.iconName || 'zap'} size={16} strokeWidth={1.8} />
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
                    <Icon name={grp.iconName || 'layers'} size={14} />
                    <span>{grp.title}</span>
                  </span>
                  <Icon name={isGroupExpanded ? 'chevronDown' : 'chevronRight'} size={14} />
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
                              <Icon name={item.iconName || 'zap'} size={15} strokeWidth={1.8} />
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
