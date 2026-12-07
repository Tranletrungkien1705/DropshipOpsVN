using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Quy trình vận hành Dropshipping có thể cấu hình tự do (tạo/sửa/bật tắt/thực thi trực tiếp theo SKU).
/// </summary>
public class DropshipWorkflow
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string TriggerEvent { get; set; } = "Theo lịch / Thủ công";

    [Required, MaxLength(80)]
    public string Channel { get; set; } = "Đa kênh (TikTok + Shopee)";

    [MaxLength(60)]
    public string TargetSkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [Range(1, 100000)]
    public int DefaultMonthlyOrders { get; set; } = 200;

    [MaxLength(400)]
    public string ThresholdRule { get; set; } = "Biên ròng >= 15%; Điểm rủi ro COD <= 60";

    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Mảng JSON các bước thực thi (StepOrder, Title, OwnerRole, ActionType, RuleHint, SlaHours).</summary>
    [Required]
    public string StepsJson { get; set; } = "[]";

    public bool IsActive { get; set; } = true;
    public int TotalRuns { get; set; }
    public DateTime? LastRunAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Nhật ký thực thi một quy trình Dropshipping.
/// </summary>
public class DropshipWorkflowRunLog
{
    public int Id { get; set; }

    public int WorkflowId { get; set; }

    [Required, MaxLength(40)]
    public string WorkflowCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string WorkflowName { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    public int MonthlyOrders { get; set; }
    public decimal EstimatedRevenueVnd { get; set; }
    public decimal EstimatedNetProfitVnd { get; set; }
    public decimal EstimatedTaxOrSavingsVnd { get; set; }
    public decimal PoBudgetVnd { get; set; }

    [Required, MaxLength(40)]
    public string Status { get; set; } = "Success";

    [MaxLength(600)]
    public string Summary { get; set; } = string.Empty;

    public string StepTraceJson { get; set; } = "[]";
    public int DurationMs { get; set; }
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
}

public class WorkflowStepConfigDto
{
    public int StepOrder { get; set; } = 1;

    [Required, MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(80)]
    public string OwnerRole { get; set; } = "Vận hành";

    [MaxLength(80)]
    public string ActionType { get; set; } = "CHECK_KPI";

    [MaxLength(350)]
    public string RuleHint { get; set; } = string.Empty;

    [Range(0, 720)]
    public int SlaHours { get; set; } = 4;
}

public class UpsertDropshipWorkflowRequest
{
    [MaxLength(40)]
    public string? Code { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string TriggerEvent { get; set; } = "Khi có đơn / SKU mới";

    [Required, MaxLength(80)]
    public string Channel { get; set; } = "TikTok Shop";

    [MaxLength(60)]
    public string TargetSkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [Range(1, 100000)]
    public int DefaultMonthlyOrders { get; set; } = 200;

    [MaxLength(400)]
    public string ThresholdRule { get; set; } = "Biên ròng >= 15%; Điểm rủi ro COD <= 60";

    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [MaxLength(20)]
    public List<WorkflowStepConfigDto> Steps { get; set; } = new();
}

public class RunDropshipWorkflowRequest
{
    [MaxLength(60)]
    public string? SkuCode { get; set; }

    [Range(1, 100000)]
    public int? MonthlyOrders { get; set; }

    [MaxLength(32)]
    public string? Mode { get; set; }

    [MaxLength(32)]
    public string? Channel { get; set; }

    [Range(0, 50)]
    public decimal? ReturnRatePct { get; set; }

    [Range(2500, 5000)]
    public decimal? CnyRate { get; set; }
}

public class DropshipWorkflowDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TriggerEvent { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string TargetSkuCode { get; set; } = string.Empty;
    public int DefaultMonthlyOrders { get; set; }
    public string ThresholdRule { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int TotalRuns { get; set; }
    public DateTime? LastRunAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public List<WorkflowStepConfigDto> Steps { get; set; } = new();
}

public class WorkflowStepExecutionTraceDto
{
    public int StepOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OwnerRole { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string RuleApplied { get; set; } = string.Empty;
    public string LiveOutput { get; set; } = string.Empty;
    public string StatusTag { get; set; } = "Hoàn tất";
}

public class DropshipWorkflowRunLogDto
{
    public int Id { get; set; }
    public int WorkflowId { get; set; }
    public string WorkflowCode { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public int MonthlyOrders { get; set; }
    public decimal EstimatedRevenueVnd { get; set; }
    public decimal EstimatedNetProfitVnd { get; set; }
    public decimal EstimatedTaxOrSavingsVnd { get; set; }
    public decimal PoBudgetVnd { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int DurationMs { get; set; }
    public DateTime ExecutedAtUtc { get; set; }
    public List<WorkflowStepExecutionTraceDto> StepTrace { get; set; } = new();
}

public class DropshipWorkflowRunResultDto
{
    public DropshipWorkflowDto Workflow { get; set; } = new();
    public DropshipWorkflowRunLogDto RunLog { get; set; } = new();
    public decimal CnyRateUsed { get; set; }
    public decimal UnitLandedCostVnd { get; set; }
    public decimal UnitSalePriceVnd { get; set; }
    public decimal UnitNetProfitVnd { get; set; }
    public decimal NetMarginPct { get; set; }
    public string Verdict { get; set; } = string.Empty;
}
