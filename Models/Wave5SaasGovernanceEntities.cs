using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Trạng thái Wizard khởi tạo Workspace Public 3 phút (cô lập 1 chiều tuyệt đối).</summary>
public class WorkspaceOnboarding
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string WorkspaceCode { get; set; } = "PUBLIC-SANDBOX-01";

    [Required, MaxLength(160)]
    public string ShopName { get; set; } = "DropshipOps VN Store";

    [MaxLength(60)]
    public string EntityType { get; set; } = "Công ty TNHH";

    [MaxLength(60)]
    public string TaxRegime2026 { get; set; } = "CORP_SMALL_17";

    [MaxLength(32)]
    public string TaxCode { get; set; } = "0318262026";

    [MaxLength(24)]
    public string InvoiceSeries { get; set; } = "1C26TYY";

    [MaxLength(100)]
    public string DefaultWarehouse { get; set; } = "Kho Thủ Đức HCM";

    [MaxLength(240)]
    public string ActiveChannelsCsv { get; set; } = "TikTok Shop,Shopee,Lazada,B2B";

    [MaxLength(60)]
    public string DefaultCarrier { get; set; } = "SPX Express";

    [MaxLength(80)]
    public string StarterPack { get; set; } = "Desk Setup & Gia dụng Thông minh";

    public bool OnboardingCompleted { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Phân quyền 6 vai trò chuẩn Shop RBAC kèm hạn mức duyệt chi &amp; ẩn giá vốn xưởng.</summary>
public class ShopRoleMember
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string MemberCode { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string RoleCode { get; set; } = "OWNER";

    [Required, MaxLength(60)]
    public string RoleName { get; set; } = "Chủ Shop";

    public decimal ApprovalLimitVnd { get; set; }
    public bool HideFactoryCost { get; set; }

    [MaxLength(300)]
    public string AllowedModulesCsv { get; set; } = string.Empty;

    [MaxLength(32)]
    public string Status { get; set; } = "Active";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Nhật ký kiểm toán bất biến cho các thao tác nhạy cảm trong Workspace.</summary>
public class WorkspaceAuditLog
{
    public int Id { get; set; }

    [MaxLength(120)]
    public string ActorName { get; set; } = string.Empty;

    [MaxLength(60)]
    public string RoleName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string ActionType { get; set; } = string.Empty;

    [MaxLength(80)]
    public string EntityRef { get; set; } = string.Empty;

    [MaxLength(500)]
    public string DetailSummary { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Severity { get; set; } = "INFO";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Quy tắc tự động hóa If-Then thực thi trực tiếp trên DB vận hành.</summary>
public class AutomationRule
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string RuleCode { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string RuleName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string TriggerEvent { get; set; } = string.Empty;

    [MaxLength(240)]
    public string ConditionText { get; set; } = string.Empty;

    [MaxLength(240)]
    public string ActionText { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
    public int RunCount { get; set; }

    [MaxLength(400)]
    public string LastRunSummary { get; set; } = string.Empty;

    public DateTime? LastRunAtUtc { get; set; }
}

/// <summary>Hộp thư cảnh báo ngoại lệ vận hành tập trung (CRITICAL / HIGH / MEDIUM).</summary>
public class ExceptionInboxItem
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string AlertCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string Category { get; set; } = "OMS";

    [Required, MaxLength(20)]
    public string Severity { get; set; } = "HIGH";

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(400)]
    public string Detail { get; set; } = string.Empty;

    [MaxLength(60)]
    public string RelatedCode { get; set; } = string.Empty;

    [MaxLength(160)]
    public string SuggestedAction { get; set; } = string.Empty;

    [MaxLength(24)]
    public string Status { get; set; } = "OPEN";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
