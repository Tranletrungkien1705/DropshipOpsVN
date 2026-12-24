import React, { useEffect, useRef, useState } from 'react';
import Icon from '../Icons';
import { api } from '../../api/client';

const REPORT_OPTIONS = [
  { key: 'revenue-pnl', label: '01. Doanh thu & Lợi nhuận Ròng (Net P&L)' },
  { key: 'sku-profitability', label: '02. Hiệu quả SKU & Ma trận 5 Kênh' },
  { key: 'inventory-aging', label: '03. Nhập-Xuất-Tồn & Tuổi tồn kho' },
  { key: 'cod-fulfillment', label: '04. Giao nhận & Phân tích Hoàn COD' },
  { key: 'cashflow-reconciliation', label: '05. Dòng tiền & Đối soát Sàn' },
  { key: 'marketing-koc-roas', label: '06. Ads, Video 9:16 & KOC ROAS' },
  { key: 'tax-tt78-register', label: '07. Thuế 2026 & Bảng kê HĐĐT TT78' },
  { key: 'after-sales-quality', label: '08. Bảo hành & Tỷ lệ Lỗi Xưởng' }
];

export default function SubscribePulseModal({
  open,
  onClose,
  initialPulse = null,
  defaultReportKey = 'revenue-pnl',
  defaultChannel = 'Tất cả',
  onSaved,
  onOpenFullHub,
  notify
}) {
  const [form, setForm] = useState({
    name: '',
    reportKey: defaultReportKey || 'revenue-pnl',
    channelFilter: defaultChannel || 'Tất cả',
    categoryFilter: 'Tất cả',
    cadence: 'DAILY',
    scheduleTimeUtc: '01:00',
    dayOfWeek: 'MON',
    deliveryChannel: 'ZALO_ZNS',
    recipientTarget: 'Chủ Shop · Zalo OA 0903***881',
    isEnabled: true
  });
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const backdropDownRef = useRef(false);

  useEffect(() => {
    if (!open) return;
    setError('');
    if (initialPulse) {
      setForm({
        name: initialPulse.name || '',
        reportKey: initialPulse.reportKey || 'revenue-pnl',
        channelFilter: initialPulse.channelFilter || 'Tất cả',
        categoryFilter: initialPulse.categoryFilter || 'Tất cả',
        cadence: initialPulse.cadence || 'DAILY',
        scheduleTimeUtc: initialPulse.scheduleTimeUtc || '01:00',
        dayOfWeek: initialPulse.dayOfWeek || 'MON',
        deliveryChannel: initialPulse.deliveryChannel || 'ZALO_ZNS',
        recipientTarget: initialPulse.recipientTarget || '',
        isEnabled: initialPulse.isEnabled !== false
      });
    } else {
      setForm({
        name: `Bản tin ${REPORT_OPTIONS.find((r) => r.key === (defaultReportKey || 'revenue-pnl'))?.label?.replace(/^\d+\.\s*/, '') || 'Doanh thu & Net P&L'}`,
        reportKey: defaultReportKey || 'revenue-pnl',
        channelFilter: defaultChannel || 'Tất cả',
        categoryFilter: 'Tất cả',
        cadence: 'DAILY',
        scheduleTimeUtc: '01:00',
        dayOfWeek: 'MON',
        deliveryChannel: 'ZALO_ZNS',
        recipientTarget: 'Chủ Shop · Zalo OA 0903***881',
        isEnabled: true
      });
    }
  }, [open, initialPulse, defaultReportKey, defaultChannel]);

  if (!open) return null;

  async function handleSubmit(e) {
    e.preventDefault();
    if (!form.name.trim() || !form.recipientTarget.trim()) {
      setError('Vui lòng nhập tên lịch Pulse và đích nhận thông báo.');
      return;
    }
    setSaving(true);
    setError('');
    try {
      const saved = initialPulse?.id
        ? await api.bi.updatePulse(initialPulse.id, form)
        : await api.bi.createPulse(form);
      notify?.(
        initialPulse?.id
          ? `Đã cập nhật lịch Pulse "${saved.name}".`
          : `Đã đăng ký lịch gửi Pulse "${saved.name}".`,
        'ok'
      );
      onSaved?.(saved);
      onClose?.();
    } catch (err) {
      const msg = err?.message || 'Không thể lưu lịch Pulse định kỳ.';
      setError(msg);
      notify?.(msg, 'err');
    } finally {
      setSaving(false);
    }
  }

  return (
    <div
      className="modal-bg"
      role="presentation"
      onMouseDown={(e) => { backdropDownRef.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (backdropDownRef.current && e.target === e.currentTarget) onClose?.();
        backdropDownRef.current = false;
      }}
    >
      <div className="modal" role="dialog" aria-modal="true" aria-label="Đăng ký Báo cáo Pulse định kỳ">
        <div className="modal-head">
          <div className="row" style={{ gap: 8 }}>
            <span className="login-badge-icon"><Icon name="mail" size={17} /></span>
            <div>
              <h2>{initialPulse?.id ? 'Chỉnh sửa Lịch gửi Pulse BI' : 'Đăng ký Nhận Báo cáo Pulse Định kỳ'}</h2>
              <div className="muted" style={{ fontSize: 11.5 }}>
                Tự động tổng hợp số liệu từ DB thành bản tin xem trong app. Kênh Zalo ZNS / Email / Webhook chưa được nối
              </div>
            </div>
          </div>
          <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng">
            <Icon name="x" size={15} />
          </button>
        </div>

        <form onSubmit={handleSubmit}>
          <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {error && (
              <div className="login-error-alert" role="alert">
                <Icon name="alertTriangle" size={15} />
                <span>{error}</span>
              </div>
            )}

            <div className="form-grid">
              <div className="f-item span-2-desktop" style={{ gridColumn: '1 / -1' }}>
                <label htmlFor="pulse-name">Tên lịch gửi bản tin Pulse *</label>
                <input
                  id="pulse-name"
                  type="text"
                  value={form.name}
                  onChange={(e) => setForm((p) => ({ ...p, name: e.target.value }))}
                  placeholder="Ví dụ: Bản tin P&L 08:00 sáng hàng ngày"
                  required
                />
              </div>

              <div className="f-item">
                <label htmlFor="pulse-report">Báo cáo BI nguồn</label>
                <select
                  id="pulse-report"
                  value={form.reportKey}
                  onChange={(e) => setForm((p) => ({ ...p, reportKey: e.target.value }))}
                >
                  {REPORT_OPTIONS.map((r) => (
                    <option key={r.key} value={r.key}>{r.label}</option>
                  ))}
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="pulse-channel">Lọc Kênh bán</label>
                <select
                  id="pulse-channel"
                  value={form.channelFilter}
                  onChange={(e) => setForm((p) => ({ ...p, channelFilter: e.target.value }))}
                >
                  <option value="Tất cả">Tất cả kênh</option>
                  <option value="TikTok Shop">TikTok Shop</option>
                  <option value="Shopee">Shopee</option>
                  <option value="Facebook Ads">Facebook Ads</option>
                  <option value="Zalo OA">Zalo OA</option>
                  <option value="B2B Doanh nghiệp">B2B Doanh nghiệp</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="pulse-cadence">Tần suất gửi</label>
                <select
                  id="pulse-cadence"
                  value={form.cadence}
                  onChange={(e) => setForm((p) => ({ ...p, cadence: e.target.value }))}
                >
                  <option value="HOURLY">Mỗi giờ (Hourly Pulse)</option>
                  <option value="DAILY">Hàng ngày (Daily 08:00)</option>
                  <option value="WEEKLY">Hàng tuần (Weekly)</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="pulse-delivery">Kênh nhận bản tin</label>
                <select
                  id="pulse-delivery"
                  value={form.deliveryChannel}
                  onChange={(e) => setForm((p) => ({ ...p, deliveryChannel: e.target.value }))}
                >
                  <option value="ZALO_ZNS">Zalo ZNS</option>
                  <option value="EMAIL">Email Báo cáo</option>
                  <option value="IN_APP">Thông báo trong App</option>
                  <option value="WEBHOOK">Webhook JSON</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="pulse-time">Giờ gửi (UTC)</label>
                <input
                  id="pulse-time"
                  type="text"
                  value={form.scheduleTimeUtc}
                  onChange={(e) => setForm((p) => ({ ...p, scheduleTimeUtc: e.target.value }))}
                  placeholder="01:00"
                />
              </div>

              <div className="f-item">
                <label htmlFor="pulse-dow">Thứ (khi chọn Hàng tuần)</label>
                <select
                  id="pulse-dow"
                  value={form.dayOfWeek}
                  onChange={(e) => setForm((p) => ({ ...p, dayOfWeek: e.target.value }))}
                  disabled={form.cadence !== 'WEEKLY'}
                >
                  <option value="MON">Thứ Hai</option>
                  <option value="TUE">Thứ Ba</option>
                  <option value="WED">Thứ Tư</option>
                  <option value="THU">Thứ Năm</option>
                  <option value="FRI">Thứ Sáu</option>
                  <option value="SAT">Thứ Bảy</option>
                  <option value="SUN">Chủ Nhật</option>
                </select>
              </div>

              <div className="f-item span-2-desktop" style={{ gridColumn: '1 / -1' }}>
                <label htmlFor="pulse-recipient">Người nhận / SĐT Zalo / Email / URL Webhook *</label>
                <input
                  id="pulse-recipient"
                  type="text"
                  value={form.recipientTarget}
                  onChange={(e) => setForm((p) => ({ ...p, recipientTarget: e.target.value }))}
                  placeholder="Ví dụ: ops@dropshipopsvn.vn hoặc Zalo OA 0903***881"
                  required
                />
              </div>
            </div>

            <label className="row" style={{ gap: 8, cursor: 'pointer', fontSize: 12.5, fontWeight: 600 }}>
              <input
                type="checkbox"
                checked={form.isEnabled}
                onChange={(e) => setForm((p) => ({ ...p, isEnabled: e.target.checked }))}
              />
              <span>Kích hoạt tự động chạy theo lịch ngay sau khi lưu</span>
            </label>
          </div>

          <div className="modal-foot" style={{ justifyContent: 'space-between', flexWrap: 'wrap' }}>
            {onOpenFullHub ? (
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => {
                  onClose?.();
                  onOpenFullHub();
                }}
              >
                <Icon name="sliders" size={14} />
                <span>Mở Trung tâm Pulse &amp; Cảnh báo</span>
              </button>
            ) : <span />}

            <div className="row" style={{ gap: 8 }}>
              <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
              <button type="submit" className="btn primary sm" disabled={saving}>
                <Icon name="checkCircle" size={14} />
                <span>{saving ? 'Đang lưu...' : (initialPulse?.id ? 'Lưu thay đổi' : 'Đăng ký Pulse')}</span>
              </button>
            </div>
          </div>
        </form>
      </div>
    </div>
  );
}
