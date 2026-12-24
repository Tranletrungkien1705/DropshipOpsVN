using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;
using VinaCore.Core.Copilot;

namespace DropshipOpsVN.Services;

public static partial class DropshipCopilotHelper
{
    public static CopilotActorContext ResolveActor(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var uid = http.User.FindFirstValue("sub")
                ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? http.User.FindFirstValue("email")
                ?? http.User.Identity.Name
                ?? "dropship-operator";

            var roles = http.User.FindAll(ClaimTypes.Role)
                .Concat(http.User.FindAll("role"))
                .Concat(http.User.FindAll("roles"))
                .SelectMany(c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (roles.Count == 0)
            {
                roles.Add("Owner");
            }

            return new CopilotActorContext(
                UserId: uid,
                Email: http.User.FindFirstValue("email") ?? http.User.FindFirstValue(ClaimTypes.Email),
                FullName: http.User.FindFirstValue("name") ?? http.User.FindFirstValue(ClaimTypes.Name) ?? "Chủ shop Public",
                Roles: roles,
                IpAddress: http.Connection.RemoteIpAddress?.ToString());
        }

        // Không nhận vai trò từ header: người gọi có thể tự khai Admin.
        // DropshipOpsVN là cổng 100% Public tự trị (không gắn SSO nội bộ)
        return new CopilotActorContext(
            UserId: GuestId(http),
            Email: null,
            FullName: "Chủ shop Public",
            Roles: ["Owner", "Sourcing", "Operations", "KOC"],
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    }

    private const string GuestCookie = "ds_guest";

    /// <summary>
    /// Mỗi trình duyệt chưa đăng nhập có một mã riêng để không đọc lịch sử, nhật ký hay xác nhận thẻ của khách khác.
    /// Mã trong cookie là 256 bit ngẫu nhiên; máy chủ chỉ lưu mã băm, nên người đọc được nhật ký không dùng lại được.
    /// </summary>
    private static string GuestId(HttpContext http)
    {
        var code = http.Request.Cookies[GuestCookie];
        if (code is not { Length: 64 } || !code.All(char.IsAsciiHexDigit))
        {
            code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            http.Response.Cookies.Append(GuestCookie, code, new CookieOptions
            {
                HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, Path = "/", MaxAge = TimeSpan.FromDays(180)
            });
        }
        return "shop-" + Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)))[..32].ToLowerInvariant();
    }

    public static string? ExtractSkuCode(string? explicitCode, string? query, IEnumerable<string> knownSkus)
    {
        if (!string.IsNullOrWhiteSpace(explicitCode))
        {
            return explicitCode.Trim().ToUpperInvariant();
        }

        if (string.IsNullOrWhiteSpace(query)) return null;

        var upper = query.ToUpperInvariant();
        foreach (var sku in knownSkus.OrderByDescending(s => s.Length))
        {
            if (!string.IsNullOrWhiteSpace(sku) && upper.Contains(sku.ToUpperInvariant(), StringComparison.Ordinal))
            {
                return sku.ToUpperInvariant();
            }
        }

        var m = MultiHyphenSkuRegex().Match(upper);
        return m.Success ? m.Value : null;
    }

    public static decimal? ParseVndAmount(string? raw, params string[] cues)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var norm = VinaVietnameseIntentRouter.Normalize(raw);

        foreach (var cue in cues)
        {
            var idx = norm.IndexOf(cue, StringComparison.Ordinal);
            if (idx < 0) continue;
            var slice = norm[idx..Math.Min(norm.Length, idx + 45)];
            var parsed = ExtractFirstMoneyValue(slice);
            if (parsed.HasValue) return parsed.Value;
        }
        return null;
    }

    public static decimal? ExtractFirstMoneyValue(string text)
    {
        var m = MoneyRegex().Match(text);
        if (!m.Success) return null;

        var numText = m.Groups["num"].Value.Replace(".", string.Empty).Replace(",", ".");
        if (!decimal.TryParse(numText, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
        {
            return null;
        }

        var unit = m.Groups["unit"].Value.ToLowerInvariant();
        return unit switch
        {
            "trieu" or "tr" or "m" => val * 1_000_000m,
            "k" or "nghin" or "ngan" => val * 1_000m,
            _ => val < 1000m && text.Contains("k", StringComparison.Ordinal) ? val * 1_000m : val
        };
    }

    public static int? ExtractQuantity(IReadOnlyDictionary<string, object?> args, string? query)
    {
        if (args.TryGetValue("quantity", out var qObj) && qObj is not null)
        {
            if (int.TryParse(qObj.ToString(), out var qVal) && qVal > 0) return qVal;
        }

        if (string.IsNullOrWhiteSpace(query)) return null;
        var norm = VinaVietnameseIntentRouter.Normalize(query);
        var m = NormalizedQtyRegex().Match(norm);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var parsed) && parsed > 0)
        {
            return parsed;
        }
        return null;
    }

    [GeneratedRegex(@"\b[A-Z]{2,6}(?:[-_][A-Z0-9]{2,16}){1,4}\b")]
    private static partial Regex MultiHyphenSkuRegex();

    [GeneratedRegex(@"(?<num>\d+(?:[.,]\d{1,3})*)\s*(?<unit>trieu|tr|nghin|ngan|k|m|d|vnd)?\b")]
    private static partial Regex MoneyRegex();

    [GeneratedRegex(@"\b(\d{1,5})\s*(?:cai|chiec|sp|san pham|bo|hop|don|unit)\b")]
    private static partial Regex NormalizedQtyRegex();
}

