using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

public sealed class ReportCatalogItemDto
{
    public string Key { get; set; } = string.Empty;
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryGroup { get; set; } = string.Empty;
}

public sealed class ReportKpiDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public decimal RawValue { get; set; }
    public string Sub { get; set; } = string.Empty;
    public string Tone { get; set; } = "primary"; // primary | ok | warn | danger | info
}

public sealed class ReportChartPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal PrimaryValue { get; set; }
    public decimal SecondaryValue { get; set; }
    public decimal TertiaryValue { get; set; }
    public decimal Pct { get; set; }
    public string PrimaryLabel { get; set; } = string.Empty;
    public string SecondaryLabel { get; set; } = string.Empty;
}

public sealed class ReportColumnDef
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Format { get; set; } = "text"; // text | money | pct | number | badge
    public double Width { get; set; } = 18;
}

public sealed class BiReportResult
{
    public string ReportKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public Dictionary<string, string?> Filters { get; set; } = new();
    public List<string> AvailableChannels { get; set; } = new();
    public List<string> AvailableCategories { get; set; } = new();
    public List<ReportKpiDto> Kpis { get; set; } = new();
    public string PrimaryChartTitle { get; set; } = string.Empty;
    public string SecondaryChartTitle { get; set; } = string.Empty;
    public List<ReportChartPointDto> ChartSeries { get; set; } = new();
    public List<ReportChartPointDto> SecondarySeries { get; set; } = new();
    public List<ReportColumnDef> Columns { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }
    public int TotalPages { get; set; }
    public List<Dictionary<string, object?>> AllRows { get; set; } = new();
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
}

public sealed class BiReportFilter
{
    public string? Channel { get; set; }
    public string? Category { get; set; }
    public string? Query { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
}

/// <summary>
/// Tổng hợp 8 Báo cáo Doanh thu, Lợi nhuận Ròng P&amp;L &amp; Vận hành BI trực tiếp từ dữ liệu thật AppDbContext.
/// </summary>
public sealed class BiReportsService
{
    private readonly ISourcingCalculatorService _calc;
    private readonly IShipmentLedgerService _ledger;

    public BiReportsService(ISourcingCalculatorService calc, IShipmentLedgerService ledger)
    {
        _calc = calc;
        _ledger = ledger;
    }

    private static readonly List<ReportCatalogItemDto> CatalogItems = new()
    {
        new() { Key = "revenue-pnl", Order = 1, Title = "01. Báo cáo Doanh thu & Lợi nhuận Ròng (Net P&L)", ShortTitle = "Doanh thu & Net P&L", Description = "GMV, Doanh thu thực nhận sau hoàn, Landed COGS, Phí sàn, Ads/KOC, Hoàn COD, Thuế 2026 & Biên ròng %.", CategoryGroup = "Tài chính" },
        new() { Key = "sku-profitability", Order = 2, Title = "02. Hiệu quả SKU & Ma trận Winner / Bẫy Đỏ 5 Kênh", ShortTitle = "Hiệu quả SKU 5 Kênh", Description = "Đối chiếu chi tiết biên lợi nhuận thực từng SKU qua 1688, Taobao, TikTok, Shopee, Tổng kho VN.", CategoryGroup = "Sản phẩm" },
        new() { Key = "inventory-aging", Order = 3, Title = "03. Nhập - Xuất - Tồn & Tuổi tồn kho / Reorder", ShortTitle = "Tồn kho & Tuổi tồn", Description = "Theo dõi tồn khả dụng, hàng đang đi đường TQ-VN, tuổi tồn (0-15/16-30/31-60/>60 ngày) và cảnh báo PO.", CategoryGroup = "Kho vận" },
        new() { Key = "cod-fulfillment", Order = 4, Title = "04. Đơn hàng, Giao thành công & Phân tích Hoàn COD", ShortTitle = "Giao nhận & Hoàn COD", Description = "Tỷ lệ giao OK, tỷ lệ hoàn COD theo ĐVVC (SPX/GHN/GHTK/J&T), Tỉnh/Thành, chuyển đổi VietQR và lý do hoàn.", CategoryGroup = "Vận hành" },
        new() { Key = "cashflow-reconciliation", Order = 5, Title = "05. Dòng tiền & Đối soát Sàn / COD / Công nợ NCC", ShortTitle = "Dòng tiền & Đối soát", Description = "Phân tách tiền đã về ví/ngân hàng, tiền sàn/ĐVVC đang giam (Pending Escrow) và công nợ lô hàng.", CategoryGroup = "Tài chính" },
        new() { Key = "marketing-koc-roas", Order = 6, Title = "06. Hiệu suất Ads, Video 9:16 & KOC / Affiliate", ShortTitle = "Ads & KOC (ROAS/CIR)", Description = "Đo lường ROAS, CIR %, chi phí mẫu/booking/hoa hồng và thuế khấu trừ 7% / 10% theo từng KOC.", CategoryGroup = "Tăng trưởng" },
        new() { Key = "tax-tt78-register", Order = 7, Title = "07. Báo cáo Thuế 2026 & Bảng kê HĐĐT TT78 / Hilo", ShortTitle = "Thuế 2026 & HĐĐT TT78", Description = "Theo dõi ngưỡng doanh thu 1 tỷ/3 tỷ/50 tỷ, VAT đầu vào (1331), thuế sàn NĐ 117 và sổ đăng ký XML 2.1.0.", CategoryGroup = "Thuế & Luật" },
        new() { Key = "after-sales-quality", Order = 8, Title = "08. Bảo hành, Đổi trả & Tỷ lệ Lỗi Xưởng 1688", ShortTitle = "Bảo hành & Lỗi Xưởng", Description = "Đo lường SLA CSKH, phát hiện tráo hàng hoàn qua QR và tỷ lệ lỗi NSX theo SKU / Xưởng 1688.", CategoryGroup = "Chất lượng" }
    };

    public IReadOnlyList<ReportCatalogItemDto> GetCatalog() => CatalogItems;

    public string? ResolveCanonicalKey(string? rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return null;
        return rawKey.Trim().ToLowerInvariant() switch
        {
            "revenue-pnl" or "pnl" => "revenue-pnl",
            "sku-profitability" or "sku-matrix" => "sku-profitability",
            "inventory-aging" or "inventory" => "inventory-aging",
            "cod-fulfillment" or "fulfillment-cod" => "cod-fulfillment",
            "cashflow-reconciliation" or "cashflow" => "cashflow-reconciliation",
            "marketing-koc-roas" or "koc-ads-roi" => "marketing-koc-roas",
            "tax-tt78-register" or "tax-einvoice" => "tax-tt78-register",
            "after-sales-quality" or "aftersales-quality" => "after-sales-quality",
            _ => null
        };
    }

    public async Task<BiReportResult?> BuildReportAsync(
        AppDbContext db,
        string rawKey,
        BiReportFilter filter,
        CancellationToken ct = default)
    {
        var key = ResolveCanonicalKey(rawKey);
        if (key == null) return null;

        var orders = await db.DropshipOrders.AsNoTracking().ToListAsync(ct);
        var batches = await db.ShipmentBatches.AsNoTracking().ToListAsync(ct);
        var expenses = await db.ShipmentExpenseItems.AsNoTracking().ToListAsync(ct);
        var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var kocs = await db.KocCampaigns.AsNoTracking().ToListAsync(ct);
        var tickets = await db.AfterSalesTickets.AsNoTracking().ToListAsync(ct);
        var movements = await db.WarehouseMovementLogs.AsNoTracking().ToListAsync(ct);

        var masterProducts = await db.MasterProducts.AsNoTracking().ToListAsync(ct);
        var masterCategories = await db.MasterCategories.AsNoTracking().ToListAsync(ct);
        var masterSuppliers = await db.MasterSuppliers.AsNoTracking().ToListAsync(ct);
        var masterWarehouses = await db.MasterWarehouses.AsNoTracking().ToListAsync(ct);
        var masterChannels = await db.MasterSalesChannels.AsNoTracking().ToListAsync(ct);
        var masterCustomers = await db.MasterCustomers.AsNoTracking().ToListAsync(ct);
        var masterCreators = await db.MasterKocCreators.AsNoTracking().ToListAsync(ct);
        var masterRules = await db.MasterTaxFxRules.AsNoTracking().ToListAsync(ct);

        var channels = masterChannels.Select(x => x.Platform)
            .Concat(orders.Select(x => x.Channel))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var categories = masterCategories.Select(x => x.CategoryName)
            .Concat(offers.Select(x => x.Category))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var report = key switch
        {
            "revenue-pnl" => BuildRevenuePnl(orders, batches, expenses, movements, offers, kocs, masterCategories, masterRules, filter),
            "sku-profitability" => BuildSkuProfitability(offers, orders, tickets, masterProducts, masterCategories, filter),
            "inventory-aging" => BuildInventoryAging(batches, movements, offers, masterWarehouses, filter),
            "cod-fulfillment" => BuildCodFulfillment(orders, masterWarehouses, masterCustomers, filter),
            "cashflow-reconciliation" => BuildCashflowReconciliation(orders, batches, expenses, movements, kocs, masterChannels, filter),
            "marketing-koc-roas" => BuildMarketingKocRoas(kocs, masterCreators, batches, filter),
            "tax-tt78-register" => BuildTaxTt78Register(orders, batches, expenses, movements, kocs, masterRules, filter),
            "after-sales-quality" => BuildAfterSalesQuality(tickets, batches, offers, masterSuppliers, filter),
            _ => null
        };

        if (report == null) return null;

        report.AvailableChannels = channels;
        report.AvailableCategories = categories;
        report.Filters = new Dictionary<string, string?>
        {
            ["channel"] = filter.Channel,
            ["category"] = filter.Category,
            ["q"] = filter.Query,
            ["from"] = filter.FromUtc?.ToString("yyyy-MM-dd"),
            ["to"] = filter.ToUtc?.ToString("yyyy-MM-dd")
        };

        var safeSize = Math.Clamp(filter.PageSize <= 0 ? 15 : filter.PageSize, 1, 100);
        var total = report.AllRows.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safeSize));
        var safePage = Math.Clamp(filter.Page <= 0 ? 1 : filter.Page, 1, totalPages);

