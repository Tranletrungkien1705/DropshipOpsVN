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
