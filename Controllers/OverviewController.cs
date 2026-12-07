using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Trung tâm điều hành tổng hợp (Command Center Overview) trả về KPI toàn bộ phân hệ DropshipOpsVN.
/// </summary>
[ApiController]
[Route("api/v1/overview")]
public class OverviewController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ISourcingCalculatorService _calc;
    private readonly LiveFxRateService _fxService;
    private readonly IShipmentLedgerService _ledger;
    private readonly DatabaseReadyState _readyState;

    public OverviewController(
        AppDbContext db,
        ISourcingCalculatorService calc,
        LiveFxRateService fxService,
        IShipmentLedgerService ledger,
        DatabaseReadyState readyState)
    {
        _db = db;
        _calc = calc;
        _fxService = fxService;
        _ledger = ledger;
        _readyState = readyState;
    }

    [HttpGet]
    public async Task<IActionResult> GetOverview(CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                lastError = _readyState.LastError
            });
        }

        var liveFx = await _fxService.GetLiveFxAsync(false, ct);
        var evalOpts = _calc.NormalizeOptions(liveFx.CnyToVnd, "retail", "tiktok_affiliate", 15m);

        var offers = await _db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var evaluatedOffers = offers.Select(o => _calc.Evaluate(o, evalOpts)).ToList();
        var winnersCount = evaluatedOffers.Count(x => x.Verdict == "NÊN LÀM");
        var trapsCount = evaluatedOffers.Count(x => x.Verdict == "LOẠI");

        var workflows = await _db.DropshipWorkflows.AsNoTracking().ToListAsync(ct);
        var orders = await _db.DropshipOrders.AsNoTracking().ToListAsync(ct);
        var kocList = await _db.KocCampaigns.AsNoTracking().ToListAsync(ct);
        var tickets = await _db.AfterSalesTickets.AsNoTracking().ToListAsync(ct);
        var ledgerOverview = await _ledger.GetOverviewAsync(_db, null, null, null, ct);

        var marketAlerts = await _db.MarketTrendAlerts
            .AsNoTracking()
            .OrderByDescending(x => x.PublishedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(5)
            .ToListAsync(ct);

        var latestScan = await _db.MarketScanLogs
            .AsNoTracking()
            .OrderByDescending(x => x.ScannedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);

        var lowStockAlerts = ledgerOverview.Batches
            .Where(b => b.CurrentStage >= 4 && b.StockAvailable <= 60)
            .OrderBy(b => b.StockAvailable)
            .Select(b => new
            {
                b.Id,
                b.BatchCode,
                b.SkuCode,
                b.ProductName,
                b.StockAvailable,
                b.DestinationWarehouse,
                b.SlaStatus
            })
            .ToList();

        var pendingOrders = orders.Count(o => o.Status is "Mới tạo" or "Chờ xác nhận ZNS");
        var codHighRiskOrders = orders.Count(o => o.RiskScore > 60 && o.Status != "Giao thành công");
        var returnedOrders = orders.Count(o => o.Status == "Hoàn COD");
        var codOrders = orders.Count(o => o.PaymentMethod == "COD");
        var orderRevenue = orders.Where(o => o.Status != "Hoàn COD").Sum(o => o.TotalValueVnd);
        var orderNetProfit = orders.Sum(o => o.NetProfitVnd);

        var openTickets = tickets.Count(t => t.Status != "Đã hoàn tất");
        var resolvedWithHours = tickets.Where(t => t.Status == "Đã hoàn tất" && t.ResolutionHours > 0).ToList();
        var avgResHours = resolvedWithHours.Count > 0
            ? Math.Round((decimal)resolvedWithHours.Average(t => t.ResolutionHours), 1, MidpointRounding.AwayFromZero)
            : 0m;

        return Ok(new
        {
            warmingUp = false,
            service = "DropshipOpsVN",
            sourcing = new
            {
                totalSkus = evaluatedOffers.Count,
                winnersCount,
                comboCount = evaluatedOffers.Count(x => x.Verdict == "COMBO / GOM LÔ"),
                trapsCount,
                avgWinnerMarginPct = winnersCount > 0
                    ? Math.Round(evaluatedOffers.Where(x => x.Verdict == "NÊN LÀM").Average(x => x.NetMarginPct), 1, MidpointRounding.AwayFromZero)
                    : 0m,
                liveFx,
                lastScanAtUtc = latestScan?.ScannedAtUtc
            },
            workflows = new
            {
                totalWorkflows = workflows.Count,
                activeWorkflows = workflows.Count(w => w.IsActive),
                totalRuns = workflows.Sum(w => w.TotalRuns)
            },
            orders = new
            {
                totalOrders = orders.Count,
                pendingOrders,
                codHighRiskOrders,
                codOrders,
                vietQrOrders = orders.Count(o => o.PaymentMethod == "VietQR"),
                returnedOrders,
                codReturnRatePct = codOrders > 0
                    ? Math.Round((returnedOrders * 100m) / codOrders, 1, MidpointRounding.AwayFromZero)
                    : 0m,
                totalRevenueVnd = orderRevenue,
                totalNetProfitVnd = orderNetProfit
            },
            warehouse = new
            {
                totalStockAvailable = ledgerOverview.TotalStockAvailable,
                lowStockAlertsCount = lowStockAlerts.Count,
                lowStockAlerts
            },
            koc = new
            {
                totalCampaigns = kocList.Count,
                activeCampaigns = kocList.Count(k => k.Status != "Đã đối soát"),
                totalGmvVnd = kocList.Sum(k => k.GmvVnd),
                totalAffiliateTax7PctVnd = kocList.Sum(k => k.AffiliateTax7PctVnd),
                totalBookingPit10PctVnd = kocList.Sum(k => k.BookingPit10PctVnd),
                totalNetPayoutVnd = kocList.Sum(k => k.NetPayoutToKocVnd)
            },
            afterSales = new
            {
                totalTickets = tickets.Count,
                openTickets,
                resolvedTickets = tickets.Count - openTickets,
                avgResolutionHours = avgResHours,
                totalClaimVnd = tickets.Sum(t => t.RefundOrClaimVnd)
            },
            ledger = new
            {
                totalBatches = ledgerOverview.TotalBatches,
                inTransitCount = ledgerOverview.InTransitCount,
                customsCount = ledgerOverview.CustomsCount,
                completedCount = ledgerOverview.CompletedCount,
                totalLandedCapitalVnd = ledgerOverview.TotalLandedCapitalVnd,
                totalCoFormESavingsVnd = ledgerOverview.TotalCoFormESavingsVnd,
                totalNetProfitAfterTaxVnd = ledgerOverview.TotalNetProfitAfterTaxVnd
            },
            marketAlerts
        });
    }
}
