using System.Data.Common;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DropshipOpsVN.Data;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace DropshipOpsVN.Services;

public sealed record Nd117TaxRateRule(
    string Code,
    string BusinessType,
    bool IsNonResident,
    string LabelVi,
    string ResidencyLabelVi,
    decimal VatRatePct,
    decimal PitRatePct,
    decimal TotalRatePct,
    string LegalBasis,
    string Examples);

public sealed record Nd117AuditEntry(
    string Id,
    string ActionLabel,
    string Actor,
    string ActorRole,
    string Timestamp,
    string Note,
    Dictionary<string, object?> Before,
    Dictionary<string, object?> After);

public sealed class Nd117LedgerItem
{
    public int Id { get; set; }
    public string SettlementCode { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ShopHandle { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public string BusinessType { get; set; } = "GOODS";
    public string BusinessTypeLabel { get; set; } = "Hàng hóa";
    public bool IsNonResident { get; set; }
    public int OrdersCount { get; set; }
    public decimal GrossGmvVnd { get; set; }
    public decimal CogsVnd { get; set; }
    public decimal PlatformFeeVnd { get; set; }
    public decimal VatRatePct { get; set; }
    public decimal PitRatePct { get; set; }
    public decimal TotalTaxRatePct { get; set; }
    public decimal ExpectedVatVnd { get; set; }
    public decimal ExpectedPitVnd { get; set; }
    public decimal ExpectedTaxTotalVnd { get; set; }
    public decimal PlatformWithheldVatVnd { get; set; }
    public decimal PlatformWithheldPitVnd { get; set; }
    public decimal PlatformWithheldTotalVnd { get; set; }
    public decimal TaxVarianceVnd { get; set; }
    public string CertificateNo { get; set; } = string.Empty;
    public decimal NetProfitAfterTaxVnd { get; set; }
    public decimal NetMarginPct { get; set; }
    public string ReconcileStatus { get; set; } = "PENDING";
    public string ReconciledBy { get; set; } = string.Empty;
    public string? ReconciledAtUtc { get; set; }
    public string Note { get; set; } = string.Empty;
    public string UpdatedAtUtc { get; set; } = string.Empty;
    public List<Nd117AuditEntry> AuditTrail { get; set; } = new();
}

public sealed record Nd117PlatformBreakdown(
    string Platform,
    int BatchCount,
    int OrdersCount,
    decimal GrossGmvVnd,
    decimal PlatformFeeVnd,
    decimal VatWithheldVnd,
    decimal PitWithheldVnd,
    decimal TotalTaxWithheldVnd,
    decimal TaxVarianceVnd,
    decimal NetProfitAfterTaxVnd,
    int MatchedCount,
    decimal MatchRatePct);

public sealed record Nd117SummaryResponse(
    string Decree,
    string EffectiveDate,
    string LegalSummary,
    decimal TotalTaxableGmvVnd,
    decimal TotalVatWithheldVnd,
    decimal TotalPitWithheldVnd,
    decimal TotalTaxWithheldVnd,
    decimal TotalExpectedTaxVnd,
    decimal TotalTaxVarianceVnd,
    decimal TotalPlatformFeeVnd,
    decimal TotalCogsVnd,
    decimal TotalNetProfitAfterTaxVnd,
    decimal AvgNetMarginPct,
    int TotalBatches,
    int TotalOrders,
    int MatchedCount,
    int PendingCount,
    int VarianceCount,
    int MissingCertCount,
    decimal CertificateMatchRatePct,
    IReadOnlyList<Nd117TaxRateRule> Rates,
    IReadOnlyList<Nd117PlatformBreakdown> ByPlatform,
    IReadOnlyList<string> Periods);

public sealed record Nd117LedgersListResponse(
    int Total,
    IReadOnlyList<Nd117LedgerItem> Items,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> Periods,
    Dictionary<string, int> StatusCounts);

public sealed class Nd117SimulateRequest
{
    public decimal GrossRevenueVnd { get; set; } = 100_000_000m;
    public string BusinessType { get; set; } = "GOODS";
    public bool IsNonResident { get; set; }
    public decimal CogsVnd { get; set; } = 52_000_000m;
    public decimal? PlatformFeePct { get; set; }
    public decimal? PlatformFeeVnd { get; set; }
    public decimal AdsCostVnd { get; set; }
    public decimal PackagingAndShipVnd { get; set; }
    public decimal ReturnRatePct { get; set; }
    public string Platform { get; set; } = "Shopee";
}

public sealed record Nd117RateComparisonItem(
    string Code,
    string LabelVi,
    string ResidencyLabelVi,
    decimal VatRatePct,
    decimal PitRatePct,
    decimal TotalRatePct,
    decimal VatWithheldVnd,
    decimal PitWithheldVnd,
    decimal TotalTaxWithheldVnd,
    decimal NetProfitAfterTaxVnd,
    decimal NetMarginPct);

public sealed record Nd117SimulateResponse(
    string Decree,
    string EffectiveDate,
    string Platform,
    string BusinessType,
    bool IsNonResident,
    string RateLabelVi,
    string LegalBasis,
    decimal GrossRevenueVnd,
    decimal CogsVnd,
    decimal PlatformFeePct,
    decimal PlatformFeeVnd,
    decimal AdsCostVnd,
    decimal PackagingAndShipVnd,
    decimal ReturnRatePct,
    decimal ReturnLossVnd,
    decimal VatRatePct,
    decimal PitRatePct,
    decimal TotalTaxRatePct,
    decimal VatWithheldVnd,
    decimal PitWithheldVnd,
    decimal TotalPlatformWithheldTaxVnd,
    decimal PlatformPayoutVnd,
    decimal NetProfitAfterTaxVnd,
    decimal NetMarginPct,
    decimal BreakEvenRevenueVnd,
    decimal Target15PctMarginRevenueVnd,
    bool IsProfitable,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<Nd117RateComparisonItem> ComparisonAllRates);

public sealed class Nd117ReconcileRequest
{
    public string? CertificateNo { get; set; }
    public decimal? ActualWithheldVatVnd { get; set; }
    public decimal? ActualWithheldPitVnd { get; set; }
    public bool? ResolveVariance { get; set; }
    public string? ForceStatus { get; set; }
    public string? Note { get; set; }
}

public sealed class Nd117BatchReconcileRequest
{
    public List<int> Ids { get; set; } = new();
    public bool? ResolveVariance { get; set; } = true;
    public string? Note { get; set; }
}

public sealed record Nd117ReconcileResult(
    Nd117LedgerItem Ledger,
    Nd117AuditEntry AuditEntry,
    Dictionary<string, object?> Before,
    Dictionary<string, object?> After);

public sealed record Nd117BatchReconcileResult(
    int ReconciledCount,
    int SkippedCount,
    IReadOnlyList<int> UpdatedIds,
    IReadOnlyList<Nd117LedgerItem> Items);

/// <summary>
/// Dịch vụ quản lý Thuế TMĐT Sàn Khấu trừ Thay theo Nghị định 117/2025/NĐ-CP (hiệu lực 01/07/2025).
/// Tự khởi tạo bảng DropshipNd117Ledgers trên cả SQLite và PostgreSQL bằng ADO.NET thuần (parameterized SQL).
/// </summary>
public sealed class Nd117TaxService
{
    public const string DecreeTitle = "Nghị định 117/2025/NĐ-CP";
    public const string EffectiveDateStr = "2025-07-01";
    public const string LegalSummaryText =
        "Từ 01/07/2025, tổ chức quản lý sàn TMĐT có chức năng thanh toán (Shopee, TikTok Shop, Lazada) thực hiện khấu trừ và nộp thuế GTGT, TNCN thay cho hộ, cá nhân kinh doanh ngay khi đơn hàng giao dịch thành công và cấp chứng từ khấu trừ thuế điện tử (CTKT).";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly IReadOnlyList<Nd117TaxRateRule> StatutoryRates =
    [
        new(
            "GOODS", "GOODS", false,
            "Hàng hóa (Cá nhân cư trú)", "Cá nhân cư trú VN",
            1.0m, 0.5m, 1.5m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 1,0% + TNCN 0,5%)",
            "Bán lẻ gia dụng, phụ kiện công nghệ, thời trang, mỹ phẩm trên Shopee/TikTok Shop/Lazada"),
        new(
            "MANUFACTURING_TRANSPORT", "MANUFACTURING_TRANSPORT", false,
            "Sản xuất, Vận tải, Dịch vụ gắn hàng hóa (Cư trú)", "Cá nhân cư trú VN",
            3.0m, 1.5m, 4.5m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 3,0% + TNCN 1,5%)",
            "Gia công OEM theo đơn, lắp đặt kèm vật tư, đóng gói vận tải tích hợp"),
        new(
            "SERVICES", "SERVICES", false,
            "Dịch vụ (Cá nhân cư trú)", "Cá nhân cư trú VN",
            5.0m, 2.0m, 7.0m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 5,0% + TNCN 2,0%)",
            "Voucher dịch vụ, tư vấn, đào tạo số, gói bảo hành mở rộng không gắn hàng hóa"),
        new(
            "GOODS_NON_RESIDENT", "GOODS", true,
            "Hàng hóa (Cá nhân không cư trú)", "Cá nhân không cư trú",
            1.0m, 1.0m, 2.0m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 1,0% + TNCN 1,0%)",
            "Cá nhân nước ngoài không cư trú bán hàng xuyên biên giới qua sàn TMĐT VN"),
        new(
            "MANUFACTURING_TRANSPORT_NON_RESIDENT", "MANUFACTURING_TRANSPORT", true,
            "Sản xuất, Vận tải, Dịch vụ gắn hàng hóa (Không cư trú)", "Cá nhân không cư trú",
            3.0m, 2.0m, 5.0m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 3,0% + TNCN 2,0%)",
            "Cung ứng sản xuất, logistics, lắp đặt kèm hàng bởi cá nhân không cư trú"),
        new(
            "SERVICES_NON_RESIDENT", "SERVICES", true,
            "Dịch vụ (Cá nhân không cư trú)", "Cá nhân không cư trú",
            5.0m, 5.0m, 10.0m,
            "Điều 5 khoản 2 NĐ 117/2025/NĐ-CP (GTGT 5,0% + TNCN 5,0%)",
            "Dịch vụ số, quảng cáo, tư vấn từ cá nhân không cư trú thu qua sàn TMĐT")
    ];

    private readonly IConfiguration _config;
    private readonly SemaphoreSlim _schemaGate = new(1, 1);
    private string? _initializedKey;

    public Nd117TaxService(IConfiguration config)
    {
        _config = config;
    }

    public static IReadOnlyList<Nd117TaxRateRule> GetStatutoryRates() => StatutoryRates;

    public static Nd117TaxRateRule ResolveRate(string? businessType, bool isNonResident)
    {
        var raw = (businessType ?? "GOODS").Trim().ToUpperInvariant();
        var nonRes = isNonResident || raw.EndsWith("_NON_RESIDENT", StringComparison.Ordinal);
        var normalizedType = raw switch
        {
            "SERVICE" or "SERVICES" or "SERVICES_NON_RESIDENT" or "DICH_VU" => "SERVICES",
            "MANUFACTURING" or "TRANSPORT" or "MANUFACTURING_TRANSPORT" or "MANUFACTURING_TRANSPORT_NON_RESIDENT" or "SAN_XUAT_VAN_TAI" => "MANUFACTURING_TRANSPORT",
            _ => "GOODS"
        };

        return StatutoryRates.First(r => r.BusinessType == normalizedType && r.IsNonResident == nonRes);
    }

    private static string GetBusinessTypeShortLabel(string businessType) => businessType switch
    {
        "SERVICES" => "Dịch vụ",
        "MANUFACTURING_TRANSPORT" => "Sản xuất / Vận tải",
        _ => "Hàng hóa"
    };

    private static decimal GetDefaultPlatformFeePct(string? platform)
    {
        var p = (platform ?? "").Trim().ToLowerInvariant();
        if (p.Contains("tiktok")) return 10.5m;
        if (p.Contains("lazada")) return 9.5m;
        return 11.5m; // Shopee default (phí cố định + thanh toán + Freeship Xtra)
    }

    public Nd117SimulateResponse Simulate(Nd117SimulateRequest req)
    {
        var gross = Math.Max(0m, req.GrossRevenueVnd);
        var cogs = Math.Max(0m, req.CogsVnd);
        var ads = Math.Max(0m, req.AdsCostVnd);
        var packShip = Math.Max(0m, req.PackagingAndShipVnd);
        var returnPct = Math.Clamp(req.ReturnRatePct, 0m, 60m);
        var platform = string.IsNullOrWhiteSpace(req.Platform) ? "Shopee" : req.Platform.Trim();

        var rule = ResolveRate(req.BusinessType, req.IsNonResident);

        decimal platformFeeVnd;
        decimal platformFeePct;
        if (req.PlatformFeeVnd.HasValue && req.PlatformFeeVnd.Value >= 0m)
        {
            platformFeeVnd = Math.Round(req.PlatformFeeVnd.Value, 0, MidpointRounding.AwayFromZero);
            platformFeePct = gross > 0m ? Math.Round(platformFeeVnd / gross * 100m, 2) : 0m;
        }
        else
        {
            platformFeePct = Math.Clamp(req.PlatformFeePct ?? GetDefaultPlatformFeePct(platform), 0m, 50m);
            platformFeeVnd = Math.Round(gross * platformFeePct / 100m, 0, MidpointRounding.AwayFromZero);
        }

        var vatWithheld = Math.Round(gross * rule.VatRatePct / 100m, 0, MidpointRounding.AwayFromZero);
        var pitWithheld = Math.Round(gross * rule.PitRatePct / 100m, 0, MidpointRounding.AwayFromZero);
        var totalTaxWithheld = vatWithheld + pitWithheld;
        var returnLoss = Math.Round(gross * returnPct / 100m, 0, MidpointRounding.AwayFromZero);

        var platformPayout = gross - platformFeeVnd - totalTaxWithheld;
        var netProfit = gross - cogs - platformFeeVnd - totalTaxWithheld - ads - packShip - returnLoss;
        var netMarginPct = gross > 0m ? Math.Round(netProfit / gross * 100m, 2) : 0m;

        var fixedCosts = cogs + ads + packShip;
        var variableRate = (platformFeePct + rule.TotalRatePct + returnPct) / 100m;
        var contributionRatio = 1m - variableRate;
        var breakEvenRevenue = contributionRatio > 0.001m
            ? Math.Ceiling(fixedCosts / contributionRatio)
            : 0m;
        var target15Revenue = contributionRatio > 0.151m
            ? Math.Ceiling(fixedCosts / (contributionRatio - 0.15m))
            : 0m;

        var warnings = new List<string>();
        if (netProfit < 0m)
        {
            warnings.Add($"Lãi ròng đang âm {Math.Abs(netProfit):N0}đ sau khi sàn khấu trừ {rule.TotalRatePct:0.##}% thuế NĐ 117 và {platformFeePct:0.##}% phí sàn. Cần tăng doanh thu lên tối thiểu {breakEvenRevenue:N0}đ để hòa vốn.");
        }
        else if (netMarginPct < 10m)
        {
            warnings.Add($"Biên lãi ròng thực nhận ({netMarginPct:0.##}%) thấp hơn ngưỡng an toàn 10%. Cân nhắc tối ưu giá vốn 1688 hoặc tạo combo tăng AOV.");
        }
        if (contributionRatio <= 0.001m)
        {
            warnings.Add("Tổng tỷ lệ phí sàn + thuế NĐ 117 + tỷ lệ hoàn vượt 100% doanh thu — không thể đạt điểm hòa vốn.");
        }
        if (rule.IsNonResident)
        {
            warnings.Add($"Áp dụng biểu thuế Cá nhân không cư trú ({rule.VatRatePct:0.##}% GTGT + {rule.PitRatePct:0.##}% TNCN = {rule.TotalRatePct:0.##}%).");
        }
        warnings.Add("Lưu trữ Chứng từ khấu trừ thuế điện tử (CTKT) của sàn tối thiểu 10 năm; phần doanh thu đã bị sàn khấu trừ theo NĐ 117/2025 không phải kê khai nộp trùng.");

        var comparisons = StatutoryRates.Select(r =>
        {
            var cVat = Math.Round(gross * r.VatRatePct / 100m, 0, MidpointRounding.AwayFromZero);
            var cPit = Math.Round(gross * r.PitRatePct / 100m, 0, MidpointRounding.AwayFromZero);
            var cTot = cVat + cPit;
            var cNet = gross - cogs - platformFeeVnd - cTot - ads - packShip - returnLoss;
            var cMargin = gross > 0m ? Math.Round(cNet / gross * 100m, 2) : 0m;
            return new Nd117RateComparisonItem(
                r.Code, r.LabelVi, r.ResidencyLabelVi,
                r.VatRatePct, r.PitRatePct, r.TotalRatePct,
                cVat, cPit, cTot, cNet, cMargin);
        }).ToList();

        return new Nd117SimulateResponse(
            DecreeTitle,
            EffectiveDateStr,
            platform,
            rule.BusinessType,
            rule.IsNonResident,
            rule.LabelVi,
            rule.LegalBasis,
            gross,
            cogs,
            platformFeePct,
            platformFeeVnd,
            ads,
            packShip,
            returnPct,
            returnLoss,
            rule.VatRatePct,
            rule.PitRatePct,
            rule.TotalRatePct,
            vatWithheld,
            pitWithheld,
            totalTaxWithheld,
            platformPayout,
            netProfit,
            netMarginPct,
            breakEvenRevenue,
            target15Revenue,
            netProfit >= 0m,
            warnings,
            comparisons);
    }

    public async Task EnsureSchemaAndSeedAsync(CancellationToken ct = default)
    {
        var (usePostgres, connStr) = DbUtil.ResolveConnection(_config);
        var cacheKey = $"{usePostgres}:{connStr}";
        if (_initializedKey == cacheKey) return;

        await _schemaGate.WaitAsync(ct);
        try
        {
            if (_initializedKey == cacheKey) return;

            await using var conn = CreateConnection(usePostgres, connStr);
            await conn.OpenAsync(ct);

            var ddl = usePostgres
                ? """
                  CREATE SCHEMA IF NOT EXISTS "dropshipops";
                  CREATE TABLE IF NOT EXISTS "dropshipops"."DropshipNd117Ledgers" (
                      "Id" SERIAL PRIMARY KEY,
                      "SettlementCode" VARCHAR(64) NOT NULL UNIQUE,
                      "Platform" VARCHAR(64) NOT NULL,
                      "ShopHandle" VARCHAR(128) NOT NULL DEFAULT '',
                      "Period" VARCHAR(16) NOT NULL,
                      "BusinessType" VARCHAR(32) NOT NULL DEFAULT 'GOODS',
                      "IsNonResident" BOOLEAN NOT NULL DEFAULT FALSE,
                      "OrdersCount" INTEGER NOT NULL DEFAULT 0,
                      "GrossGmvVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "CogsVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "PlatformFeeVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "VatRatePct" NUMERIC(6,2) NOT NULL DEFAULT 1.0,
                      "PitRatePct" NUMERIC(6,2) NOT NULL DEFAULT 0.5,
                      "ExpectedVatVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "ExpectedPitVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "PlatformWithheldVatVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "PlatformWithheldPitVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "TaxVarianceVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "CertificateNo" VARCHAR(96) NOT NULL DEFAULT '',
                      "NetProfitAfterTaxVnd" NUMERIC(18,2) NOT NULL DEFAULT 0,
                      "NetMarginPct" NUMERIC(8,2) NOT NULL DEFAULT 0,
                      "ReconcileStatus" VARCHAR(32) NOT NULL DEFAULT 'PENDING',
                      "ReconciledBy" VARCHAR(128) NOT NULL DEFAULT '',
                      "ReconciledAtUtc" VARCHAR(64) NULL,
                      "Note" TEXT NOT NULL DEFAULT '',
                      "AuditTrailJson" TEXT NOT NULL DEFAULT '[]',
                      "UpdatedAtUtc" VARCHAR(64) NOT NULL
                  );
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Platform" ON "dropshipops"."DropshipNd117Ledgers" ("Platform");
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Period" ON "dropshipops"."DropshipNd117Ledgers" ("Period");
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Status" ON "dropshipops"."DropshipNd117Ledgers" ("ReconcileStatus");
                  """
                : """
                  CREATE TABLE IF NOT EXISTS "DropshipNd117Ledgers" (
                      "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                      "SettlementCode" TEXT NOT NULL UNIQUE,
                      "Platform" TEXT NOT NULL,
                      "ShopHandle" TEXT NOT NULL DEFAULT '',
                      "Period" TEXT NOT NULL,
                      "BusinessType" TEXT NOT NULL DEFAULT 'GOODS',
                      "IsNonResident" INTEGER NOT NULL DEFAULT 0,
                      "OrdersCount" INTEGER NOT NULL DEFAULT 0,
                      "GrossGmvVnd" REAL NOT NULL DEFAULT 0,
                      "CogsVnd" REAL NOT NULL DEFAULT 0,
                      "PlatformFeeVnd" REAL NOT NULL DEFAULT 0,
                      "VatRatePct" REAL NOT NULL DEFAULT 1.0,
                      "PitRatePct" REAL NOT NULL DEFAULT 0.5,
                      "ExpectedVatVnd" REAL NOT NULL DEFAULT 0,
                      "ExpectedPitVnd" REAL NOT NULL DEFAULT 0,
                      "PlatformWithheldVatVnd" REAL NOT NULL DEFAULT 0,
                      "PlatformWithheldPitVnd" REAL NOT NULL DEFAULT 0,
                      "TaxVarianceVnd" REAL NOT NULL DEFAULT 0,
                      "CertificateNo" TEXT NOT NULL DEFAULT '',
                      "NetProfitAfterTaxVnd" REAL NOT NULL DEFAULT 0,
                      "NetMarginPct" REAL NOT NULL DEFAULT 0,
                      "ReconcileStatus" TEXT NOT NULL DEFAULT 'PENDING',
                      "ReconciledBy" TEXT NOT NULL DEFAULT '',
                      "ReconciledAtUtc" TEXT NULL,
                      "Note" TEXT NOT NULL DEFAULT '',
                      "AuditTrailJson" TEXT NOT NULL DEFAULT '[]',
                      "UpdatedAtUtc" TEXT NOT NULL
                  );
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Platform" ON "DropshipNd117Ledgers" ("Platform");
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Period" ON "DropshipNd117Ledgers" ("Period");
                  CREATE INDEX IF NOT EXISTS "IX_DropshipNd117Ledgers_Status" ON "DropshipNd117Ledgers" ("ReconcileStatus");
                  """;

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = ddl;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            long existingCount;
            await using (var countCmd = conn.CreateCommand())
            {
                countCmd.CommandText = usePostgres
                    ? """SELECT COUNT(1) FROM "dropshipops"."DropshipNd117Ledgers";"""
                    : """SELECT COUNT(1) FROM "DropshipNd117Ledgers";""";
                existingCount = Convert.ToInt64(await countCmd.ExecuteScalarAsync(ct));
            }

            if (existingCount == 0)
            {
                await SeedInitialLedgersAsync(conn, usePostgres, ct);
            }

            _initializedKey = cacheKey;
        }
        finally
        {
            _schemaGate.Release();
        }
    }

    public async Task<Nd117SummaryResponse> GetSummaryAsync(CancellationToken ct = default)
    {
        var items = await LoadAllLedgersAsync(ct);

        var totalGmv = items.Sum(x => x.GrossGmvVnd);
        var totalVat = items.Sum(x => x.PlatformWithheldVatVnd);
        var totalPit = items.Sum(x => x.PlatformWithheldPitVnd);
        var totalTax = totalVat + totalPit;
        var totalExpected = items.Sum(x => x.ExpectedTaxTotalVnd);
        var totalVariance = items.Sum(x => x.TaxVarianceVnd);
        var totalFee = items.Sum(x => x.PlatformFeeVnd);
        var totalCogs = items.Sum(x => x.CogsVnd);
        var totalNet = items.Sum(x => x.NetProfitAfterTaxVnd);
        var avgMargin = totalGmv > 0m ? Math.Round(totalNet / totalGmv * 100m, 2) : 0m;

        var totalBatches = items.Count;
        var matched = items.Count(x => x.ReconcileStatus == "MATCHED");
        var pending = items.Count(x => x.ReconcileStatus == "PENDING");
        var variance = items.Count(x => x.ReconcileStatus == "VARIANCE");
        var missing = items.Count(x => x.ReconcileStatus == "MISSING_CERT");
        var matchRate = totalBatches > 0 ? Math.Round((decimal)matched / totalBatches * 100m, 1) : 0m;

        var byPlatform = items
            .GroupBy(x => x.Platform)
            .OrderByDescending(g => g.Sum(i => i.GrossGmvVnd))
            .Select(g =>
            {
                var cnt = g.Count();
                var m = g.Count(i => i.ReconcileStatus == "MATCHED");
                return new Nd117PlatformBreakdown(
                    g.Key,
                    cnt,
                    g.Sum(i => i.OrdersCount),
                    g.Sum(i => i.GrossGmvVnd),
                    g.Sum(i => i.PlatformFeeVnd),
                    g.Sum(i => i.PlatformWithheldVatVnd),
                    g.Sum(i => i.PlatformWithheldPitVnd),
                    g.Sum(i => i.PlatformWithheldTotalVnd),
                    g.Sum(i => i.TaxVarianceVnd),
                    g.Sum(i => i.NetProfitAfterTaxVnd),
                    m,
                    cnt > 0 ? Math.Round((decimal)m / cnt * 100m, 1) : 0m);
            })
            .ToList();

        var periods = items
            .Select(x => x.Period)
            .Distinct()
            .OrderByDescending(p => p)
            .ToList();

        return new Nd117SummaryResponse(
            DecreeTitle,
            EffectiveDateStr,
            LegalSummaryText,
            totalGmv,
            totalVat,
            totalPit,
            totalTax,
            totalExpected,
            totalVariance,
            totalFee,
            totalCogs,
            totalNet,
            avgMargin,
            totalBatches,
            items.Sum(x => x.OrdersCount),
            matched,
            pending,
            variance,
            missing,
            matchRate,
            StatutoryRates,
            byPlatform,
            periods);
    }

    public async Task<Nd117LedgersListResponse> GetLedgersAsync(
        string? q,
        string? platform,
        string? status,
        string? period,
        CancellationToken ct = default)
    {
        var all = await LoadAllLedgersAsync(ct);

        IEnumerable<Nd117LedgerItem> filtered = all;
        if (!string.IsNullOrWhiteSpace(platform) && !platform.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var pf = platform.Trim();
            filtered = filtered.Where(x => x.Platform.Equals(pf, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            filtered = filtered.Where(x => x.ReconcileStatus.Equals(st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(period) && !period.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var pr = period.Trim();
            filtered = filtered.Where(x => x.Period.Equals(pr, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var needle = q.Trim();
            filtered = filtered.Where(x =>
                x.SettlementCode.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.Platform.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.ShopHandle.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.CertificateNo.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.Period.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.BusinessTypeLabel.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                x.Note.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        var resultList = filtered
            .OrderByDescending(x => x.Period)
            .ThenByDescending(x => x.Id)
            .ToList();

        var platforms = all.Select(x => x.Platform).Distinct().OrderBy(x => x).ToList();
        var periods = all.Select(x => x.Period).Distinct().OrderByDescending(x => x).ToList();
        var statusCounts = new Dictionary<string, int>
        {
            ["ALL"] = all.Count,
            ["MATCHED"] = all.Count(x => x.ReconcileStatus == "MATCHED"),
            ["PENDING"] = all.Count(x => x.ReconcileStatus == "PENDING"),
            ["VARIANCE"] = all.Count(x => x.ReconcileStatus == "VARIANCE"),
            ["MISSING_CERT"] = all.Count(x => x.ReconcileStatus == "MISSING_CERT")
        };

        return new Nd117LedgersListResponse(resultList.Count, resultList, platforms, periods, statusCounts);
    }

    public async Task<Nd117ReconcileResult?> ReconcileAsync(
        int id,
        Nd117ReconcileRequest? req,
        string actorName,
        string actorRole,
        CancellationToken ct = default)
    {
        await EnsureSchemaAndSeedAsync(ct);
        var (usePostgres, connStr) = DbUtil.ResolveConnection(_config);
        await using var conn = CreateConnection(usePostgres, connStr);
        await conn.OpenAsync(ct);

        var existing = await GetByIdInternalAsync(conn, usePostgres, id, ct);
        if (existing is null) return null;

        return await ApplyReconcileInternalAsync(conn, usePostgres, existing, req, actorName, actorRole, "Đối soát chứng từ NĐ 117", ct);
    }

    public async Task<Nd117BatchReconcileResult> BatchReconcileAsync(
        Nd117BatchReconcileRequest req,
        string actorName,
        string actorRole,
        CancellationToken ct = default)
    {
        await EnsureSchemaAndSeedAsync(ct);
        var ids = (req.Ids ?? new List<int>()).Where(x => x > 0).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Nd117BatchReconcileResult(0, 0, Array.Empty<int>(), Array.Empty<Nd117LedgerItem>());
        }

        var (usePostgres, connStr) = DbUtil.ResolveConnection(_config);
        await using var conn = CreateConnection(usePostgres, connStr);
        await conn.OpenAsync(ct);

        var updatedIds = new List<int>();
        var items = new List<Nd117LedgerItem>();
        var skipped = 0;

        foreach (var id in ids)
        {
            var existing = await GetByIdInternalAsync(conn, usePostgres, id, ct);
            if (existing is null)
            {
                skipped++;
                continue;
            }

            var singleReq = new Nd117ReconcileRequest
            {
                ResolveVariance = req.ResolveVariance ?? true,
                Note = string.IsNullOrWhiteSpace(req.Note)
                    ? "Đối soát chứng từ khấu trừ thuế NĐ 117/2025 hàng loạt"
                    : req.Note.Trim()
            };

            var res = await ApplyReconcileInternalAsync(
                conn, usePostgres, existing, singleReq, actorName, actorRole, "Đối soát hàng loạt NĐ 117", ct);
            updatedIds.Add(res.Ledger.Id);
            items.Add(res.Ledger);
        }

        return new Nd117BatchReconcileResult(updatedIds.Count, skipped, updatedIds, items);
    }

    private async Task<Nd117ReconcileResult> ApplyReconcileInternalAsync(
        DbConnection conn,
        bool usePostgres,
        Nd117LedgerItem item,
        Nd117ReconcileRequest? req,
        string actorName,
        string actorRole,
        string actionLabel,
        CancellationToken ct)
    {
        var before = SnapshotOf(item);
        var nowIso = DateTimeOffset.UtcNow.ToString("O");
        var actor = string.IsNullOrWhiteSpace(actorName) ? "Kế toán Thuế TMĐT" : actorName.Trim();
        var role = string.IsNullOrWhiteSpace(actorRole) ? "Accountant" : actorRole.Trim();

        var nextCert = !string.IsNullOrWhiteSpace(req?.CertificateNo)
            ? req!.CertificateNo!.Trim().ToUpperInvariant()
            : (string.IsNullOrWhiteSpace(item.CertificateNo) || item.CertificateNo.Equals("Chưa cấp", StringComparison.OrdinalIgnoreCase)
                ? GenerateCertificateNo(item.Platform, item.Period, item.Id)
                : item.CertificateNo);

        var resolveVariance = req?.ResolveVariance ?? (!req?.ActualWithheldVatVnd.HasValue ?? true) && (!req?.ActualWithheldPitVnd.HasValue ?? true);

        decimal nextVat = req?.ActualWithheldVatVnd.HasValue == true
            ? Math.Max(0m, Math.Round(req.ActualWithheldVatVnd.Value, 0, MidpointRounding.AwayFromZero))
            : (resolveVariance ? item.ExpectedVatVnd : item.PlatformWithheldVatVnd);

        decimal nextPit = req?.ActualWithheldPitVnd.HasValue == true
            ? Math.Max(0m, Math.Round(req.ActualWithheldPitVnd.Value, 0, MidpointRounding.AwayFromZero))
            : (resolveVariance ? item.ExpectedPitVnd : item.PlatformWithheldPitVnd);

        var nextTaxTotal = nextVat + nextPit;
        var nextVariance = nextTaxTotal - item.ExpectedTaxTotalVnd;
        var nextNetProfit = item.GrossGmvVnd - item.CogsVnd - item.PlatformFeeVnd - nextTaxTotal;
        var nextNetMargin = item.GrossGmvVnd > 0m ? Math.Round(nextNetProfit / item.GrossGmvVnd * 100m, 2) : 0m;

        var validStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MATCHED", "PENDING", "VARIANCE", "MISSING_CERT" };
        string nextStatus;
        if (!string.IsNullOrWhiteSpace(req?.ForceStatus) && validStatuses.Contains(req!.ForceStatus!.Trim()))
        {
            nextStatus = req.ForceStatus.Trim().ToUpperInvariant();
        }
        else if (string.IsNullOrWhiteSpace(nextCert) || nextCert.Equals("Chưa cấp", StringComparison.OrdinalIgnoreCase))
        {
            nextStatus = "MISSING_CERT";
        }
        else if (nextVariance != 0m)
        {
            nextStatus = "VARIANCE";
        }
        else
        {
            nextStatus = "MATCHED";
        }

        var nextNote = !string.IsNullOrWhiteSpace(req?.Note)
            ? req!.Note!.Trim()
            : (nextStatus == "MATCHED"
                ? $"Đã đối soát khớp chứng từ {nextCert} theo NĐ 117/2025/NĐ-CP."
                : item.Note);

        item.CertificateNo = nextCert;
        item.PlatformWithheldVatVnd = nextVat;
        item.PlatformWithheldPitVnd = nextPit;
        item.PlatformWithheldTotalVnd = nextTaxTotal;
        item.TaxVarianceVnd = nextVariance;
        item.NetProfitAfterTaxVnd = nextNetProfit;
        item.NetMarginPct = nextNetMargin;
        item.ReconcileStatus = nextStatus;
        item.ReconciledBy = actor;
        item.ReconciledAtUtc = nowIso;
        item.Note = nextNote;
        item.UpdatedAtUtc = nowIso;

        var after = SnapshotOf(item);
        var auditEntry = new Nd117AuditEntry(
            Id: $"aud_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{item.Id}",
            ActionLabel: actionLabel,
            Actor: actor,
            ActorRole: role,
            Timestamp: nowIso,
            Note: nextNote,
            Before: before,
            After: after);

        item.AuditTrail.Insert(0, auditEntry);
        if (item.AuditTrail.Count > 25)
        {
            item.AuditTrail = item.AuditTrail.Take(25).ToList();
        }

        var auditJson = JsonSerializer.Serialize(item.AuditTrail, JsonOpts);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = usePostgres
            ? """
              UPDATE "dropshipops"."DropshipNd117Ledgers"
              SET "PlatformWithheldVatVnd" = @pVat,
                  "PlatformWithheldPitVnd" = @pPit,
                  "TaxVarianceVnd" = @pVar,
                  "CertificateNo" = @pCert,
                  "NetProfitAfterTaxVnd" = @pNet,
                  "NetMarginPct" = @pMargin,
                  "ReconcileStatus" = @pStatus,
                  "ReconciledBy" = @pBy,
                  "ReconciledAtUtc" = @pAt,
                  "Note" = @pNote,
                  "AuditTrailJson" = @pAudit,
                  "UpdatedAtUtc" = @pUpd
              WHERE "Id" = @pId;
              """
            : """
              UPDATE "DropshipNd117Ledgers"
              SET "PlatformWithheldVatVnd" = @pVat,
                  "PlatformWithheldPitVnd" = @pPit,
                  "TaxVarianceVnd" = @pVar,
                  "CertificateNo" = @pCert,
                  "NetProfitAfterTaxVnd" = @pNet,
                  "NetMarginPct" = @pMargin,
                  "ReconcileStatus" = @pStatus,
                  "ReconciledBy" = @pBy,
                  "ReconciledAtUtc" = @pAt,
                  "Note" = @pNote,
                  "AuditTrailJson" = @pAudit,
                  "UpdatedAtUtc" = @pUpd
              WHERE "Id" = @pId;
              """;

        AddParam(cmd, "@pVat", item.PlatformWithheldVatVnd);
        AddParam(cmd, "@pPit", item.PlatformWithheldPitVnd);
        AddParam(cmd, "@pVar", item.TaxVarianceVnd);
        AddParam(cmd, "@pCert", item.CertificateNo);
        AddParam(cmd, "@pNet", item.NetProfitAfterTaxVnd);
        AddParam(cmd, "@pMargin", item.NetMarginPct);
        AddParam(cmd, "@pStatus", item.ReconcileStatus);
        AddParam(cmd, "@pBy", item.ReconciledBy);
        AddParam(cmd, "@pAt", item.ReconciledAtUtc ?? "");
        AddParam(cmd, "@pNote", item.Note);
        AddParam(cmd, "@pAudit", auditJson);
        AddParam(cmd, "@pUpd", item.UpdatedAtUtc);
        AddParam(cmd, "@pId", item.Id);
        await cmd.ExecuteNonQueryAsync(ct);

        return new Nd117ReconcileResult(item, auditEntry, before, after);
    }

    private static Dictionary<string, object?> SnapshotOf(Nd117LedgerItem x) => new()
    {
        ["settlementCode"] = x.SettlementCode,
        ["platform"] = x.Platform,
        ["period"] = x.Period,
        ["certificateNo"] = x.CertificateNo,
        ["reconcileStatus"] = x.ReconcileStatus,
        ["platformWithheldVatVnd"] = x.PlatformWithheldVatVnd,
        ["platformWithheldPitVnd"] = x.PlatformWithheldPitVnd,
        ["platformWithheldTotalVnd"] = x.PlatformWithheldTotalVnd,
        ["taxVarianceVnd"] = x.TaxVarianceVnd,
        ["netProfitAfterTaxVnd"] = x.NetProfitAfterTaxVnd,
        ["netMarginPct"] = x.NetMarginPct,
        ["reconciledBy"] = x.ReconciledBy,
        ["note"] = x.Note
    };

    private static string GenerateCertificateNo(string platform, string period, int id)
    {
        var prefix = platform.Contains("TikTok", StringComparison.OrdinalIgnoreCase)
            ? "TTS"
            : platform.Contains("Lazada", StringComparison.OrdinalIgnoreCase)
                ? "LAZ"
                : "SHP";
        var ym = period.Replace("-", "");
        return $"CTKT-{prefix}-{ym}-{id:00000}";
    }

    private async Task<List<Nd117LedgerItem>> LoadAllLedgersAsync(CancellationToken ct)
    {
        await EnsureSchemaAndSeedAsync(ct);
        var (usePostgres, connStr) = DbUtil.ResolveConnection(_config);
        await using var conn = CreateConnection(usePostgres, connStr);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = usePostgres
            ? """
              SELECT "Id", "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType",
                     "IsNonResident", "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                     "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                     "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                     "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                     "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                     "AuditTrailJson", "UpdatedAtUtc"
              FROM "dropshipops"."DropshipNd117Ledgers"
              ORDER BY "Period" DESC, "Id" DESC;
              """
            : """
              SELECT "Id", "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType",
                     "IsNonResident", "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                     "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                     "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                     "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                     "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                     "AuditTrailJson", "UpdatedAtUtc"
              FROM "DropshipNd117Ledgers"
              ORDER BY "Period" DESC, "Id" DESC;
              """;

        var list = new List<Nd117LedgerItem>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(ReadLedgerRow(reader));
        }

        return list;
    }

    private async Task<Nd117LedgerItem?> GetByIdInternalAsync(DbConnection conn, bool usePostgres, int id, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = usePostgres
            ? """
              SELECT "Id", "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType",
                     "IsNonResident", "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                     "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                     "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                     "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                     "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                     "AuditTrailJson", "UpdatedAtUtc"
              FROM "dropshipops"."DropshipNd117Ledgers"
              WHERE "Id" = @pId;
              """
            : """
              SELECT "Id", "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType",
                     "IsNonResident", "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                     "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                     "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                     "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                     "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                     "AuditTrailJson", "UpdatedAtUtc"
              FROM "DropshipNd117Ledgers"
              WHERE "Id" = @pId;
              """;
        AddParam(cmd, "@pId", id);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadLedgerRow(reader) : null;
    }

    private static Nd117LedgerItem ReadLedgerRow(DbDataReader r)
    {
        var bType = r.GetString(5);
        var isNonRes = r.IsDBNull(6) ? false : Convert.ToInt32(r.GetValue(6)) != 0;
        var vatRate = Convert.ToDecimal(r.GetValue(11));
        var pitRate = Convert.ToDecimal(r.GetValue(12));
        var expVat = Convert.ToDecimal(r.GetValue(13));
        var expPit = Convert.ToDecimal(r.GetValue(14));
        var actVat = Convert.ToDecimal(r.GetValue(15));
        var actPit = Convert.ToDecimal(r.GetValue(16));
        var auditJson = r.IsDBNull(25) ? "[]" : r.GetString(25);

        List<Nd117AuditEntry> trail;
        try
        {
            trail = JsonSerializer.Deserialize<List<Nd117AuditEntry>>(auditJson, JsonOpts) ?? new List<Nd117AuditEntry>();
        }
        catch
        {
            trail = new List<Nd117AuditEntry>();
        }

        return new Nd117LedgerItem
        {
            Id = Convert.ToInt32(r.GetValue(0)),
            SettlementCode = r.GetString(1),
            Platform = r.GetString(2),
            ShopHandle = r.GetString(3),
            Period = r.GetString(4),
            BusinessType = bType,
            BusinessTypeLabel = GetBusinessTypeShortLabel(bType) + (isNonRes ? " (Không cư trú)" : ""),
            IsNonResident = isNonRes,
            OrdersCount = Convert.ToInt32(r.GetValue(7)),
            GrossGmvVnd = Convert.ToDecimal(r.GetValue(8)),
            CogsVnd = Convert.ToDecimal(r.GetValue(9)),
            PlatformFeeVnd = Convert.ToDecimal(r.GetValue(10)),
            VatRatePct = vatRate,
            PitRatePct = pitRate,
            TotalTaxRatePct = vatRate + pitRate,
            ExpectedVatVnd = expVat,
            ExpectedPitVnd = expPit,
            ExpectedTaxTotalVnd = expVat + expPit,
            PlatformWithheldVatVnd = actVat,
            PlatformWithheldPitVnd = actPit,
            PlatformWithheldTotalVnd = actVat + actPit,
            TaxVarianceVnd = Convert.ToDecimal(r.GetValue(17)),
            CertificateNo = r.GetString(18),
            NetProfitAfterTaxVnd = Convert.ToDecimal(r.GetValue(19)),
            NetMarginPct = Convert.ToDecimal(r.GetValue(20)),
            ReconcileStatus = r.GetString(21),
            ReconciledBy = r.IsDBNull(22) ? "" : r.GetString(22),
            ReconciledAtUtc = r.IsDBNull(23) ? null : (string.IsNullOrWhiteSpace(r.GetString(23)) ? null : r.GetString(23)),
            Note = r.IsDBNull(24) ? "" : r.GetString(24),
            AuditTrail = trail,
            UpdatedAtUtc = r.GetString(26)
        };
    }

    private static async Task SeedInitialLedgersAsync(DbConnection conn, bool usePostgres, CancellationToken ct)
    {
        var seeds = new[]
        {
            // (Code, Platform, Shop, Period, Type, NonRes, Orders, GMV, COGS, Fee, VarVat, VarPit, CertNo, Status, RecBy, Note)
            ("ND117-SHP-202507-01", "Shopee", "smartdesk.official", "2025-07", "GOODS", false, 312, 148_500_000m, 76_200_000m, 17_077_500m, 0m, 0m, "CTKT-SHP-202507-00104", "MATCHED", "Nguyễn Minh Châu", "Kỳ đầu tiên áp dụng NĐ 117/2025/NĐ-CP — Shopee khấu trừ đủ 1,0% GTGT + 0,5% TNCN."),
            ("ND117-TTS-202507-02", "TikTok Shop", "@dropship.home.vn", "2025-07", "GOODS", false, 268, 129_400_000m, 64_800_000m, 13_587_000m, 0m, 0m, "CTKT-TTS-202507-00219", "MATCHED", "Nguyễn Minh Châu", "Khớp bảng kê quyết toán tuần 1–4 tháng 07/2025 trên Seller Center."),
            ("ND117-LAZ-202507-03", "Lazada", "VinaTech Gadget Mall", "2025-07", "GOODS", false, 145, 74_200_000m, 39_100_000m, 7_049_000m, 0m, 0m, "CTKT-LAZ-202507-00088", "MATCHED", "Trần Quốc Bảo", "Đã tải chứng từ CTKT XML từ Lazada Finance Portal."),

            ("ND117-SHP-202508-04", "Shopee", "smartdesk.official", "2025-08", "GOODS", false, 344, 166_800_000m, 84_900_000m, 19_182_000m, 0m, 0m, "CTKT-SHP-202508-00341", "MATCHED", "Nguyễn Minh Châu", "Đợt sale 8.8 — khớp 100% doanh thu giao thành công và thuế khấu trừ."),
            ("ND117-TTS-202508-05", "TikTok Shop", "@dropship.home.vn", "2025-08", "GOODS", false, 294, 142_600_000m, 71_300_000m, 14_973_000m, 285_000m, 142_500m, "CTKT-TTS-202508-00412", "VARIANCE", "", "Lệch dương +427.500đ do sàn chưa trừ hoàn thuế 18 đơn trả hàng cuối kỳ tháng 08."),
            ("ND117-LAZ-202508-06", "Lazada", "VinaTech Gadget Mall", "2025-08", "MANUFACTURING_TRANSPORT", false, 96, 68_000_000m, 32_500_000m, 6_460_000m, 0m, 0m, "CTKT-LAZ-202508-00115", "MATCHED", "Trần Quốc Bảo", "Nhóm đơn gia công khắc tên laser kèm sản phẩm — áp mức 3,0% GTGT + 1,5% TNCN."),

            ("ND117-SHP-202509-07", "Shopee", "beautytech.vn", "2025-09", "GOODS", false, 389, 192_400_000m, 96_800_000m, 22_126_000m, 0m, 0m, "CTKT-SHP-202509-00589", "MATCHED", "Nguyễn Minh Châu", "Chiến dịch 9.9 Siêu Sale — đã lưu hồ sơ CTKT điện tử vào kho kế toán."),
            ("ND117-TTS-202509-08", "TikTok Shop", "@koc.studio.vn", "2025-09", "SERVICES", false, 64, 54_000_000m, 12_000_000m, 5_400_000m, 0m, 0m, "CTKT-TTS-202509-00604", "PENDING", "", "Gói dịch vụ bảo hành mở rộng & lắp đặt từ xa — biểu 5,0% GTGT + 2,0% TNCN, chờ kế toán duyệt."),
            ("ND117-LAZ-202509-09", "Lazada", "VinaTech Gadget Mall", "2025-09", "GOODS", false, 162, 86_500_000m, 45_200_000m, 8_217_500m, 0m, 0m, "Chưa cấp", "MISSING_CERT", "", "Sàn đã trừ tiền thuế trên sao kê nhưng chưa phát hành mã chứng từ CTKT điện tử."),

            ("ND117-SHP-202510-10", "Shopee", "smartdesk.official", "2025-10", "GOODS", false, 418, 214_000_000m, 108_400_000m, 24_610_000m, -190_000m, -95_000m, "CTKT-SHP-202510-00712", "VARIANCE", "", "Lệch âm -285.000đ do 9 đơn trợ giá đồng tài trợ sàn tính khác cơ sở doanh thu."),
            ("ND117-TTS-202510-11", "TikTok Shop", "@dropship.home.vn", "2025-10", "GOODS", false, 356, 178_900_000m, 89_500_000m, 18_784_500m, 0m, 0m, "CTKT-TTS-202510-00798", "PENDING", "", "Chờ đối chiếu bảng kê 10.10 với sao kê ngân hàng TK 112."),
            ("ND117-LAZ-202510-12", "Lazada", "GlobalCrossBorder.VN", "2025-10", "GOODS", true, 82, 62_000_000m, 31_400_000m, 5_890_000m, 0m, 0m, "CTKT-LAZ-202510-00291", "MATCHED", "Lê Thu Hà", "Gian hàng cá nhân không cư trú — áp đúng mức 1,0% GTGT + 1,0% TNCN = 2,0%."),

            ("ND117-SHP-202511-13", "Shopee", "beautytech.vn", "2025-11", "GOODS", false, 520, 268_000_000m, 134_600_000m, 30_820_000m, 0m, 0m, "CTKT-SHP-202511-00944", "PENDING", "", "Đợt 11.11 Mega Sale — đã nhận file CTKT, chờ kế toán bấm xác nhận đối soát."),
            ("ND117-TTS-202511-14", "TikTok Shop", "@dropship.home.vn", "2025-11", "GOODS", false, 475, 244_500_000m, 121_800_000m, 25_672_500m, 340_000m, 170_000m, "CTKT-TTS-202511-01025", "VARIANCE", "", "Phiên livestream 11.11 có 24 đơn hoàn sau đối soát — chênh lệch +510.000đ cần tra soát."),
            ("ND117-LAZ-202512-15", "Lazada", "VinaTech Gadget Mall", "2025-12", "MANUFACTURING_TRANSPORT", false, 138, 98_400_000m, 47_900_000m, 9_348_000m, 0m, 0m, "Chưa cấp", "MISSING_CERT", "", "Kỳ 12.12 — đã tạm giữ 4,5% thuế NĐ 117, đang đợi Lazada phát hành CTKT cuối năm.")
        };

        var baseTime = new DateTimeOffset(2025, 12, 20, 9, 0, 0, TimeSpan.Zero);

        for (int i = 0; i < seeds.Length; i++)
        {
            var s = seeds[i];
            var rule = ResolveRate(s.Item5, s.Item6);
            var gmv = s.Item8;
            var cogs = s.Item9;
            var fee = s.Item10;
            var expVat = Math.Round(gmv * rule.VatRatePct / 100m, 0, MidpointRounding.AwayFromZero);
            var expPit = Math.Round(gmv * rule.PitRatePct / 100m, 0, MidpointRounding.AwayFromZero);
            var actVat = expVat + s.Item11;
            var actPit = expPit + s.Item12;
            var variance = (actVat + actPit) - (expVat + expPit);
            var netProfit = gmv - cogs - fee - (actVat + actPit);
            var netMargin = gmv > 0m ? Math.Round(netProfit / gmv * 100m, 2) : 0m;
            var ts = baseTime.AddDays(i - seeds.Length).ToString("O");
            var reconciledAt = s.Item14 == "MATCHED" ? ts : "";

            var initialAudit = new List<Nd117AuditEntry>
            {
                new(
                    Id: $"seed_{i + 1}",
                    ActionLabel: s.Item14 == "MATCHED" ? "Đồng bộ & Khớp chứng từ CTKT" : "Đồng bộ sao kê khấu trừ NĐ 117",
                    Actor: string.IsNullOrEmpty(s.Item15) ? "Hệ thống Đối soát Sàn" : s.Item15,
                    ActorRole: string.IsNullOrEmpty(s.Item15) ? "System" : "Accountant",
                    Timestamp: ts,
                    Note: s.Item16,
                    Before: new Dictionary<string, object?>
                    {
                        ["reconcileStatus"] = "IMPORTED",
                        ["certificateNo"] = "Chưa đối soát",
                        ["platformWithheldTotalVnd"] = 0m,
                        ["taxVarianceVnd"] = 0m
                    },
                    After: new Dictionary<string, object?>
                    {
                        ["reconcileStatus"] = s.Item14,
                        ["certificateNo"] = s.Item13,
                        ["platformWithheldVatVnd"] = actVat,
                        ["platformWithheldPitVnd"] = actPit,
                        ["platformWithheldTotalVnd"] = actVat + actPit,
                        ["taxVarianceVnd"] = variance,
                        ["netProfitAfterTaxVnd"] = netProfit
                    })
            };

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = usePostgres
                ? """
                  INSERT INTO "dropshipops"."DropshipNd117Ledgers" (
                      "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType", "IsNonResident",
                      "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                      "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                      "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                      "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                      "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                      "AuditTrailJson", "UpdatedAtUtc"
                  ) VALUES (
                      @pCode, @pPlat, @pShop, @pPeriod, @pType, @pNonRes,
                      @pOrders, @pGmv, @pCogs, @pFee,
                      @pVatRate, @pPitRate, @pExpVat, @pExpPit,
                      @pActVat, @pActPit, @pVar,
                      @pCert, @pNet, @pMargin,
                      @pStatus, @pBy, @pAt, @pNote,
                      @pAudit, @pUpd
                  );
                  """
                : """
                  INSERT INTO "DropshipNd117Ledgers" (
                      "SettlementCode", "Platform", "ShopHandle", "Period", "BusinessType", "IsNonResident",
                      "OrdersCount", "GrossGmvVnd", "CogsVnd", "PlatformFeeVnd",
                      "VatRatePct", "PitRatePct", "ExpectedVatVnd", "ExpectedPitVnd",
                      "PlatformWithheldVatVnd", "PlatformWithheldPitVnd", "TaxVarianceVnd",
                      "CertificateNo", "NetProfitAfterTaxVnd", "NetMarginPct",
                      "ReconcileStatus", "ReconciledBy", "ReconciledAtUtc", "Note",
                      "AuditTrailJson", "UpdatedAtUtc"
                  ) VALUES (
                      @pCode, @pPlat, @pShop, @pPeriod, @pType, @pNonRes,
                      @pOrders, @pGmv, @pCogs, @pFee,
                      @pVatRate, @pPitRate, @pExpVat, @pExpPit,
                      @pActVat, @pActPit, @pVar,
                      @pCert, @pNet, @pMargin,
                      @pStatus, @pBy, @pAt, @pNote,
                      @pAudit, @pUpd
                  );
                  """;

            AddParam(cmd, "@pCode", s.Item1);
            AddParam(cmd, "@pPlat", s.Item2);
            AddParam(cmd, "@pShop", s.Item3);
            AddParam(cmd, "@pPeriod", s.Item4);
            AddParam(cmd, "@pType", s.Item5);
            AddParam(cmd, "@pNonRes", usePostgres ? (object)s.Item6 : (s.Item6 ? 1 : 0));
            AddParam(cmd, "@pOrders", s.Item7);
            AddParam(cmd, "@pGmv", gmv);
            AddParam(cmd, "@pCogs", cogs);
            AddParam(cmd, "@pFee", fee);
            AddParam(cmd, "@pVatRate", rule.VatRatePct);
            AddParam(cmd, "@pPitRate", rule.PitRatePct);
            AddParam(cmd, "@pExpVat", expVat);
            AddParam(cmd, "@pExpPit", expPit);
            AddParam(cmd, "@pActVat", actVat);
            AddParam(cmd, "@pActPit", actPit);
            AddParam(cmd, "@pVar", variance);
            AddParam(cmd, "@pCert", s.Item13);
            AddParam(cmd, "@pNet", netProfit);
            AddParam(cmd, "@pMargin", netMargin);
            AddParam(cmd, "@pStatus", s.Item14);
            AddParam(cmd, "@pBy", s.Item15);
            AddParam(cmd, "@pAt", reconciledAt);
            AddParam(cmd, "@pNote", s.Item16);
            AddParam(cmd, "@pAudit", JsonSerializer.Serialize(initialAudit, JsonOpts));
            AddParam(cmd, "@pUpd", ts);
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static DbConnection CreateConnection(bool usePostgres, string connStr)
    {
        if (usePostgres)
        {
            return new NpgsqlConnection(connStr);
        }

        var builderSqlite = new SqliteConnectionStringBuilder(connStr);
        if (!string.IsNullOrWhiteSpace(builderSqlite.DataSource) && builderSqlite.DataSource != ":memory:")
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(builderSqlite.DataSource));
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        }

        return new SqliteConnection(connStr);
    }

    private static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
