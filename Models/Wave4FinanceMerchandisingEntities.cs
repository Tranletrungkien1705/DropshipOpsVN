using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Niêm yết đa sàn từ 1 Master SKU với bộ đệm tồn kho chống oversell &amp; Margin Guard.</summary>
public class ChannelListing
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string ListingCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ChannelName { get; set; } = "TikTok Shop";

    [MaxLength(100)]
    public string StoreName { get; set; } = string.Empty;

    [MaxLength(220)]
    public string ChannelTitle { get; set; } = string.Empty;

    public int AvailableStock { get; set; }
    public int StockBufferQty { get; set; } = 5;
    public int PushableStock { get; set; }
    public decimal SalePriceVnd { get; set; }
    public decimal LandedCostVnd { get; set; }
    public decimal PlatformFeePct { get; set; } = 10m;
    public decimal AdsCpaVnd { get; set; }
    public decimal ProjectedNetProfitVnd { get; set; }
    public decimal ProjectedNetMarginPct { get; set; }

    [MaxLength(20)]
    public string GuardZone { get; set; } = "GREEN";

    public bool AdsPaused { get; set; }
    public bool ComboApplied { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Cảnh báo Real-Time Margin Guard vùng Vàng (5-15%) và vùng Đỏ (&lt;5%).</summary>
public class MarginGuardAlert
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string ListingCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string ChannelName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Severity { get; set; } = "YELLOW";

    [MaxLength(240)]
    public string TriggerReason { get; set; } = string.Empty;

    public decimal CurrentMarginPct { get; set; }
    public decimal CurrentProfitVnd { get; set; }

    [MaxLength(200)]
    public string SuggestedAction { get; set; } = string.Empty;

    [MaxLength(120)]
    public string ResolutionAction { get; set; } = string.Empty;

    [MaxLength(32)]
    public string Status { get; set; } = "OPEN";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Phiên đối soát 3 chiều: Sao kê Sàn / COD ĐVVC &lt;-&gt; Đơn OMS &lt;-&gt; Tiền về Bank.</summary>
public class SettlementBatch
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string BatchCode { get; set; } = string.Empty;

    [MaxLength(32)]
    public string SourceType { get; set; } = "PLATFORM";

    [MaxLength(80)]
    public string ChannelOrCarrier { get; set; } = "TikTok Shop";

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string TrackingCode { get; set; } = string.Empty;

    public decimal ExpectedNetPayoutVnd { get; set; }
    public decimal PlatformSettledVnd { get; set; }
    public decimal BankCreditedVnd { get; set; }
    public decimal DiscrepancyVnd { get; set; }
    public decimal ExpectedWeightKg { get; set; }
    public decimal BilledWeightKg { get; set; }
    public decimal WeightPenaltyVnd { get; set; }

    [MaxLength(40)]
    public string ReconcileStatus { get; set; } = "MATCHED";

    public DateTime SettledAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Phiếu khiếu nại ĐVVC/Sàn khi phát hiện phạt lệch cân nặng hoặc chưa giải ngân COD.</summary>
public class CarrierDisputeTicket
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string DisputeCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string SettlementBatchCode { get; set; } = string.Empty;

    [MaxLength(80)]
    public string ChannelOrCarrier { get; set; } = string.Empty;

    [MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(80)]
    public string DisputeType { get; set; } = "WEIGHT_OVERCHARGE";

    public decimal ClaimAmountVnd { get; set; }

    [MaxLength(300)]
    public string EvidenceSummary { get; set; } = string.Empty;

    [MaxLength(32)]
    public string Status { get; set; } = "OPEN";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Hàng đợi Hóa đơn điện tử TT78 tự động sau Delivered+7d &amp; điều chỉnh/hủy 04/SS-HĐĐT.</summary>
public class EInvoiceDocument
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string InvoiceNo { get; set; } = string.Empty;

    [MaxLength(20)]
    public string SeriesCode { get; set; } = "1C26TYY";

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(160)]
    public string CustomerName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string BuyerTaxCode { get; set; } = "0000000000";

    public decimal TotalPreTaxVnd { get; set; }
    public decimal VatRatePct { get; set; } = 8m;
    public decimal VatAmountVnd { get; set; }
    public decimal TotalAmountVnd { get; set; }
    public DateTime DeliveredAtUtc { get; set; } = DateTime.UtcNow.AddDays(-8);
    public DateTime EligibleIssueAtUtc { get; set; } = DateTime.UtcNow.AddDays(-1);

    [MaxLength(32)]
    public string Status { get; set; } = "DRAFT_READY";

    [MaxLength(240)]
    public string AdjustmentReason { get; set; } = string.Empty;

    [MaxLength(40)]
    public string OriginalInvoiceNo { get; set; } = string.Empty;

    [MaxLength(32)]
    public string XmlType { get; set; } = "TT78_ORIGINAL";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
