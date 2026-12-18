import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../Icons';
import PaginationBar from '../PaginationBar';
import { api, fmtDate } from '../../api/client';

const METRIC_LABELS = {
  COD_RETURN_RATE: 'Hoàn COD (%)',
  MARGIN_DROP: 'Tụt biên lãi (%)',
  SKU_STOCKOUT: 'Cạn tồn SKU'
};

function severityTone(sev) {
  if (sev === 'CRITICAL') return 'danger';
  if (sev === 'HIGH') return 'warning';
  return 'info';
}

function statusTone(st) {
  if (st === 'OPEN') return 'danger';
  if (st === 'ACKNOWLEDGED') return 'warning';
  return 'success';
}

export default function AlertHistoryLog({ refreshSignal = 0, notify, onUpdated }) {
  const [metricType, setMetricType] = useState('ALL');
  const [status, setStatus] = useState('ALL');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [data, setData] = useState({ items: [], totalItems: 0, totalPages: 1 });
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api.bi.listAlertEvents({ metricType, status, page, pageSize });
      setData(res || { items: [], totalItems: 0, totalPages: 1 });
    } catch (err) {
      notify?.(err?.message || 'Không tải được lịch sử cảnh báo ngưỡng.', 'err');
    } finally {
      setLoading(false);
    }
  }, [metricType, status, page, pageSize, notify]);

  useEffect(() => {
    load();
  }, [load, refreshSignal]);

  async function handleAck(evt, nextStatus) {
    setBusyId(evt.id);
    try {
      await api.bi.ackAlertEvent(evt.id, { status: nextStatus });
      notify?.(`Đã cập nhật cảnh báo ${evt.eventCode} -> ${nextStatus}.`, 'ok');
      await load();
      onUpdated?.();
    } catch (err) {
      notify?.(err?.message || 'Không cập nhật được trạng thái cảnh báo.', 'err');
    } finally {
      setBusyId(null);
    }
  }

  const items = Array.isArray(data.items) ? data.items : [];

  return (
    <div className="card" style={{ padding: 0, overflow: 'hidden', marginBottom: 0 }}>
      <div className="card-header" style={{ padding: '12px 16px', marginBottom: 0, flexWrap: 'wrap', gap: 10 }}>
        <div className="row" style={{ gap: 8 }}>
          <Icon name="history" size={16} />
          <h3 className="card-title" style={{ fontSize: 14 }}>Nhật ký Sự kiện Cảnh báo Ngưỡng</h3>
          <span className="badge info tnum">{data.totalItems ?? items.length} sự kiện</span>
        </div>

        <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
          <select
            aria-label="Lọc theo chỉ số"
            value={metricType}
            onChange={(e) => { setMetricType(e.target.value); setPage(1); }}
            style={{ minWidth: 150, padding: '5px 8px', fontSize: 12.5 }}
          >
            <option value="ALL">Tất cả chỉ số</option>
            <option value="COD_RETURN_RATE">Hoàn COD (%)</option>
            <option value="MARGIN_DROP">Tụt biên lãi (%)</option>
            <option value="SKU_STOCKOUT">Cạn tồn SKU</option>
          </select>

          <select
            aria-label="Lọc theo trạng thái"
            value={status}
            onChange={(e) => { setStatus(e.target.value); setPage(1); }}
            style={{ minWidth: 140, padding: '5px 8px', fontSize: 12.5 }}
          >
            <option value="ALL">Tất cả trạng thái</option>
            <option value="OPEN">Chưa xử lý (OPEN)</option>
            <option value="ACKNOWLEDGED">Đã tiếp nhận</option>
            <option value="RESOLVED">Đã khắc phục</option>
          </select>
        </div>
      </div>

      <div className="table-wrap" style={{ border: 'none', borderRadius: 0 }}>
        <table className="master-table">
          <thead>
            <tr>
              <th>Mã sự kiện</th>
              <th>Quy tắc &amp; Chỉ số</th>
              <th className="right">Thực tế / Ngưỡng</th>
              <th>Đối tượng</th>
              <th>Chi tiết &amp; Khuyến nghị</th>
              <th>Mức độ</th>
              <th>Trạng thái</th>
              <th>Thời điểm</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {loading ? (
              <tr>
                <td colSpan={9} className="center muted" style={{ padding: 24 }}>Đang tải lịch sử cảnh báo...</td>
              </tr>
            ) : items.length === 0 ? (
              <tr>
                <td colSpan={9} className="center muted" style={{ padding: 24 }}>Chưa có sự kiện cảnh báo nào khớp bộ lọc.</td>
              </tr>
            ) : (
              items.map((evt) => (
                <tr key={evt.id}>
                  <td className="mono" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{evt.eventCode}</td>
                  <td>
                    <div style={{ fontWeight: 600 }}>{evt.ruleName}</div>
                    <div className="muted" style={{ fontSize: 11.5 }}>
                      {METRIC_LABELS[evt.metricType] || evt.metricType}
                    </div>
                  </td>
                  <td className="right mono tnum" style={{ whiteSpace: 'nowrap' }}>
                    <strong style={{ color: 'var(--err)' }}>{Number(evt.actualValue).toFixed(1)}</strong>
                    <span className="muted"> / {Number(evt.thresholdValue).toFixed(1)}</span>
                  </td>
                  <td className="mono" style={{ fontSize: 12 }}>{evt.entityRef || '—'}</td>
                  <td style={{ minWidth: 220, maxWidth: 340 }}>
                    <div style={{ fontSize: 12.2 }}>{evt.summary}</div>
                    {evt.recommendation && (
                      <div className="muted" style={{ fontSize: 11.5, marginTop: 2 }}>
                        Gợi ý: {evt.recommendation}
                      </div>
                    )}
                  </td>
                  <td><span className={`badge ${severityTone(evt.severity)}`}>{evt.severity}</span></td>
                  <td><span className={`badge ${statusTone(evt.status)}`}>{evt.status}</span></td>
                  <td className="tnum muted" style={{ fontSize: 11.5, whiteSpace: 'nowrap' }}>{fmtDate(evt.triggeredAtUtc)}</td>
                  <td className="right" style={{ whiteSpace: 'nowrap' }}>
                    {evt.status === 'OPEN' && (
                      <button
                        type="button"
                        className="btn ghost xs"
                        disabled={busyId === evt.id}
                        onClick={() => handleAck(evt, 'ACKNOWLEDGED')}
                        style={{ marginRight: 4 }}
                      >
                        Tiếp nhận
                      </button>
                    )}
                    {evt.status !== 'RESOLVED' && (
                      <button
                        type="button"
                        className="btn primary xs"
                        disabled={busyId === evt.id}
                        onClick={() => handleAck(evt, 'RESOLVED')}
                      >
                        Đánh dấu Xong
                      </button>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <PaginationBar
        page={data.page ?? page}
        pageSize={data.pageSize ?? pageSize}
        totalItems={data.totalItems ?? 0}
        onPageChange={(next) => setPage(next)}
        onPageSizeChange={(sz) => { setPageSize(sz); setPage(1); }}
        itemLabel="sự kiện cảnh báo"
      />
    </div>
  );
}