public sealed class SearchHighMargin1688SkusTool(
    IServiceScopeFactory scopeFactory,
    ISourcingCalculatorService calculator) : IVinaCopilotTool
{
    public string Name => "search_high_margin_1688_skus";
    public string DisplayName => "Tìm SKU 1688 Biên Ròng Cao";
    public string Description => "Đọc toàn bộ 120 SKU nguồn hàng 1688/Taobao/VN trong cơ sở dữ liệu, loại bẫy giá đỏ và xếp hạng theo biên lãi ròng thực tế.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Owner", "Sourcing", "Operations", "KOC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("category", "string", "Tên ngành hàng cần lọc (tùy chọn)", false),
        new("minMarginPct", "number", "Biên ròng tối thiểu % (mặc định 15)", false),
        new("query", "string", "Từ khóa tìm kiếm sản phẩm hoặc ngành hàng", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "sku 1688", "bien rong", "bien lai", "nguon hang", "tim sku", "top sku", "san pham lai cao", "1688", "winner", "khong bay gia"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var opt = calculator.NormalizeOptions(3550m, "retail", "tiktok_affiliate", 15m);
        var evaluated = offers.Select(o => calculator.Evaluate(o, opt)).ToList();

        var catFilter = arguments.TryGetValue("category", out var cVal) ? cVal?.ToString()?.Trim() : null;
        var rawQuery = arguments.TryGetValue("query", out var qVal) ? qVal?.ToString()?.Trim() : null;
        var minMargin = 15m;
        if (arguments.TryGetValue("minMarginPct", out var mVal) && mVal is not null &&
            decimal.TryParse(mVal.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedMargin))
        {
            minMargin = parsedMargin;
        }

        IEnumerable<SupplierOfferEvaluatedDto> filtered = evaluated.Where(x => !x.IsRedOceanTrap);

        if (!string.IsNullOrWhiteSpace(catFilter))
        {
            filtered = filtered.Where(x => x.Category.Contains(catFilter, StringComparison.OrdinalIgnoreCase));
        }
        else if (!string.IsNullOrWhiteSpace(rawQuery))
        {
            var matchedCat = evaluated
                .Select(x => x.Category)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(cat => VinaVietnameseIntentRouter.Normalize(rawQuery)
                    .Contains(VinaVietnameseIntentRouter.Normalize(cat), StringComparison.Ordinal));
            if (!string.IsNullOrWhiteSpace(matchedCat))
            {
                filtered = filtered.Where(x => x.Category.Equals(matchedCat, StringComparison.OrdinalIgnoreCase));
            }
        }

        var top = filtered
            .Where(x => x.NetMarginPct >= minMargin)
            .OrderByDescending(x => x.NetMarginPct)
            .ThenByDescending(x => x.NetProfitVnd)
            .Take(8)
            .ToList();

        if (top.Count == 0)
        {
            top = filtered
                .OrderByDescending(x => x.NetMarginPct)
                .Take(8)
                .ToList();
        }

        var rows = top.Select(x => (IReadOnlyList<string>)
        [
            x.SkuCode,
            x.ProductName,
            x.Category,
            $"{x.FactoryPriceCny:N1}¥",
            $"{x.LandedCostRetailVnd:N0}đ",
            $"{x.TargetSalePriceVnd:N0}đ",
            $"{x.NetMarginPct:0.0}% ({x.NetProfitVnd:N0}đ)",
            x.Verdict
        ]).ToList();

        var winnerCount = evaluated.Count(x => !x.IsRedOceanTrap && x.NetMarginPct >= 15m);
        var avgWinnerMargin = evaluated.Where(x => !x.IsRedOceanTrap && x.NetMarginPct >= 15m)
            .Select(x => x.NetMarginPct)
            .DefaultIfEmpty(0m)
            .Average();

        var best = top.FirstOrDefault();
        var summary = best is null
            ? "Chưa có dữ liệu SKU phù hợp trong hệ thống."
            : $"Đã quét {offers.Count} SKU 1688/VN (lọc {winnerCount} SKU biên ròng >=15%, trung bình {avgWinnerMargin:0.0}%). Top #1: {best.SkuCode} ({best.ProductName}) đạt biên ròng {best.NetMarginPct:0.0}% ({best.NetProfitVnd:N0}đ/đơn).";

        return new CopilotToolResult(
            Summary: summary,
            Table: new CopilotTableData(
                Title: $"Top {top.Count} SKU 1688 Biên Ròng Cao Nhất (Tỷ giá 3.550đ/¥)",
                Columns: ["SKU", "Sản phẩm", "Ngành", "Giá xưởng", "Landed", "Giá bán", "Biên & Lãi ròng", "Kết luận"],
                Rows: rows),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel 120 SKU", "xlsx", "/api/v1/export/sourcing.xlsx"),
                new CopilotExportLink("Xuất PDF Báo cáo SKU #1", "pdf", best is not null ? $"/api/v1/export/sku/{best.Id}/report.pdf" : "/api/v1/export/masters/products.pdf")
            ],
            EntityCode: best?.SkuCode);
    }
}

