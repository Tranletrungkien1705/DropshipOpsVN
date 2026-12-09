import React, { useRef, useState } from 'react';

export const CONSENT_POLICY_VERSION = '2026.1';

export default function ConsentCheckbox({
  consentProfileAndLogin = false,
  consentPreferencesAndAiHistory = false,
  onChangeTier1,
  onChangeTier2,
  onChange,
  showError = false,
  policyVersion = CONSENT_POLICY_VERSION,
  disabled = false
}) {
  const [policyModalOpen, setPolicyModalOpen] = useState(false);
  const policyBackdropDownRef = useRef(false);

  const handleTier1 = (checked) => {
    onChangeTier1?.(checked);
    onChange?.({
      consentProfileAndLogin: checked,
      consentPreferencesAndAiHistory
    });
  };

  const handleTier2 = (checked) => {
    onChangeTier2?.(checked);
    onChange?.({
      consentProfileAndLogin,
      consentPreferencesAndAiHistory: checked
    });
  };

  return (
    <div className={`vc-consent-box ${showError && !consentProfileAndLogin ? 'vc-consent-error' : ''}`}>
      <label className="vc-consent-row">
        <input
          type="checkbox"
          checked={Boolean(consentProfileAndLogin)}
          onChange={(e) => handleTier1(e.target.checked)}
          disabled={disabled}
          aria-required="true"
        />
        <span>
          <span className="vc-consent-badge vc-consent-badge-req">Bắt buộc · Mức 1</span>
          Tôi đồng ý cho DropshipOpsVN lưu trữ và sử dụng thông tin cá nhân (Họ tên, Email, Số điện thoại, Vai trò Shop và thông tin phiên) để khởi tạo Workspace Public và phục vụ vận hành nghiệp vụ theo{' '}
          <strong>Nghị định 13/2023/NĐ-CP</strong>.
        </span>
      </label>

      <label className="vc-consent-row">
        <input
          type="checkbox"
          checked={Boolean(consentPreferencesAndAiHistory)}
          onChange={(e) => handleTier2(e.target.checked)}
          disabled={disabled}
        />
        <span>
          <span className="vc-consent-badge vc-consent-badge-opt">Tùy chọn · Mức 2</span>
          Cho phép ghi nhớ tùy chỉnh giao diện (bộ lọc 120 SKU, chế độ xem, cấu hình tỷ giá CNY) và lịch sử thao tác trợ lý vận hành theo hồ sơ Shop của tôi.
        </span>
      </label>

      {showError && !consentProfileAndLogin ? (
        <div role="alert" style={{ color: '#b91c1c', fontSize: 12.5, fontWeight: 600 }}>
          Vui lòng tích đồng ý Mức 1 (NĐ 13/2023/NĐ-CP) trước khi Đăng ký / Khởi tạo Workspace.
        </div>
      ) : null}

      <button
        type="button"
        className="vc-consent-policy-link"
        onClick={() => setPolicyModalOpen(true)}
      >
        Xem chi tiết Chính sách Lưu trữ Dữ liệu (v{policyVersion})
      </button>

      {policyModalOpen && (
        <div
          className="vc-modal-backdrop"
          role="dialog"
          aria-modal="true"
          aria-label="Chính sách Bảo vệ Dữ liệu Cá nhân NĐ 13/2023"
          onMouseDown={(e) => { policyBackdropDownRef.current = e.target === e.currentTarget; }}
          onClick={(e) => {
            if (policyBackdropDownRef.current && e.target === e.currentTarget) setPolicyModalOpen(false);
            policyBackdropDownRef.current = false;
          }}
        >
          <div className="vc-modal">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12, gap: 8 }}>
              <h3 style={{ margin: 0, fontSize: 16.5, color: '#0f172a' }}>
                Chính sách Bảo vệ Dữ liệu Cá nhân (v{policyVersion})
              </h3>
              <button
                type="button"
                className="btn gray xs"
                onClick={() => setPolicyModalOpen(false)}
                aria-label="Đóng chính sách"
              >
                Đóng
              </button>
            </div>
            <div style={{ fontSize: 13.2, lineHeight: 1.55, color: '#334155', display: 'grid', gap: 10 }}>
              <p style={{ margin: 0 }}>
                <strong>Căn cứ pháp lý:</strong> Nghị định 13/2023/NĐ-CP về Bảo vệ dữ liệu cá nhân (áp dụng 100% độc lập trong không gian Public DropshipOpsVN).
              </p>
              <div>
                <strong>1. Dữ liệu được thu thập &amp; lưu trữ:</strong>
                <ul style={{ margin: '4px 0 0 18px', padding: 0 }}>
                  <li>Họ và tên, Email, Số điện thoại liên hệ vận hành Shop &amp; Vai trò RBAC.</li>
                  <li>Nhật ký đồng thuận &amp; thông tin phiên (thời điểm UTC, địa chỉ IP, User-Agent).</li>
                  <li>Tùy chọn giao diện &amp; bộ lọc phân tích (chỉ lưu khi bật Mức 2).</li>
                </ul>
              </div>
              <div>
                <strong>2. Thời hạn lưu trữ:</strong> Trong suốt thời gian Workspace hoạt động và tối đa 12 tháng sau khi nhận yêu cầu hủy/xóa trừ trường hợp pháp luật kế toán - thuế (NĐ 70/2025/NĐ-CP) yêu cầu lưu giữ chứng từ.
              </div>
              <div>
                <strong>3. Quyền của chủ thể dữ liệu:</strong> Bạn có thể xem lại trạng thái đồng thuận, xuất bản sao dữ liệu cá nhân (<code>/api/v1/consent/export</code>), hoặc tắt Mức 2 / rút lại đồng thuận bất cứ lúc nào.
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
