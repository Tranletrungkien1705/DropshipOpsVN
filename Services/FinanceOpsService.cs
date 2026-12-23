using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>
/// Wave 4: Niêm yết đa sàn &amp; Margin Guard, Đối soát 3 chiều, Dòng tiền 6 Hũ + Runway 30 ngày, Tự động TT78 &amp; 04/SS-HĐĐT.
/// </summary>
public sealed class FinanceOpsService
{
    private readonly Tt78HiloXmlService _tt78Xml;

    public FinanceOpsService(Tt78HiloXmlService tt78Xml)
    {
        _tt78Xml = tt78Xml;
    }

    public async Task<object> GetListingsAndMarginGuardAsync(AppDbContext db, string? zone, string? channel, string? q, CancellationToken ct)
    {
        var all = (await db.ChannelListings.AsNoTracking().ToListAsync(ct))
            .OrderBy(x => x.ProjectedNetMarginPct)
            .ThenBy(x => x.Id)
            .ToList();
        var alerts = await db.MarginGuardAlerts.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

        IEnumerable<ChannelListing> filtered = all;
        if (!string.IsNullOrWhiteSpace(zone) && zone != "Tất cả")
        {
            filtered = filtered.Where(x => string.Equals(x.GuardZone, zone.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(channel) && channel != "Tất cả")
        {
            filtered = filtered.Where(x => string.Equals(x.ChannelName, channel.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(x =>
                x.SkuCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ListingCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ChannelTitle.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return new
        {
            summary = new
            {
                totalListings = all.Count,
                greenCount = all.Count(x => x.GuardZone == "GREEN"),
                yellowCount = all.Count(x => x.GuardZone == "YELLOW"),
                redCount = all.Count(x => x.GuardZone == "RED"),
                adsPausedCount = all.Count(x => x.AdsPaused),
                comboAppliedCount = all.Count(x => x.ComboApplied),
                openAlertsCount = alerts.Count(a => a.Status == "OPEN")
            },
            listings = filtered.ToList(),
            alerts
        };
    }

    public async Task<ChannelListing> UpsertChannelListingAsync(AppDbContext db, UpsertChannelListingRequest req, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sku = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == sku, ct);
        var existing = !string.IsNullOrWhiteSpace(req.ListingCode)
            ? await db.ChannelListings.FirstOrDefaultAsync(x => x.ListingCode == req.ListingCode.Trim().ToUpperInvariant(), ct)
            : null;

        var code = existing?.ListingCode ?? $"LST-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var built = DeepOpsSeeder.BuildListing(
            code,
            sku,
            !string.IsNullOrWhiteSpace(req.ProductName) ? req.ProductName.Trim() : (offer?.ProductName ?? sku),
            string.IsNullOrWhiteSpace(req.ChannelName) ? "TikTok Shop" : req.ChannelName.Trim(),
            string.IsNullOrWhiteSpace(req.StoreName) ? "DropshipOps Official" : req.StoreName.Trim(),
            string.IsNullOrWhiteSpace(req.ChannelTitle) ? (offer?.ProductName ?? sku) : req.ChannelTitle.Trim(),
            req.AvailableStock,
            req.StockBufferQty,
            req.SalePriceVnd > 0m ? req.SalePriceVnd : (offer?.TargetSalePriceVnd ?? 299000m),
            req.LandedCostVnd > 0m ? req.LandedCostVnd : 120000m,
            req.PlatformFeePct > 0m ? req.PlatformFeePct : 10.5m,
            req.AdsCpaVnd,
            req.AdsPaused,
            req.ComboApplied,
            now);

        if (existing == null)
        {
            db.ChannelListings.Add(built);
            await db.SaveChangesAsync(ct);
            return built;
        }

        existing.ProductName = built.ProductName;
        existing.ChannelName = built.ChannelName;
        existing.StoreName = built.StoreName;
        existing.ChannelTitle = built.ChannelTitle;
        existing.AvailableStock = built.AvailableStock;
        existing.StockBufferQty = built.StockBufferQty;
        existing.PushableStock = built.PushableStock;
        existing.SalePriceVnd = built.SalePriceVnd;
        existing.LandedCostVnd = built.LandedCostVnd;
        existing.PlatformFeePct = built.PlatformFeePct;
        existing.AdsCpaVnd = built.AdsCpaVnd;
        existing.ProjectedNetProfitVnd = built.ProjectedNetProfitVnd;
        existing.ProjectedNetMarginPct = built.ProjectedNetMarginPct;
        existing.GuardZone = built.GuardZone;
        existing.AdsPaused = built.AdsPaused;
        existing.ComboApplied = built.ComboApplied;
        existing.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<object> RecalculateMarginGuardAsync(AppDbContext db, RecalcMarginGuardRequest req, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var listings = await db.ChannelListings.ToListAsync(ct);
        var fxMultiplier = req.CnyRateShockPct != 0m ? 1m + (req.CnyRateShockPct / 100m) : 1m;
        var feeAdd = req.ExtraPlatformFeePct;

        var openAlerts = await db.MarginGuardAlerts.Where(a => a.Status == "OPEN").ToListAsync(ct);
        db.MarginGuardAlerts.RemoveRange(openAlerts);

        var yellowCount = 0;
        var redCount = 0;

        foreach (var l in listings)
        {
            // Giá vốn và phí sàn gốc giữ nguyên: kịch bản chỉ đổi lãi dự kiến, chạy lại không cộng dồn.
            var landedCost = Math.Round(l.LandedCostVnd * fxMultiplier, 0, MidpointRounding.AwayFromZero);
            var platformFee = Math.Max(0m, l.PlatformFeePct + feeAdd);
            var recalculated = DeepOpsSeeder.BuildListing(
                l.ListingCode, l.SkuCode, l.ProductName, l.ChannelName, l.StoreName, l.ChannelTitle,
                l.AvailableStock, l.StockBufferQty, l.SalePriceVnd, landedCost,
                platformFee, l.AdsCpaVnd, l.AdsPaused, l.ComboApplied, now);

            l.PushableStock = recalculated.PushableStock;
            l.ProjectedNetProfitVnd = recalculated.ProjectedNetProfitVnd;
            l.ProjectedNetMarginPct = recalculated.ProjectedNetMarginPct;
            l.GuardZone = recalculated.GuardZone;
            l.UpdatedAtUtc = now;

            if (l.GuardZone is "YELLOW" or "RED")
            {
                if (l.GuardZone == "RED") redCount++;
                else yellowCount++;

                db.MarginGuardAlerts.Add(new MarginGuardAlert
                {
                    ListingCode = l.ListingCode,
                    SkuCode = l.SkuCode,
                    ChannelName = l.ChannelName,
                    Severity = l.GuardZone,
                    TriggerReason = $"Quét Margin Guard: Biên ròng {l.ProjectedNetMarginPct:0.0}% (FX {req.CnyRateShockPct:+0.0;-0.0;0}%, Phí {feeAdd:+0.0;-0.0;0}%)",
                    CurrentMarginPct = l.ProjectedNetMarginPct,
                    CurrentProfitVnd = l.ProjectedNetProfitVnd,
                    SuggestedAction = l.GuardZone == "RED"
                        ? "Áp Combo B2B cứu Bẫy Đỏ hoặc Tạm dừng Ads"
                        : "Tăng giá bán +6% hoặc cắt Voucher đồng tài trợ",
                    Status = "OPEN",
                    CreatedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
        return new { recalculated = listings.Count, yellowCount, redCount };
    }

    public async Task<(bool Ok, string? Error, object? Result)> ApplyMarginGuardActionAsync(
        AppDbContext db,
        int alertId,
        string actionType,
        CancellationToken ct)
    {
        var alert = await db.MarginGuardAlerts.FirstOrDefaultAsync(x => x.Id == alertId, ct);
        if (alert == null) return (false, $"Không tìm thấy cảnh báo Margin Guard #{alertId}.", null);
        if (alert.Status != "OPEN") return (false, $"Cảnh báo #{alertId} đã được xử lý.", null);

        var listing = await db.ChannelListings.FirstOrDefaultAsync(x => x.ListingCode == alert.ListingCode, ct);
        if (listing == null) return (false, $"Không tìm thấy listing '{alert.ListingCode}'.", null);

        var now = DateTime.UtcNow;
        var normAction = actionType.Trim().ToUpperInvariant();
        if (normAction.Contains("COMBO"))
        {
            if (listing.ComboApplied) return (false, $"Listing '{listing.ListingCode}' đã áp combo rồi.", null);
            listing.ComboApplied = true;
            listing.SalePriceVnd = Math.Max(249000m, listing.SalePriceVnd * 3m);
            listing.LandedCostVnd = Math.Round(listing.LandedCostVnd * 2.15m, 0);
            listing.PlatformFeePct = Math.Min(listing.PlatformFeePct, 6.0m);
            listing.AdsCpaVnd = Math.Round(listing.AdsCpaVnd * 0.7m, 0);
            alert.ResolutionAction = "Áp Combo B2B cứu Bẫy Đỏ";
        }
        else if (normAction.Contains("PAUSE") || normAction.Contains("ADS"))
        {
            listing.AdsPaused = true;
            alert.ResolutionAction = "Tạm dừng Ads";
        }
        else
        {
            listing.SalePriceVnd = Math.Round(listing.SalePriceVnd * 1.08m, 0);
            alert.ResolutionAction = "Tăng giá bán +8%";
        }

        var rebuilt = DeepOpsSeeder.BuildListing(
            listing.ListingCode, listing.SkuCode, listing.ProductName, listing.ChannelName, listing.StoreName,
            listing.ChannelTitle, listing.AvailableStock, listing.StockBufferQty, listing.SalePriceVnd,
            listing.LandedCostVnd, listing.PlatformFeePct, listing.AdsCpaVnd, listing.AdsPaused, listing.ComboApplied, now);

        listing.ProjectedNetProfitVnd = rebuilt.ProjectedNetProfitVnd;
        listing.ProjectedNetMarginPct = rebuilt.ProjectedNetMarginPct;
        listing.GuardZone = rebuilt.GuardZone;
        listing.UpdatedAtUtc = now;

        alert.CurrentMarginPct = listing.ProjectedNetMarginPct;
        alert.CurrentProfitVnd = listing.ProjectedNetProfitVnd;
        alert.Status = "RESOLVED";

        await db.SaveChangesAsync(ct);
        return (true, null, new { alert, listing });
    }

    public async Task<object> GetReconciliationWorkspaceAsync(AppDbContext db, string? status, CancellationToken ct)
    {
        var batches = await db.SettlementBatches.AsNoTracking().OrderByDescending(x => x.SettledAtUtc).ToListAsync(ct);
        var disputes = await db.CarrierDisputeTickets.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);

        IEnumerable<SettlementBatch> filtered = batches;
        if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
        {
            filtered = filtered.Where(x => string.Equals(x.ReconcileStatus, status.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return new
        {
            summary = new
            {
                totalBatches = batches.Count,
                matchedCount = batches.Count(x => x.ReconcileStatus == "MATCHED"),
                weightPenaltyCount = batches.Count(x => x.ReconcileStatus == "WEIGHT_OVERCHARGE"),
                uncreditedCodCount = batches.Count(x => x.ReconcileStatus == "UNCREDITED_ESCROW"),
                totalDiscrepancyVnd = batches.Sum(x => x.DiscrepancyVnd),
                totalWeightPenaltyVnd = batches.Sum(x => x.WeightPenaltyVnd),
                openDisputes = disputes.Count(d => d.Status is "OPEN" or "SUBMITTED")
            },
            batches = filtered.ToList(),
            disputes
        };
    }

    public async Task<object> Run3WayReconciliationAsync(AppDbContext db, CancellationToken ct)
    {
        var batches = await db.SettlementBatches.ToListAsync(ct);
        var now = DateTime.UtcNow;
        var alertsCreated = 0;

        foreach (var b in batches)
        {
            b.DiscrepancyVnd = b.BankCreditedVnd - b.ExpectedNetPayoutVnd;
            if (b.BilledWeightKg > b.ExpectedWeightKg * 1.15m && b.WeightPenaltyVnd <= 0m)
            {
                b.WeightPenaltyVnd = Math.Round((b.BilledWeightKg - b.ExpectedWeightKg) * 25000m, 0);
                b.ReconcileStatus = "WEIGHT_OVERCHARGE";
            }
            else if (b.BankCreditedVnd == 0m && b.ExpectedNetPayoutVnd > 0m)
            {
                b.ReconcileStatus = "UNCREDITED_ESCROW";
            }
            else if (Math.Abs(b.DiscrepancyVnd) > 5000m && b.ReconcileStatus == "MATCHED")
            {
                b.ReconcileStatus = "FEE_VARIANCE";
            }

            if (b.ReconcileStatus != "MATCHED")
            {
                var alertCode = $"EX-REC-{b.BatchCode}";
                if (!await db.ExceptionInboxItems.AnyAsync(x => x.AlertCode == alertCode, ct))
                {
                    db.ExceptionInboxItems.Add(new ExceptionInboxItem
                    {
                        AlertCode = alertCode,
                        Category = "RECONCILE",
                        Severity = "HIGH",
                        Title = $"Lệch đối soát {b.BatchCode} ({b.ChannelOrCarrier}): {b.DiscrepancyVnd:N0}đ",
                        Detail = $"Trạng thái {b.ReconcileStatus} · Cân nặng {b.ExpectedWeightKg:0.00}kg vs ĐVVC {b.BilledWeightKg:0.00}kg.",
                        RelatedCode = b.BatchCode,
                        SuggestedAction = "Mở Carrier Dispute Ticket",
                        Status = "OPEN",
                        CreatedAtUtc = now
                    });
                    alertsCreated++;
                }
            }
        }

        await db.SaveChangesAsync(ct);
        return new { checkedCount = batches.Count, discrepancyCount = batches.Count(x => x.ReconcileStatus != "MATCHED"), alertsCreated };
    }

    public async Task<(bool Ok, string? Error, CarrierDisputeTicket? Result)> CreateDisputeFromBatchAsync(
        AppDbContext db,
        int batchId,
        CancellationToken ct)
    {
        var batch = await db.SettlementBatches.FirstOrDefaultAsync(x => x.Id == batchId, ct);
        if (batch == null) return (false, $"Không tìm thấy phiên đối soát #{batchId}.", null);
        if (await db.CarrierDisputeTickets.AnyAsync(x => x.SettlementBatchCode == batch.BatchCode && (x.Status == "OPEN" || x.Status == "SUBMITTED"), ct))
        {
            return (false, $"Phiên {batch.BatchCode} đang có khiếu nại chưa đóng.", null);
        }

        var now = DateTime.UtcNow;
        var claim = Math.Max(batch.WeightPenaltyVnd, Math.Abs(batch.DiscrepancyVnd));
        var ticket = new CarrierDisputeTicket
        {
            DisputeCode = $"DSP-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            SettlementBatchCode = batch.BatchCode,
            ChannelOrCarrier = batch.ChannelOrCarrier,
            OrderCode = batch.OrderCode,
            DisputeType = batch.ReconcileStatus == "MATCHED" ? "GENERAL_CHECK" : batch.ReconcileStatus,
            ClaimAmountVnd = claim,
            EvidenceSummary = $"Đối soát 3 bên {batch.BatchCode}: Kỳ vọng {batch.ExpectedNetPayoutVnd:N0}đ, Bank về {batch.BankCreditedVnd:N0}đ, Cân nặng {batch.ExpectedWeightKg:0.00}kg vs {batch.BilledWeightKg:0.00}kg.",
            Status = "OPEN",
            CreatedAtUtc = now
        };
        batch.ReconcileStatus = "DISPUTED";
        db.CarrierDisputeTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return (true, null, ticket);
    }

    public async Task<(bool Ok, string? Error, CarrierDisputeTicket? Result)> UpdateDisputeStatusAsync(
        AppDbContext db,
        int id,
        string status,
        CancellationToken ct)
    {
        var ticket = await db.CarrierDisputeTickets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (ticket == null) return (false, $"Không tìm thấy khiếu nại #{id}.", null);
        ticket.Status = status.Trim().ToUpperInvariant();
        await db.SaveChangesAsync(ct);
        return (true, null, ticket);
    }

    public async Task<object> GetCashflow6JarsAsync(AppDbContext db, CancellationToken ct)
    {
        var settlements = await db.SettlementBatches.AsNoTracking().ToListAsync(ct);
        var rescueOrders = await db.CodRescueTasks.AsNoTracking().ToListAsync(ct);
        var pos = await db.PurchaseOrders.AsNoTracking().ToListAsync(ct);
        var rmbPaid = await db.RmbPaymentLedgers.AsNoTracking().ToListAsync(ct);
        var kocs = await db.KocCampaigns.AsNoTracking().ToListAsync(ct);
        var invoices = await db.EInvoiceDocuments.AsNoTracking().ToListAsync(ct);

        // shortcut: chưa có chỗ nhập số dư đầu kỳ nên đây là dòng tiền ròng đã ghi nhận; thêm khi có màn nhập số dư.
        var bankCash = settlements.Sum(s => s.BankCreditedVnd) - rmbPaid.Sum(r => r.AmountCny * r.LockedRateVnd + r.ServiceFeeVnd);
        var pendingPlatform = rescueOrders
            .Where(o => o.OrderState is "Delivered" or "InTransit" && o.Channel is "TikTok Shop" or "Shopee" or "Lazada")
            .Sum(o => o.TotalValueVnd * 0.86m)
            + settlements.Where(s => s.SourceType == "PLATFORM" && s.BankCreditedVnd == 0m).Sum(s => s.ExpectedNetPayoutVnd);

        var pendingCod = rescueOrders
            .Where(o => o.OrderState is "InTransit" or "DeliveryRescue" or "Attempt1" or "Attempt3" && o.Channel is "Facebook Ads" or "Zalo OA")
            .Sum(o => o.TotalValueVnd * 0.92m)
            + settlements.Where(s => s.SourceType == "CARRIER_COD" && s.BankCreditedVnd == 0m).Sum(s => s.ExpectedNetPayoutVnd);

        var totalPoVnd = pos.Where(p => p.Status != "Completed").Sum(p => p.TotalCny * p.LockedRateVnd);
        var openPoCodes = pos.Where(p => p.Status != "Completed").Select(p => p.PoCode).ToHashSet();
        var totalPaidVnd = rmbPaid.Where(r => openPoCodes.Contains(r.PoCode)).Sum(r => r.AmountCny * r.LockedRateVnd);
        var rmbPayable1688 = Math.Max(0m, totalPoVnd - totalPaidVnd);

        var kocPayable = kocs.Where(k => k.Status != "Đã thanh toán").Sum(k => k.NetPayoutToKocVnd);

        var taxReserve = invoices.Where(i => i.XmlType == "TT78_ORIGINAL").Sum(i => i.VatAmountVnd)
            + kocs.Sum(k => k.AffiliateTax7PctVnd + k.BookingPit10PctVnd);

        var jars = new[]
        {
            new { code = "CASH_BANK", name = "1. Cash-in-Bank (TK 111/112)", amountVnd = Math.Round(bankCash, 0), nature = "Đã về ngân hàng trừ đã trả xưởng, chưa gồm số dư đầu kỳ", tone = "ok" },
            new { code = "PENDING_PLATFORM", name = "2. Pending-Platform (Ví Sàn T+7)", amountVnd = Math.Round(pendingPlatform, 0), nature = "Chờ hết cửa sổ đổi trả", tone = "info" },
            new { code = "PENDING_COD", name = "3. Pending-COD (ĐVVC thu hộ)", amountVnd = Math.Round(pendingCod, 0), nature = "Chờ đối soát chuyển khoản", tone = "info" },
            new { code = "RMB_PAYABLE_1688", name = "4. RMB-Payable-1688 (Công nợ xưởng)", amountVnd = Math.Round(rmbPayable1688, 0), nature = "Phải trả 70% PO / Alipay", tone = "warn" },
            new { code = "KOC_PAYABLE", name = "5. KOC-Payable (Hoa hồng & Booking)", amountVnd = Math.Round(kocPayable, 0), nature = "Chờ chốt Net GMV cuối kỳ", tone = "warn" },
            new { code = "TAX_RESERVE_2026", name = "6. Tax-Reserve-2026 (VAT + TNCN/TNDN)", amountVnd = Math.Round(taxReserve, 0), nature = "Quỹ thuế không được tiêu nhầm", tone = "danger" }
        };

        var runwayDays = new List<object>();
        var runningBalance = bankCash;
        var dailyInflow = Math.Round((pendingPlatform + pendingCod) / 14m, 0);
        var dailyOutflow = Math.Round((rmbPayable1688 + kocPayable + taxReserve + 30_000_000m) / 30m, 0);

        for (var day = 1; day <= 30; day++)
        {
            var inflow = day <= 14 ? dailyInflow : Math.Round(dailyInflow * 0.75m, 0);
            var outflow = day % 10 == 0 ? dailyOutflow + Math.Round(rmbPayable1688 * 0.3m, 0) : dailyOutflow;
            runningBalance = runningBalance + inflow - outflow;
            runwayDays.Add(new
            {
                day,
                dateLabel = DateTime.UtcNow.AddDays(day).ToString("dd/MM"),
                inflowVnd = inflow,
                outflowVnd = outflow,
                projectedFreeCashVnd = Math.Round(runningBalance, 0)
            });
        }

        var netWorkingCapital = bankCash + pendingPlatform + pendingCod - rmbPayable1688 - kocPayable - taxReserve;

        return new
        {
            summary = new
            {
                cashInBankVnd = Math.Round(bankCash, 0),
                pendingPlatformVnd = Math.Round(pendingPlatform, 0),
                pendingCodVnd = Math.Round(pendingCod, 0),
                rmbPayable1688Vnd = Math.Round(rmbPayable1688, 0),
                kocPayableVnd = Math.Round(kocPayable, 0),
                taxReserve2026Vnd = Math.Round(taxReserve, 0),
                netWorkingCapitalVnd = Math.Round(netWorkingCapital, 0),
                minRunwayBalanceVnd = runwayDays.Min(x => (decimal)((dynamic)x).projectedFreeCashVnd),
                runwayAlert = runwayDays.Any(x => (decimal)((dynamic)x).projectedFreeCashVnd < 0m)
            },
            jars,
            runway30Days = runwayDays
        };
    }

    public async Task<object> GetTt78QueueAsync(AppDbContext db, CancellationToken ct)
    {
        var docs = await db.EInvoiceDocuments.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        return new
        {
            summary = new
            {
                totalDocuments = docs.Count,
                draftReadyCount = docs.Count(d => d.Status == "DRAFT_READY"),
                issuedCount = docs.Count(d => d.Status == "ISSUED_HILO"),
                adjusted04SsCount = docs.Count(d => d.XmlType == "TT78_04SS_ADJUST" || d.Status == "ADJUSTED_04SS"),
                totalTaxableVnd = docs.Sum(d => d.TotalPreTaxVnd),
                totalVatVnd = docs.Sum(d => d.VatAmountVnd)
            },
            items = docs
        };
    }

    public async Task<object> RunTt78AutoQueueAsync(AppDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var deliveredOrders = await db.CodRescueTasks
            .AsNoTracking()
            .Where(o => o.OrderState == "Delivered" && o.UpdatedAtUtc <= now.AddDays(-7))
            .ToListAsync(ct);

        var createdDrafts = 0;
        var seq = (await db.EInvoiceDocuments.AsNoTracking().Select(x => x.InvoiceNo).ToListAsync(ct))
            .Select(no => int.TryParse(no, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        foreach (var order in deliveredOrders)
        {
            if (await db.EInvoiceDocuments.AnyAsync(x => x.OrderCode == order.OrderCode, ct)) continue;
            var preTax = Math.Round(order.TotalValueVnd / 1.08m, 0, MidpointRounding.AwayFromZero);
            var vat = order.TotalValueVnd - preTax;
            seq++;
            db.EInvoiceDocuments.Add(new EInvoiceDocument
            {
                InvoiceNo = seq.ToString("00000000"),
                SeriesCode = "1C26TYY",
                OrderCode = order.OrderCode,
                CustomerName = order.CustomerName,
                BuyerTaxCode = order.Channel.Contains("B2B", StringComparison.OrdinalIgnoreCase) ? string.Empty : "0000000000",
                TotalPreTaxVnd = preTax,
                VatRatePct = 8m,
                VatAmountVnd = vat,
                TotalAmountVnd = order.TotalValueVnd,
                DeliveredAtUtc = order.UpdatedAtUtc,
                EligibleIssueAtUtc = order.UpdatedAtUtc.AddDays(7),
                Status = "DRAFT_READY",
                XmlType = "TT78_ORIGINAL",
                UpdatedAtUtc = now
            });
            createdDrafts++;
        }

        // Flag late RMAs on already issued invoices for 04/SS
        var rmas = await db.RmaCases.AsNoTracking().ToListAsync(ct);
        var flagged04Ss = 0;
        foreach (var rma in rmas)
        {
            var inv = await db.EInvoiceDocuments.FirstOrDefaultAsync(x => x.OrderCode == rma.OrderCode && x.Status == "ISSUED_HILO", ct);
            if (inv != null && inv.XmlType != "TT78_04SS_ADJUST")
            {
                inv.XmlType = "TT78_04SS_ADJUST";
                inv.AdjustmentReason = $"Phát sinh {rma.RmaCode}: {rma.Reason}";
                inv.OriginalInvoiceNo = inv.InvoiceNo;
                inv.UpdatedAtUtc = now;
                flagged04Ss++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new { createdDrafts, flagged04Ss, totalQueue = await db.EInvoiceDocuments.CountAsync(ct) };
    }

    public async Task<(bool Ok, string? Error, EInvoiceDocument? Result)> IssueEInvoiceAsync(AppDbContext db, int id, string? buyerTaxCode, CancellationToken ct)
    {
        var doc = await db.EInvoiceDocuments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (doc == null) return (false, $"Không tìm thấy hóa đơn #{id}.", null);
        if (doc.Status != "DRAFT_READY") return (false, $"Hóa đơn {doc.InvoiceNo} đã được phát hành.", null);

        var taxCode = string.IsNullOrWhiteSpace(buyerTaxCode) ? doc.BuyerTaxCode : buyerTaxCode.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(taxCode, @"^\d{10}(-?\d{3})?$|^\d{12}$"))
        {
            return (false, $"Hóa đơn {doc.InvoiceNo} thiếu mã số thuế người mua hợp lệ (10, 12 hoặc 13 số).", null);
        }
        doc.BuyerTaxCode = taxCode;

        doc.Status = doc.XmlType == "TT78_04SS_ADJUST" ? "ADJUSTED_04SS" : "ISSUED_HILO";
        doc.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null, doc);
    }

    public async Task<Tt78HiloPreviewResponse?> Build04SsXmlAsync(AppDbContext db, int id, string? reason, CancellationToken ct)
    {
        var doc = await db.EInvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (doc == null) return null;

        return _tt78Xml.Build04SsAdjustmentForEInvoice(doc, reason);
    }

    public async Task<(bool Ok, string? Error, object? Result)> Adjust04SsAsync(AppDbContext db, int id, string? reason, CancellationToken ct)
    {
        var doc = await db.EInvoiceDocuments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (doc == null) return (false, $"Không tìm thấy HĐĐT #{id}.", null);

        var trimmedReason = string.IsNullOrWhiteSpace(reason)
            ? (!string.IsNullOrWhiteSpace(doc.AdjustmentReason) ? doc.AdjustmentReason : $"Điều chỉnh giảm do hoàn trễ đơn hàng {doc.OrderCode}")
            : reason.Trim();

        doc.AdjustmentReason = trimmedReason;
        doc.XmlType = "TT78_04SS_ADJUST";
        doc.Status = "ADJUSTED_04SS";
        doc.OriginalInvoiceNo = string.IsNullOrWhiteSpace(doc.OriginalInvoiceNo) ? doc.InvoiceNo : doc.OriginalInvoiceNo;
        doc.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var preview = _tt78Xml.Build04SsAdjustmentForEInvoice(doc, trimmedReason);
        return (true, null, new { document = doc, preview });
    }
}

public sealed class UpsertChannelListingRequest
{
    public string ListingCode { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string ChannelName { get; set; } = "TikTok Shop";
    public string StoreName { get; set; } = string.Empty;
    public string ChannelTitle { get; set; } = string.Empty;
    public int AvailableStock { get; set; } = 100;
    public int StockBufferQty { get; set; } = 10;
    public decimal SalePriceVnd { get; set; }
    public decimal LandedCostVnd { get; set; }
    public decimal PlatformFeePct { get; set; } = 10.5m;
    public decimal AdsCpaVnd { get; set; } = 45000m;
    public bool AdsPaused { get; set; }
    public bool ComboApplied { get; set; }
}

public sealed class RecalcMarginGuardRequest
{
    public decimal CnyRateShockPct { get; set; }
    public decimal ExtraPlatformFeePct { get; set; }
}

public sealed class ApplyMarginActionRequest
{
    public string ActionType { get; set; } = "COMBO_B2B";
}

public sealed class UpdateDisputeStatusRequest
{
    public string Status { get; set; } = "SUBMITTED";
}

public sealed class IssueEInvoiceRequest
{
    public string? BuyerTaxCode { get; set; }
}

public sealed class Adjust04SsRequest
{
    public string? Reason { get; set; }
}
