import React, { useEffect, useRef, useState } from 'react';
import Icon from '../Icons';
import { api } from '../../api/client';

const METRICS = [
  { value: 'COD_RETURN_RATE', label: 'Tỷ lệ Hoàn COD (%)', defaultOp: 'GT', defaultVal: 10 },
  { value: 'MARGIN_DROP', label: 'Biên Lãi Ròng SKU (%)', defaultOp: 'LT', defaultVal: 15 },
  { value: 'SKU_STOCKOUT', label: 'Tồn kho Lô hàng (sản phẩm)', defaultOp: 'LTE', defaultVal: 50 }
];

export default function ThresholdAlertModal({
  open,
  onClose,
  initialRule = null,
  onSaved,
  notify
}) {
  const [form, setForm] = useState({
    ruleName: '',
    metricType: 'COD_RETURN_RATE',
    comparisonOp: 'GT',
    thresholdValue: 10,
    channelFilter: 'Tất cả',
    severity: 'HIGH',
    cooldownMinutes: 60,
    isEnabled: true
  });
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const backdropDownRef = useRef(false);

  useEffect(() => {
    if (!open) return;
    setError('');
    if (initialRule) {
      setForm({
        ruleName: initialRule.ruleName || '',
        metricType: initialRule.metricType || 'COD_RETURN_RATE',
        comparisonOp: initialRule.comparisonOp || 'GT',
        thresholdValue: Number(initialRule.thresholdValue ?? 10),
        channelFilter: initialRule.channelFilter || 'Tất cả',
        severity: initialRule.severity || 'HIGH',
        cooldownMinutes: Number(initialRule.cooldownMinutes ?? 60),
        isEnabled: initialRule.isEnabled !== false
      });
    } else {
      setForm({
        ruleName: 'Cảnh báo Tỷ lệ Hoàn COD vượt ngưỡng',
        metricType: 'COD_RETURN_RATE',
        comparisonOp: 'GT',
        thresholdValue: 10,
        channelFilter: 'Tất cả',
        severity: 'CRITICAL',
        cooldownMinutes: 60,
        isEnabled: true
      });
    }
  }, [open, initialRule]);

  if (!open) return null;

  function handleMetricChange(nextMetric) {
    const meta = METRICS.find((m) => m.value === nextMetric);
    setForm((prev) => ({
      ...prev,
      metricType: nextMetric,
      comparisonOp: meta?.defaultOp || prev.comparisonOp,
      thresholdValue: meta?.defaultVal ?? prev.thresholdValue,
      ruleName: initialRule?.id ? prev.ruleName : `Cảnh báo ${meta?.label || nextMetric}`
    }));
  }

  async function handleSubmit(e) {
    e.preventDefault();
    if (!form.ruleName.trim()) {
      setError('Vui lòng nhập tên quy tắc cảnh báo.');
      return;
    }
    setSaving(true);
    setError('');
    try {
      const payload = {
        ...form,
        thresholdValue: Number(form.thresholdValue) || 0,
        cooldownMinutes: Math.max(1, Number(form.cooldownMinutes) || 60)
      };
      const saved = initialRule?.id
        ? await api.bi.updateAlertRule(initialRule.id, payload)
        : await api.bi.createAlertRule(payload);
      notify?.(`Đã lưu quy tắc cảnh báo "${saved.ruleName}".`, 'ok');
      onSaved?.(saved);
      onClose?.();
    } catch (err) {
      const msg = err?.message || 'Không thể lưu quy tắc cảnh báo.';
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
      <div className="modal" role="dialog" aria-modal="true" aria-label="Cấu hình Quy tắc Cảnh báo Ngưỡng">
        <div className="modal-head">
          <div className="row" style={{ gap: 8 }}>
            <span className="login-badge-icon"><Icon name="alertTriangle" size={17} /></span>
            <div>
              <h2>{initialRule?.id ? 'Chỉnh sửa Quy tắc Cảnh báo Ngưỡng' : 'Tạo Quy tắc Cảnh báo Ngưỡng BI'}</h2>
              <div className="muted" style={{ fontSize: 11.5 }}>
                AlertEvaluationWorker tự động quét định kỳ hoàn COD, biên lãi ròng và tồn kho SKU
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
                <label htmlFor="rule-name">Tên quy tắc cảnh báo *</label>
                <input
                  id="rule-name"
                  type="text"
                  value={form.ruleName}
                  onChange={(e) => setForm((p) => ({ ...p, ruleName: e.target.value }))}
                  required
                />
              </div>

              <div className="f-item">
                <label htmlFor="rule-metric">Chỉ số theo dõi</label>
                <select
                  id="rule-metric"
                  value={form.metricType}
                  onChange={(e) => handleMetricChange(e.target.value)}
                >
                  {METRICS.map((m) => (
                    <option key={m.value} value={m.value}>{m.label}</option>
                  ))}
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="rule-channel">Phạm vi Kênh</label>
                <select
                  id="rule-channel"
                  value={form.channelFilter}
                  onChange={(e) => setForm((p) => ({ ...p, channelFilter: e.target.value }))}
                >
                  <option value="Tất cả">Tất cả kênh</option>
                  <option value="TikTok Shop">TikTok Shop</option>
                  <option value="Shopee">Shopee</option>
                  <option value="Facebook Ads">Facebook Ads</option>
                  <option value="Zalo OA">Zalo OA</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="rule-op">Điều kiện so sánh</label>
                <select
                  id="rule-op"
                  value={form.comparisonOp}
                  onChange={(e) => setForm((p) => ({ ...p, comparisonOp: e.target.value }))}
                >
                  <option value="GT">Lớn hơn (&gt;)</option>
                  <option value="GTE">Lớn hơn hoặc bằng (&ge;)</option>
                  <option value="LT">Nhỏ hơn (&lt;)</option>
                  <option value="LTE">Nhỏ hơn hoặc bằng (&le;)</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="rule-threshold">Giá trị ngưỡng</label>
                <input
                  id="rule-threshold"
                  type="number"
                  step="0.1"
                  value={form.thresholdValue}
                  onChange={(e) => setForm((p) => ({ ...p, thresholdValue: e.target.value }))}
                  required
                />
              </div>

              <div className="f-item">
                <label htmlFor="rule-severity">Mức độ nghiêm trọng</label>
                <select
                  id="rule-severity"
                  value={form.severity}
                  onChange={(e) => setForm((p) => ({ ...p, severity: e.target.value }))}
                >
                  <option value="CRITICAL">CRITICAL (Khẩn cấp)</option>
                  <option value="HIGH">HIGH (Cao)</option>
                  <option value="MEDIUM">MEDIUM (Trung bình)</option>
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="rule-cooldown">Thời gian nghỉ giữa 2 lần báo (phút)</label>
                <input
                  id="rule-cooldown"
                  type="number"
                  min="1"
                  value={form.cooldownMinutes}
                  onChange={(e) => setForm((p) => ({ ...p, cooldownMinutes: e.target.value }))}
                />
              </div>
            </div>

            <label className="row" style={{ gap: 8, cursor: 'pointer', fontSize: 12.5, fontWeight: 600 }}>
              <input
                type="checkbox"
                checked={form.isEnabled}
                onChange={(e) => setForm((p) => ({ ...p, isEnabled: e.target.checked }))}
              />
              <span>Bật theo dõi tự động</span>
            </label>
          </div>

          <div className="modal-foot">
            <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
            <button type="submit" className="btn primary sm" disabled={saving}>
              <Icon name="checkCircle" size={14} />
              <span>{saving ? 'Đang lưu...' : 'Lưu quy tắc'}</span>
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