public sealed class CalculateOrderProfitAndTax2026Tool(
    IServiceScopeFactory scopeFactory,
    ISourcingCalculatorService calculator) : IVinaCopilotTool
{
    public string Name => "calculate_order_profit_and_tax_2026";
    public string DisplayName => "Tính Lãi Ròng & Thuế TMĐT 2026";
    public string Description => "Tính chi tiết phí sàn Shopee/TikTok Shop, chi phí hoàn COD, thuế GTGT/TNCN/TNDN 2026 và lãi ròng thực nhận trên mỗi đơn hàng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Owner", "Sourcing", "Operations", "KOC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("salePriceVnd", "number", "Giá bán ra (VND)", false),
        new("landedCostVnd", "number", "Giá vốn về kho VN (VND)", false),
        new("channel", "string", "Kênh bán: tiktok_affiliate | shopee_search | ads_landing", false, ["tiktok_affiliate", "shopee_search", "ads_landing"]),
        new("skuCode", "string", "Mã SKU cần lấy thông số trực tiếp từ DB (tùy chọn)", false),
        new("taxRegime", "string", "Chế độ thuế 2026: HKD_REVENUE_1_3B | CORP_SMALL_17 | PERSONAL_UNDER_1B", false),
        new("query", "string", "Câu hỏi tiếng Việt chứa giá bán, giá vốn, kênh bán", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tinh lai", "loi nhuan", "thue 2026", "phi san", "shopee", "tiktok", "gia ban", "gia von", "unit economics", "vat", "tncn"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rawQuery = arguments.TryGetValue("query", out var qObj) ? qObj?.ToString() : null;
        var normQuery = VinaVietnameseIntentRouter.Normalize(rawQuery ?? string.Empty);

        var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var skuCode = DropshipCopilotHelper.ExtractSkuCode(
            arguments.TryGetValue("skuCode", out var scObj) ? scObj?.ToString() : null,
            rawQuery,
            offers.Select(o => o.SkuCode));

        var matchedOffer = !string.IsNullOrWhiteSpace(skuCode)
            ? offers.FirstOrDefault(o => o.SkuCode.Equals(skuCode, StringComparison.OrdinalIgnoreCase))
            : null;

        var channel = arguments.TryGetValue("channel", out var chObj) ? chObj?.ToString() : null;
        if (string.IsNullOrWhiteSpace(channel))
        {
            channel = normQuery.Contains("shopee", StringComparison.Ordinal)
                ? "shopee_search"
                : normQuery.Contains("landing", StringComparison.Ordinal) || normQuery.Contains("facebook", StringComparison.Ordinal)
                    ? "ads_landing"
                    : "tiktok_affiliate";
        }

        var category = arguments.TryGetValue("category", out var catObj) && !string.IsNullOrWhiteSpace(catObj?.ToString())
            ? catObj!.ToString()!
            : (matchedOffer?.Category ?? "Gia dụng thông minh");

        var salePrice = ParseArgDecimal(arguments, "salePriceVnd")
            ?? DropshipCopilotHelper.ParseVndAmount(rawQuery, "gia ban", "ban ra", "ban")
            ?? matchedOffer?.TargetSalePriceVnd
            ?? 299_000m;

        decimal landedCost;
        if (ParseArgDecimal(arguments, "landedCostVnd") is decimal explicitLanded && explicitLanded > 0)
        {
            landedCost = explicitLanded;
        }
        else if (DropshipCopilotHelper.ParseVndAmount(rawQuery, "gia von", "von", "landed") is decimal parsedLanded && parsedLanded > 0)
        {
            landedCost = parsedLanded;
        }
        else if (matchedOffer is not null)
        {
            var eval = calculator.Evaluate(matchedOffer, calculator.NormalizeOptions(3550m, "retail", channel, 12m));
            landedCost = eval.ActiveLandedCostVnd;
        }
        else
        {
            landedCost = Math.Round(salePrice * 0.36m, 0);
        }

        var returnRate = ParseArgDecimal(arguments, "returnRatePct") ?? 12m;
        var regime = arguments.TryGetValue("taxRegime", out var regObj) ? regObj?.ToString() : null;
        if (string.IsNullOrWhiteSpace(regime))
        {
            regime = normQuery.Contains("cong ty", StringComparison.Ordinal) || normQuery.Contains("tndn", StringComparison.Ordinal)
                ? "CORP_SMALL_17"
                : normQuery.Contains("duoi 1 ty", StringComparison.Ordinal)
                    ? "PERSONAL_UNDER_1B"
                    : "HKD_REVENUE_1_3B";
        }

        var econ = SourcingCalculatorService.GetChannelEconomics(category, channel);
        var (platformAndAds, returnLoss, preTaxProfit, _) =
            SourcingCalculatorService.ComputeOrderEconomics(landedCost, salePrice, econ, returnRate);

        var deliveredRate = 1m - (Math.Clamp(returnRate, 0m, 50m) / 100m);
        var effectiveRev = salePrice * deliveredRate;
        decimal taxVnd = regime switch
        {
            "PERSONAL_UNDER_1B" => 0m,
            "CORP_SMALL_17" => Math.Round(effectiveRev * 0.04m + Math.Max(0m, preTaxProfit) * 0.17m, 0),
            _ => Math.Round(effectiveRev * 0.015m, 0) // HKD 1% VAT + 0.5% TNCN theo NĐ 117/2025
        };

        var netAfterTax = Math.Round(preTaxProfit - taxVnd, 0);
        var afterTaxMargin = salePrice > 0m ? Math.Round((netAfterTax / salePrice) * 100m, 1) : 0m;

        var channelLabel = channel switch
        {
            "shopee_search" => "Shopee Search",
            "ads_landing" => "Ads Landing Page",
            _ => "TikTok Shop Affiliate"
        };

        var taxLabel = regime switch
        {
            "PERSONAL_UNDER_1B" => "Cá nhân <1 tỷ/năm (Miễn thuế NĐ 141/2026)",
            "CORP_SMALL_17" => "DN nhỏ (VAT khấu trừ ròng ~4% + TNDN 17%)",
            _ => "HKD 1–3 tỷ (1.5% doanh thu: 1% GTGT + 0.5% TNCN NĐ 117/2025)"
        };

        List<IReadOnlyList<string>> rows =
        [
            ["Giá bán niêm yết", $"{salePrice:N0}đ", matchedOffer is not null ? $"Theo SKU {matchedOffer.SkuCode}" : "Theo tham số nhập"],
            ["Giá vốn về kho (Landed)", $"{landedCost:N0}đ", $"Hệ số giá x{(landedCost > 0 ? salePrice / landedCost : 0):0.2}"],
            ["Phí sàn + Thanh toán + Hạ tầng", $"{(salePrice * (econ.CommissionPct + econ.PaymentFeePct) + econ.FixedOrderFeeVnd):N0}đ", $"{(econ.CommissionPct + econ.PaymentFeePct) * 100:0.0}% + {econ.FixedOrderFeeVnd:N0}đ/đơn"],
            ["Ads / KOC + Đóng gói", $"{(salePrice * econ.AdsPct + econ.PackagingVnd):N0}đ", $"Ads {econ.AdsPct * 100:0.0}% + Đóng gói {econ.PackagingVnd:N0}đ"],
            ["Dự phòng rủi ro hoàn COD", $"{returnLoss:N0}đ", $"Tỷ lệ hoàn {returnRate:0.0}% ({channelLabel})"],
            ["Thuế 2026 ước tính", $"{taxVnd:N0}đ", taxLabel],
            ["LÃI RÒNG SAU THUẾ", $"{netAfterTax:N0}đ", $"Biên ròng {afterTaxMargin:0.0}%"]
        ];

        return new CopilotToolResult(
            Summary: $"Phân tích đơn hàng kênh {channelLabel} (Giá bán {salePrice:N0}đ, Giá vốn {landedCost:N0}đ, hoàn COD {returnRate:0}%): Phí sàn/Ads {platformAndAds:N0}đ, hoàn {returnLoss:N0}đ, thuế 2026 {taxVnd:N0}đ → Lãi ròng sau thuế {netAfterTax:N0}đ/đơn ({afterTaxMargin:0.0}%).",
            Table: new CopilotTableData(
                Title: $"Unit Economics & Thuế 2026 ({channelLabel})",
                Columns: ["Khoản mục", "Số tiền / Tỷ lệ", "Diễn giải 2026"],
                Rows: rows),
            EntityCode: matchedOffer?.SkuCode);
    }

    private static decimal? ParseArgDecimal(IReadOnlyDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var val) || val is null) return null;
        return decimal.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var num) && num > 0
            ? num
            : null;
    }
}

public sealed class ListHighRiskCodOrdersTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_high_risk_cod_orders";
    public string DisplayName => "Lọc Đơn Rủi Ro Bom Hàng COD";
    public string Description => "Đọc danh sách đơn hàng COD và hàng đợi giải cứu OMS có điểm rủi ro bom hàng cao từ DB DropshipOpsVN.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Owner", "Sourcing", "Operations", "KOC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("minRiskScore", "integer", "Ngưỡng điểm rủi ro tối thiểu (0-100, mặc định 50)", false),
        new("channel", "string", "Kênh bán cần lọc (tùy chọn)", false),
        new("query", "string", "Từ khóa tìm kiếm", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "bom cod", "rui ro cod", "don hang rui ro", "chong bom", "hoan cod", "giai cuu", "cod cao", "don bom"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var minScore = 50;
        if (arguments.TryGetValue("minRiskScore", out var sVal) && sVal is not null && int.TryParse(sVal.ToString(), out var parsed))
        {
            minScore = Math.Clamp(parsed, 0, 100);
        }

        var orders = (await db.DropshipOrders.AsNoTracking().ToListAsync(ct))
            .OrderByDescending(o => o.RiskScore)
            .ThenByDescending(o => o.TotalValueVnd)
            .ToList();

        var rescueTasks = await db.CodRescueTasks.AsNoTracking()
            .Where(t => t.OrderState == "HoldDeposit" || t.OrderState == "DeliveryRescue")
            .ToListAsync(ct);

        var highRisk = orders
            .Where(o => o.RiskScore >= minScore || o.RiskLevel == "Cao")
            .Take(10)
            .ToList();

        if (highRisk.Count == 0)
        {
            highRisk = orders.Take(8).ToList();
        }

        var rows = highRisk.Select(o => (IReadOnlyList<string>)
        [
            o.OrderCode,
            $"{PublicPrivacy.Name(o.CustomerName)} ({o.MaskedPhone})",
            o.Channel,
            o.Province,
            $"{o.TotalValueVnd:N0}đ",
            $"{o.RiskScore}đ ({o.RiskLevel})",
            o.Status,
            o.RecommendedAction
        ]).ToList();

        var totalAtRiskVnd = highRisk.Sum(o => o.TotalValueVnd);
        return new CopilotToolResult(
            Summary: $"Phát hiện {orders.Count(o => o.RiskScore >= 60)} đơn rủi ro bom COD cao (>=60đ) và {rescueTasks.Count} đơn OMS đang HoldDeposit/DeliveryRescue. Top {highRisk.Count} đơn rủi ro có tổng giá trị {totalAtRiskVnd:N0}đ — khuyến nghị gửi ZNS + chuyển cọc 20% VietQR.",
            Table: new CopilotTableData(
                Title: $"Danh sách Đơn Rủi Ro Bom COD (Tổng {orders.Count} đơn trong DB)",
                Columns: ["Mã đơn", "Khách hàng", "Kênh", "Tỉnh/TP", "Giá trị", "Điểm rủi ro", "Trạng thái", "Đề xuất xử lý"],
                Rows: rows),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel Đơn hàng", "xlsx", "/api/v1/export/orders.xlsx"),
                new CopilotExportLink("Xuất Excel OMS Giải cứu", "xlsx", "/api/v1/export/ops-deep/oms.xlsx")
            ]);
    }
}

