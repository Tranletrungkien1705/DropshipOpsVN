import React, { useCallback, useEffect, useState } from 'react';
import Icon from '../../components/Icons';
import KpiCard from '../../components/KpiCard';
import ConsentCheckbox from '../../components/ConsentCheckbox';
import { api, downloadBinaryFile, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

export default function WorkspaceGovernancePage({ notify }) {
  const [subTab, setSubTab] = useState('inbox');
  const [onboarding, setOnboarding] = useState({
    shopName: 'DropshipOps VN Store',
    entityType: 'Công ty TNHH',
    taxRegime2026: 'CORP_SMALL_17',
    taxCode: '0318262026',
    invoiceSeries: '1C26TYY',
    defaultWarehouse: 'Kho Thủ Đức HCM',
    activeChannelsCsv: 'TikTok Shop,Shopee,Lazada,B2B',
    defaultCarrier: 'SPX Express',
    starterPack: 'Desk Setup & Gia dụng Thông minh',
    ownerFullName: 'Chủ Shop DropshipOps',
    ownerEmail: 'owner@dropshipopsvn.local',
    ownerPhone: '',
    consentProfileAndLogin: false,
    consentPreferencesAndAiHistory: false
  });
  const [payAccount, setPayAccount] = useState({ bankCode: '', accountNumber: '', accountName: '' });
  const [showConsentError,setShowConsentError] = useState(false);
  const [rolesData, setRolesData] = useState({ standardRoles: [], members: [], auditLogs: [] });
  const [rulesData, setRulesData] = useState({ summary: {}, rules: [], inbox: [] });
  const [memberForm, setMemberForm] = useState({
    fullName: 'Nhân viên mới',
    roleCode: 'CSKH',
    roleName: 'CSKH/Chốt đơn',
    approvalLimitVnd: 300000,
    hideFactoryCost: true
  });

  const load = useCallback(async () => {
    try {
      const [ob, rl, ru] = await Promise.all([
        api.getWorkspaceOnboarding(),
        api.getWorkspaceRoles(),
        api.getWorkspaceRules()
      ]);
      if (ob && ob.shopName) {
        setOnboarding((prev) => ({
          ...prev,
          ...ob,
          ownerFullName: ob.ownerFullName || prev.ownerFullName,
          ownerEmail: ob.ownerEmail || prev.ownerEmail,
          ownerPhone: ob.ownerPhone ?? prev.ownerPhone
        }));
      }
      setRolesData(rl || { standardRoles: [], members: [], auditLogs: [] });
      setRulesData(ru || { summary: {}, rules: [], inbox: [] });
    } catch (err) {
      notify?.(err.message || 'Không tải được Quản trị Shop.', 'err');
    }
  }, [notify]);

  useEffect(() => { load(); }, [load]);

  async function handleSaveOnboarding(e) {
    e.preventDefault();
    if (!onboarding.consentProfileAndLogin) {
      setShowConsentError(true);
      notify?.('Vui lòng tích đồng ý Mức 1 (Nghị định 13/2023/NĐ-CP) trước khi lưu cấu hình Workspace.', 'err');
      return;
    }
    try {
      await api.saveWorkspaceOnboarding(onboarding);
      notify?.('Đã lưu cấu hình Onboarding 3 phút, Pháp nhân Thuế 2026 & Đồng thuận NĐ 13/2023.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  // Khách chưa đăng nhập không đọc được số tài khoản (401): để trống ô, không báo lỗi.
  useEffect(() => {
    if (subTab === 'onboarding') api.getPaymentAccount().then(setPayAccount).catch((err) => console.info('[VinaCore]', err.message));
  }, [subTab]);

  async function handleSavePayAccount(e) {
    e.preventDefault();
    try {
      setPayAccount(await api.savePaymentAccount(payAccount));
      notify?.('Đã lưu tài khoản nhận cọc.', 'ok');
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleAddMember(e) {
    e.preventDefault();
    try {
      await api.upsertWorkspaceMember({
        ...memberForm,
        approvalLimitVnd: Number(memberForm.approvalLimitVnd) || 0
      });
      notify?.('Đã cập nhật thành viên & ghi Audit Log bất biến.', 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleRunRule(rule) {
    try {
      const res = await api.runWorkspaceRule(rule.id);
      notify?.(`Rule ${rule.ruleCode} chạy thành công — sinh ${res.alertsGenerated} cảnh báo Exception Inbox.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleToggleRule(rule) {
    try {
      await api.toggleWorkspaceRule(rule.id);
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  async function handleResolveInbox(item) {
    try {
      await api.resolveWorkspaceInbox(item.id, { status: 'RESOLVED' });
      notify?.(`Đã xử lý cảnh báo ${item.alertCode}.`, 'ok');
      await load();
    } catch (err) {
      notify?.(err.message, 'err');
    }
  }

  const rs = rulesData.summary || {};

  useVinaPageExport(() => ({
    title: 'Quản trị Shop, RBAC 6 Vai trò & Rules If-Then',
    onExportExcel: () => downloadBinaryFile(api.export.opsDeepXlsxUrl('workspace'), 'DropshipOpsVN-Workspace-Governance.xlsx'),
    onExportPdf: () => downloadBinaryFile(api.export.opsDeepPdfUrl('workspace'), 'DropshipOpsVN-Workspace-Governance.pdf')
  }), []);

  return (
    <div style={{ display: 'grid', gap: 16 }}>
      <div className="card">
        <div className="card-head">
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>Quản trị Shop Public SaaS: Onboarding, RBAC 6 Vai trò, Rules If-Then &amp; Exception Inbox</h2>
            <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
              Cô lập tự trị 100% trong DropshipOpsVN (không liên kết nội bộ). Phân quyền 6 vai trò kèm hạn mức duyệt chi &amp; nhật ký kiểm toán bất biến.
            </p>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="refresh" size={14} /> Làm mới</button>
        </div>

        <div className="kpi-grid" style={{ marginTop: 12 }}>
          <KpiCard label="Exception Inbox đang mở" value={rs.openAlerts ?? 0} sub={`${rs.criticalAlerts ?? 0} mức CRITICAL`} tone="danger" />
          <KpiCard label="Rules Tự động If-Then" value={rs.totalRules ?? 0} sub={`${rs.enabledRules ?? 0} đang bật`} tone="info" />
          <KpiCard label="Thành viên RBAC 6 Vai trò" value={(rolesData.members || []).length} sub="Chủ Shop · Mua · Kho · CSKH · KT · MKT" tone="success" />
          <KpiCard label="Pháp nhân 2026" value={onboarding.entityType} sub={`${onboarding.taxRegime2026} · ${onboarding.invoiceSeries}`} />
        </div>

        <div className="row" style={{ gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
          {[
            { id: 'inbox', label: 'Exception Inbox & Rules If-Then' },
            { id: 'onboarding', label: 'Wizard Khởi tạo 3 Phút' },
            { id: 'rbac', label: 'RBAC 6 Vai trò & Audit Log' }
          ].map((t) => (
            <button key={t.id} type="button" className={`btn sm ${subTab === t.id ? 'primary' : 'ghost'}`} onClick={() => setSubTab(t.id)}>
              {t.label}
            </button>
          ))}
        </div>
      </div>

      {subTab === 'inbox' && (
        <>
          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Hộp thư Cảnh báo Ngoại lệ (Exception Inbox)</h3>
            <div className="table-wrap">
              <table className="ops-table">
                <thead>
                  <tr>
                    <th>Mã</th>
                    <th>Mức độ &amp; Phân hệ</th>
                    <th>Nội dung cảnh báo</th>
                    <th>Đề xuất xử lý</th>
                    <th>Trạng thái</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {(rulesData.inbox || []).map((item) => (
                    <tr key={item.id}>
                      <td><strong>{item.alertCode}</strong></td>
                      <td>
                        <span className={`badge ${item.severity === 'CRITICAL' ? 'danger' : (item.severity === 'HIGH' ? 'warning' : 'info')}`}>{item.severity}</span>
                        <div className="muted" style={{ fontSize: 11 }}>{item.category} · {item.relatedCode}</div>
                      </td>
                      <td><strong>{item.title}</strong><div className="muted" style={{ fontSize: 12 }}>{item.detail}</div></td>
                      <td style={{ fontSize: 12 }}>{item.suggestedAction}</td>
                      <td><span className={`badge ${item.status === 'RESOLVED' ? 'success' : 'warning'}`}>{item.status}</span></td>
                      <td>
                        {item.status !== 'RESOLVED' && (
                          <button type="button" className="btn primary xs" onClick={() => handleResolveInbox(item)}>Đánh dấu đã xử lý</button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Động cơ Quy tắc Tự động If-Then (Chạy kiểm tra trực tiếp trên DB)</h3>
            <div className="table-wrap">
              <table className="ops-table">
                <thead>
                  <tr>
                    <th>Mã Rule</th>
                    <th>Tên quy tắc &amp; Trigger</th>
                    <th>Điều kiện (IF) → Hành động (THEN)</th>
                    <th>Lần chạy cuối</th>
                    <th>Trạng thái</th>
                    <th>Thực thi</th>
                  </tr>
                </thead>
                <tbody>
                  {(rulesData.rules || []).map((r) => (
                    <tr key={r.id}>
                      <td><strong>{r.ruleCode}</strong></td>
                      <td><strong>{r.ruleName}</strong><div className="muted" style={{ fontSize: 12 }}>{r.triggerEvent}</div></td>
                      <td style={{ fontSize: 12 }}><div>IF: {r.conditionText}</div><div>THEN: {r.ActionText || r.actionText}</div></td>
                      <td style={{ fontSize: 12 }}><div>Lượt: <strong>{r.runCount}</strong></div><div className="muted">{r.lastRunSummary}</div></td>
                      <td>
                        <button type="button" className={`btn xs ${r.isEnabled ? 'ghost' : 'warning'}`} onClick={() => handleToggleRule(r)}>
                          {r.isEnabled ? 'Đang bật' : 'Đã tắt'}
                        </button>
                      </td>
                      <td>
                        <button type="button" className="btn primary xs" onClick={() => handleRunRule(r)}>
                          <Icon name="play" size={12} /> Chạy Rule
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {subTab === 'onboarding' && (
        <div className="card">
          <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Wizard Khởi tạo Workspace Public 3 Phút (Pháp nhân &amp; Thuế 2026)</h3>
          <form onSubmit={handleSaveOnboarding} className="form-grid">
            <label className="field"><span>Tên Shop / Doanh nghiệp</span><input className="input" required value={onboarding.shopName} onChange={(e) => setOnboarding({ ...onboarding, shopName: e.target.value })} /></label>
            <label className="field"><span>Loại hình pháp nhân</span>
              <select className="input" value={onboarding.entityType} onChange={(e) => setOnboarding({ ...onboarding, entityType: e.target.value })}>
                <option value="Cá nhân">Cá nhân (&lt; 1 tỷ/năm)</option>
                <option value="HKD">Hộ kinh doanh (HKD 1–50 tỷ)</option>
                <option value="Công ty TNHH">Công ty TNHH / CP</option>
              </select>
            </label>
            <label className="field"><span>Chế độ thuế 2026</span>
              <select className="input" value={onboarding.taxRegime2026} onChange={(e) => setOnboarding({ ...onboarding, taxRegime2026: e.target.value })}>
                <option value="PERSONAL_UNDER_1B">Cá nhân miễn thuế &lt; 1 tỷ</option>
                <option value="HKD_REVENUE_1_3B">HKD 1.5% doanh thu (1–3 tỷ)</option>
                <option value="CORP_MICRO_15">DN siêu nhỏ TNDN 15%</option>
                <option value="CORP_SMALL_17">DN nhỏ TNDN 17% (TT 133)</option>
                <option value="CORP_STD_20">DN chuẩn TNDN 20%</option>
              </select>
            </label>
            <label className="field"><span>MST / CCCD</span><input className="input" value={onboarding.taxCode} onChange={(e) => setOnboarding({ ...onboarding, taxCode: e.target.value })} /></label>
            <label className="field"><span>Ký hiệu HĐĐT TT78</span><input className="input" value={onboarding.invoiceSeries} onChange={(e) => setOnboarding({ ...onboarding, invoiceSeries: e.target.value })} /></label>
            <label className="field"><span>Kho mặc định</span><input className="input" value={onboarding.defaultWarehouse} onChange={(e) => setOnboarding({ ...onboarding, defaultWarehouse: e.target.value })} /></label>
            <label className="field"><span>Họ tên Chủ Shop *</span><input className="input" required value={onboarding.ownerFullName || ''} onChange={(e) => setOnboarding({ ...onboarding, ownerFullName: e.target.value })} /></label>
            <label className="field"><span>Email quản lý *</span><input className="input" type="email" required value={onboarding.ownerEmail || ''} onChange={(e) => setOnboarding({ ...onboarding, ownerEmail: e.target.value })} /></label>
            <label className="field"><span>Số điện thoại</span><input className="input" value={onboarding.ownerPhone || ''} onChange={(e) => setOnboarding({ ...onboarding, ownerPhone: e.target.value })} /></label>
            <label className="field span-2-desktop" style={{ gridColumn: 'span 2' }}><span>Các kênh bán kích hoạt</span><input className="input" value={onboarding.activeChannelsCsv} onChange={(e) => setOnboarding({ ...onboarding, activeChannelsCsv: e.target.value })} /></label>
            <div style={{ gridColumn: '1 / -1' }}>
              <ConsentCheckbox
                consentProfileAndLogin={Boolean(onboarding.consentProfileAndLogin)}
                consentPreferencesAndAiHistory={Boolean(onboarding.consentPreferencesAndAiHistory)}
                showError={showConsentError}
                onChangeTier1={(checked) => {
                  setOnboarding((prev) => ({ ...prev, consentProfileAndLogin: checked }));
                  if (checked) setShowConsentError(false);
                }}
                onChangeTier2={(checked) => setOnboarding((prev) => ({ ...prev, consentPreferencesAndAiHistory: checked }))}
              />
            </div>
            <div className="row" style={{ gridColumn: '1 / -1', justifyContent: 'flex-end' }}>
              <button type="submit" className="btn primary" disabled={!onboarding.consentProfileAndLogin}>Lưu cấu hình Workspace</button>
            </div>
          </form>
        </div>
      )}

      {subTab === 'onboarding' && (
        <div className="card">
          <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Tài khoản nhận cọc VietQR</h3>
          <form onSubmit={handleSavePayAccount} className="form-grid">
            <label className="field"><span>Mã ngân hàng</span><input className="input" required maxLength={20} placeholder="VCB" value={payAccount.bankCode} onChange={(e) => setPayAccount({ ...payAccount, bankCode: e.target.value })} /></label>
            <label className="field"><span>Số tài khoản</span><input className="input" required maxLength={24} value={payAccount.accountNumber} onChange={(e) => setPayAccount({ ...payAccount, accountNumber: e.target.value })} /></label>
            <label className="field"><span>Chủ tài khoản</span><input className="input" required maxLength={120} value={payAccount.accountName} onChange={(e) => setPayAccount({ ...payAccount, accountName: e.target.value })} /></label>
            <div className="row" style={{ gridColumn: '1 / -1', justifyContent: 'flex-end' }}>
              <button type="submit" className="btn primary">Lưu tài khoản</button>
            </div>
          </form>
        </div>
      )}

      {subTab === 'rbac' && (
        <>
          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Phân quyền 6 Vai trò chuẩn Shop RBAC &amp; Hạn mức phê duyệt</h3>
            <form onSubmit={handleAddMember} className="form-grid" style={{ marginBottom: 12 }}>
              <label className="field"><span>Họ tên nhân sự</span><input className="input" required value={memberForm.fullName} onChange={(e) => setMemberForm({ ...memberForm, fullName: e.target.value })} /></label>
              <label className="field"><span>Vai trò (6 Roles)</span>
                <select
                  className="input"
                  value={memberForm.roleCode}
                  onChange={(e) => {
                    const found = (rolesData.standardRoles || []).find((r) => r.roleCode === e.target.value);
                    setMemberForm({
                      ...memberForm,
                      roleCode: e.target.value,
                      roleName: found?.roleName || e.target.value,
                      approvalLimitVnd: found?.defaultLimit ?? 1000000,
                      hideFactoryCost: found?.hideCost ?? false
                    });
                  }}
                >
                  {(!rolesData.standardRoles || rolesData.standardRoles.length === 0) && (
                    <option value={memberForm.roleCode || 'OWNER'}>Chủ Shop (OWNER)</option>
                  )}
                  {(rolesData.standardRoles || []).map((r) => <option key={r.roleCode} value={r.roleCode}>{r.roleName} ({r.roleCode})</option>)}
                </select>
              </label>
              <label className="field"><span>Hạn mức duyệt (VNĐ)</span><input type="number" className="input" value={memberForm.approvalLimitVnd} onChange={(e) => setMemberForm({ ...memberForm, approvalLimitVnd: e.target.value })} /></label>
              <div className="row" style={{ alignItems: 'flex-end' }}>
                <button type="submit" className="btn primary sm">Thêm / Cập nhật RBAC</button>
              </div>
            </form>

            <div className="table-wrap">
              <table className="ops-table">
                <thead>
                  <tr>
                    <th>Mã NV</th>
                    <th>Họ tên</th>
                    <th>Vai trò</th>
                    <th>Hạn mức phê duyệt</th>
                    <th>Ẩn giá vốn 1688</th>
                    <th>Phân hệ được phép</th>
                  </tr>
                </thead>
                <tbody>
                  {(rolesData.members || []).map((m) => (
                    <tr key={m.id}>
                      <td><strong>{m.memberCode}</strong></td>
                      <td>{m.fullName}</td>
                      <td><span className="badge info">{m.roleName}</span></td>
                      <td className="tnum">{fmtMoney(m.approvalLimitVnd)}</td>
                      <td><span className={`badge ${m.hideFactoryCost ? 'warning' : 'success'}`}>{m.hideFactoryCost ? 'Đang ẩn giá vốn' : 'Xem đầy đủ'}</span></td>
                      <td style={{ fontSize: 12 }}>{m.allowedModulesCsv}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Nhật ký Kiểm toán Bất biến (Workspace Audit Logs)</h3>
            <div className="table-wrap">
              <table className="ops-table">
                <thead>
                  <tr>
                    <th>Thời gian</th>
                    <th>Người thực hiện</th>
                    <th>Hành động</th>
                    <th>Đối tượng</th>
                    <th>Chi tiết</th>
                  </tr>
                </thead>
                <tbody>
                  {(rolesData.auditLogs || []).map((log) => (
                    <tr key={log.id}>
                      <td className="muted" style={{ fontSize: 12 }}>{fmtDate(log.createdAtUtc)}</td>
                      <td>{log.actorName} ({log.roleName})</td>
                      <td><span className="badge info">{log.actionType}</span></td>
                      <td><strong>{log.entityRef}</strong></td>
                      <td style={{ fontSize: 12 }}>{log.detailSummary}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
