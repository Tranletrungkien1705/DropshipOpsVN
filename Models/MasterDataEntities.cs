using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Master 1: Danh mục Vật phẩm / SKU &amp; Biến thể.</summary>
public class MasterProduct
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(120)]
    public string VariantName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string CategoryCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SupplierCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string Barcode { get; set; } = string.Empty;

    public decimal WeightKg { get; set; } = 0.35m;

    [MaxLength(60)]
    public string DimensionsCm { get; set; } = "20x15x8";

    [MaxLength(32)]
    public string HsCode { get; set; } = string.Empty;

    public decimal BaseCostVnd { get; set; }
    public decimal WholesaleCostVnd { get; set; }
    public decimal RetailPriceVnd { get; set; }
    public decimal MinMarginPct { get; set; } = 15m;

    [MaxLength(60)]
    public string SubLabelStatus { get; set; } = "Đạt chuẩn NĐ 43";

    [MaxLength(400)]
    public string ImageUrl { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 2: Ngành hàng &amp; Định mức Phí/Thuế.</summary>
public class MasterCategory
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string CategoryCode { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string CategoryName { get; set; } = string.Empty;

    public decimal TikTokFeePct { get; set; }
    public decimal ShopeeFeePct { get; set; }
    public decimal LazadaFeePct { get; set; }
    public decimal VatRatePct { get; set; } = 8m;
    public decimal DefaultCodReturnPct { get; set; } = 12m;
    public decimal MinSafeMarginPct { get; set; } = 15m;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 3: Xưởng nguồn &amp; Nhà cung cấp (1688 / Taobao / Tổng kho VN).</summary>
public class MasterSupplier
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string SupplierCode { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Platform { get; set; } = "1688";

    [MaxLength(100)]
    public string ClusterRegion { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Badge { get; set; } = "Đầu Trâu 1688";

    public decimal Rating { get; set; } = 4.8m;
    public int YearsActive { get; set; } = 5;
    public decimal RepeatBuyerPct { get; set; } = 32m;
    public int MoqUnits { get; set; } = 5;
    public int LeadTimeDays { get; set; } = 7;
    public decimal DefectRatePct { get; set; } = 1.2m;

    [MaxLength(160)]
    public string ContactChannel { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 4: Kho bãi &amp; Line Vận chuyển / ĐVVC.</summary>
public class MasterWarehouse
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Type { get; set; } = "Kho VN";

    [MaxLength(160)]
    public string Location { get; set; } = string.Empty;

    public decimal FreightRatePerKgVnd { get; set; }
    public decimal BaseDomesticFeeVnd { get; set; }
    public decimal ReturnFeeVnd { get; set; }
    public int AvgTransitDays { get; set; } = 3;
    public int CapacityUnits { get; set; } = 10000;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 5: Kênh bán &amp; Gian hàng 2026.</summary>
public class MasterSalesChannel
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string ChannelCode { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string ChannelName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Platform { get; set; } = "TikTok Shop";

    [MaxLength(120)]
    public string StoreHandle { get; set; } = string.Empty;

    public decimal CommissionPct { get; set; }
    public decimal PaymentFeePct { get; set; }
    public decimal FreeshipXtraPct { get; set; }
    public decimal VoucherSubsidyPct { get; set; }
    public int SettlementDays { get; set; } = 7;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 6: Khách hàng &amp; Blacklist COD.</summary>
public class MasterCustomer
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string CustomerCode { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Province { get; set; } = "TP. Hồ Chí Minh";

    [Required, MaxLength(30)]
    public string CustomerType { get; set; } = "B2C";

    public int TotalOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public int ReturnedOrders { get; set; }
    public decimal TotalSpentVnd { get; set; }
    public int CodRiskScore { get; set; }
    public bool IsBlacklisted { get; set; }

    [MaxLength(400)]
    public string Notes { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 7: KOC / Affiliate &amp; Gói Booking.</summary>
public class MasterKocCreator
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string CreatorCode { get; set; } = string.Empty;

    [Required, MaxLength(140)]
    public string CreatorName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ChannelPlatform { get; set; } = "TikTok Shop";

    [Required, MaxLength(100)]
    public string Handle { get; set; } = string.Empty;

    public int FollowersCount { get; set; }
    public decimal CommissionPct { get; set; } = 15m;
    public decimal PitTaxPct { get; set; } = 7m;
    public decimal BookingFeeVnd { get; set; }
    public decimal AvgRoas { get; set; } = 4.2m;

    [MaxLength(40)]
    public string Status { get; set; } = "Đang hợp tác";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 8: Bảng giá &amp; Gói Combo Tăng AOV.</summary>
public class MasterPriceCombo
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string PriceCode { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string ComboName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string TargetChannel { get; set; } = "TikTok Shop";

    [MaxLength(240)]
    public string SkuComposition { get; set; } = string.Empty;

    public decimal BaseCostVnd { get; set; }
    public decimal SalePriceVnd { get; set; }
    public decimal GrossMarginPct { get; set; }

    [MaxLength(80)]
    public string PromoType { get; set; } = "Combo tăng AOV";

    [MaxLength(32)]
    public string ValidFrom { get; set; } = "2026-01-01";

    [MaxLength(32)]
    public string ValidTo { get; set; } = "2026-12-31";

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 9: Biểu thuế 2026, Tỷ giá &amp; Định phí.</summary>
public class MasterTaxFxRule
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string RuleCode { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string RuleName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string RegimeType { get; set; } = "CORP_SMALL_17";

    public decimal CnyVndRate { get; set; } = 3550m;
    public decimal VatPct { get; set; } = 8m;
    public decimal PitOrCitPct { get; set; } = 17m;
    public decimal DefaultAdsPct { get; set; } = 14m;
    public decimal PackagingCostVnd { get; set; } = 3500m;
    public int EffectiveYear { get; set; } = 2026;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Master 10: Lý do Hoàn/Hủy, SLA &amp; Mẫu ZNS/Email.</summary>
public class MasterReturnSlaTemplate
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string TemplateCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Category { get; set; } = "Mẫu ZNS";

    [Required, MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    public int SlaHours { get; set; } = 24;

    [MaxLength(120)]
    public string TriggerEvent { get; set; } = string.Empty;

    [MaxLength(600)]
    public string ContentPreview { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
