import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../components/Icons';
import SubscribePulseModal from '../components/bi/SubscribePulseModal';
import ThresholdAlertModal from '../components/bi/ThresholdAlertModal';
import ScheduledDigestDrawer from '../components/bi/ScheduledDigestDrawer';
import AlertHistoryLog from '../components/bi/AlertHistoryLog';
import { api, fmtDate } from '../api/client';
import { useVinaPageExport } from '../vinacore-ui';

const CADENCE_LABELS = {
  HOURLY: 'Mỗi giờ',
  DAILY: 'Hàng ngày',
  WEEKLY: 'Hàng tuần'
};

const DELIVERY_LABELS = {
  ZALO_ZNS: 'Zalo ZNS',
  EMAIL: 'Email',
  IN_APP: 'In-App',
  WEBHOOK: 'Webhook'
};

const METRIC_LABELS = {
  COD_RETURN_RATE: 'Tỷ lệ Hoàn COD (%)',
  MARGIN_DROP: 'Biên Lãi Ròng (%)',
  SKU_STOCKOUT: 'Tồn kho SKU (sp)'
};

const OP_SYMBOLS = {
  GT: '>',
  GTE: '≥',
  LT: '<',
  LTE: '≤'
};

export default function PulseSubscriptionsPage({ notify }) {
  const [subTab, setSubTab] = useState('pulses');
  const [pulses, setPulses] = useState([]);
  const [rules, setRules] = useState([]);
  const [openEventsCount, setOpenEventsCount] = useState(0);
  const [loading, setLoading] = useState(true);

  const [pulseModalOpen, setPulseModalOpen] = useState(false);
  const [editingPulse, setEditingPulse] = useState(null);
  const [ruleModalOpen, setRuleModalOpen] = useState(false);
  const [editingRule, setEditingRule] = useState(null);

  const [digestDrawerOpen, setDigestDrawerOpen] = useState(false);
  const [activeDigest, setActiveDigest] = useState(null);
  const [sendingPulseId, setSendingPulseId] = useState(null);
  const [evaluating, setEvaluating] = useState(false);
  const [historyRefresh, setHistoryRefresh] = useState(0);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      const [pRes, rRes] = await Promise.all([
        api.bi.listPulses(),
        api.bi.listAlertRules()
      ]);
      setPulses(Array.isArray(pRes?.items) ? pRes.items : []);
      setRules(Array.isArray(rRes?.items) ? rRes.items : []);
      setOpenEventsCount(Number(rRes?.openEventsCount ?? 0));
    } catch (err) {
      notify?.(err?.message || 'Không tải được dữ liệu Lịch Pulse & Cảnh báo.', 'err');
    } finally {
      setLoading(false);
    }
  }, [notify]);

  useEffect(() => {
    loadAll();
  }, [loadAll]);

  useVinaPageExport(() => {
    const buildPayload = () => ({
      title: 'Lịch Pulse Báo cáo & Quy tắc Cảnh báo Ngưỡng BI',
      sheetName: 'BiPulseAlerts',
      fileName: 'DropshipOpsVN-BI-Pulse-Alerts',
      columns: ['Mã', 'Tên cấu hình', 'Loại / Chỉ số', 'Tần suất / Ngưỡng', 'Trạng thái', 'Số lần chạy'],
      rows: [
        ...pulses.map((p) => [
          p.code,
          p.name,
          `Pulse (${p.deliveryChannel})`,
          CADENCE_LABELS[p.cadence] || p.cadence,
          p.isEnabled ? 'Đang bật' : 'Tạm tắt',
          p.sendCount
        ]),
        ...rules.map((r) => [
          r.code,
          r.ruleName,
          METRIC_LABELS[r.metricType] || r.metricType,
          `${OP_SYMBOLS[r.comparisonOp] || r.comparisonOp} ${r.thresholdValue}`,
          r.isEnabled ? 'Đang bật' : 'Tạm tắt',
          r.triggerCount
        ])
      ]
    });
    return {
      title: 'Pulse & Cảnh báo BI',
      onExportExcel: () => api.export.tableXlsx(buildPayload(), 'DropshipOpsVN-BI-Pulse-Alerts.xlsx'),
      onExportPdf: () => api.export.tablePdf(buildPayload(), 'DropshipOpsVN-BI-Pulse-Alerts.pdf')
    };
  }, [pulses, rules]);

  async function handleSendTest(pulseId) {
    setSendingPulseId(pulseId);
    try {
      const res = await api.bi.sendTestPulse(pulseId);
      setActiveDigest(res?.digest || null);
      setDigestDrawerOpen(true);
      notify?.('Đã tổng hợp bản tin. App chưa nối kênh Zalo, email nên chưa gửi cho ai.', 'ok');
      await loadAll();
    } catch (err) {
      notify?.(err?.message || 'Không tổng hợp được bản tin Pulse.', 'err');
    } finally {
      setSendingPulseId(null);
    }
  }

  async function handleTogglePulse(p) {
    try {
      await api.bi.updatePulse(p.id, { ...p, isEnabled: !p.isEnabled });
      notify?.(`Đã ${p.isEnabled ? 'tạm tắt' : 'bật'} lịch Pulse "${p.name}".`, 'ok');
      await loadAll();
    } catch (err) {
      notify?.(err?.message || 'Không cập nhật được trạng thái lịch Pulse.', 'err');
    }
  }

  async function handleDeletePulse(p) {
    try {
      await api.bi.deletePulse(p.id);
      notify?.(`Đã xóa lịch Pulse "${p.name}".`, 'ok');
      await loadAll();
    } catch (err) {
      notify?.(err?.message || 'Không xóa được lịch Pulse.', 'err');
    }
  }

  async function handleToggleRule(r) {
    try {
      await api.bi.updateAlertRule(r.id, { ...r, isEnabled: !r.isEnabled });
      notify?.(`Đã ${r.isEnabled ? 'tạm tắt' : 'bật'} quy tắc "${r.ruleName}".`, 'ok');
      await loadAll();
    } catch (err) {
      notify?.(err?.message || 'Không cập nhật được quy tắc.', 'err');
    }
  }

  async function handleEvaluateNow() {
    setEvaluating(true);
    try {
      const res = await api.bi.evaluateAlertRules();
      const count = res?.triggeredCount ?? 0;
      notify?.(`Đã chạy đánh giá toàn bộ quy tắc ngưỡng — kích hoạt ${count} sự kiện mới.`, count > 0 ? 'ok' : 'ok');
      setHistoryRefresh((n) => n + 1);
      await loadAll();
      if (count > 0) setSubTab('history');
    } catch (err) {
      notify?.(err?.message || 'Không chạy được bộ đánh giá quy tắc.', 'err');
    } finally {
      setEvaluating(false);
    }
  }

  const enabledPulses = pulses.filter((p) => p.isEnabled).length;
  const totalDispatches = pulses.reduce((acc, p) => acc + Number(p.sendCount || 0), 0);
  const enabledRules = rules.filter((r) => r.isEnabled).length;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
      <div className="view-header" style={{ marginBottom: 0 }}>
        <div>
          <h1 className="view-title">
            <Icon name="zap" size={20} />
            <span>Lịch Gửi Pulse Định Kỳ &amp; Cảnh Báo Ngưỡng BI</span>
          </h1>
          <p className="view-subtitle">
            Tự động tổng hợp bản tin P&amp;L hàng ngày, hàng tuần để xem trong app (chưa nối kênh gửi Zalo, email) và giám sát hoàn COD, tụt biên lãi, cạn tồn SKU theo thời gian thực.
          </p>
        </div>

        <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
          <button
            type="button"
            className="btn ghost sm"
            onClick={handleEvaluateNow}
            disabled={evaluating}
          >
            <Icon name="refresh" size={14} />
            <span>{evaluating ? 'Đang quét ngưỡng...' : 'Quét Ngưỡng Ngay'}</span>
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => { setEditingRule(null); setRuleModalOpen(true); }}
          >
            <Icon name="alertTriangle" size={14} />
            <span>+ Quy tắc Ngưỡng</span>
          </button>
          <button
            type="button"
            className="btn primary sm"
            onClick={() => { setEditingPulse(null); setPulseModalOpen(true); }}
          >
            <Icon name="plus" size={14} />
            <span>+ Đăng ký Pulse</span>
          </button>
        </div>
      </div>

      {/* KPI Summary */}
      <div className="kpi-grid" style={{ marginBottom: 0 }}>
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Lịch Pulse đang bật</span>
            <span className="kpi-icon tone-ok"><Icon name="mail" size={16} /></span>
          </div>
          <div className="kpi-val">{enabledPulses} / {pulses.length}</div>
          <div className="kpi-sub"><span>Tổng {totalDispatches} bản tin đã phát</span></div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Quy tắc Ngưỡng đang chạy</span>
            <span className="kpi-icon tone-info"><Icon name="sliders" size={16} /></span>
          </div>
          <div className="kpi-val">{enabledRules} / {rules.length}</div>
          <div className="kpi-sub"><span>Hoàn COD · Tụt Biên · Cạn Tồn SKU</span></div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Cảnh báo Chưa xử lý (OPEN)</span>
            <span className={`kpi-icon ${openEventsCount > 0 ? 'tone-warn' : 'tone-ok'}`}>
              <Icon name="alertTriangle" size={16} />
            </span>
          </div>
          <div className="kpi-val" style={{ color: openEventsCount > 0 ? 'var(--err)' : undefined }}>
            {openEventsCount}
          </div>
          <div className="kpi-sub"><span>AlertEvaluationWorker quét tự động mỗi 2 phút</span></div>
        </div>
      </div>

      {/* Sub-tabs */}
      <div className="pill-tabs">
        <button
          type="button"
          className={`pill-tab ${subTab === 'pulses' ? 'active' : ''}`}
          onClick={() => setSubTab('pulses')}
        >
          Lịch Pulse định kỳ ({pulses.length})
        </button>
        <button
          type="button"
          className={`pill-tab ${subTab === 'rules' ? 'active' : ''}`}
          onClick={() => setSubTab('rules')}
        >
          Quy tắc Cảnh báo Ngưỡng ({rules.length})
        </button>
        <button
          type="button"
          className={`pill-tab ${subTab === 'history' ? 'active' : ''}`}
          onClick={() => setSubTab('history')}
        >
          Nhật ký Sự kiện Cảnh báo {openEventsCount > 0 ? `(${openEventsCount} mở)` : ''}
        </button>
      </div>

      {subTab === 'pulses' && (
        <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
          <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
            <h3 className="card-title" style={{ fontSize: 14 }}>Danh sách Đăng ký Báo cáo Định kỳ</h3>
            <span className="badge primary tnum">{pulses.length} lịch</span>
          </div>
          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table className="master-table">
              <thead>
                <tr>
                  <th>Mã &amp; Tên lịch Pulse</th>
                  <th>Báo cáo nguồn</th>
                  <th>Tần suất</th>
                  <th>Kênh &amp; Người nhận</th>
                  <th>Bản tin gần nhất</th>
                  <th className="right">Số lần tổng hợp</th>
                  <th>Trạng thái</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan={8} className="center muted" style={{ padding: 24 }}>Đang tải danh sách lịch Pulse...</td>
                  </tr>
                ) : pulses.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="center muted" style={{ padding: 24 }}>Chưa có lịch Pulse nào. Nhấn &ldquo;+ Đăng ký Pulse&rdquo; để tạo.</td>
                  </tr>
                ) : (
                  pulses.map((p) => (
                    <tr key={p.id}>
                      <td>
                        <div className="mono muted" style={{ fontSize: 11 }}>{p.code}</div>
                        <div style={{ fontWeight: 700 }}>{p.name}</div>
                      </td>
                      <td>
                        <div>{p.reportKey}</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>
                          Kênh: {p.channelFilter || 'Tất cả'}
                        </div>
                      </td>
                      <td>
                        <span className="badge info">{CADENCE_LABELS[p.cadence] || p.cadence}</span>
                        <div className="muted tnum" style={{ fontSize: 11, marginTop: 2 }}>
                          Kế tiếp: {fmtDate(p.nextRunAtUtc)}
                        </div>
                      </td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{DELIVERY_LABELS[p.deliveryChannel] || p.deliveryChannel}</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>{p.recipientTarget}</div>
                      </td>
                      <td style={{ minWidth: 200, maxWidth: 300 }}>
                        <div style={{ fontSize: 12 }}>{p.lastDigestSummary || 'Chưa phát bản tin nào'}</div>
                        {p.lastSentAtUtc && (
                          <div className="muted tnum" style={{ fontSize: 11 }}>Lúc: {fmtDate(p.lastSentAtUtc)}</div>
                        )}
                      </td>
                      <td className="right mono tnum" style={{ fontWeight: 700 }}>{p.sendCount}</td>
                      <td>
                        <button
                          type="button"
                          className={`badge ${p.isEnabled ? 'success' : 'secondary'}`}
                          style={{ border: 'none', cursor: 'pointer' }}
                          onClick={() => handleTogglePulse(p)}
                          title="Bấm để bật/tắt"
                        >
                          {p.isEnabled ? 'Đang bật' : 'Tạm tắt'}
                        </button>
                      </td>
                      <td className="right" style={{ whiteSpace: 'nowrap' }}>
                        <button
                          type="button"
                          className="btn primary xs"
                          disabled={sendingPulseId === p.id}
                          onClick={() => handleSendTest(p.id)}
                          style={{ marginRight: 4 }}
                        >
                          <Icon name="send" size={12} />
                          <span>{sendingPulseId === p.id ? 'Đang tổng hợp...' : 'Xem thử'}</span>
                        </button>
                        <button
                          type="button"
                          className="btn gray xs"
                          onClick={() => { setEditingPulse(p); setPulseModalOpen(true); }}
                          style={{ marginRight: 4 }}
                          aria-label={`Sửa ${p.name}`}
                        >
                          <Icon name="edit" size={12} />
                        </button>
                        <button
                          type="button"
                          className="btn gray xs"
                          onClick={() => handleDeletePulse(p)}
                          aria-label={`Xóa ${p.name}`}
                        >
                          <Icon name="trash" size={12} />
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {subTab === 'rules' && (
        <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
          <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0 }}>
            <h3 className="card-title" style={{ fontSize: 14 }}>Quy tắc Cảnh báo Ngưỡng Tự động</h3>
            <span className="badge primary tnum">{rules.length} quy tắc</span>
          </div>
          <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
            <table className="master-table">
              <thead>
                <tr>
                  <th>Mã &amp; Tên quy tắc</th>
                  <th>Chỉ số theo dõi</th>
                  <th>Ngưỡng kích hoạt</th>
                  <th>Kênh lọc</th>
                  <th>Mức độ</th>
                  <th className="right">Số lần báo</th>
                  <th>Trạng thái</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rules.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="center muted" style={{ padding: 24 }}>Chưa có quy tắc cảnh báo ngưỡng nào.</td>
                  </tr>
                ) : (
                  rules.map((r) => (
                    <tr key={r.id}>
                      <td>
                        <div className="mono muted" style={{ fontSize: 11 }}>{r.code}</div>
                        <div style={{ fontWeight: 700 }}>{r.ruleName}</div>
                      </td>
                      <td>{METRIC_LABELS[r.metricType] || r.metricType}</td>
                      <td className="mono tnum" style={{ fontWeight: 700 }}>
                        {OP_SYMBOLS[r.comparisonOp] || r.comparisonOp} {Number(r.thresholdValue).toFixed(1)}
                      </td>
                      <td>{r.channelFilter || 'Tất cả'}</td>
                      <td>
                        <span className={`badge ${r.severity === 'CRITICAL' ? 'danger' : r.severity === 'HIGH' ? 'warning' : 'info'}`}>
                          {r.severity}
                        </span>
                      </td>
                      <td className="right mono tnum">{r.triggerCount}</td>
                      <td>
                        <button
                          type="button"
                          className={`badge ${r.isEnabled ? 'success' : 'secondary'}`}
                          style={{ border: 'none', cursor: 'pointer' }}
                          onClick={() => handleToggleRule(r)}
                        >
                          {r.isEnabled ? 'Đang bật' : 'Tạm tắt'}
                        </button>
                      </td>
                      <td className="right" style={{ whiteSpace: 'nowrap' }}>
                        <button
                          type="button"
                          className="btn gray xs"
                          onClick={() => { setEditingRule(r); setRuleModalOpen(true); }}
                        >
                          <Icon name="edit" size={12} />
                          <span>Sửa</span>
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {subTab === 'history' && (
        <AlertHistoryLog
          refreshSignal={historyRefresh}
          notify={notify}
          onUpdated={loadAll}
        />
      )}

      <SubscribePulseModal
        open={pulseModalOpen}
        onClose={() => setPulseModalOpen(false)}
        initialPulse={editingPulse}
        onSaved={loadAll}
        notify={notify}
      />

      <ThresholdAlertModal
        open={ruleModalOpen}
        onClose={() => setRuleModalOpen(false)}
        initialRule={editingRule}
        onSaved={loadAll}
        notify={notify}
      />

      <ScheduledDigestDrawer
        open={digestDrawerOpen}
        onClose={() => setDigestDrawerOpen(false)}
        digest={activeDigest}
        onResend={handleSendTest}
        resending={Boolean(sendingPulseId)}
      />
    </div>
  );
}