public sealed class CreateCrossborderPoDraftTool(
    IServiceScopeFactory scopeFactory,
    OperationsDeepService opsService) : IVinaCopilotTool
{
    public string Name => "create_crossborder_po_draft";
    public string DisplayName => "Tạo Nháp PO Nhập Hàng 1688";
    public string Description => "Tạo đơn đặt hàng xưởng 1688/Taobao (Purchase Order) trong DB DropshipOpsVN, tự tính tỷ giá khóa RMB và hạn mức duyệt (yêu cầu Thẻ Xác Nhận).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Owner", "Sourcing", "Operations", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("skuCode", "string", "Mã SKU cần nhập (VD: OFF-LIGHTBAR-PRO)", true),
        new("quantity", "integer", "Số lượng đặt xưởng (mặc định 100)", true),
        new("unitPriceCny", "number", "Đơn giá tệ (tùy chọn, mặc định lấy theo catalog DB)", false),
        new("query", "string", "Câu lệnh tiếng Việt", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tao po", "tao nhap po", "dat hang 1688", "len don po", "nhap hang 1688", "purchase order", "po nhap"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rawQuery = arguments.TryGetValue("query", out var qObj) ? qObj?.ToString() : null;
        var allOffers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);

        var skuCode = DropshipCopilotHelper.ExtractSkuCode(
            arguments.TryGetValue("skuCode", out var scObj) ? scObj?.ToString() : null,
            rawQuery,
            allOffers.Select(o => o.SkuCode)) ?? allOffers.FirstOrDefault()?.SkuCode ?? "OFF-LIGHTBAR-PRO";

        var matchedOffer = allOffers.FirstOrDefault(o => o.SkuCode.Equals(skuCode, StringComparison.OrdinalIgnoreCase));
        var qty = DropshipCopilotHelper.ExtractQuantity(arguments, rawQuery) ?? Math.Max(50, matchedOffer?.Moq ?? 100);

        decimal unitCny = 0m;
        if (arguments.TryGetValue("unitPriceCny", out var pObj) && pObj is not null &&
            decimal.TryParse(pObj.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedPrice))
        {
            unitCny = parsedPrice;
        }

        var (ok, err, po) = await opsService.CreatePurchaseOrderAsync(
            db,
            new CreatePurchaseOrderRequest
            {
                SkuCode = skuCode,
                ProductName = matchedOffer?.ProductName ?? skuCode,
                SupplierName = matchedOffer?.SupplierName ?? "Xưởng 1688 Nguồn gốc",
                QuantityOrdered = qty,
                UnitPriceCny = unitCny > 0m ? unitCny : (matchedOffer?.FactoryPriceCny ?? 32m),
                SpotRateVnd = 3550m,
                LockedRateVnd = 3585m
            },
            ct);

        if (!ok || po is null)
        {
            return new CopilotToolResult(Summary: err ?? "Không thể tạo PO nhập hàng 1688.");
        }

        return new CopilotToolResult(
            Summary: $"Đã tạo thành công PO **{po.PoCode}** nhập {po.QuantityOrdered} cái **{po.SkuCode}** ({po.ProductName}) từ {po.SupplierName}. Tổng giá trị: {po.TotalCny:N1}¥ (~{po.TotalCny * po.LockedRateVnd:N0}đ ở tỷ giá khóa {po.LockedRateVnd:N0}đ), Trạng thái: {po.Status} ({po.ApproverRole}).",
            Table: new CopilotTableData(
                Title: $"Phiếu PO Nhập Hàng 1688 ({po.PoCode})",
                Columns: ["Mã PO", "SKU", "Xưởng 1688", "Số lượng", "Đơn giá (¥)", "Tổng (¥)", "Dự toán Landed/sp", "Trạng thái"],
                Rows:
                [
                    [
                        po.PoCode,
                        po.SkuCode,
                        po.SupplierName,
                        po.QuantityOrdered.ToString(CultureInfo.InvariantCulture),
                        $"{po.UnitPriceCny:N2}¥",
                        $"{po.TotalCny:N1}¥",
                        $"{po.ForecastLandedCostVnd:N0}đ",
                        po.Status
                    ]
                ]),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel Thu mua PO", "xlsx", "/api/v1/export/ops-deep/procurement.xlsx"),
                new CopilotExportLink("Xuất PDF Thu mua PO", "pdf", "/api/v1/export/ops-deep/procurement.pdf")
            ],
            EntityCode: po.PoCode);
    }
}

