using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Kết quả xác thực tỷ giá CNY/VND &amp; USD/VND trực tiếp từ nguồn thị trường.</summary>
public class LiveFxRateDto
{
    public decimal CnyToVnd { get; set; }
    public decimal UsdToVnd { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime FetchedAtUtc { get; set; }
    public bool IsLive { get; set; }
}

/// <summary>Hồ sơ nguồn hàng &amp; nhà cung cấp 1688 / TikTok Shop VN / Tổng kho VN phục vụ đối chiếu giá vốn (Unit Economics VN).</summary>
public class SupplierOffer
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Category { get; set; } = "Vật dụng văn phòng";

    [MaxLength(100)]
    public string SubNiche { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string SourcePlatform { get; set; } = "1688";

    [Required, MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string SupplierRegion { get; set; } = string.Empty;

    [MaxLength(60)]
    public string BadgeTier { get; set; } = "Đầu Trâu 1688";

    [Range(0, 5)]
    public decimal TrustScore { get; set; } = 4.8m;

    [Range(0, 100)]
    public int YearsInBusiness { get; set; } = 4;

    [Range(0, 100)]
    public decimal RepeatBuyerRatePct { get; set; } = 32m;

    [Range(1, 100000)]
    public int Moq { get; set; } = 2;

    [Range(0, 1000000)]
    public decimal FactoryPriceCny { get; set; }

    [Range(0, 100000)]
    public decimal DomesticCnShipCny { get; set; }

    [Range(0, 1000000000)]
    public decimal LocalWholesaleVnd { get; set; }

    [Range(0.01, 1000)]
    public decimal WeightKg { get; set; } = 0.35m;

    [Range(0, 1000000000)]
    public decimal MarketPriceTikTokVn { get; set; }

    [Range(1, 1000000000)]
    public decimal TargetSalePriceVnd { get; set; }

    [MaxLength(160)]
    public string SearchKeywordCn { get; set; } = string.Empty;

    [MaxLength(500)]
    public string SourceUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    public string TikTokBenchmarkUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    public string CostDownStrategy { get; set; } = string.Empty;

    [MaxLength(400)]
    public string ComboIdea { get; set; } = string.Empty;

    public bool IsRedOceanTrap { get; set; }

    [MaxLength(600)]
    public string Notes { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Tham số tính toán Unit Economics động cho nguồn hàng TQ-VN.</summary>
public class SourcingEvalOptions
{
    public decimal CnyRate { get; set; } = 3550m;
    public string Mode { get; set; } = "retail";
    public string Channel { get; set; } = "tiktok_affiliate";
    public decimal ReturnRatePct { get; set; } = 15m;
}

/// <summary>Kết quả phân tích giá vốn và lãi ròng của một nguồn hàng.</summary>
public class SupplierOfferEvaluatedDto
{
    public int Id { get; set; }
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SubNiche { get; set; } = string.Empty;
    public string SourcePlatform { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierRegion { get; set; } = string.Empty;
    public string BadgeTier { get; set; } = string.Empty;
    public decimal TrustScore { get; set; }
    public int YearsInBusiness { get; set; }
    public decimal RepeatBuyerRatePct { get; set; }
    public int Moq { get; set; }
    public decimal FactoryPriceCny { get; set; }
    public decimal DomesticCnShipCny { get; set; }
    public decimal LocalWholesaleVnd { get; set; }
    public decimal WeightKg { get; set; }
    public decimal MarketPriceTikTokVn { get; set; }
    public decimal TargetSalePriceVnd { get; set; }
    public string SearchKeywordCn { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string TikTokBenchmarkUrl { get; set; } = string.Empty;
    public string CostDownStrategy { get; set; } = string.Empty;
    public string ComboIdea { get; set; } = string.Empty;
    public bool IsRedOceanTrap { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }

    public decimal LandedCostRetailVnd { get; set; }
    public decimal LandedCostBulkVnd { get; set; }
    public decimal ActiveLandedCostVnd { get; set; }
    public decimal PriceMultiple { get; set; }
    public decimal GrossMarginPct { get; set; }
    public decimal NetProfitVnd { get; set; }
    public decimal NetMarginPct { get; set; }
    public decimal MarketGapVnd { get; set; }
    public decimal ReturnLossPerOrderVnd { get; set; }
    public string Verdict { get; set; } = "COMBO / GOM LÔ";
    public string VerdictReason { get; set; } = string.Empty;

    public List<string> Strengths { get; set; } = new();
    public List<string> Weaknesses { get; set; } = new();
    public List<string> BestPlatforms { get; set; } = new();
    public List<PlatformBenchmarkDto> PlatformBenchmarks { get; set; } = new();

    public decimal PlatformFeePctApplied { get; set; }
    public decimal FixedOrderFeeVnd { get; set; }
    public int SampleOrderQtyUsed { get; set; }
    public MultiAngleAnalysisDto MultiAngle { get; set; } = new();
}

/// <summary>Đối chiếu giá và độ tin cậy nguồn hàng đa nền tảng.</summary>
public class PlatformBenchmarkDto
{
    public string PlatformName { get; set; } = string.Empty;
    public string RoleLabel { get; set; } = string.Empty;
    public decimal EstimatedPriceVnd { get; set; }
    public string LeadTimeLabel { get; set; } = string.Empty;
    public string TrustLevel { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

/// <summary>Phân tích đa chiều 360°: Đối thủ, 4 kịch bản kinh tế, nỗi đau 1–2 sao, Bull/Bear, Pháp lý &amp; Link tìm kiếm thực tế.</summary>
public class MultiAngleAnalysisDto
{
    public List<CompetitorBenchmarkDto> Competitors { get; set; } = new();
    public List<EconomicsScenarioDto> Scenarios { get; set; } = new();
    public List<BuyerPainPointDto> BuyerPainPoints { get; set; } = new();
    public List<string> BullCase { get; set; } = new();
    public List<string> BearCase { get; set; } = new();
    public string GoCriteria { get; set; } = string.Empty;
    public string StopLossCriteria { get; set; } = string.Empty;
    public ComplianceOpsPerspectiveDto ComplianceOps { get; set; } = new();
    public List<ExternalSearchLinkDto> LiveSearchLinks { get; set; } = new();
    public string PackSizeWarning { get; set; } = string.Empty;
}

/// <summary>Hồ sơ đối thủ thực tế trên các sàn TMĐT Việt Nam (2025–2026).</summary>
public class CompetitorBenchmarkDto
{
    public string CompetitorName { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string PriceRangeLabel { get; set; } = string.Empty;
    public string TypicalPackSize { get; set; } = string.Empty;
    public string MonthlyDemandSignal { get; set; } = string.Empty;
    public string EdgeOverUs { get; set; } = string.Empty;
    public string WeaknessToExploit { get; set; } = string.Empty;
}

/// <summary>Kịch bản Unit Economics so sánh bán lẻ 1 cái, đóng Combo, nhập lô Form E và B2B.</summary>
public class EconomicsScenarioDto
{
    public string ScenarioCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int PackSize { get; set; }
    public decimal UnitLandedCostVnd { get; set; }
    public decimal SalePriceVnd { get; set; }
    public decimal PlatformAndAdsCostVnd { get; set; }
    public decimal ReturnLossVnd { get; set; }
    public decimal NetProfitPerOrderVnd { get; set; }
    public decimal NetMarginPct { get; set; }
    public string Verdict { get; set; } = string.Empty;
    public string KeyInsight { get; set; } = string.Empty;
}

/// <summary>Điểm nghẽn từ đánh giá 1–2 sao thực tế của người mua Việt Nam và cách hóa giải.</summary>
public class BuyerPainPointDto
{
    public string Complaint { get; set; } = string.Empty;
    public string FrequencyLabel { get; set; } = string.Empty;
    public string WinningCounterMove { get; set; } = string.Empty;
}

/// <summary>Góc nhìn Pháp lý, Hải quan C/O Form E, QCVN và Phí sàn 2025–2026.</summary>
public class ComplianceOpsPerspectiveDto
{
    public string HsCodeHint { get; set; } = string.Empty;
    public string ImportDutyMfnVsFormE { get; set; } = string.Empty;
    public string SpecializedInspection { get; set; } = string.Empty;
    public string ShopeeFee2026 { get; set; } = string.Empty;
    public string TikTokFee2026 { get; set; } = string.Empty;
    public string LazadaFee2026 { get; set; } = string.Empty;
    public string TypicalCodReturnBand { get; set; } = string.Empty;
    public string PackagingAndWarrantyNote { get; set; } = string.Empty;
}

/// <summary>Liên kết tìm kiếm trực tiếp trên sàn TMĐT và nguồn hàng 1688/Taobao.</summary>
public class ExternalSearchLinkDto
{
    public string Platform { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
}

/// <summary>Tín hiệu tin tức/thị trường thu thập trực tiếp từ Google News VN RSS.</summary>
public class LiveCompetitorSignalDto
{
    public string Title { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTime PublishedAtUtc { get; set; }
    public string AngleTag { get; set; } = string.Empty;
}

/// <summary>Kết quả dò đối thủ đa nguồn trực tuyến cho một từ khóa sản phẩm bất kỳ.</summary>
public class CompetitorProbeResponseDto
{
    public string Query { get; set; } = string.Empty;
    public string MatchedCategory { get; set; } = string.Empty;
    public DateTime FetchedAtUtc { get; set; }
    public bool IsLive { get; set; }
    public string LiveSourceSummary { get; set; } = string.Empty;
    public List<CompetitorBenchmarkDto> Competitors { get; set; } = new();
    public List<LiveCompetitorSignalDto> LiveSignals { get; set; } = new();
    public ComplianceOpsPerspectiveDto MarketBaseline { get; set; } = new();
    public List<ExternalSearchLinkDto> SearchLinks { get; set; } = new();
}

/// <summary>DTO tạo hoặc cập nhật nguồn hàng nhà cung cấp.</summary>
public class UpsertSupplierOfferRequest
{
    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Category { get; set; } = "Vật dụng văn phòng";

    [MaxLength(100)]
    public string SubNiche { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string SourcePlatform { get; set; } = "1688";

    [Required, MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string SupplierRegion { get; set; } = string.Empty;

    [MaxLength(60)]
    public string BadgeTier { get; set; } = "Đầu Trâu 1688";

    [Range(0, 5)]
    public decimal TrustScore { get; set; } = 4.7m;

    [Range(0, 100)]
    public int YearsInBusiness { get; set; } = 3;

    [Range(0, 100)]
    public decimal RepeatBuyerRatePct { get; set; } = 28m;

    [Range(1, 100000)]
    public int Moq { get; set; } = 2;

    [Range(0, 1000000)]
    public decimal FactoryPriceCny { get; set; }

    [Range(0, 100000)]
    public decimal DomesticCnShipCny { get; set; }

    [Range(0, 1000000000)]
    public decimal LocalWholesaleVnd { get; set; }

    [Range(0.01, 1000)]
    public decimal WeightKg { get; set; } = 0.35m;

    [Range(0, 1000000000)]
    public decimal MarketPriceTikTokVn { get; set; }

    [Range(1, 1000000000)]
    public decimal TargetSalePriceVnd { get; set; }

    [MaxLength(160)]
    public string SearchKeywordCn { get; set; } = string.Empty;

    [MaxLength(500)]
    public string SourceUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    public string TikTokBenchmarkUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    public string CostDownStrategy { get; set; } = string.Empty;

    [MaxLength(400)]
    public string ComboIdea { get; set; } = string.Empty;

    public bool IsRedOceanTrap { get; set; }

    [MaxLength(600)]
    public string Notes { get; set; } = string.Empty;
}

/// <summary>Yêu cầu nhập hàng loạt tối đa 50 nhà cung cấp từ JSON array hoặc CSV.</summary>
public class BulkImportSuppliersRequest
{
    [MaxLength(50)]
    public List<UpsertSupplierOfferRequest>? Items { get; set; }

    [MaxLength(100000)]
    public string? CsvContent { get; set; }

    public bool UpdateExisting { get; set; }
}

/// <summary>Kết quả nhập hàng loạt nguồn hàng.</summary>
public class BulkImportSuppliersResultDto
{
    public int TotalProcessed { get; set; }
    public int ImportedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<SupplierOfferEvaluatedDto> ImportedItems { get; set; } = new();
}

/// <summary>Thống kê theo từng ngành hàng.</summary>
public class SourcingCategorySummaryDto
{
    public string Category { get; set; } = string.Empty;
    public int TotalOffers { get; set; }
    public int WinnerCount { get; set; }
    public int ComboOrBulkCount { get; set; }
    public int TrapCount { get; set; }
    public decimal WinnerRatePct { get; set; }
    public decimal CheapestLandedCostVnd { get; set; }
    public decimal BestNetMarginPct { get; set; }
    public decimal AvgNetMarginPct { get; set; }
    public decimal AvgPriceMultiple { get; set; }

    public List<string> Strengths { get; set; } = new();
    public List<string> Weaknesses { get; set; } = new();
    public string BestChannels { get; set; } = string.Empty;
    public string RecommendedPlaybook { get; set; } = string.Empty;
}

/// <summary>Tổng hợp chỉ số toàn sàn nguồn hàng 1688 - TikTok Shop VN.</summary>
public class SourcingSummaryResponse
{
    public int TotalOffers { get; set; }
    public int WinnerCount { get; set; }
    public int ComboOrBulkCount { get; set; }
    public int TrapCount { get; set; }
    public decimal AvgWinnerMarginPct { get; set; }
    public decimal CheapestWinnerLandedVnd { get; set; }
    public List<SourcingCategorySummaryDto> Categories { get; set; } = new();
    public List<SupplierOfferEvaluatedDto> TopWinners { get; set; } = new();
}