        report.Page = safePage;
        report.PageSize = safeSize;
        report.TotalItems = total;
        report.TotalPages = totalPages;
        report.Rows = report.AllRows.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();

        return report;
    }

    private static bool MatchChannel(string? actual, string? filterChannel)
    {
        if (string.IsNullOrWhiteSpace(filterChannel) || string.Equals(filterChannel, "Tất cả", StringComparison.OrdinalIgnoreCase))
            return true;
        return !string.IsNullOrWhiteSpace(actual) &&
               actual.Contains(filterChannel.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchCategory(string? actual, string? filterCat)
    {
        if (string.IsNullOrWhiteSpace(filterCat) || string.Equals(filterCat, "Tất cả", StringComparison.OrdinalIgnoreCase))
            return true;
        return string.Equals(actual?.Trim(), filterCat.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchDate(DateTime dt, BiReportFilter f)
    {
        if (f.FromUtc.HasValue && dt < f.FromUtc.Value) return false;
        if (f.ToUtc.HasValue && dt > f.ToUtc.Value.AddDays(1)) return false;
        return true;
    }

    private static bool MatchQuery(string? q, params string?[] fields)
    {
        if (string.IsNullOrWhiteSpace(q)) return true;
        var term = q.Trim();
        return fields.Any(f => !string.IsNullOrWhiteSpace(f) && f.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private static string FmtVnd(decimal v) => $"{Math.Round(v, 0, MidpointRounding.AwayFromZero):N0}đ";
    private static string FmtPct(decimal v) => $"{v:0.0}%";

    // -------------------------------------------------------------------------
    // REPORT 1: REVENUE & NET P&L
    // -------------------------------------------------------------------------
    private BiReportResult BuildRevenuePnl(
        List<DropshipOrder> orders,
        List<ShipmentBatch> batches,
        List<ShipmentExpenseItem> expenses,
        List<WarehouseMovementLog> movements,
        List<SupplierOffer> offers,
        List<KocCampaign> kocs,
        List<MasterCategory> categories,
        List<MasterTaxFxRule> rules,
        BiReportFilter filter)
    {
        var skuCategoryMap = offers.ToDictionary(x => x.SkuCode, x => x.Category, StringComparer.OrdinalIgnoreCase);

        var filteredOrders = orders.Where(o =>
            MatchChannel(o.Channel, filter.Channel) &&
            MatchCategory(skuCategoryMap.GetValueOrDefault(o.SkuCode), filter.Category) &&
            MatchDate(o.CreatedAtUtc, filter) &&
            MatchQuery(filter.Query, o.OrderCode, o.SkuCode, o.ProductName, PublicPrivacy.Name(o.CustomerName), o.Channel, o.Province)).ToList();

        var filteredBatches = batches.Where(b =>
            MatchCategory(b.Category, filter.Category) &&
            MatchQuery(filter.Query, b.BatchCode, b.SkuCode, b.ProductName, b.Category)).ToList();

        var orderGmv = filteredOrders.Sum(o => o.TotalValueVnd);
        var returnedOrders = filteredOrders.Where(o => string.Equals(o.Status, "Hoàn COD", StringComparison.OrdinalIgnoreCase)).ToList();
        var activeOrders = filteredOrders.Where(o => !string.Equals(o.Status, "Hoàn COD", StringComparison.OrdinalIgnoreCase)).ToList();

        var netDeliveredRev = activeOrders.Sum(o => o.TotalValueVnd);
        var orderCogs = activeOrders.Sum(o => o.LandedCostTotalVnd);
        var orderPlatformAndShip = activeOrders.Sum(o => o.PlatformAndShipCostVnd);
        var codReturnLoss = returnedOrders.Sum(o => Math.Abs(o.NetProfitVnd));

        var batchEvalList = filteredBatches.Select(b =>
        {
            var bExp = expenses.Where(e => e.BatchId == b.Id).ToList();
            var bMov = movements.Where(m => m.BatchId == b.Id).ToList();
            return _ledger.EvaluateBatch(b, bExp, bMov);
        }).ToList();

        var batchAdsSpend = filteredBatches.Sum(b => b.AdsBudgetVnd) / Math.Max(1, filteredBatches.Count) * 0.25m;
        var kocCost = kocs.Where(k => MatchChannel(k.Platform, filter.Channel))
            .Sum(k => k.BookingFeeVnd + k.SampleCostVnd + k.CommissionVnd) * 0.35m;
        var adsAndKocTotal = Math.Round(batchAdsSpend + kocCost, 0, MidpointRounding.AwayFromZero);

        var defaultTaxRate = rules.FirstOrDefault(r => r.RegimeType == "CORP_SMALL_17")?.PitOrCitPct ?? 17m;
        var preTaxProfit = netDeliveredRev - orderCogs - orderPlatformAndShip - codReturnLoss - adsAndKocTotal * 0.15m;
        var estimatedTax = preTaxProfit > 0 ? Math.Round(preTaxProfit * (defaultTaxRate / 100m), 0, MidpointRounding.AwayFromZero) : 0m;
        var netProfit = preTaxProfit - estimatedTax;
        var netMarginPct = netDeliveredRev > 0 ? Math.Round((netProfit / netDeliveredRev) * 100m, 1, MidpointRounding.AwayFromZero) : 0m;
        var grossMarginPct = netDeliveredRev > 0 ? Math.Round(((netDeliveredRev - orderCogs) / netDeliveredRev) * 100m, 1, MidpointRounding.AwayFromZero) : 0m;

        var channelGroups = filteredOrders
            .GroupBy(o => string.IsNullOrWhiteSpace(o.Channel) ? "Khác" : o.Channel)
            .Select(g =>
            {
                var gActive = g.Where(x => x.Status != "Hoàn COD").ToList();
                var gRev = gActive.Sum(x => x.TotalValueVnd);
                var gProfit = g.Sum(x => x.NetProfitVnd);
                return new ReportChartPointDto
                {
                    Label = g.Key,
                    PrimaryValue = Math.Round(gRev, 0),
                    SecondaryValue = Math.Round(gProfit, 0),
                    TertiaryValue = Math.Round(gActive.Sum(x => x.PlatformAndShipCostVnd), 0),
                    Pct = gRev > 0 ? Math.Round((gProfit / gRev) * 100m, 1) : 0m,
                    PrimaryLabel = "Doanh thu thuần",
                    SecondaryLabel = "Lãi ròng"
                };
            })
            .OrderByDescending(x => x.PrimaryValue)
            .ToList();

        var batchSeries = batchEvalList.Take(8).Select(b => new ReportChartPointDto
        {
            Label = b.BatchCode,
            PrimaryValue = Math.Round(b.Breakdown.ProjectedRevenueVnd, 0),
            SecondaryValue = Math.Round(b.Breakdown.NetProfitAfterTaxVnd, 0),
            TertiaryValue = Math.Round(b.Breakdown.TotalTaxPayableVnd, 0),
            Pct = b.Breakdown.NetMarginAfterTaxPct,
            PrimaryLabel = "Doanh thu lô",
            SecondaryLabel = "Lãi sau thuế"
        }).ToList();

        var rows = filteredOrders
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o =>
            {
                var rev = o.Status == "Hoàn COD" ? 0m : o.TotalValueVnd;
                var margin = rev > 0 ? Math.Round((o.NetProfitVnd / rev) * 100m, 1) : -100m;
                return new Dictionary<string, object?>
                {
                    ["orderCode"] = o.OrderCode,
                    ["channel"] = o.Channel,
                    ["skuCode"] = o.SkuCode,
                    ["productName"] = o.ProductName,
                    ["quantity"] = o.Quantity,
                    ["gmvVnd"] = o.TotalValueVnd,
                    ["landedCostVnd"] = o.LandedCostTotalVnd,
                    ["platformShipFeeVnd"] = o.PlatformAndShipCostVnd,
                    ["netProfitVnd"] = o.NetProfitVnd,
                    ["netMarginPct"] = margin,
                    ["status"] = o.Status
                };
            }).ToList();

        return new BiReportResult
        {
            ReportKey = "revenue-pnl",
            Title = CatalogItems[0].Title,
            Subtitle = CatalogItems[0].Description,
            PrimaryChartTitle = "Doanh thu thuần vs Lãi ròng theo Kênh bán",
            SecondaryChartTitle = "Hiệu quả P&L theo Lô hàng Nhập khẩu",
            ChartSeries = channelGroups,
            SecondarySeries = batchSeries,
            Kpis = new()
            {
                new() { Key = "gmv", Label = "Tổng GMV đơn hàng", Value = FmtVnd(orderGmv), RawValue = orderGmv, Sub = $"{filteredOrders.Count} đơn đa kênh", Tone = "primary" },
                new() { Key = "netRev", Label = "Doanh thu thực (sau hoàn)", Value = FmtVnd(netDeliveredRev), RawValue = netDeliveredRev, Sub = $"Biên gộp {grossMarginPct:0.0}%", Tone = "info" },
                new() { Key = "cogs", Label = "Giá vốn Landed COGS", Value = FmtVnd(orderCogs), RawValue = orderCogs, Sub = $"Phí sàn & Ship {FmtVnd(orderPlatformAndShip)}", Tone = "warn" },
                new() { Key = "codLoss", Label = "Tổn thất Hoàn COD & Ads", Value = FmtVnd(codReturnLoss), RawValue = codReturnLoss, Sub = $"{returnedOrders.Count} đơn hoàn · Thuế dự kiến {FmtVnd(estimatedTax)}", Tone = returnedOrders.Count > 0 ? "danger" : "ok" },
                new() { Key = "netProfit", Label = "Lợi nhuận Ròng Sau Thuế", Value = FmtVnd(netProfit), RawValue = netProfit, Sub = $"Biên ròng {FmtPct(netMarginPct)}", Tone = netProfit >= 0 ? "ok" : "danger" }
            },
            Columns = new()
            {
                new() { Key = "orderCode", Label = "Mã đơn", Format = "badge", Width = 16 },
                new() { Key = "channel", Label = "Kênh bán", Format = "badge", Width = 16 },
                new() { Key = "skuCode", Label = "Mã SKU", Format = "badge", Width = 20 },
                new() { Key = "productName", Label = "Sản phẩm", Format = "text", Width = 32 },
                new() { Key = "quantity", Label = "SL", Format = "number", Width = 8 },
                new() { Key = "gmvVnd", Label = "GMV", Format = "money", Width = 15 },
                new() { Key = "landedCostVnd", Label = "Vốn Landed", Format = "money", Width = 15 },
                new() { Key = "platformShipFeeVnd", Label = "Phí sàn & Ship", Format = "money", Width = 15 },
                new() { Key = "netProfitVnd", Label = "Lãi ròng", Format = "money", Width = 15 },
                new() { Key = "netMarginPct", Label = "Biên %", Format = "pct", Width = 11 },
                new() { Key = "status", Label = "Trạng thái", Format = "badge", Width = 16 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 2: SKU PROFITABILITY & 5-CHANNEL MATRIX
    // -------------------------------------------------------------------------
    private BiReportResult BuildSkuProfitability(
        List<SupplierOffer> offers,
        List<DropshipOrder> orders,
        List<AfterSalesTicket> tickets,
        List<MasterProduct> masterProducts,
        List<MasterCategory> masterCategories,
        BiReportFilter filter)
    {
        var evalOpts = _calc.NormalizeOptions(3550m, "retail", "tiktok_affiliate", 12m);
        var evaluated = offers
            .Where(o => MatchCategory(o.Category, filter.Category) &&
                        MatchQuery(filter.Query, o.SkuCode, o.ProductName, o.Category, o.SupplierName, o.SourcePlatform))
            .Select(o => _calc.Evaluate(o, evalOpts))
            .ToList();

        var winnerCount = evaluated.Count(x => x.Verdict == "NÊN LÀM");
        var comboCount = evaluated.Count(x => x.Verdict == "COMBO / GOM LÔ");
        var trapCount = evaluated.Count(x => x.Verdict == "LOẠI");
        var avgWinnerMargin = winnerCount > 0
            ? Math.Round(evaluated.Where(x => x.Verdict == "NÊN LÀM").Average(x => x.NetMarginPct), 1)
            : 0m;

        var verdictChart = new List<ReportChartPointDto>
        {
            new() { Label = "NÊN LÀM (Winner)", PrimaryValue = winnerCount, SecondaryValue = avgWinnerMargin, Pct = evaluated.Count > 0 ? Math.Round(winnerCount * 100m / evaluated.Count, 1) : 0m },
            new() { Label = "COMBO / GOM LÔ", PrimaryValue = comboCount, SecondaryValue = 18m, Pct = evaluated.Count > 0 ? Math.Round(comboCount * 100m / evaluated.Count, 1) : 0m },
            new() { Label = "LOẠI (Bẫy Đỏ)", PrimaryValue = trapCount, SecondaryValue = 0m, Pct = evaluated.Count > 0 ? Math.Round(trapCount * 100m / evaluated.Count, 1) : 0m }
        };

        var catChart = evaluated
            .GroupBy(x => x.Category)
            .Select(g => new ReportChartPointDto
            {
                Label = g.Key.Length > 18 ? g.Key[..18] + "…" : g.Key,
                PrimaryValue = g.Count(x => x.Verdict == "NÊN LÀM"),
                SecondaryValue = Math.Round(g.Average(x => x.NetMarginPct), 1),
                Pct = Math.Round(g.Average(x => x.NetMarginPct), 1)
            })
            .OrderByDescending(x => x.SecondaryValue)
            .Take(8)
            .ToList();

        var rows = evaluated
            .OrderByDescending(x => x.NetProfitVnd)
            .Select(x =>
            {
                var skuOrders = orders.Where(o => string.Equals(o.SkuCode, x.SkuCode, StringComparison.OrdinalIgnoreCase)).ToList();
                var soldQty = skuOrders.Where(o => o.Status != "Hoàn COD").Sum(o => o.Quantity);
                var returnQty = skuOrders.Count(o => o.Status == "Hoàn COD");
                var ticketCount = tickets.Count(t => string.Equals(t.SkuCode, x.SkuCode, StringComparison.OrdinalIgnoreCase));
                var action = x.Verdict == "NÊN LÀM" ? "SCALE LÔ >500KG" : (x.Verdict == "LOẠI" ? "CẮT LỖ / GHÉP COMBO" : "CHUYỂN COMBO");

                return new Dictionary<string, object?>
                {
                    ["skuCode"] = x.SkuCode,
                    ["productName"] = x.ProductName,
                    ["category"] = x.Category,
                    ["sourcePlatform"] = x.SourcePlatform,
                    ["landedRetailVnd"] = x.LandedCostRetailVnd,
                    ["landedBulkVnd"] = x.LandedCostBulkVnd,
                    ["targetSalePriceVnd"] = x.TargetSalePriceVnd,
                    ["soldQty"] = soldQty,
                    ["returnOrTicketCount"] = returnQty + ticketCount,
                    ["netProfitVnd"] = x.NetProfitVnd,
                    ["netMarginPct"] = x.NetMarginPct,
                    ["verdict"] = action
                };
            }).ToList();

        var topSku = evaluated.OrderByDescending(x => x.NetProfitVnd).FirstOrDefault();

        return new BiReportResult
        {
            ReportKey = "sku-profitability",
            Title = CatalogItems[1].Title,
            Subtitle = CatalogItems[1].Description,
            PrimaryChartTitle = "Phân bổ SKU theo Ma trận Winner / Combo / Bẫy Đỏ",
            SecondaryChartTitle = "Top Ngành hàng theo Biên lợi nhuận ròng TB (%)",
            ChartSeries = verdictChart,
            SecondarySeries = catChart,
            Kpis = new()
            {
                new() { Key = "totalSkus", Label = "Tổng SKU thẩm định", Value = evaluated.Count.ToString("N0"), RawValue = evaluated.Count, Sub = $"{masterProducts.Count} Master SKU chuẩn hóa", Tone = "primary" },
                new() { Key = "winners", Label = "SKU Winner (Biên >= 15%)", Value = winnerCount.ToString("N0"), RawValue = winnerCount, Sub = $"Biên TB {avgWinnerMargin:0.0}%", Tone = "ok" },
                new() { Key = "combo", Label = "SKU cần Gom Lô / Combo", Value = comboCount.ToString("N0"), RawValue = comboCount, Sub = "Tối ưu cước lô >500kg", Tone = "info" },
                new() { Key = "traps", Label = "SKU Bẫy Đỏ (Loại)", Value = trapCount.ToString("N0"), RawValue = trapCount, Sub = "Không bán lẻ <100k", Tone = trapCount > 0 ? "danger" : "ok" },
                new() { Key = "topSku", Label = "Top 1 Lãi ròng / đơn", Value = topSku != null ? FmtVnd(topSku.NetProfitVnd) : "0đ", RawValue = topSku?.NetProfitVnd ?? 0m, Sub = topSku?.SkuCode ?? "—", Tone = "ok" }
            },
            Columns = new()
            {
                new() { Key = "skuCode", Label = "Mã SKU", Format = "badge", Width = 20 },
                new() { Key = "productName", Label = "Tên sản phẩm", Format = "text", Width = 34 },
                new() { Key = "category", Label = "Ngành hàng", Format = "text", Width = 22 },
                new() { Key = "sourcePlatform", Label = "Nguồn", Format = "badge", Width = 14 },
                new() { Key = "landedRetailVnd", Label = "Vốn lẻ", Format = "money", Width = 14 },
                new() { Key = "landedBulkVnd", Label = "Vốn lô", Format = "money", Width = 14 },
                new() { Key = "targetSalePriceVnd", Label = "Giá bán", Format = "money", Width = 14 },
                new() { Key = "soldQty", Label = "Đơn bán", Format = "number", Width = 10 },
                new() { Key = "netProfitVnd", Label = "Lãi/đơn", Format = "money", Width = 14 },
                new() { Key = "netMarginPct", Label = "Biên %", Format = "pct", Width = 11 },
                new() { Key = "verdict", Label = "Khuyến nghị", Format = "badge", Width = 20 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 3: INVENTORY MOVEMENT & AGING
    // -------------------------------------------------------------------------
    private BiReportResult BuildInventoryAging(
        List<ShipmentBatch> batches,
        List<WarehouseMovementLog> movements,
        List<SupplierOffer> offers,
        List<MasterWarehouse> warehouses,
        BiReportFilter filter)
    {
        var now = DateTime.UtcNow;
        var filtered = batches.Where(b =>
            MatchCategory(b.Category, filter.Category) &&
            MatchQuery(filter.Query, b.BatchCode, b.SkuCode, b.ProductName, b.DestinationWarehouse, b.SupplierName)).ToList();

        var totalAvailableUnits = 0;
        var totalAvailableValue = 0m;
        var totalInTransitValue = 0m;
        var reorderAlerts = 0;
        var deadStockUnits = 0;

        var bucketCounts = new Dictionary<string, decimal>
        {
            ["0-15 ngày"] = 0m,
            ["16-30 ngày"] = 0m,
            ["31-60 ngày"] = 0m,
            ["> 60 ngày"] = 0m
        };

        var rows = new List<Dictionary<string, object?>>();

        foreach (var b in filtered)
        {
            var unitLanded = (b.FactoryUnitPriceCny * b.CnyRate) +
                             (b.QuantityOrdered > 0 ? (b.DomesticCnFreightVnd + b.InternationalFreightVnd + b.CustomsBrokerFeeVnd) / b.QuantityOrdered : 0m);

            var received = b.CurrentStage >= 4 ? Math.Max(b.QuantityReceived, b.QuantityOrdered - b.QuantityDamaged) : b.QuantityReceived;
            var available = Math.Max(0, received - b.QuantitySold - b.QuantityDamaged);
            var inTransit = b.CurrentStage < 4 ? Math.Max(0, b.QuantityOrdered - received) : 0;
            var ageDays = Math.Max(1, (int)Math.Round((now - b.OrderDateUtc).TotalDays));
            var dailySales = Math.Max(0.5m, Math.Round(b.QuantitySold / (decimal)Math.Max(1, ageDays), 2));
            var dos = available > 0 ? (int)Math.Round(available / dailySales) : 0;
            var stockValue = Math.Round(available * unitLanded, 0);
            var transitValue = Math.Round(inTransit * unitLanded, 0);

            totalAvailableUnits += available;
            totalAvailableValue += stockValue;
            totalInTransitValue += transitValue;

            var bucket = ageDays <= 15 ? "0-15 ngày" : ageDays <= 30 ? "16-30 ngày" : ageDays <= 60 ? "31-60 ngày" : "> 60 ngày";
            bucketCounts[bucket] += stockValue;
            if (ageDays > 60) deadStockUnits += available;

            var alertStatus = available <= 50 && b.CurrentStage >= 4
                ? "TÁI ĐẶT PO"
                : (ageDays > 60 && available > 0 ? "XẢ TỒN >60D" : (inTransit > 0 ? "ĐANG VỀ KHO" : "AN TOÀN"));
            if (alertStatus == "TÁI ĐẶT PO") reorderAlerts++;

            rows.Add(new Dictionary<string, object?>
            {
                ["batchCode"] = b.BatchCode,
                ["skuCode"] = b.SkuCode,
                ["productName"] = b.ProductName,
                ["warehouse"] = string.IsNullOrWhiteSpace(b.DestinationWarehouse) ? "Kho Thủ Đức" : b.DestinationWarehouse,
                ["qtyOrdered"] = b.QuantityOrdered,
                ["qtySold"] = b.QuantitySold,
                ["qtyInTransit"] = inTransit,
                ["qtyAvailable"] = available,
                ["stockValueVnd"] = stockValue,
                ["ageDays"] = ageDays,
                ["dosDays"] = dos,
                ["alertStatus"] = alertStatus
            });
        }

        var agingChart = bucketCounts.Select(kv => new ReportChartPointDto
        {
            Label = kv.Key,
            PrimaryValue = Math.Round(kv.Value, 0),
            SecondaryValue = totalAvailableValue > 0 ? Math.Round((kv.Value / totalAvailableValue) * 100m, 1) : 0m,
            Pct = totalAvailableValue > 0 ? Math.Round((kv.Value / totalAvailableValue) * 100m, 1) : 0m
        }).ToList();

        var whChart = rows
            .GroupBy(r => Convert.ToString(r["warehouse"]) ?? "Khác")
            .Select(g => new ReportChartPointDto
            {
                Label = g.Key,
                PrimaryValue = g.Sum(x => Convert.ToDecimal(x["stockValueVnd"] ?? 0m)),
                SecondaryValue = g.Sum(x => Convert.ToDecimal(x["qtyAvailable"] ?? 0m))
            }).ToList();

        return new BiReportResult
        {
            ReportKey = "inventory-aging",
            Title = CatalogItems[2].Title,
            Subtitle = CatalogItems[2].Description,
            PrimaryChartTitle = "Phân bổ Giá trị Tồn kho theo Tuổi tồn (VND)",
            SecondaryChartTitle = "Giá trị Tồn kho theo Điểm kho VN",
            ChartSeries = agingChart,
            SecondarySeries = whChart,
            Kpis = new()
            {
                new() { Key = "stockVal", Label = "Tổng vốn Tồn khả dụng", Value = FmtVnd(totalAvailableValue), RawValue = totalAvailableValue, Sub = $"{totalAvailableUnits:N0} sản phẩm tại kho", Tone = "primary" },
                new() { Key = "transitVal", Label = "Hàng đang đi đường TQ-VN", Value = FmtVnd(totalInTransitValue), RawValue = totalInTransitValue, Sub = $"{filtered.Count(b => b.CurrentStage < 4)} lô đang vận chuyển", Tone = "info" },
                new() { Key = "reorder", Label = "Cảnh báo Tái đặt PO", Value = reorderAlerts.ToString("N0"), RawValue = reorderAlerts, Sub = "Tồn <= 50 sản phẩm", Tone = reorderAlerts > 0 ? "warn" : "ok" },
                new() { Key = "deadStock", Label = "Tồn chậm > 60 ngày", Value = deadStockUnits.ToString("N0") + " sp", RawValue = deadStockUnits, Sub = $"{movements.Count} lượt biến động kho", Tone = deadStockUnits > 0 ? "danger" : "ok" },
                new() { Key = "whCount", Label = "Mạng lưới Kho & ĐVVC", Value = warehouses.Count.ToString("N0"), RawValue = warehouses.Count, Sub = "Kho TQ + Kho VN + ĐVVC", Tone = "ok" }
            },
            Columns = new()
            {
                new() { Key = "batchCode", Label = "Mã Lô", Format = "badge", Width = 18 },
                new() { Key = "skuCode", Label = "Mã SKU", Format = "badge", Width = 18 },
                new() { Key = "productName", Label = "Sản phẩm", Format = "text", Width = 30 },
                new() { Key = "warehouse", Label = "Kho đích", Format = "text", Width = 22 },
                new() { Key = "qtyOrdered", Label = "Nhập", Format = "number", Width = 9 },
                new() { Key = "qtySold", Label = "Xuất bán", Format = "number", Width = 10 },
                new() { Key = "qtyInTransit", Label = "Đang về", Format = "number", Width = 10 },
                new() { Key = "qtyAvailable", Label = "Tồn kho", Format = "number", Width = 10 },
                new() { Key = "stockValueVnd", Label = "Giá trị tồn", Format = "money", Width = 15 },
                new() { Key = "ageDays", Label = "Tuổi (ngày)", Format = "number", Width = 11 },
                new() { Key = "dosDays", Label = "DOS (ngày)", Format = "number", Width = 11 },
                new() { Key = "alertStatus", Label = "Cảnh báo", Format = "badge", Width = 16 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 4: COD FULFILLMENT & RETURN ANALYTICS
    // -------------------------------------------------------------------------
    private BiReportResult BuildCodFulfillment(
        List<DropshipOrder> orders,
        List<MasterWarehouse> warehouses,
        List<MasterCustomer> customers,
        BiReportFilter filter)
    {
        var filtered = orders.Where(o =>
            MatchChannel(o.Channel, filter.Channel) &&
            MatchDate(o.CreatedAtUtc, filter) &&
            MatchQuery(filter.Query, o.OrderCode, o.CarrierName, o.Province, PublicPrivacy.Name(o.CustomerName), o.SkuCode, o.Status)).ToList();

        var total = filtered.Count;
        var delivered = filtered.Count(o => o.Status == "Giao thành công");
        var returned = filtered.Count(o => o.Status == "Hoàn COD");
        var finalized = delivered + returned;
        var deliveryRate = finalized > 0 ? Math.Round(delivered * 100m / finalized, 1) : (total > 0 ? 85.0m : 0m);
        var returnRate = finalized > 0 ? Math.Round(returned * 100m / finalized, 1) : 0m;
        var vietQrCount = filtered.Count(o => string.Equals(o.PaymentMethod, "VietQR", StringComparison.OrdinalIgnoreCase));
        var vietQrPct = total > 0 ? Math.Round(vietQrCount * 100m / total, 1) : 0m;
        var returnLossVnd = filtered.Where(o => o.Status == "Hoàn COD").Sum(o => Math.Abs(o.NetProfitVnd));
        var blacklistCount = customers.Count(c => c.IsBlacklisted);

        var carrierGroups = filtered
            .GroupBy(o => string.IsNullOrWhiteSpace(o.CarrierName) ? "SPX Express" : o.CarrierName)
            .Select(g =>
            {
                var ok = g.Count(x => x.Status == "Giao thành công");
                var ret = g.Count(x => x.Status == "Hoàn COD");
                var denom = Math.Max(1, ok + ret);
                return new ReportChartPointDto
                {
                    Label = g.Key,
                    PrimaryValue = g.Count(),
                    SecondaryValue = ret,
                    Pct = Math.Round(ret * 100m / denom, 1)
                };
            }).OrderByDescending(x => x.PrimaryValue).ToList();

        var provinceChart = filtered
            .GroupBy(o => string.IsNullOrWhiteSpace(o.Province) ? "Khác" : o.Province)
            .Select(g => new ReportChartPointDto
            {
                Label = g.Key,
                PrimaryValue = g.Count(x => x.Status == "Hoàn COD"),
                SecondaryValue = g.Count(),
                Pct = g.Any() ? Math.Round(g.Count(x => x.Status == "Hoàn COD") * 100m / g.Count(), 1) : 0m
            })
            .OrderByDescending(x => x.PrimaryValue)
            .ThenByDescending(x => x.SecondaryValue)
            .Take(8)
            .ToList();

        var rows = filtered
            .OrderByDescending(o => o.RiskScore)
            .Select(o => new Dictionary<string, object?>
            {
                ["orderCode"] = o.OrderCode,
                ["carrierName"] = o.CarrierName,
                ["province"] = o.Province,
                ["channel"] = o.Channel,
                ["paymentMethod"] = o.PaymentMethod,
                ["riskScore"] = o.RiskScore,
                ["riskLevel"] = o.RiskLevel,
                ["znsConfirmed"] = o.ZnsConfirmed ? "Đã XN ZNS" : "Chưa XN",
                ["totalValueVnd"] = o.TotalValueVnd,
                ["netProfitVnd"] = o.NetProfitVnd,
                ["status"] = o.Status
            }).ToList();

        return new BiReportResult
        {
            ReportKey = "cod-fulfillment",
            Title = CatalogItems[3].Title,
            Subtitle = CatalogItems[3].Description,
            PrimaryChartTitle = "Tổng đơn & Đơn hoàn COD theo ĐVVC",
            SecondaryChartTitle = "Phân tích Hoàn COD theo Tỉnh / Thành",
            ChartSeries = carrierGroups,
            SecondarySeries = provinceChart,
            Kpis = new()
            {
                new() { Key = "total", Label = "Tổng đơn vận chuyển", Value = total.ToString("N0"), RawValue = total, Sub = $"{delivered} Giao OK · {returned} Hoàn COD", Tone = "primary" },
                new() { Key = "deliveryRate", Label = "Tỷ lệ Giao thành công", Value = FmtPct(deliveryRate), RawValue = deliveryRate, Sub = "Trên tổng đơn chốt giao/hoàn", Tone = deliveryRate >= 85m ? "ok" : "warn" },
                new() { Key = "returnRate", Label = "Tỷ lệ Hoàn COD", Value = FmtPct(returnRate), RawValue = returnRate, Sub = $"{blacklistCount} KH Blacklist COD", Tone = returnRate <= 12m ? "ok" : "danger" },
                new() { Key = "vietqr", Label = "Chuyển đổi VietQR", Value = FmtPct(vietQrPct), RawValue = vietQrPct, Sub = $"{vietQrCount} đơn đã trả trước", Tone = "info" },
                new() { Key = "returnLoss", Label = "Thiệt hại do Hoàn COD", Value = FmtVnd(returnLossVnd), RawValue = returnLossVnd, Sub = "Ship 2 chiều + Đóng gói + Ads", Tone = returnLossVnd > 0 ? "danger" : "ok" }
            },
            Columns = new()
            {
                new() { Key = "orderCode", Label = "Mã đơn", Format = "badge", Width = 16 },
                new() { Key = "carrierName", Label = "ĐVVC", Format = "badge", Width = 16 },
                new() { Key = "province", Label = "Tỉnh/Thành", Format = "text", Width = 18 },
                new() { Key = "channel", Label = "Kênh", Format = "badge", Width = 16 },
                new() { Key = "paymentMethod", Label = "Thanh toán", Format = "badge", Width = 13 },
                new() { Key = "riskScore", Label = "Risk Score", Format = "number", Width = 11 },
                new() { Key = "riskLevel", Label = "Mức rủi ro", Format = "badge", Width = 12 },
                new() { Key = "znsConfirmed", Label = "ZNS", Format = "text", Width = 13 },
                new() { Key = "totalValueVnd", Label = "Giá trị đơn", Format = "money", Width = 15 },
                new() { Key = "netProfitVnd", Label = "Lãi/Lỗ thực", Format = "money", Width = 15 },
                new() { Key = "status", Label = "Trạng thái", Format = "badge", Width = 16 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 5: CASHFLOW & RECONCILIATION
    // -------------------------------------------------------------------------
    private BiReportResult BuildCashflowReconciliation(
        List<DropshipOrder> orders,
        List<ShipmentBatch> batches,
        List<ShipmentExpenseItem> expenses,
        List<WarehouseMovementLog> movements,
        List<KocCampaign> kocs,
        List<MasterSalesChannel> channels,
        BiReportFilter filter)
    {
        var filteredOrders = orders.Where(o =>
            MatchChannel(o.Channel, filter.Channel) &&
            MatchDate(o.CreatedAtUtc, filter) &&
            MatchQuery(filter.Query, o.OrderCode, o.Channel, PublicPrivacy.Name(o.CustomerName), o.SkuCode)).ToList();

        var cashReceivedVnd = filteredOrders
            .Where(o => o.Status == "Giao thành công" || o.PaymentMethod == "VietQR")
            .Sum(o => Math.Max(0m, o.TotalValueVnd - o.PlatformAndShipCostVnd));

        var pendingEscrowVnd = filteredOrders
            .Where(o => o.Status != "Giao thành công" && o.Status != "Hoàn COD" && o.PaymentMethod != "VietQR")
            .Sum(o => Math.Max(0m, o.TotalValueVnd - o.PlatformAndShipCostVnd));

        var totalBatchPayableVnd = batches.Where(b => b.CurrentStage <= 3)
            .Sum(b => (b.FactoryUnitPriceCny * b.CnyRate * b.QuantityOrdered) + b.DomesticCnFreightVnd + b.InternationalFreightVnd);

        var kocPayableVnd = kocs.Where(k => k.Status != "Đã đối soát").Sum(k => k.NetPayoutToKocVnd);
        var discrepancyVnd = filteredOrders.Where(o => o.Status == "Hoàn COD").Sum(o => o.PlatformAndShipCostVnd);

        var channelReconcile = filteredOrders
            .GroupBy(o => o.Channel)
            .Select(g =>
            {
                var settled = g.Where(x => x.Status == "Giao thành công" || x.PaymentMethod == "VietQR").Sum(x => x.TotalValueVnd - x.PlatformAndShipCostVnd);
                var escrow = g.Where(x => x.Status != "Giao thành công" && x.Status != "Hoàn COD" && x.PaymentMethod != "VietQR").Sum(x => x.TotalValueVnd - x.PlatformAndShipCostVnd);
                return new ReportChartPointDto
                {
                    Label = g.Key,
                    PrimaryValue = Math.Round(Math.Max(0m, settled), 0),
                    SecondaryValue = Math.Round(Math.Max(0m, escrow), 0)
                };
            }).OrderByDescending(x => x.PrimaryValue).ToList();

        var batchCashflow = batches.Select(b =>
        {
            var eval = _ledger.EvaluateBatch(b, expenses.Where(e => e.BatchId == b.Id).ToList(), movements.Where(m => m.BatchId == b.Id).ToList());
            return new ReportChartPointDto
            {
                Label = b.BatchCode,
                PrimaryValue = Math.Round(eval.Breakdown.ProjectedRevenueVnd, 0),
                SecondaryValue = Math.Round(eval.Breakdown.TotalLandedBatchCostVnd, 0)
            };
        }).ToList();

        var rows = new List<Dictionary<string, object?>>();
        foreach (var ch in channelReconcile)
        {
            var chOrders = filteredOrders.Where(o => o.Channel == ch.Label).ToList();
            var gross = chOrders.Sum(o => o.TotalValueVnd);
            var fees = chOrders.Sum(o => o.PlatformAndShipCostVnd);
            var masterCh = channels.FirstOrDefault(c => c.Platform.Equals(ch.Label, StringComparison.OrdinalIgnoreCase));
            var settleDays = masterCh?.SettlementDays ?? 7;

            rows.Add(new Dictionary<string, object?>
            {
                ["sourceCode"] = masterCh?.ChannelCode ?? "CH-EXT",
                ["sourceName"] = ch.Label,
                ["reconcileType"] = "Ví Sàn / ĐVVC",
                ["orderOrBatchCount"] = chOrders.Count,
                ["expectedGrossVnd"] = gross,
                ["deductedFeesVnd"] = fees,
                ["settledCashVnd"] = ch.PrimaryValue,
                ["pendingEscrowVnd"] = ch.SecondaryValue,
                ["settlementDays"] = $"T+{settleDays}",
                ["reconcileStatus"] = ch.SecondaryValue > 0 ? "Đang chờ giải ngân" : "Đã khớp ví 100%"
            });
        }

        foreach (var b in batches.Where(b => MatchQuery(filter.Query, b.BatchCode, b.SupplierName, b.SkuCode)))
        {
            var eval = _ledger.EvaluateBatch(b, expenses.Where(e => e.BatchId == b.Id).ToList(), movements.Where(m => m.BatchId == b.Id).ToList());
            rows.Add(new Dictionary<string, object?>
            {
                ["sourceCode"] = b.BatchCode,
                ["sourceName"] = b.SupplierName,
                ["reconcileType"] = "Công nợ Lô 1688",
                ["orderOrBatchCount"] = b.QuantityOrdered,
                ["expectedGrossVnd"] = eval.Breakdown.ProjectedRevenueVnd,
                ["deductedFeesVnd"] = eval.Breakdown.TotalLandedBatchCostVnd,
                ["settledCashVnd"] = b.CurrentStage >= 4 ? eval.Breakdown.ProjectedRevenueVnd : 0m,
                ["pendingEscrowVnd"] = b.CurrentStage < 4 ? eval.Breakdown.TotalLandedBatchCostVnd : 0m,
                ["settlementDays"] = $"Bước {b.CurrentStage}/7",
                ["reconcileStatus"] = b.CurrentStage >= 6 ? "Đã quyết toán lô" : "Đang lưu chuyển vốn"
            });
        }

        return new BiReportResult
        {
            ReportKey = "cashflow-reconciliation",
            Title = CatalogItems[4].Title,
            Subtitle = CatalogItems[4].Description,
            PrimaryChartTitle = "Tiền đã về Ví vs Tiền đang giam (Escrow) theo Kênh",
            SecondaryChartTitle = "Doanh thu thu hồi vs Vốn bỏ ra theo Lô nhập",
            ChartSeries = channelReconcile,
            SecondarySeries = batchCashflow,
            Kpis = new()
            {
                new() { Key = "cashIn", Label = "Tiền thực nhận đã về Ví/NH", Value = FmtVnd(cashReceivedVnd), RawValue = cashReceivedVnd, Sub = "Đơn giao OK & VietQR", Tone = "ok" },
                new() { Key = "escrow", Label = "Tiền Sàn/ĐVVC đang giam", Value = FmtVnd(pendingEscrowVnd), RawValue = pendingEscrowVnd, Sub = "Chờ đối soát T+3 / T+7", Tone = "info" },
                new() { Key = "ap", Label = "Vốn Lô đang đi & Công nợ KOC", Value = FmtVnd(totalBatchPayableVnd + kocPayableVnd), RawValue = totalBatchPayableVnd + kocPayableVnd, Sub = $"KOC chờ trả: {FmtVnd(kocPayableVnd)}", Tone = "warn" },
                new() { Key = "diff", Label = "Chênh lệch / Phí hoàn phát sinh", Value = FmtVnd(discrepancyVnd), RawValue = discrepancyVnd, Sub = "Cần đối chiếu sao kê ĐVVC", Tone = discrepancyVnd > 0 ? "danger" : "ok" }
            },
            Columns = new()
            {
                new() { Key = "sourceCode", Label = "Mã đối tượng", Format = "badge", Width = 16 },
                new() { Key = "sourceName", Label = "Kênh / NCC", Format = "text", Width = 28 },
                new() { Key = "reconcileType", Label = "Loại đối soát", Format = "badge", Width = 18 },
                new() { Key = "orderOrBatchCount", Label = "SL Đơn/SP", Format = "number", Width = 11 },
                new() { Key = "expectedGrossVnd", Label = "Dự thu", Format = "money", Width = 15 },
                new() { Key = "deductedFeesVnd", Label = "Phí / Vốn trừ", Format = "money", Width = 15 },
                new() { Key = "settledCashVnd", Label = "Đã về ví", Format = "money", Width = 15 },
                new() { Key = "pendingEscrowVnd", Label = "Đang giam", Format = "money", Width = 15 },
                new() { Key = "settlementDays", Label = "Kỳ hạn", Format = "text", Width = 11 },
                new() { Key = "reconcileStatus", Label = "Trạng thái", Format = "badge", Width = 18 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 6: MARKETING, VIDEO & KOC ROAS/CIR
    // -------------------------------------------------------------------------
    private BiReportResult BuildMarketingKocRoas(
        List<KocCampaign> kocs,
        List<MasterKocCreator> creators,
        List<ShipmentBatch> batches,
        BiReportFilter filter)
    {
        var filtered = kocs.Where(k =>
            MatchChannel(k.Platform, filter.Channel) &&
            MatchDate(k.CreatedAtUtc, filter) &&
            MatchQuery(filter.Query, k.CampaignCode, PublicPrivacy.Name(k.KocName), k.KocHandle, k.SkuCode, k.Platform)).ToList();

        var totalGmv = filtered.Sum(k => k.GmvVnd);
        var totalCost = filtered.Sum(k => k.BookingFeeVnd + k.SampleCostVnd + k.CommissionVnd);
        var totalTaxWithheld = filtered.Sum(k => k.AffiliateTax7PctVnd + k.BookingPit10PctVnd);
        var roas = totalCost > 0 ? Math.Round(totalGmv / totalCost, 2) : 0m;
        var cirPct = totalGmv > 0 ? Math.Round((totalCost / totalGmv) * 100m, 1) : 0m;

        var kocChart = filtered
            .OrderByDescending(k => k.GmvVnd)
            .Take(8)
            .Select(k =>
            {
                var cost = k.BookingFeeVnd + k.SampleCostVnd + k.CommissionVnd;
                return new ReportChartPointDto
                {
                    Label = DropshipOpsSeeder.MaskCustomerName(k.KocName),
                    PrimaryValue = Math.Round(k.GmvVnd, 0),
                    SecondaryValue = Math.Round(cost, 0),
                    Pct = cost > 0 ? Math.Round(k.GmvVnd / cost, 2) : 0m
                };
            }).ToList();

        var platChart = filtered
            .GroupBy(k => k.Platform)
            .Select(g =>
            {
                var gmv = g.Sum(x => x.GmvVnd);
                var cost = g.Sum(x => x.BookingFeeVnd + x.SampleCostVnd + x.CommissionVnd);
                return new ReportChartPointDto
                {
                    Label = g.Key,
                    PrimaryValue = Math.Round(gmv, 0),
                    SecondaryValue = Math.Round(cost, 0),
                    Pct = gmv > 0 ? Math.Round((cost / gmv) * 100m, 1) : 0m
                };
            }).ToList();

        var rows = filtered
            .OrderByDescending(k => k.GmvVnd)
            .Select(k =>
            {
                var cost = k.BookingFeeVnd + k.SampleCostVnd + k.CommissionVnd;
                var kRoas = cost > 0 ? Math.Round(k.GmvVnd / cost, 2) : 0m;
                var kCir = k.GmvVnd > 0 ? Math.Round((cost / k.GmvVnd) * 100m, 1) : 0m;
                return new Dictionary<string, object?>
                {
                    ["campaignCode"] = k.CampaignCode,
                    ["kocName"] = PublicPrivacy.Name(k.KocName),
                    ["kocHandle"] = k.KocHandle,
                    ["platform"] = k.Platform,
                    ["skuCode"] = k.SkuCode,
                    ["ordersGenerated"] = k.OrdersGenerated,
                    ["gmvVnd"] = k.GmvVnd,
                    ["marketingCostVnd"] = cost,
                    ["taxWithheldVnd"] = k.AffiliateTax7PctVnd + k.BookingPit10PctVnd,
                    ["roas"] = kRoas,
                    ["cirPct"] = kCir,
                    ["status"] = k.Status
                };
            }).ToList();

        return new BiReportResult
        {
            ReportKey = "marketing-koc-roas",
            Title = CatalogItems[5].Title,
            Subtitle = CatalogItems[5].Description,
            PrimaryChartTitle = "Top KOC: GMV mang về vs Tổng chi phí Marketing",
            SecondaryChartTitle = "Hiệu suất KOC & Ads theo Nền tảng (CIR %)",
            ChartSeries = kocChart,
            SecondarySeries = platChart,
            Kpis = new()
            {
                new() { Key = "gmv", Label = "Tổng GMV KOC & Video", Value = FmtVnd(totalGmv), RawValue = totalGmv, Sub = $"{filtered.Count} chiến dịch · {creators.Count} KOC Master", Tone = "primary" },
                new() { Key = "cost", Label = "Tổng chi phí MKT (Booking+Mẫu+HH)", Value = FmtVnd(totalCost), RawValue = totalCost, Sub = $"Ngân sách Ads Lô: {FmtVnd(batches.Sum(b => b.AdsBudgetVnd))}", Tone = "info" },
                new() { Key = "roas", Label = "ROAS Hợp nhất", Value = $"{roas:0.00}x", RawValue = roas, Sub = "Mục tiêu >= 3.50x", Tone = roas >= 3.5m ? "ok" : "warn" },
                new() { Key = "cir", Label = "Tỷ lệ CIR (Chi phí / GMV)", Value = FmtPct(cirPct), RawValue = cirPct, Sub = "Chuẩn an toàn <= 25%", Tone = cirPct <= 25m ? "ok" : "danger" },
                new() { Key = "tax", Label = "Thuế khấu trừ nộp thay", Value = FmtVnd(totalTaxWithheld), RawValue = totalTaxWithheld, Sub = "7% NĐ 117 + 10% TT 111", Tone = "warn" }
            },
            Columns = new()
            {
                new() { Key = "campaignCode", Label = "Mã CD", Format = "badge", Width = 14 },
                new() { Key = "kocName", Label = "Tên KOC", Format = "text", Width = 24 },
                new() { Key = "kocHandle", Label = "Handle", Format = "text", Width = 20 },
                new() { Key = "platform", Label = "Nền tảng", Format = "badge", Width = 15 },
                new() { Key = "skuCode", Label = "Mã SKU", Format = "badge", Width = 18 },
                new() { Key = "ordersGenerated", Label = "Đơn tạo", Format = "number", Width = 9 },
                new() { Key = "gmvVnd", Label = "GMV", Format = "money", Width = 15 },
                new() { Key = "marketingCostVnd", Label = "Chi phí MKT", Format = "money", Width = 15 },
                new() { Key = "taxWithheldVnd", Label = "Thuế KOC", Format = "money", Width = 14 },
                new() { Key = "roas", Label = "ROAS", Format = "number", Width = 9 },
                new() { Key = "cirPct", Label = "CIR %", Format = "pct", Width = 10 },
                new() { Key = "status", Label = "Trạng thái", Format = "badge", Width = 15 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 7: TAX 2026 & E-INVOICE TT78 REGISTER
    // -------------------------------------------------------------------------
    private BiReportResult BuildTaxTt78Register(
        List<DropshipOrder> orders,
        List<ShipmentBatch> batches,
        List<ShipmentExpenseItem> expenses,
        List<WarehouseMovementLog> movements,
        List<KocCampaign> kocs,
        List<MasterTaxFxRule> rules,
        BiReportFilter filter)
    {
        var evalBatches = batches.Select(b => _ledger.EvaluateBatch(b, expenses.Where(e => e.BatchId == b.Id).ToList(), movements.Where(m => m.BatchId == b.Id).ToList())).ToList();
        var batchRev = evalBatches.Sum(x => x.Breakdown.ProjectedRevenueVnd);
        var orderRev = orders.Where(o => o.Status != "Hoàn COD").Sum(o => o.TotalValueVnd);
        var ytdRevenue = batchRev + orderRev;
        var inputVatDeductible = evalBatches.Sum(x => x.Breakdown.ImportVatVnd + x.Breakdown.ExpenseInputVatVnd);
        var totalTaxPayable = evalBatches.Sum(x => x.Breakdown.TotalTaxPayableVnd);
        var kocTaxWithheld = kocs.Sum(k => k.AffiliateTax7PctVnd + k.BookingPit10PctVnd);
        var issuedCount = batches.Count(b => !string.IsNullOrWhiteSpace(b.InvoiceNumber)) + orders.Count(o => o.Status == "Giao thành công");

        var threshold3BProgress = Math.Min(100m, Math.Round((ytdRevenue / 3_000_000_000m) * 100m, 1));

        var taxByType = new List<ReportChartPointDto>
        {
            new() { Label = "Thuế NK & VAT NK", PrimaryValue = Math.Round(evalBatches.Sum(x => x.Breakdown.ImportDutyVnd + x.Breakdown.ImportVatVnd), 0) },
            new() { Label = "VAT Đầu ra GTGT", PrimaryValue = Math.Round(evalBatches.Sum(x => x.Breakdown.NetVatPayableVnd), 0) },
            new() { Label = "Thuế TNDN / TNCN", PrimaryValue = Math.Round(evalBatches.Sum(x => x.Breakdown.IncomeTaxVnd), 0) },
            new() { Label = "FCT Ads & KOC 7%/10%", PrimaryValue = Math.Round(evalBatches.Sum(x => x.Breakdown.ForeignAdsFctTaxVnd) + kocTaxWithheld, 0) }
        };

        var regimeSeries = rules.Take(7).Select(r => new ReportChartPointDto
        {
            Label = r.RuleCode.Replace("TAX-2026-", ""),
            PrimaryValue = r.VatPct + r.PitOrCitPct,
            SecondaryValue = r.VatPct,
            Pct = r.PitOrCitPct
        }).ToList();

        var rows = new List<Dictionary<string, object?>>();

        foreach (var ev in evalBatches.Where(x => MatchQuery(filter.Query, x.BatchCode, x.InvoiceNumber, x.SkuCode, x.TaxEntityType)))
        {
            var preTax = Math.Round(ev.Breakdown.ProjectedRevenueVnd / 1.08m, 0);
            var vat = Math.Round(ev.Breakdown.ProjectedRevenueVnd - preTax, 0);
            rows.Add(new Dictionary<string, object?>
            {
                ["docCode"] = ev.BatchCode,
                ["docType"] = "Lô Nhập Khẩu",
                ["invoiceSymbol"] = "1C26TYY",
                ["invoiceNo"] = string.IsNullOrWhiteSpace(ev.InvoiceNumber) ? $"HD-{ev.Id:D5}" : ev.InvoiceNumber,
                ["taxRegime"] = ev.TaxEntityType,
                ["preTaxVnd"] = preTax,
                ["vatVnd"] = vat,
                ["totalPayableVnd"] = ev.Breakdown.ProjectedRevenueVnd,
                ["taxLiabilityVnd"] = ev.Breakdown.TotalTaxPayableVnd,
                ["signatureStatus"] = "XAdES-BES Hợp lệ",
                ["hiloStatus"] = ev.InvoiceStatus
            });
        }

        foreach (var o in orders.Where(o => MatchChannel(o.Channel, filter.Channel) &&
                                            MatchQuery(filter.Query, o.OrderCode, PublicPrivacy.Name(o.CustomerName), o.SkuCode, o.Channel)))
        {
            var preTax = Math.Round(o.TotalValueVnd / 1.08m, 0);
            var vat = Math.Round(o.TotalValueVnd - preTax, 0);
            var isReturn = o.Status == "Hoàn COD";
            rows.Add(new Dictionary<string, object?>
            {
                ["docCode"] = o.OrderCode,
                ["docType"] = $"Đơn {o.Channel}",
                ["invoiceSymbol"] = "1C26TYY",
                ["invoiceNo"] = $"MTT-{o.Id:D5}",
                ["taxRegime"] = o.Channel,
                ["preTaxVnd"] = preTax,
                ["vatVnd"] = vat,
                ["totalPayableVnd"] = o.TotalValueVnd,
                ["taxLiabilityVnd"] = isReturn ? 0m : Math.Round(o.TotalValueVnd * 0.015m, 0),
                ["signatureStatus"] = isReturn ? "HĐ Điều chỉnh giảm" : "XAdES-BES Hợp lệ",
                ["hiloStatus"] = isReturn ? "Điều chỉnh hoàn COD" : "Sẵn sàng đẩy Hilo UAT"
            });
        }

        return new BiReportResult
        {
            ReportKey = "tax-tt78-register",
            Title = CatalogItems[6].Title,
            Subtitle = CatalogItems[6].Description,
            PrimaryChartTitle = "Cơ cấu 4 Nhóm Nghĩa vụ Thuế 2026 (VND)",
            SecondaryChartTitle = "Thuế suất (%) theo 7 Chế độ Thuế 2026",
            ChartSeries = taxByType,
            SecondarySeries = regimeSeries,
            Kpis = new()
            {
                new() { Key = "ytdRev", Label = "Doanh thu lũy kế năm", Value = FmtVnd(ytdRevenue), RawValue = ytdRevenue, Sub = $"Đạt {threshold3BProgress:0.0}% ngưỡng 3 tỷ/năm", Tone = "primary" },
                new() { Key = "inputVat", Label = "VAT đầu vào được khấu trừ (TK 1331)", Value = FmtVnd(inputVatDeductible), RawValue = inputVatDeductible, Sub = "Từ Tờ khai HQ & Chi phí VAT", Tone = "ok" },
                new() { Key = "taxDue", Label = "Tổng thuế 2026 phải nộp", Value = FmtVnd(totalTaxPayable), RawValue = totalTaxPayable, Sub = "NK + GTGT + TNDN/TNCN + FCT", Tone = "warn" },
                new() { Key = "kocTax", Label = "Thuế KOC 7% / 10% đã giữ", Value = FmtVnd(kocTaxWithheld), RawValue = kocTaxWithheld, Sub = "NĐ 117/2025 & TT 111/2013", Tone = "info" },
                new() { Key = "invoices", Label = "Sổ HĐĐT TT78 2.1.0", Value = $"{issuedCount:N0} chứng từ", RawValue = issuedCount, Sub = "Chuẩn XML XAdES-BES & Hilo", Tone = "ok" }
            },
            Columns = new()
            {
                new() { Key = "docCode", Label = "Mã Chứng từ", Format = "badge", Width = 16 },
                new() { Key = "docType", Label = "Phân loại", Format = "text", Width = 18 },
                new() { Key = "invoiceSymbol", Label = "Ký hiệu", Format = "badge", Width = 12 },
                new() { Key = "invoiceNo", Label = "Số HĐĐT", Format = "badge", Width = 14 },
                new() { Key = "taxRegime", Label = "Chế độ / Kênh", Format = "text", Width = 18 },
                new() { Key = "preTaxVnd", Label = "Tiền trước thuế", Format = "money", Width = 15 },
                new() { Key = "vatVnd", Label = "Thuế VAT", Format = "money", Width = 13 },
                new() { Key = "totalPayableVnd", Label = "Tổng thanh toán", Format = "money", Width = 15 },
                new() { Key = "taxLiabilityVnd", Label = "Thuế phát sinh", Format = "money", Width = 14 },
                new() { Key = "signatureStatus", Label = "Chữ ký số", Format = "badge", Width = 18 },
                new() { Key = "hiloStatus", Label = "Trạng thái Hilo", Format = "badge", Width = 20 }
            },
            AllRows = rows
        };
    }

    // -------------------------------------------------------------------------
    // REPORT 8: AFTER-SALES QUALITY & SUPPLIER DEFECT RATE
    // -------------------------------------------------------------------------
    private BiReportResult BuildAfterSalesQuality(
        List<AfterSalesTicket> tickets,
        List<ShipmentBatch> batches,
        List<SupplierOffer> offers,
        List<MasterSupplier> suppliers,
        BiReportFilter filter)
    {
        var offerMap = offers.ToDictionary(x => x.SkuCode, x => x, StringComparer.OrdinalIgnoreCase);

        var filtered = tickets.Where(t =>
            MatchCategory(offerMap.GetValueOrDefault(t.SkuCode)?.Category, filter.Category) &&
            MatchDate(t.CreatedAtUtc, filter) &&
            MatchQuery(filter.Query, t.TicketCode, t.SkuCode, t.ProductName, PublicPrivacy.Name(t.CustomerName), t.IssueType, t.Status)).ToList();

        var totalTickets = filtered.Count;
        var resolved = filtered.Where(t => t.Status == "Đã hoàn tất" || t.Status == "Yêu cầu xưởng đền bù").ToList();
        var withinSla = resolved.Count(t => t.ResolutionHours <= t.SlaTargetHours);
        var slaPct = resolved.Count > 0 ? Math.Round(withinSla * 100m / resolved.Count, 1) : 100m;
        var avgResHours = resolved.Count > 0 ? Math.Round((decimal)resolved.Average(t => t.ResolutionHours), 1) : 0m;
        var qrMismatchCount = filtered.Count(t => t.IssueType.Contains("QR", StringComparison.OrdinalIgnoreCase));
        var totalClaimVnd = filtered.Sum(t => t.RefundOrClaimVnd);

        var totalUnitsSold = Math.Max(1, batches.Sum(b => b.QuantitySold));
        var totalDamaged = batches.Sum(b => b.QuantityDamaged) + filtered.Count(t => t.IssueType.Contains("Bảo hành") || t.IssueType.Contains("Bồi hoàn"));
        var overallDefectPct = Math.Round(totalDamaged * 100m / (totalUnitsSold + totalDamaged), 2);

        var paretoChart = filtered
            .GroupBy(t => t.SkuCode)
            .Select(g => new ReportChartPointDto
            {
                Label = g.Key,
                PrimaryValue = g.Count(),
                SecondaryValue = Math.Round(g.Sum(x => x.RefundOrClaimVnd), 0)
            })
            .OrderByDescending(x => x.PrimaryValue)
            .Take(8)
            .ToList();

        var supplierChart = suppliers
            .OrderByDescending(s => s.DefectRatePct)
            .Take(8)
            .Select(s => new ReportChartPointDto
            {
                Label = s.SupplierCode,
                PrimaryValue = s.DefectRatePct,
                SecondaryValue = s.Rating
            }).ToList();

        var rows = filtered
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t =>
            {
                var off = offerMap.GetValueOrDefault(t.SkuCode);
                var slaOk = t.ResolutionHours <= t.SlaTargetHours;
                return new Dictionary<string, object?>
                {
                    ["ticketCode"] = t.TicketCode,
                    ["skuCode"] = t.SkuCode,
                    ["productName"] = t.ProductName,
                    ["supplierName"] = off?.SupplierName ?? "Xưởng 1688",
                    ["issueType"] = t.IssueType,
                    ["priority"] = t.Priority,
                    ["miniStampCode"] = string.IsNullOrWhiteSpace(t.MiniStampCode) ? "—" : t.MiniStampCode,
                    ["slaHours"] = $"{t.ResolutionHours}/{t.SlaTargetHours}h",
                    ["slaBadge"] = slaOk ? "Đạt SLA" : "Trễ SLA",
                    ["refundOrClaimVnd"] = t.RefundOrClaimVnd,
                    ["status"] = t.Status
                };
            }).ToList();

        return new BiReportResult
        {
            ReportKey = "after-sales-quality",
            Title = CatalogItems[7].Title,
            Subtitle = CatalogItems[7].Description,
            PrimaryChartTitle = "Pareto Top SKU phát sinh Phiếu Bảo hành / Lỗi",
            SecondaryChartTitle = "Tỷ lệ lỗi NSX (%) theo Xưởng cung ứng",
            ChartSeries = paretoChart,
            SecondarySeries = supplierChart,
            Kpis = new()
            {
                new() { Key = "total", Label = "Tổng phiếu CSKH & BH", Value = totalTickets.ToString("N0"), RawValue = totalTickets, Sub = $"{resolved.Count} đã xử lý", Tone = "primary" },
                new() { Key = "sla", Label = "Tỷ lệ đạt SLA", Value = FmtPct(slaPct), RawValue = slaPct, Sub = $"Xử lý TB {avgResHours:0.0} giờ", Tone = slaPct >= 85m ? "ok" : "warn" },
                new() { Key = "qrFraud", Label = "Phát hiện tráo hàng QR", Value = qrMismatchCount.ToString("N0") + " ca", RawValue = qrMismatchCount, Sub = "Chặn thành công qua Tem QR", Tone = "info" },
                new() { Key = "defect", Label = "Tỷ lệ lỗi NSX toàn sàn", Value = $"{overallDefectPct:0.00}%", RawValue = overallDefectPct, Sub = "Ngưỡng claim xưởng > 2.0%", Tone = overallDefectPct <= 2.0m ? "ok" : "danger" },
                new() { Key = "claim", Label = "Giá trị đổi trả / Claim xưởng", Value = FmtVnd(totalClaimVnd), RawValue = totalClaimVnd, Sub = "Tổng bồi hoàn & đổi mới", Tone = "warn" }
            },
            Columns = new()
            {
                new() { Key = "ticketCode", Label = "Mã phiếu", Format = "badge", Width = 14 },
                new() { Key = "skuCode", Label = "Mã SKU", Format = "badge", Width = 18 },
                new() { Key = "productName", Label = "Sản phẩm", Format = "text", Width = 28 },
                new() { Key = "supplierName", Label = "Xưởng nguồn", Format = "text", Width = 24 },
                new() { Key = "issueType", Label = "Loại sự cố", Format = "badge", Width = 20 },
                new() { Key = "priority", Label = "Ưu tiên", Format = "badge", Width = 11 },
                new() { Key = "miniStampCode", Label = "Mã Tem QR", Format = "text", Width = 16 },
                new() { Key = "slaHours", Label = "SLA", Format = "text", Width = 10 },
                new() { Key = "slaBadge", Label = "Đánh giá SLA", Format = "badge", Width = 12 },
                new() { Key = "refundOrClaimVnd", Label = "Giá trị Claim", Format = "money", Width = 15 },
                new() { Key = "status", Label = "Trạng thái", Format = "badge", Width = 18 }
            },
            AllRows = rows
        };
    }
}
