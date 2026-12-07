using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Đơn hàng Dropshipping đa kênh kèm chấm điểm rủi ro bom hàng COD (0-100) và lãi ròng đơn hàng.
/// </summary>
public class DropshipOrder
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Channel { get; set; } = "TikTok Shop";

    [Required, MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string MaskedPhone { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Province { get; set; } = "TP. Hồ Chí Minh";

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Range(1, 10000)]
    public int Quantity { get; set; } = 1;

    public decimal UnitSalePriceVnd { get; set; }
    public decimal TotalValueVnd { get; set; }
    public decimal LandedCostTotalVnd { get; set; }
    public decimal PlatformAndShipCostVnd { get; set; }
    public decimal NetProfitVnd { get; set; }

    /// <summary>Phương thức thanh toán: COD | VietQR.</summary>
    [Required, MaxLength(20)]
    public string PaymentMethod { get; set; } = "COD";

    public int PriorReturnCount { get; set; }

    /// <summary>Điểm rủi ro bom hàng COD (0-100).</summary>
    public int RiskScore { get; set; }

    /// <summary>Thấp | Trung bình | Cao.</summary>
    [Required, MaxLength(30)]
    public string RiskLevel { get; set; } = "Thấp";

    [MaxLength(300)]
    public string RecommendedAction { get; set; } = string.Empty;

    /// <summary>Mới tạo | Chờ xác nhận ZNS | Đã đóng gói | Đang giao | Giao thành công | Hoàn COD.</summary>
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Mới tạo";

    public bool ZnsConfirmed { get; set; }

    [MaxLength(60)]
    public string CarrierName { get; set; } = "SPX Express";

    [MaxLength(400)]
    public string Notes { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateDropshipOrderRequest
{
    [Required, MaxLength(50)]
    public string Channel { get; set; } = "TikTok Shop";

    [Required, MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string CustomerPhone { get; set; } = "0903000111";

    [Required, MaxLength(80)]
    public string Province { get; set; } = "TP. Hồ Chí Minh";

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [Range(1, 500)]
    public int Quantity { get; set; } = 1;

    [Required, MaxLength(20)]
    public string PaymentMethod { get; set; } = "COD";

    [Range(0, 20)]
    public int PriorReturnCount { get; set; }

    [MaxLength(60)]
    public string? CarrierName { get; set; }

    [MaxLength(400)]
    public string Notes { get; set; } = string.Empty;
}

public class UpdateDropshipOrderStatusRequest
{
    [Required, MaxLength(40)]
    public string Status { get; set; } = "Đã đóng gói";

    public bool? ConfirmZns { get; set; }
    public bool? SwitchToVietQr { get; set; }

    [MaxLength(400)]
    public string? Notes { get; set; }
}

public class CodRiskEvaluationDto
{
    public int RiskScore { get; set; }
    public string RiskLevel { get; set; } = "Thấp";
    public string RecommendedAction { get; set; } = string.Empty;
    public List<string> RiskFactors { get; set; } = new();
}

public class OrdersSummaryDto
{
    public int TotalOrders { get; set; }
    public int PendingOrders { get; set; }
    public int HighRiskOrders { get; set; }
    public int CodOrdersCount { get; set; }
    public int VietQrOrdersCount { get; set; }
    public int DeliveredOrdersCount { get; set; }
    public int ReturnedOrdersCount { get; set; }
    public decimal CodReturnRatePct { get; set; }
    public decimal TotalRevenueVnd { get; set; }
    public decimal TotalNetProfitVnd { get; set; }
}

public class OrdersListResponse
{
    public bool WarmingUp { get; set; }
    public string? LastError { get; set; }
    public OrdersSummaryDto Summary { get; set; } = new();
    public List<DropshipOrder> Items { get; set; } = new();
}
