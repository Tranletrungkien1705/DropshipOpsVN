using DropshipOpsVN.Models;

namespace DropshipOpsVN.Services;

/// <summary>
/// Động cơ chấm điểm rủi ro bom hàng COD (0-100) và tính P&amp;L đơn hàng đa kênh Dropshipping Việt Nam.
/// </summary>
public sealed class OrderCodService
{
    private static readonly string[] RemoteProvinces =
    {
        "Cà Mau", "Kiên Giang", "Phú Quốc", "Hà Giang", "Cao Bằng", "Lai Châu", "Điện Biên", "Côn Đảo", "Lý Sơn"
    };

    public CodRiskEvaluationDto EvaluateCodRisk(
        string paymentMethod,
        decimal orderTotalVnd,
        string channel,
        int priorReturnCount,
        string province)
    {
        var score = 0;
        var factors = new List<string>();
        var normPay = NormalizePaymentMethod(paymentMethod);
        var normChannel = (channel ?? string.Empty).Trim();
        var normProvince = (province ?? string.Empty).Trim();

        if (normPay == "COD")
        {
            score += 35;
            factors.Add("Thanh toán COD (+35đ)");
        }
        else
        {
            factors.Add("Đã thanh toán trước VietQR (+0đ)");
        }

        if (orderTotalVnd > 500_000m)
        {
            score += 20;
            factors.Add("Giá trị đơn > 500.000đ (+20đ)");
        }
        else if (orderTotalVnd > 300_000m)
        {
            score += 10;
            factors.Add("Giá trị đơn > 300.000đ (+10đ)");
        }

        if (normChannel.Contains("Facebook", StringComparison.OrdinalIgnoreCase))
        {
            score += 20;
            factors.Add("Kênh Facebook Ads mua ngẫu hứng (+20đ)");
        }
        else if (normChannel.Contains("TikTok", StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
            factors.Add("Kênh TikTok Shop (+10đ)");
        }
        else if (normChannel.Contains("B2B", StringComparison.OrdinalIgnoreCase))
        {
            score -= 15;
            factors.Add("Khách doanh nghiệp B2B có hợp đồng (-15đ)");
        }
        else
        {
            score += 5;
            factors.Add($"Kênh {normChannel} (+5đ)");
        }

        if (priorReturnCount > 0)
        {
            var penalty = priorReturnCount * 25;
            score += penalty;
            factors.Add($"Lịch sử hoàn {priorReturnCount} lần (+{penalty}đ)");
        }

        if (RemoteProvinces.Any(r => normProvince.Contains(r, StringComparison.OrdinalIgnoreCase)))
        {
            score += 10;
            factors.Add($"Tuyến giao xa/biên giới/hải đảo ({normProvince}) (+10đ)");
        }

        score = Math.Clamp(score, 0, 100);

        var riskLevel = score > 60
            ? "Cao"
            : score >= 35
                ? "Trung bình"
                : "Thấp";

        var recommendedAction = normPay == "VietQR"
            ? "Đơn đã thanh toán trước VietQR — Đóng gói ưu tiên và giao ngay."
            : score > 60
                ? "Gửi ZNS xác nhận đơn + Tặng voucher 15k đổi sang thanh toán VietQR trước khi xuất kho."
                : score >= 35
                    ? "Gửi tin nhắn ZNS tự động xác nhận địa chỉ & khung giờ nhận hàng."
                    : "Độ tin cậy cao — Đẩy thẳng qua hãng vận chuyển đóng gói bình thường.";

        return new CodRiskEvaluationDto
        {
            RiskScore = score,
            RiskLevel = riskLevel,
            RecommendedAction = recommendedAction,
            RiskFactors = factors
        };
    }

    public static string NormalizePaymentMethod(string? raw)
        => string.Equals(raw?.Trim(), "VietQR", StringComparison.OrdinalIgnoreCase)
            ? "VietQR"
            : "COD";

    public static string MaskPhone(string? rawPhone)
    {
        var digits = new string((rawPhone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length < 7) return "09xx***xxx";
        return $"{digits[..3]}***{digits[^3..]}";
    }
}
