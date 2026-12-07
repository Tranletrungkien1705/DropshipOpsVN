using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Nhật ký mỗi lần chạy Job quét thị trường đa nguồn (tỷ giá CNY/VND, Google News RSS VN, chấm điểm 120 SKU).
/// </summary>
public class MarketScanLog
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string TriggerSource { get; set; } = "Quét công khai theo yêu cầu";

    public decimal CnyRateUsed { get; set; }
    public decimal UsdRateUsed { get; set; }
    public int TotalSkusScanned { get; set; }
    public int WinnerCount { get; set; }
    public int TrapCount { get; set; }
    public int TrendSignalsFound { get; set; }
    public decimal AvgWinnerMarginPct { get; set; }

    [MaxLength(60)]
    public string TopOpportunitySku { get; set; } = string.Empty;

    [MaxLength(500)]
    public string TopOpportunitySummary { get; set; } = string.Empty;

    public string HighlightsJson { get; set; } = "[]";

    [Required, MaxLength(40)]
    public string Status { get; set; } = "Success";

    public int DurationMs { get; set; }
    public DateTime ScannedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Tín hiệu tin tức &amp; xu hướng TMĐT / Logistics Việt Nam thu thập từ Google News RSS công khai (tối đa 30 dòng mới nhất).
/// </summary>
public class MarketTrendAlert
{
    public int Id { get; set; }

    [Required, MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string SourceName { get; set; } = "Google News VN";

    [Required, MaxLength(600)]
    public string ArticleUrl { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SignalCategory { get; set; } = "Thị trường TMĐT";

    [MaxLength(30)]
    public string ImpactLevel { get; set; } = "Trung bình";

    [MaxLength(400)]
    public string ActionHint { get; set; } = string.Empty;

    public bool IsLiveFeed { get; set; }

    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime FetchedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ScannerTopMoverDto
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SourcePlatform { get; set; } = string.Empty;
    public decimal ActiveLandedCostVnd { get; set; }
    public decimal TargetSalePriceVnd { get; set; }
    public decimal NetProfitVnd { get; set; }
    public decimal NetMarginPct { get; set; }
    public decimal PriceMultiple { get; set; }
    public string Verdict { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
}

public class MarketScanLogDto
{
    public int Id { get; set; }
    public string TriggerSource { get; set; } = string.Empty;
    public decimal CnyRateUsed { get; set; }
    public decimal UsdRateUsed { get; set; }
    public int TotalSkusScanned { get; set; }
    public int WinnerCount { get; set; }
    public int TrapCount { get; set; }
    public int TrendSignalsFound { get; set; }
    public decimal AvgWinnerMarginPct { get; set; }
    public string TopOpportunitySku { get; set; } = string.Empty;
    public string TopOpportunitySummary { get; set; } = string.Empty;
    public List<ScannerTopMoverDto> Highlights { get; set; } = new();
    public string Status { get; set; } = string.Empty;
    public int DurationMs { get; set; }
    public DateTime ScannedAtUtc { get; set; }
}

public class MarketTrendAlertDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string ArticleUrl { get; set; } = string.Empty;
    public string SignalCategory { get; set; } = string.Empty;
    public string ImpactLevel { get; set; } = string.Empty;
    public string ActionHint { get; set; } = string.Empty;
    public bool IsLiveFeed { get; set; }
    public DateTime PublishedAtUtc { get; set; }
    public DateTime FetchedAtUtc { get; set; }
}

public class SourcingScannerResponse
{
    public bool WarmingUp { get; set; }
    public string? LastError { get; set; }
    public bool Throttled { get; set; }
    public int CooldownRemainingSeconds { get; set; }
    public string? Message { get; set; }
    public string JobName { get; set; } = "Quét Thị Trường Đa Nguồn (Tỷ giá CNY/VND + Tin TMĐT/Logistics + 120 SKU)";
    public string ScheduleLabel { get; set; } = "Công khai tương tác (Giới hạn 6 lần/phút)";
    public int CooldownSeconds { get; set; } = 10;
    public LiveFxRateDto? LiveFx { get; set; }
    public int TotalSkus { get; set; }
    public int WinnerCount { get; set; }
    public int TrapCount { get; set; }
    public decimal AvgWinnerMarginPct { get; set; }
    public string NewsFeedStatus { get; set; } = "Sẵn sàng";
    public List<ScannerTopMoverDto> TopMovers { get; set; } = new();
    public List<MarketTrendAlertDto> TrendAlerts { get; set; } = new();
    public List<MarketScanLogDto> RecentLogs { get; set; } = new();
}

/// <summary>Mẫu quy trình vận hành nguồn hàng tham chiếu nhanh.</summary>
public class SourcingWorkflowTemplateDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TargetGoal { get; set; } = string.Empty;
    public string DurationLabel { get; set; } = string.Empty;
    public string BestForMode { get; set; } = string.Empty;
    public string BestForChannel { get; set; } = string.Empty;
    public List<string> KeyKpis { get; set; } = new();
    public List<SourcingWorkflowStepTemplateDto> DefaultSteps { get; set; } = new();
}

public class SourcingWorkflowStepTemplateDto
{
    public int StepOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OwnerRole { get; set; } = string.Empty;
    public string ActionSummary { get; set; } = string.Empty;
}

public class WorkflowSimulateRequest
{
    [Required, MaxLength(40)]
    public string WorkflowCode { get; set; } = "WF-SRC-01";

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    public int MonthlyOrders { get; set; } = 150;
    public string? Mode { get; set; }
    public string? Channel { get; set; }
    public decimal? ReturnRatePct { get; set; }
    public decimal? CnyRate { get; set; }
}

public class WorkflowSimulatedStepDto
{
    public int StepOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OwnerRole { get; set; } = string.Empty;
    public string ActionSummary { get; set; } = string.Empty;
    public string ComputedMetric { get; set; } = string.Empty;
    public string StatusTag { get; set; } = "Đạt chuẩn";
}

public class WorkflowSimulateResponse
{
    public string WorkflowCode { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int MonthlyOrders { get; set; }
    public string Verdict { get; set; } = string.Empty;
    public decimal EstimatedSampleBudgetVnd { get; set; }
    public decimal MonthlyRevenueVnd { get; set; }
    public decimal MonthlyNetProfitVnd { get; set; }
    public int BreakEvenOrders { get; set; }
    public string RecommendedAction { get; set; } = string.Empty;
    public SourcingEvalOptions OptionsUsed { get; set; } = new();
    public List<WorkflowSimulatedStepDto> Steps { get; set; } = new();
}

public class VideoScriptRequest
{
    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string Format { get; set; } = "tiktok_review_30s";

    [MaxLength(40)]
    public string Tone { get; set; } = "honest_deal";

    [MaxLength(200)]
    public string? CustomHook { get; set; }

    public decimal? CnyRate { get; set; }
    public string? Mode { get; set; }
    public string? Channel { get; set; }
}

public class VideoSceneDto
{
    public int Index { get; set; }
    public int StartSec { get; set; }
    public int EndSec { get; set; }
    public string Phase { get; set; } = string.Empty;
    public string Headline { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public string VoiceoverVi { get; set; } = string.Empty;
    public string VisualCue { get; set; } = string.Empty;
    public string BadgeText { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#0f766e";
}

public class VideoScriptResponse
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string Tone { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int TotalDurationSec { get; set; }
    public string MusicStyle { get; set; } = string.Empty;
    public List<string> Hashtags { get; set; } = new();
    public List<VideoSceneDto> Scenes { get; set; } = new();
    public string SrtContent { get; set; } = string.Empty;
    public string DockerPipelineScript { get; set; } = string.Empty;
}
