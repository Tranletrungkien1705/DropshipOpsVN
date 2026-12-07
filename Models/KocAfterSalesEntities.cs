using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Chiến dịch KOC / Affiliate Seeding kèm tự động tính thuế NĐ 117/2025 (7% Affiliate) và TT 111/2013 (10% TNCN booking >= 2 triệu).
/// </summary>
public class KocCampaign
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string CampaignCode { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string KocName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string KocHandle { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Platform { get; set; } = "TikTok Shop";

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Range(0, 1000000000)]
    public decimal BookingFeeVnd { get; set; }

    [Range(0, 100000000)]
    public decimal SampleCostVnd { get; set; }

    [Range(0, 100)]
    public decimal CommissionPct { get; set; } = 15m;

    [Range(0, 10000000000)]
    public decimal GmvVnd { get; set; }

    public int OrdersGenerated { get; set; }

    /// <summary>Hoa hồng Affiliate = GMV * CommissionPct / 100.</summary>
    public decimal CommissionVnd { get; set; }

    /// <summary>ROI % = (GMV - Tổng chi phí KOC) / Tổng chi phí KOC * 100.</summary>
    public decimal RoiPct { get; set; }

    /// <summary>NĐ 117/2025: 5% GTGT + 2% TNCN = 7% trên hoa hồng Affiliate.</summary>
    public decimal AffiliateTax7PctVnd { get; set; }

    /// <summary>TT 111/2013: Khấu trừ bắt buộc 10% TNCN khi chi phí booking cá nhân >= 2.000.000đ/lần.</summary>
    public decimal BookingPit10PctVnd { get; set; }

    /// <summary>Thực chi sau khi khấu trừ thuế phải nộp thay cho KOC.</summary>
    public decimal NetPayoutToKocVnd { get; set; }

    /// <summary>Đã gửi mẫu | Đang lên video | Đang chạy Ads | Đã đối soát.</summary>
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Đã gửi mẫu";

    [MaxLength(400)]
    public string Notes { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateKocCampaignRequest
{
    [Required, MaxLength(120)]
    public string KocName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string KocHandle { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Platform { get; set; } = "TikTok Shop";

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [Range(0, 1000000000)]
    public decimal BookingFeeVnd { get; set; }

    [Range(0, 100000000)]
    public decimal SampleCostVnd { get; set; } = 150000m;

    [Range(0, 100)]
    public decimal CommissionPct { get; set; } = 15m;

    [Range(0, 10000000000)]
    public decimal GmvVnd { get; set; }

    [Range(0, 1000000)]
    public int OrdersGenerated { get; set; }

    [MaxLength(40)]
    public string Status { get; set; } = "Đã gửi mẫu";

    [MaxLength(400)]
    public string Notes { get; set; } = string.Empty;
}

public class UpdateKocStatusRequest
{
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Đang lên video";

    [Range(0, 10000000000)]
    public decimal? GmvVnd { get; set; }

    [Range(0, 1000000)]
    public int? OrdersGenerated { get; set; }

    [MaxLength(400)]
    public string? Notes { get; set; }
}

public class KocSummaryDto
{
    public int TotalCampaigns { get; set; }
    public int ActiveCampaigns { get; set; }
    public decimal TotalGmvVnd { get; set; }
    public decimal TotalCommissionVnd { get; set; }
    public decimal TotalAffiliateTax7PctVnd { get; set; }
    public decimal TotalBookingPit10PctVnd { get; set; }
    public decimal TotalNetPayoutVnd { get; set; }
    public decimal AvgRoiPct { get; set; }
}

public class KocListResponse
{
    public bool WarmingUp { get; set; }
    public string? LastError { get; set; }
    public KocSummaryDto Summary { get; set; } = new();
    public List<KocCampaign> Items { get; set; } = new();
}

/// <summary>
/// Phiếu CSKH Hậu mãi, Đổi trả 7 ngày, Bảo hành điện tử &amp; Khiếu nại xưởng TQ.
/// </summary>
public class AfterSalesTicket
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string TicketCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>Đổi mới 7 ngày | Bảo hành điện tử 12T | Đối chiếu tráo hàng QR | Tư vấn HDSD | Bồi hoàn xưởng TQ.</summary>
    [Required, MaxLength(60)]
    public string IssueType { get; set; } = "Đổi mới 7 ngày";

    [MaxLength(60)]
    public string MiniStampCode { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Priority { get; set; } = "Trung bình";

    /// <summary>Mới tiếp nhận | Đang kiểm tra QC | Chờ gửi đổi mới | Đã hoàn tất | Yêu cầu xưởng đền bù.</summary>
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Mới tiếp nhận";

    [Range(0, 100000000)]
    public decimal RefundOrClaimVnd { get; set; }

    [Range(0, 720)]
    public int SlaTargetHours { get; set; } = 24;

    public int ResolutionHours { get; set; }

    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(500)]
    public string ResolutionNote { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateAfterSalesTicketRequest
{
    [MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [Required, MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string IssueType { get; set; } = "Đổi mới 7 ngày";

    [MaxLength(60)]
    public string MiniStampCode { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Priority { get; set; } = "Trung bình";

    [Range(0, 100000000)]
    public decimal RefundOrClaimVnd { get; set; }

    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;
}

public class UpdateAfterSalesTicketStatusRequest
{
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Đã hoàn tất";

    [Range(0, 720)]
    public int? ResolutionHours { get; set; }

    [MaxLength(500)]
    public string? ResolutionNote { get; set; }
}

public class AfterSalesSummaryDto
{
    public int TotalTickets { get; set; }
    public int OpenTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public int Exchange7DaysCount { get; set; }
    public int WarrantyCount { get; set; }
    public int FraudQrMismatchCount { get; set; }
    public decimal AvgResolutionHours { get; set; }
    public decimal TotalClaimVnd { get; set; }
    public List<SkuDefectStatDto> TopDefectSkus { get; set; } = new();
}

public class SkuDefectStatDto
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int TicketCount { get; set; }
}

public class AfterSalesListResponse
{
    public bool WarmingUp { get; set; }
    public string? LastError { get; set; }
    public AfterSalesSummaryDto Summary { get; set; } = new();
    public List<AfterSalesTicket> Items { get; set; } = new();
}

public class SubLabelRequest
{
    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [MaxLength(180)]
    public string ImporterName { get; set; } = "Công ty TNHH Thương mại DropshipOpsVN";

    [MaxLength(260)]
    public string ImporterAddress { get; set; } = "Tầng 5, Khu Công Nghệ Cao, TP. Thủ Đức, TP. Hồ Chí Minh";

    [MaxLength(40)]
    public string? HsCode { get; set; }

    [MaxLength(40)]
    public string? MiniStampBatchCode { get; set; }

    [Range(2020, 2035)]
    public int ManufactureYear { get; set; } = 2026;
}

public class SubLabelResponse
{
    public string TenHangHoa { get; set; } = string.Empty;
    public string XuatXu { get; set; } = "Trung Quốc (Made in China)";
    public string DonViNhapKhau { get; set; } = string.Empty;
    public string DiaChiNhapKhau { get; set; } = string.Empty;
    public string MaSku { get; set; } = string.Empty;
    public string HsCode { get; set; } = string.Empty;
    public string ThanhPhanThongSo { get; set; } = string.Empty;
    public string HuongDanSuDung { get; set; } = string.Empty;
    public string CanhBaoAnToan { get; set; } = string.Empty;
    public int NamSanXuat { get; set; } = 2026;
    public string MaXacThucQrMiniStamp { get; set; } = string.Empty;
    public string VerifyUrl { get; set; } = string.Empty;
    public string LegalComplianceNote { get; set; } = string.Empty;
    public string PrintableText { get; set; } = string.Empty;
}