public sealed class GetSixJarCashflowSummaryTool(
    IServiceScopeFactory scopeFactory,
    FinanceOpsService financeService) : IVinaCopilotTool
{
    public string Name => "get_six_jar_cashflow_summary";
    public string DisplayName => "Tổng Hợp Dòng Tiền 6 Hũ & Runway";
    public string Description => "Đọc thực trạng 6 hũ dòng tiền Dropshipping (Cash-in-Bank, Ví sàn T+7, COD, Công nợ 1688, KOC, Quỹ thuế 2026) và Runway 30 ngày từ DB.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Owner", "Sourcing", "Operations", "KOC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Yêu cầu tra cứu dòng tiền 6 hũ", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "dong tien 6 hu", "6 hu", "six jar", "runway", "tax reserve", "vi san", "cong no 1688", "von luu dong"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rawResult = await financeService.GetCashflow6JarsAsync(db, ct);
        var root = JsonSerializer.SerializeToElement(rawResult);
        var sum = root.GetProperty("summary");
        var jars = root.GetProperty("jars");

        var nwc = sum.GetProperty("netWorkingCapitalVnd").GetDecimal();
        var minRunway = sum.GetProperty("minRunwayBalanceVnd").GetDecimal();
        var alert = sum.GetProperty("runwayAlert").GetBoolean();
        var bankCash = sum.GetProperty("cashInBankVnd").GetDecimal();

        var rows = new List<IReadOnlyList<string>>();
        foreach (var j in jars.EnumerateArray())
        {
            rows.Add([
                j.GetProperty("name").GetString() ?? "",
                $"{j.GetProperty("amountVnd").GetDecimal():N0}đ",
                j.GetProperty("nature").GetString() ?? ""
            ]);
        }

        return new CopilotToolResult(
            Summary: $"Dòng tiền 6 Hũ DropshipOpsVN: Tiền mặt TK 111/112 = {bankCash:N0}đ | Vốn lưu động ròng = {nwc:N0}đ | Đáy Runway 30 ngày = {minRunway:N0}đ ({(alert ? "CẢNH BÁO ÂM DÒNG TIỀN" : "An toàn thanh khoản")}).",
            Table: new CopilotTableData(
                Title: "Báo cáo Dòng tiền 6 Hũ & Quỹ Thuế 2026",
                Columns: ["Hũ dòng tiền", "Số dư hiện tại", "Bản chất & Ghi chú"],
                Rows: rows),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel Đối soát & Dòng tiền", "xlsx", "/api/v1/export/ops-deep/cashflow.xlsx"),
                new CopilotExportLink("Xuất PDF Đối soát & Dòng tiền", "pdf", "/api/v1/export/ops-deep/cashflow.pdf")
            ]);
    }
}
