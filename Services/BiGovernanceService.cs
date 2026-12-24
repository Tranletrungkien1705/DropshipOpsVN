using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

public sealed record BiPulseDigestDto(
    int SubscriptionId,
    string Code,
    string Name,
    string ReportKey,
    string ReportTitle,
    string DeliveryChannel,
    string RecipientTarget,
    string Cadence,
    DateTime SentAtUtc,
    string Summary,
    List<ReportKpiDto> Kpis,
    List<Dictionary<string, object?>> TopRows);

public sealed record BiDrilldownResult(
    string Metric,
    string Dimension,
    string Value,
    string Title,
    string Subtitle,
    Dictionary<string, object?> Summary,
    List<ReportColumnDef> Columns,
    List<Dictionary<string, object?>> Rows,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);

public sealed record SnapshotVerifyResult(
    bool IsValid,
    string ErrorCode,
    string Message,
    SharedSnapshot? Snapshot,
    bool ReadOnly = true);

/// <summary>
/// Dịch vụ quản trị BI nâng cao: Scheduled Pulse Digest, Đánh giá Cảnh báo Ngưỡng (COD/Margin/Stockout),
/// Drill-down Đa chiều từ Biểu đồ &amp; Snapshot chia sẻ ký HMAC-SHA256 có thời hạn.
/// </summary>
public sealed class BiGovernanceService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly BiReportsService _reports;
    private readonly ISourcingCalculatorService _calc;
    private readonly IShipmentLedgerService _ledger;
    private readonly LiveFxRateService _fx;
    private readonly IConfiguration _config;
    private readonly ILogger<BiGovernanceService> _logger;

    public BiGovernanceService(
        BiReportsService reports,
        ISourcingCalculatorService calc,
        IShipmentLedgerService ledger,
        LiveFxRateService fx,
        IConfiguration config,
        ILogger<BiGovernanceService> logger)
    {
        _reports = reports;
        _calc = calc;
        _ledger = ledger;
        _fx = fx;
        _config = config;
        _logger = logger;
    }

    public string ResolveHmacSecret()
    {
        var envSecret = Environment.GetEnvironmentVariable("BI_SNAPSHOT_HMAC_SECRET");
        if (!string.IsNullOrWhiteSpace(envSecret)) return envSecret.Trim();
        var cfgSecret = _config["BiSnapshot:HmacSecret"];
        if (!string.IsNullOrWhiteSpace(cfgSecret)) return cfgSecret.Trim();
        return "DropshipOpsVN-BI-Snapshot-Hmac-Key-2026";
    }

    public static DateTime ComputeNextRunAtUtc(string cadence, string? scheduleTimeUtc, string? dayOfWeek, DateTime fromUtc)
    {
        var norm = (cadence ?? "DAILY").Trim().ToUpperInvariant();
        if (norm == "HOURLY") return fromUtc.AddHours(1);
        if (norm == "WEEKLY") return fromUtc.AddDays(7);
        return fromUtc.AddDays(1);
    }

    public async Task<BiPulseDigestDto> BuildAndDispatchPulseAsync(
        AppDbContext db,
        ReportPulseSubscription sub,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var report = await _reports.BuildReportAsync(
            db,
            sub.ReportKey,
            new BiReportFilter
            {
                Channel = string.IsNullOrWhiteSpace(sub.ChannelFilter) || sub.ChannelFilter == "Tất cả" ? null : sub.ChannelFilter,
                Category = string.IsNullOrWhiteSpace(sub.CategoryFilter) || sub.CategoryFilter == "Tất cả" ? null : sub.CategoryFilter,
                Page = 1,
                PageSize = 5
            },
            ct);

        var title = report?.Title ?? $"Báo cáo {sub.ReportKey}";
        var kpis = report?.Kpis ?? new List<ReportKpiDto>();
        var topRows = report?.Rows?.Take(5).ToList() ?? new List<Dictionary<string, object?>>();

        var kpiBrief = kpis.Count > 0
            ? string.Join(" · ", kpis.Take(3).Select(k => $"{k.Label}: {k.Value}"))
            : "Đã tổng hợp dữ liệu vận hành mới nhất.";
        var summary = $"[{sub.DeliveryChannel}] {title} — {kpiBrief} ({report?.TotalItems ?? 0} dòng dữ liệu).";
        if (summary.Length > 580) summary = summary[..580];

        sub.LastSentAtUtc = now;
        sub.SendCount += 1;
        sub.LastDigestSummary = summary;
        sub.NextRunAtUtc = ComputeNextRunAtUtc(sub.Cadence, sub.ScheduleTimeUtc, sub.DayOfWeek, now);
        sub.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);

        return new BiPulseDigestDto(
            SubscriptionId: sub.Id,
            Code: sub.Code,
            Name: sub.Name,
            ReportKey: sub.ReportKey,
            ReportTitle: title,
            DeliveryChannel: sub.DeliveryChannel,
            RecipientTarget: sub.RecipientTarget,
            Cadence: sub.Cadence,
            SentAtUtc: now,
            Summary: summary,
            Kpis: kpis,
            TopRows: topRows);
    }

    public async Task<IReadOnlyList<ThresholdAlertEvent>> EvaluateThresholdRulesAsync(
        AppDbContext db,
        bool forceBypassCooldown = false,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var rules = await db.ThresholdAlertRules
            .Where(r => r.IsEnabled)
            .OrderBy(r => r.Id)
            .ToListAsync(ct);

        if (rules.Count == 0) return Array.Empty<ThresholdAlertEvent>();

        var orders = await db.DropshipOrders.AsNoTracking().ToListAsync(ct);
        var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var listings = await db.ChannelListings.AsNoTracking().ToListAsync(ct);
        var ledgerOverview = await _ledger.GetOverviewAsync(db, null, null, null, ct);
        var fx = await _fx.GetLiveFxAsync(false, ct);

        var createdEvents = new List<ThresholdAlertEvent>();

        foreach (var rule in rules)
        {
            rule.LastEvaluatedAtUtc = now;

            if (!forceBypassCooldown &&
                rule.LastTriggeredAtUtc.HasValue &&
                (now - rule.LastTriggeredAtUtc.Value).TotalMinutes < Math.Max(1, rule.CooldownMinutes))
            {
                continue;
            }

            var eval = EvaluateSingleRule(rule, orders, offers, listings, ledgerOverview.Batches, fx.CnyToVnd);
            if (!eval.Triggered) continue;

            var evt = new ThresholdAlertEvent
            {
                EventCode = $"EVT-{now:yyMMddHHmm}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
                RuleId = rule.Id,
                RuleCode = rule.Code,
                RuleName = rule.RuleName,
                MetricType = rule.MetricType,
                ActualValue = eval.ActualValue,
                ThresholdValue = rule.ThresholdValue,
                Severity = rule.Severity,
                EntityRef = eval.EntityRef,
                Summary = eval.Summary,
                Recommendation = eval.Recommendation,
                Status = "OPEN",
                TriggeredAtUtc = now
            };

            rule.LastTriggeredAtUtc = now;
            rule.TriggerCount += 1;
            rule.UpdatedAtUtc = now;

            db.ThresholdAlertEvents.Add(evt);
            createdEvents.Add(evt);
        }

        await db.SaveChangesAsync(ct);
        return createdEvents;
    }

    private (bool Triggered, decimal ActualValue, string EntityRef, string Summary, string Recommendation) EvaluateSingleRule(
        ThresholdAlertRule rule,
        List<DropshipOrder> orders,
        List<SupplierOffer> offers,
        List<ChannelListing> listings,
        List<ShipmentBatchEvaluatedDto> batches,
        decimal cnyRate)
    {
        var metric = (rule.MetricType ?? string.Empty).Trim().ToUpperInvariant();
        var hasChannelFilter = !string.IsNullOrWhiteSpace(rule.ChannelFilter) &&
            !string.Equals(rule.ChannelFilter, "Tất cả", StringComparison.OrdinalIgnoreCase);

        if (metric == "COD_RETURN_RATE")
        {
            var scoped = orders
                .Where(o => string.Equals(o.PaymentMethod, "COD", StringComparison.OrdinalIgnoreCase) &&
                            (!hasChannelFilter || o.Channel.Contains(rule.ChannelFilter, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (scoped.Count == 0) return (false, 0m, string.Empty, string.Empty, string.Empty);

            var returned = scoped.Count(o => string.Equals(o.Status, "Hoàn COD", StringComparison.OrdinalIgnoreCase));
            var ratePct = Math.Round((returned * 100m) / scoped.Count, 1, MidpointRounding.AwayFromZero);
            if (!Compare(ratePct, rule.ComparisonOp, rule.ThresholdValue))
                return (false, ratePct, string.Empty, string.Empty, string.Empty);

            var scopeLabel = hasChannelFilter ? rule.ChannelFilter : "Toàn bộ kênh COD";
            return (
                true,
                ratePct,
                scopeLabel,
                $"Tỷ lệ hoàn COD ({scopeLabel}) đạt {ratePct:0.0}% ({returned}/{scoped.Count} đơn) — vi phạm ngưỡng {rule.ComparisonOp} {rule.ThresholdValue:0.0}%.",
                "Kích hoạt xác nhận ZNS & ưu đãi 15.000đ chuyển VietQR cho đơn RiskScore > 60."
            );
        }

        if (metric == "MARGIN_DROP")
        {
            var evalOpts = _calc.NormalizeOptions(cnyRate, "retail", "tiktok_affiliate", 15m);
            var minMargin = decimal.MaxValue;
            var worstEntity = string.Empty;

            foreach (var l in listings.Where(x => !hasChannelFilter || x.ChannelName.Contains(rule.ChannelFilter, StringComparison.OrdinalIgnoreCase)))
            {
                if (l.ProjectedNetMarginPct < minMargin)
                {
                    minMargin = l.ProjectedNetMarginPct;
                    worstEntity = $"{l.SkuCode} ({l.ChannelName})";
                }
            }

            if (minMargin == decimal.MaxValue)
            {
                foreach (var o in offers.Where(x => !x.IsRedOceanTrap))
                {
                    var ev = _calc.Evaluate(o, evalOpts);
                    if (ev.NetMarginPct < minMargin)
                    {
                        minMargin = ev.NetMarginPct;
                        worstEntity = o.SkuCode;
                    }
                }
            }

            if (minMargin == decimal.MaxValue) return (false, 0m, string.Empty, string.Empty, string.Empty);
            minMargin = Math.Round(minMargin, 1, MidpointRounding.AwayFromZero);

            if (!Compare(minMargin, rule.ComparisonOp, rule.ThresholdValue))
                return (false, minMargin, string.Empty, string.Empty, string.Empty);

            return (
                true,
                minMargin,
                worstEntity,
                $"Biên lãi ròng của {worstEntity} giảm còn {minMargin:0.0}% — chạm ngưỡng cảnh báo {rule.ComparisonOp} {rule.ThresholdValue:0.0}%.",
                "Rà soát lại giá bán, cắt giảm chi phí Ads CPA hoặc chuyển sang đóng gói Combo tăng AOV."
            );
        }

        if (metric == "SKU_STOCKOUT")
        {
            var stocked = batches
                .Where(b => b.CurrentStage >= 4)
                .OrderBy(b => b.StockAvailable)
                .ToList();

            if (stocked.Count == 0) return (false, 0m, string.Empty, string.Empty, string.Empty);

            var lowest = stocked[0];
            var avail = (decimal)lowest.StockAvailable;
            if (!Compare(avail, rule.ComparisonOp, rule.ThresholdValue))
                return (false, avail, string.Empty, string.Empty, string.Empty);

            var lowCount = stocked.Count(b => Compare(b.StockAvailable, rule.ComparisonOp, rule.ThresholdValue));
            return (
                true,
                avail,
                lowest.SkuCode,
                $"Có {lowCount} lô hàng sắp cạn tồn kho; thấp nhất là {lowest.SkuCode} ({lowest.BatchCode}) còn {lowest.StockAvailable} sản phẩm tại {lowest.DestinationWarehouse}.",
                "Lập ngay đơn đặt hàng PO bổ sung tới xưởng 1688 để tránh đứt gãy đơn sàn."
            );
        }

        return (false, 0m, string.Empty, string.Empty, string.Empty);
    }

    private static bool Compare(decimal actual, string? op, decimal threshold)
    {
        return (op ?? "GT").Trim().ToUpperInvariant() switch
        {
            "GT" => actual > threshold,
            "GTE" => actual >= threshold,
            "LT" => actual < threshold,
            "LTE" => actual <= threshold,
            _ => actual > threshold
        };
    }

    public async Task<BiDrilldownResult> ExecuteDrilldownAsync(
        AppDbContext db,
        DrilldownQuery query,
        CancellationToken ct = default)
    {
        var metric = string.IsNullOrWhiteSpace(query.Metric) ? "revenue" : query.Metric.Trim().ToLowerInvariant();
        var dimension = string.IsNullOrWhiteSpace(query.Dimension) ? "channel" : query.Dimension.Trim().ToLowerInvariant();
        var val = (query.Value ?? string.Empty).Trim();

        var safePageSize = Math.Clamp(query.PageSize <= 0 ? 15 : query.PageSize, 1, 100);
        var safePage = Math.Max(1, query.Page);

        // SKU / Margin / Product dimension drilldown
        if (dimension is "sku" or "category" or "margin" || metric is "margin")
        {
            var offers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
            var orders = await db.DropshipOrders.AsNoTracking().ToListAsync(ct);
            var fx = await _fx.GetLiveFxAsync(false, ct);
            var evalOpts = _calc.NormalizeOptions(fx.CnyToVnd, "retail", "tiktok_affiliate", 15m);

            var offerBySku = offers.ToDictionary(o => o.SkuCode, StringComparer.OrdinalIgnoreCase);

            var filteredOrders = orders.Where(o =>
            {
                if (!string.IsNullOrWhiteSpace(query.Channel) && query.Channel != "Tất cả" &&
                    !o.Channel.Contains(query.Channel, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (!string.IsNullOrWhiteSpace(query.SearchQuery) &&
                    !o.OrderCode.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) &&
                    !o.SkuCode.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) &&
                    !o.ProductName.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (!string.IsNullOrWhiteSpace(val))
                {
                    if (dimension == "sku")
                        return o.SkuCode.Contains(val, StringComparison.OrdinalIgnoreCase) || o.ProductName.Contains(val, StringComparison.OrdinalIgnoreCase);
                    if (dimension == "category")
                        return offerBySku.TryGetValue(o.SkuCode, out var off) && off.Category.Contains(val, StringComparison.OrdinalIgnoreCase);
                    if (dimension == "channel")
                        return o.Channel.Contains(val, StringComparison.OrdinalIgnoreCase);
                }
                return true;
            }).ToList();

            if (dimension == "sku" || (dimension == "category" && filteredOrders.Count == 0) || metric == "margin")
            {
                var skuRows = offers
                    .Where(o =>
                    {
                        if (!string.IsNullOrWhiteSpace(query.Category) && query.Category != "Tất cả" &&
                            !o.Category.Equals(query.Category, StringComparison.OrdinalIgnoreCase))
                            return false;
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            if (dimension == "category") return o.Category.Contains(val, StringComparison.OrdinalIgnoreCase);
                            if (dimension == "sku") return o.SkuCode.Contains(val, StringComparison.OrdinalIgnoreCase) || o.ProductName.Contains(val, StringComparison.OrdinalIgnoreCase);
                            if (dimension == "channel") return o.SourcePlatform.Contains(val, StringComparison.OrdinalIgnoreCase);
                        }
                        if (!string.IsNullOrWhiteSpace(query.SearchQuery))
                        {
                            return o.SkuCode.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) ||
                                   o.ProductName.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase);
                        }
                        return true;
                    })
                    .Select(o =>
                    {
                        var ev = _calc.Evaluate(o, evalOpts);
                        var skuOrders = orders.Where(od => od.SkuCode.Equals(o.SkuCode, StringComparison.OrdinalIgnoreCase)).ToList();
                        return new { Offer = o, Eval = ev, OrderCount = skuOrders.Count, Revenue = skuOrders.Sum(x => x.TotalValueVnd) };
                    })
                    .OrderByDescending(x => x.Eval.NetMarginPct)
                    .ToList();

                var total = skuRows.Count;
                var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safePageSize));
                var clampedPage = Math.Clamp(safePage, 1, totalPages);

                var columns = new List<ReportColumnDef>
                {
                    new() { Key = "skuCode", Label = "Mã SKU", Format = "text" },
                    new() { Key = "productName", Label = "Sản phẩm", Format = "text" },
                    new() { Key = "category", Label = "Ngành hàng", Format = "text" },
                    new() { Key = "landedCostVnd", Label = "Giá vốn về kho", Format = "money" },
                    new() { Key = "salePriceVnd", Label = "Giá bán mục tiêu", Format = "money" },
                    new() { Key = "netMarginPct", Label = "Biên ròng %", Format = "pct" },
                    new() { Key = "orderCount", Label = "Số đơn", Format = "number" },
                    new() { Key = "verdict", Label = "Đánh giá", Format = "badge" }
                };

                var rows = skuRows.Skip((clampedPage - 1) * safePageSize).Take(safePageSize)
                    .Select(x => new Dictionary<string, object?>
                    {
                        ["skuCode"] = x.Offer.SkuCode,
                        ["productName"] = x.Offer.ProductName,
                        ["category"] = x.Offer.Category,
                        ["landedCostVnd"] = x.Eval.ActiveLandedCostVnd,
                        ["salePriceVnd"] = x.Offer.TargetSalePriceVnd,
                        ["netMarginPct"] = x.Eval.NetMarginPct,
                        ["orderCount"] = x.OrderCount,
                        ["verdict"] = x.Eval.Verdict
                    }).ToList();

                return new BiDrilldownResult(
                    Metric: metric,
                    Dimension: dimension,
                    Value: string.IsNullOrEmpty(val) ? "Tất cả" : val,
                    Title: $"Drill-down SKU & Biên lợi nhuận ({dimension}: {(string.IsNullOrEmpty(val) ? "Tất cả" : val)})",
                    Subtitle: $"Đối chiếu trực tiếp {total} SKU từ dữ liệu nguồn 1688 & đơn hàng đa kênh.",
                    Summary: new Dictionary<string, object?>
                    {
                        ["totalSkus"] = total,
                        ["winnersCount"] = skuRows.Count(x => x.Eval.Verdict == "NÊN LÀM"),
                        ["avgMarginPct"] = total > 0 ? Math.Round(skuRows.Average(x => x.Eval.NetMarginPct), 1) : 0m,
                        ["totalRevenueVnd"] = skuRows.Sum(x => x.Revenue)
                    },
                    Columns: columns,
                    Rows: rows,
                    Page: clampedPage,
                    PageSize: safePageSize,
                    TotalItems: total,
                    TotalPages: totalPages);
            }
        }

        // Warehouse / Stock drilldown
        if (dimension is "warehouse" or "batch" || metric is "stock")
        {
            var ledgerOverview = await _ledger.GetOverviewAsync(db, null, null, query.SearchQuery, ct);
            var filteredBatches = ledgerOverview.Batches
                .Where(b =>
                    string.IsNullOrWhiteSpace(val) ||
                    b.DestinationWarehouse.Contains(val, StringComparison.OrdinalIgnoreCase) ||
                    b.BatchCode.Contains(val, StringComparison.OrdinalIgnoreCase) ||
                    b.SkuCode.Contains(val, StringComparison.OrdinalIgnoreCase) ||
                    b.Category.Contains(val, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var total = filteredBatches.Count;
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safePageSize));
            var clampedPage = Math.Clamp(safePage, 1, totalPages);

            var columns = new List<ReportColumnDef>
            {
                new() { Key = "batchCode", Label = "Mã Lô", Format = "text" },
                new() { Key = "skuCode", Label = "SKU", Format = "text" },
                new() { Key = "productName", Label = "Tên sản phẩm", Format = "text" },
                new() { Key = "warehouse", Label = "Kho đích", Format = "text" },
                new() { Key = "stockAvailable", Label = "Tồn khả dụng", Format = "number" },
                new() { Key = "netProfitAfterTaxVnd", Label = "Lãi ròng sau thuế", Format = "money" },
                new() { Key = "slaStatus", Label = "Trạng thái SLA", Format = "badge" }
            };

            var rows = filteredBatches.Skip((clampedPage - 1) * safePageSize).Take(safePageSize)
                .Select(b => new Dictionary<string, object?>
                {
                    ["batchCode"] = b.BatchCode,
                    ["skuCode"] = b.SkuCode,
                    ["productName"] = b.ProductName,
                    ["warehouse"] = b.DestinationWarehouse,
                    ["stockAvailable"] = b.StockAvailable,
                    ["netProfitAfterTaxVnd"] = b.Breakdown?.NetProfitAfterTaxVnd ?? 0m,
                    ["slaStatus"] = b.SlaStatus
                }).ToList();

            return new BiDrilldownResult(
                Metric: metric,
                Dimension: dimension,
                Value: string.IsNullOrEmpty(val) ? "Tất cả" : val,
                Title: $"Drill-down Tồn kho & Lô hàng ({dimension}: {(string.IsNullOrEmpty(val) ? "Tất cả" : val)})",
                Subtitle: $"Tổng hợp {total} lô hàng nhập khẩu & tồn kho MiniWMS.",
                Summary: new Dictionary<string, object?>
                {
                    ["totalBatches"] = total,
                    ["totalStockAvailable"] = filteredBatches.Sum(x => x.StockAvailable),
                    ["totalNetProfitAfterTaxVnd"] = filteredBatches.Sum(x => x.Breakdown?.NetProfitAfterTaxVnd ?? 0m)
                },
                Columns: columns,
                Rows: rows,
                Page: clampedPage,
                PageSize: safePageSize,
                TotalItems: total,
                TotalPages: totalPages);
        }

        // KOC dimension drilldown
        if (dimension is "koc" or "creator" || metric is "koc_gmv")
        {
            var kocs = await db.KocCampaigns.AsNoTracking().ToListAsync(ct);
            var filteredKocs = kocs
                .Where(k =>
                    string.IsNullOrWhiteSpace(val) ||
                    PublicPrivacy.Name(k.KocName).Contains(val, StringComparison.OrdinalIgnoreCase) ||
                    k.Platform.Contains(val, StringComparison.OrdinalIgnoreCase) ||
                    k.SkuCode.Contains(val, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(k => k.GmvVnd)
                .ToList();

            var total = filteredKocs.Count;
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safePageSize));
            var clampedPage = Math.Clamp(safePage, 1, totalPages);

            var columns = new List<ReportColumnDef>
            {
                new() { Key = "campaignCode", Label = "Mã Chiến dịch", Format = "text" },
                new() { Key = "kocName", Label = "KOC / Creator", Format = "text" },
                new() { Key = "platform", Label = "Nền tảng", Format = "text" },
                new() { Key = "skuCode", Label = "SKU", Format = "text" },
                new() { Key = "gmvVnd", Label = "GMV", Format = "money" },
                new() { Key = "roiPct", Label = "ROI %", Format = "pct" },
                new() { Key = "status", Label = "Trạng thái", Format = "badge" }
            };

            var rows = filteredKocs.Skip((clampedPage - 1) * safePageSize).Take(safePageSize)
                .Select(k => new Dictionary<string, object?>
                {
                    ["campaignCode"] = k.CampaignCode,
                    ["kocName"] = PublicPrivacy.Name(k.KocName),
                    ["platform"] = k.Platform,
                    ["skuCode"] = k.SkuCode,
                    ["gmvVnd"] = k.GmvVnd,
                    ["roiPct"] = k.RoiPct,
                    ["status"] = k.Status
                }).ToList();

            return new BiDrilldownResult(
                Metric: metric,
                Dimension: dimension,
                Value: string.IsNullOrEmpty(val) ? "Tất cả" : val,
                Title: $"Drill-down Chiến dịch KOC ({dimension}: {(string.IsNullOrEmpty(val) ? "Tất cả" : val)})",
                Subtitle: $"Chi tiết {total} chiến dịch KOC / Affiliate.",
                Summary: new Dictionary<string, object?>
                {
                    ["totalCampaigns"] = total,
                    ["totalGmvVnd"] = filteredKocs.Sum(x => x.GmvVnd),
                    ["totalOrders"] = filteredKocs.Sum(x => x.OrdersGenerated)
                },
                Columns: columns,
                Rows: rows,
                Page: clampedPage,
                PageSize: safePageSize,
                TotalItems: total,
                TotalPages: totalPages);
        }

        // Default: Orders drilldown (channel, carrier, province, status, risk, payment, report, or fallback)
        var allOrders = await db.DropshipOrders.AsNoTracking().OrderByDescending(o => o.CreatedAtUtc).ToListAsync(ct);
        var matchedOrders = allOrders.Where(o =>
        {
            if (!string.IsNullOrWhiteSpace(query.Channel) && query.Channel != "Tất cả" &&
                !o.Channel.Contains(query.Channel, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrWhiteSpace(query.SearchQuery) &&
                !o.OrderCode.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) &&
                !PublicPrivacy.Name(o.CustomerName).Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) &&
                !o.SkuCode.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase) &&
                !o.ProductName.Contains(query.SearchQuery, StringComparison.OrdinalIgnoreCase))
                return false;

            if (metric == "cod_return" && string.IsNullOrWhiteSpace(val))
                return o.Status == "Hoàn COD" || o.RiskScore > 60;

            if (string.IsNullOrWhiteSpace(val)) return true;

            return dimension switch
            {
                "channel" => o.Channel.Contains(val, StringComparison.OrdinalIgnoreCase),
                "carrier" => o.CarrierName.Contains(val, StringComparison.OrdinalIgnoreCase),
                "province" => o.Province.Contains(val, StringComparison.OrdinalIgnoreCase),
                "status" => o.Status.Contains(val, StringComparison.OrdinalIgnoreCase),
                "risk" => o.RiskLevel.Contains(val, StringComparison.OrdinalIgnoreCase),
                "payment" => o.PaymentMethod.Contains(val, StringComparison.OrdinalIgnoreCase),
                _ => o.Channel.Contains(val, StringComparison.OrdinalIgnoreCase)
                     || o.CarrierName.Contains(val, StringComparison.OrdinalIgnoreCase)
                     || o.Province.Contains(val, StringComparison.OrdinalIgnoreCase)
                     || o.SkuCode.Contains(val, StringComparison.OrdinalIgnoreCase)
                     || o.Status.Contains(val, StringComparison.OrdinalIgnoreCase)
            };
        }).ToList();

        var ordTotal = matchedOrders.Count;
        var ordPages = Math.Max(1, (int)Math.Ceiling(ordTotal / (double)safePageSize));
        var ordPage = Math.Clamp(safePage, 1, ordPages);

        var ordColumns = new List<ReportColumnDef>
        {
            new() { Key = "orderCode", Label = "Mã Đơn", Format = "text" },
            new() { Key = "channel", Label = "Kênh", Format = "text" },
            new() { Key = "customerName", Label = "Khách hàng", Format = "text" },
            new() { Key = "province", Label = "Tỉnh/Thành", Format = "text" },
            new() { Key = "skuCode", Label = "SKU", Format = "text" },
            new() { Key = "carrierName", Label = "ĐVVC", Format = "text" },
            new() { Key = "totalValueVnd", Label = "Giá trị đơn", Format = "money" },
            new() { Key = "netProfitVnd", Label = "Lãi ròng", Format = "money" },
            new() { Key = "riskScore", Label = "Điểm COD", Format = "number" },
            new() { Key = "status", Label = "Trạng thái", Format = "badge" }
        };

        var ordRows = matchedOrders.Skip((ordPage - 1) * safePageSize).Take(safePageSize)
            .Select(o => new Dictionary<string, object?>
            {
                ["orderCode"] = o.OrderCode,
                ["channel"] = o.Channel,
                ["customerName"] = PublicPrivacy.Name(o.CustomerName),
                ["province"] = o.Province,
                ["skuCode"] = o.SkuCode,
                ["carrierName"] = o.CarrierName,
                ["totalValueVnd"] = o.TotalValueVnd,
                ["netProfitVnd"] = o.NetProfitVnd,
                ["riskScore"] = o.RiskScore,
                ["status"] = o.Status
            }).ToList();

        var codCount = matchedOrders.Count(o => o.PaymentMethod == "COD");
        var codReturned = matchedOrders.Count(o => o.Status == "Hoàn COD");

        return new BiDrilldownResult(
            Metric: metric,
            Dimension: dimension,
            Value: string.IsNullOrEmpty(val) ? "Tất cả" : val,
            Title: $"Drill-down Đơn hàng ({dimension}: {(string.IsNullOrEmpty(val) ? "Tất cả" : val)})",
            Subtitle: $"Truy xuất trực tiếp {ordTotal} đơn hàng từ AppDbContext.",
            Summary: new Dictionary<string, object?>
            {
                ["totalOrders"] = ordTotal,
                ["totalValueVnd"] = matchedOrders.Sum(x => x.TotalValueVnd),
                ["totalNetProfitVnd"] = matchedOrders.Sum(x => x.NetProfitVnd),
                ["codReturnRatePct"] = codCount > 0 ? Math.Round(codReturned * 100m / codCount, 1) : 0m
            },
            Columns: ordColumns,
            Rows: ordRows,
            Page: ordPage,
            PageSize: safePageSize,
            TotalItems: ordTotal,
            TotalPages: ordPages);
    }

    public async Task<(SharedSnapshot Snapshot, PublicSnapshotToken Token)> CreateSnapshotAsync(
        AppDbContext db,
        string title,
        string reportKey,
        string? channel,
        string? category,
        string? searchQuery,
        int expiresInHours,
        string createdBy,
        DateTime? explicitExpiresAtUtc = null,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var safeHours = Math.Clamp(expiresInHours <= 0 ? 72 : expiresInHours, 1, 720);
        var expiresAtUtc = explicitExpiresAtUtc.HasValue
            ? DateTime.SpecifyKind(explicitExpiresAtUtc.Value, DateTimeKind.Utc)
            : now.AddHours(safeHours);

        var canonicalKey = _reports.ResolveCanonicalKey(reportKey) ?? "revenue-pnl";
        var report = await _reports.BuildReportAsync(
            db,
            canonicalKey,
            new BiReportFilter
            {
                Channel = string.IsNullOrWhiteSpace(channel) || channel == "Tất cả" ? null : channel,
                Category = string.IsNullOrWhiteSpace(category) || category == "Tất cả" ? null : category,
                Query = searchQuery,
                Page = 1,
                PageSize = 25
            },
            ct);

        var snapCode = $"SNAP-{now:yyMMddHHmm}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var filtersObj = new { channel = channel ?? "Tất cả", category = category ?? "Tất cả", q = searchQuery ?? string.Empty };
        var summaryObj = new
        {
            reportTitle = report?.Title ?? title,
            kpis = report?.Kpis ?? new List<ReportKpiDto>(),
            totalItems = report?.TotalItems ?? 0
        };
        var payloadObj = new
        {
            columns = report?.Columns ?? new List<ReportColumnDef>(),
            rows = report?.Rows ?? new List<Dictionary<string, object?>>(),
            chartSeries = report?.ChartSeries ?? new List<ReportChartPointDto>()
        };

        var entity = new SharedSnapshot
        {
            SnapshotCode = snapCode,
            Title = string.IsNullOrWhiteSpace(title) ? (report?.Title ?? "Ảnh chụp Báo cáo BI") : title.Trim(),
            ReportKey = canonicalKey,
            FiltersJson = JsonSerializer.Serialize(filtersObj, JsonOpts),
            SummaryJson = JsonSerializer.Serialize(summaryObj, JsonOpts),
            PayloadJson = JsonSerializer.Serialize(payloadObj, JsonOpts),
            CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? "Chủ Shop Public" : createdBy.Trim(),
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = now,
            ViewCount = 0,
            IsRevoked = false
        };

        db.SharedSnapshots.Add(entity);
        await db.SaveChangesAsync(ct);

        var token = PublicSnapshotToken.Create(snapCode, expiresAtUtc, ResolveHmacSecret());
        return (entity, token);
    }

    public async Task<SnapshotVerifyResult> ResolveSnapshotAsync(
        AppDbContext db,
        string token,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        if (!PublicSnapshotToken.TryParseAndVerify(token, ResolveHmacSecret(), now, out var parsed, out var reason))
        {
            if (reason == "EXPIRED")
            {
                return new SnapshotVerifyResult(false, "SNAPSHOT_EXPIRED", "Liên kết snapshot báo cáo đã hết hạn.", null);
            }
            return new SnapshotVerifyResult(false, "SNAPSHOT_INVALID_TOKEN", "Chữ ký HMAC của snapshot không hợp lệ hoặc đã bị sửa đổi.", null);
        }

        var entity = await db.SharedSnapshots
            .FirstOrDefaultAsync(x => x.SnapshotCode == parsed!.SnapshotCode, ct);

        if (entity == null)
        {
            return new SnapshotVerifyResult(false, "SNAPSHOT_NOT_FOUND", "Không tìm thấy dữ liệu snapshot tương ứng.", null);
        }

        if (entity.IsRevoked)
        {
            return new SnapshotVerifyResult(false, "SNAPSHOT_REVOKED", "Snapshot này đã bị thu hồi quyền chia sẻ.", null);
        }

        if (entity.ExpiresAtUtc <= now)
        {
            return new SnapshotVerifyResult(false, "SNAPSHOT_EXPIRED", "Liên kết snapshot báo cáo đã hết hạn.", null);
        }

        entity.ViewCount += 1;
        await db.SaveChangesAsync(ct);

        return new SnapshotVerifyResult(true, string.Empty, "OK", entity, ReadOnly: true);
    }

    public void LogEvaluationError(Exception ex)
    {
        _logger.LogWarning(ex, "Chu kỳ đánh giá BI Pulse / Threshold Alert gặp lỗi tạm thời.");
    }
}
