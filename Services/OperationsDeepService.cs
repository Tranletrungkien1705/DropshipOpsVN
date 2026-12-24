using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>
/// Động cơ tác nghiệp lõi Wave 3: OMS 15 trạng thái + tách/gộp/cọc VietQR/giải cứu giao hỏng,
/// Thu mua PO + khóa tỷ giá RMB + gom kiện TQ-VN, WMS Wave/Scan-to-Pack/QC hoàn, RMA 9 bước &amp; /verify QR nội tại.
/// </summary>
public sealed class OperationsDeepService
{
    public static readonly string[] Oms15States =
    {
        "Draft", "RiskScored", "HoldDeposit", "Confirmed", "Picking", "Packed",
        "HandedOver", "InTransit", "Attempt1", "DeliveryRescue", "Attempt3",
        "Delivered", "PartialReturn", "FullReturn", "Settled", "Cancelled"
    };

    public static readonly string[] Rma9States =
    {
        "ReturnRequested", "EvidenceReview", "Approved", "DisputedToPlatform",
        "ReturnInTransit", "WarehouseQC", "RefundedOrExchanged",
        "CarrierClaim", "SupplierChargeback", "ClosedRejected"
    };

    private static readonly string[] ClosedStates = { "Delivered", "PartialReturn", "FullReturn", "Settled", "Cancelled" };

    /// <summary>Đơn đã giao/hoàn/quyết toán/hủy chỉ được đi tiếp theo đường hoàn hàng và quyết toán.</summary>
    private static bool CanTransition(string from, string to) => from switch
    {
        "Cancelled" or "Settled" => false,
        "Delivered" => to is "PartialReturn" or "FullReturn" or "Settled",
        "PartialReturn" => to is "FullReturn" or "Settled",
        "FullReturn" => to == "Settled",
        _ => true
    };

    private static string ClosedError(CodRescueTask t) =>
        $"Đơn '{t.OrderCode}' đang ở trạng thái {t.OrderState}, không thực hiện được thao tác này.";

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private readonly OrderCodService _codService;

    public OperationsDeepService(OrderCodService codService)
    {
        _codService = codService;
    }

    public async Task<object> GetOmsDeepWorkspaceAsync(AppDbContext db, string? state, string? q, CancellationToken ct)
    {
        var tasks = await db.CodRescueTasks.AsNoTracking()
            .OrderByDescending(x => x.UpdatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        var lines = await db.OrderLines.AsNoTracking()
            .OrderBy(x => x.Id)
            .ToListAsync(ct);

        var histories = await db.OrderStateHistories.AsNoTracking()
            .OrderByDescending(x => x.ChangedAtUtc)
            .Take(80)
            .ToListAsync(ct);

        var linesByOrder = lines.GroupBy(x => x.OrderCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var historyByOrder = histories.GroupBy(x => x.OrderCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        IEnumerable<CodRescueTask> filtered = tasks;
        if (!string.IsNullOrWhiteSpace(state) && !string.Equals(state, "Tất cả", StringComparison.OrdinalIgnoreCase))
        {
            var st = state.Trim();
            filtered = filtered.Where(x => string.Equals(x.OrderState, st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(x =>
                x.OrderCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                PublicPrivacy.Name(x.CustomerName).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Province.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Channel.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var orders = filtered.Select(t => new
        {
            t.Id,
            t.OrderCode,
            t.CustomerName,
            t.MaskedPhone,
            t.Channel,
            t.Province,
            t.TotalValueVnd,
            t.RiskScore,
            t.OrderState,
            t.AttemptCount,
            t.FailureReason,
            t.VietQrDepositRequired,
            t.VietQrDepositAmountVnd,
            t.VietQrPayload,
            t.VietQrPaid,
            t.RescueAction,
            t.RescueStatus,
            t.SlaDeadlineUtc,
            t.MergedIntoOrderCode,
            t.ParentSplitOrderCode,
            t.UpdatedAtUtc,
            Lines = linesByOrder.TryGetValue(t.OrderCode, out var ol) ? ol : new List<OrderLine>(),
            History = historyByOrder.TryGetValue(t.OrderCode, out var oh) ? oh : new List<OrderStateHistory>()
        }).ToList();

        var rescueQueue = tasks
            .Where(t => t.OrderState is "DeliveryRescue" or "HoldDeposit" or "Attempt1" or "Attempt3" || (t.RescueStatus == "OPEN" && !ClosedStates.Contains(t.OrderState)))
            .OrderByDescending(t => t.RiskScore)
            .ToList();

        return new
        {
            states15 = Oms15States,
            summary = new
            {
                totalOrders = tasks.Count,
                holdDepositCount = tasks.Count(x => x.OrderState == "HoldDeposit"),
                rescueQueueCount = rescueQueue.Count,
                vietQrPaidCount = tasks.Count(x => x.VietQrPaid),
                totalLines = lines.Count,
                comboExplodedLines = lines.Count(x => x.IsCombo),
                highRiskPendingValueVnd = tasks.Where(x => x.RiskScore >= 70 && x.OrderState != "Settled").Sum(x => x.TotalValueVnd)
            },
            orders,
            rescueQueue,
            recentHistories = histories.Take(30).ToList()
        };
    }

    public async Task<(bool Ok, string? Error, object? Result)> CreateMultiLineOrderAsync(
        AppDbContext db,
        CreateMultiLineOrderRequest req,
        CancellationToken ct)
    {
        if (req.Lines == null || req.Lines.Count == 0)
        {
            return (false, "Đơn hàng phải có ít nhất 1 dòng SKU.", null);
        }

        var now = DateTime.UtcNow;
        var orderCode = string.IsNullOrWhiteSpace(req.OrderCode)
            ? $"DH-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}"
            : req.OrderCode.Trim().ToUpperInvariant();

        if (await db.CodRescueTasks.AnyAsync(x => x.OrderCode == orderCode, ct))
        {
            return (false, $"Mã đơn hàng '{orderCode}' đã tồn tại.", null);
        }

        var offers = await db.SupplierOffers.AsNoTracking().ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);
        var combos = await db.MasterPriceCombos.AsNoTracking().ToListAsync(ct);

        var builtLines = new List<OrderLine>();
        foreach (var lineReq in req.Lines)
        {
            var sku = lineReq.SkuCode.Trim().ToUpperInvariant();
            var qty = Math.Max(1, lineReq.Quantity);
            var matchedCombo = combos.FirstOrDefault(c =>
                string.Equals(c.PriceCode, sku, StringComparison.OrdinalIgnoreCase) ||
                sku.StartsWith("COMBO-", StringComparison.OrdinalIgnoreCase));

            offers.TryGetValue(sku, out var offer);
            var unitSale = lineReq.UnitSalePriceVnd > 0m
                ? lineReq.UnitSalePriceVnd
                : (matchedCombo?.SalePriceVnd > 0m ? matchedCombo.SalePriceVnd : (offer?.TargetSalePriceVnd ?? 299000m));
            var unitLanded = matchedCombo?.BaseCostVnd > 0m
                ? matchedCombo.BaseCostVnd
                : (offer != null ? Math.Round((offer.FactoryPriceCny + offer.DomesticCnShipCny) * 3580m + offer.WeightKg * 35000m, 0) : 120000m);

            var isCombo = matchedCombo != null || sku.Contains("COMBO", StringComparison.OrdinalIgnoreCase) || sku.Contains("SET", StringComparison.OrdinalIgnoreCase);
            var bomJson = isCombo
                ? JsonSerializer.Serialize(BuildComboBom(sku, matchedCombo?.SkuComposition, qty), WebJson)
                : "[]";

            builtLines.Add(new OrderLine
            {
                OrderCode = orderCode,
                SkuCode = sku,
                ProductName = !string.IsNullOrWhiteSpace(lineReq.ProductName)
                    ? lineReq.ProductName.Trim()
                    : (matchedCombo?.ComboName ?? offer?.ProductName ?? sku),
                IsCombo = isCombo,
                Quantity = qty,
                UnitSalePriceVnd = unitSale,
                UnitLandedCostVnd = unitLanded,
                LineTotalVnd = unitSale * qty,
                ComboBomJson = bomJson,
                SplitGroup = "MAIN",
                CreatedAtUtc = now
            });
        }

        var totalValue = builtLines.Sum(l => l.LineTotalVnd);
        var eval = _codService.EvaluateCodRisk(req.PaymentMethod, totalValue, req.Channel, req.PriorReturnCount, req.Province);
        var isCod = OrderCodService.NormalizePaymentMethod(req.PaymentMethod) == "COD";
        var needsDeposit = isCod && (totalValue > 500_000m || eval.RiskScore >= 70);
        var depositAmount = needsDeposit ? Math.Round(totalValue * 0.20m, 0, MidpointRounding.AwayFromZero) : 0m;
        var initialState = needsDeposit ? "HoldDeposit" : "Confirmed";
        var payCfg = needsDeposit ? await VietQrConfig.GetActiveAsync(db, ct) : null;

        var task = new CodRescueTask
        {
            OrderCode = orderCode,
            CustomerName = req.CustomerName.Trim(),
            MaskedPhone = OrderCodService.MaskPhone(req.Phone),
            Channel = req.Channel.Trim(),
            Province = req.Province.Trim(),
            TotalValueVnd = totalValue,
            RiskScore = eval.RiskScore,
            OrderState = initialState,
            AttemptCount = 0,
            FailureReason = needsDeposit ? $"COD rủi ro {eval.RiskScore}đ / >500k -> yêu cầu cọc 20% VietQR" : string.Empty,
            VietQrDepositRequired = needsDeposit,
            VietQrDepositAmountVnd = depositAmount,
            VietQrPayload = needsDeposit ? VietQrConfig.BuildPayload(payCfg, depositAmount, orderCode) : string.Empty,
            VietQrPaid = !isCod,
            RescueAction = needsDeposit ? "Đã sinh VietQR cọc 20% & đẩy hàng đợi CSKH" : "Đủ điều kiện xuất Wave Picking",
            RescueStatus = needsDeposit ? "OPEN" : "RESCUED",
            SlaDeadlineUtc = now.AddHours(needsDeposit ? 6 : 12),
            UpdatedAtUtc = now
        };

        db.OrderLines.AddRange(builtLines);
        db.CodRescueTasks.Add(task);
        db.OrderStateHistories.AddRange(
            new OrderStateHistory { OrderCode = orderCode, FromState = "Draft", ToState = "RiskScored", ActorRole = "Hệ thống", Note = $"Chấm RiskScore {eval.RiskScore}đ ({builtLines.Count} dòng SKU)", ChangedAtUtc = now },
            new OrderStateHistory { OrderCode = orderCode, FromState = "RiskScored", ToState = initialState, ActorRole = "OMS Engine", Note = task.RescueAction, ChangedAtUtc = now.AddSeconds(1) }
        );

        await db.SaveChangesAsync(ct);
        return (true, null, new { order = task, lines = builtLines });
    }

    public async Task<(bool Ok, string? Error, object? Result)> UpdateOrderLinesAsync(
        AppDbContext db,
        string orderCode,
        List<OrderLineInputDto> linesReq,
        CancellationToken ct)
    {
        var task = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (task == null) return (false, $"Không tìm thấy đơn '{orderCode}'.", null);
        if (linesReq == null || linesReq.Count == 0) return (false, "Cần ít nhất 1 dòng hàng.", null);
        if (ClosedStates.Contains(task.OrderState)) return (false, ClosedError(task), null);

        var existing = await db.OrderLines.Where(x => x.OrderCode == orderCode).ToListAsync(ct);
        db.OrderLines.RemoveRange(existing);

        var now = DateTime.UtcNow;
        var offers = await db.SupplierOffers.AsNoTracking().ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);
        var updatedLines = new List<OrderLine>();
        foreach (var l in linesReq)
        {
            var sku = l.SkuCode.Trim().ToUpperInvariant();
            offers.TryGetValue(sku, out var offer);
            var qty = Math.Max(1, l.Quantity);
            var price = l.UnitSalePriceVnd > 0m ? l.UnitSalePriceVnd : (offer?.TargetSalePriceVnd ?? 299000m);
            var isCombo = sku.Contains("COMBO", StringComparison.OrdinalIgnoreCase) || sku.Contains("SET", StringComparison.OrdinalIgnoreCase);

            updatedLines.Add(new OrderLine
            {
                OrderCode = orderCode,
                SkuCode = sku,
                ProductName = !string.IsNullOrWhiteSpace(l.ProductName) ? l.ProductName.Trim() : (offer?.ProductName ?? sku),
                IsCombo = isCombo,
                Quantity = qty,
                UnitSalePriceVnd = price,
                UnitLandedCostVnd = offer != null ? Math.Round((offer.FactoryPriceCny + offer.DomesticCnShipCny) * 3580m, 0) : 110000m,
                LineTotalVnd = price * qty,
                ComboBomJson = isCombo ? JsonSerializer.Serialize(BuildComboBom(sku, null, qty), WebJson) : "[]",
                SplitGroup = string.IsNullOrWhiteSpace(l.SplitGroup) ? "MAIN" : l.SplitGroup.Trim(),
                CreatedAtUtc = now
            });
        }

        db.OrderLines.AddRange(updatedLines);
        task.TotalValueVnd = updatedLines.Sum(x => x.LineTotalVnd);
        if (task.VietQrDepositRequired && !task.VietQrPaid)
        {
            task.VietQrDepositAmountVnd = Math.Round(task.TotalValueVnd * 0.20m, 0, MidpointRounding.AwayFromZero);
            task.VietQrPayload = VietQrConfig.BuildPayload(await VietQrConfig.GetActiveAsync(db, ct), task.VietQrDepositAmountVnd, task.OrderCode);
        }
        task.UpdatedAtUtc = now;
        db.OrderStateHistories.Add(new OrderStateHistory
        {
            OrderCode = orderCode,
            FromState = task.OrderState,
            ToState = task.OrderState,
            ActorRole = "CSKH",
            Note = $"Cập nhật {updatedLines.Count} dòng SKU, tổng mới {task.TotalValueVnd:N0}đ",
            ChangedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        return (true, null, new { order = task, lines = updatedLines });
    }

    public async Task<(bool Ok, string? Error, CodRescueTask? Result)> TransitionOrderStateAsync(
        AppDbContext db,
        string orderCode,
        string targetState,
        string? note,
        CancellationToken ct)
    {
        var task = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (task == null) return (false, $"Không tìm thấy đơn '{orderCode}'.", null);

        var matchedState = Oms15States.FirstOrDefault(s => string.Equals(s, targetState.Trim(), StringComparison.OrdinalIgnoreCase));
        if (matchedState == null)
        {
            return (false, $"Trạng thái '{targetState}' không nằm trong 15 trạng thái OMS hợp lệ.", null);
        }

        if (!CanTransition(task.OrderState, matchedState))
        {
            return (false, $"Không thể chuyển đơn '{orderCode}' từ {task.OrderState} sang {matchedState}.", null);
        }

        var prev = task.OrderState;
        var now = DateTime.UtcNow;
        task.OrderState = matchedState;
        task.UpdatedAtUtc = now;

        if (matchedState is "DeliveryRescue" or "Attempt1" or "Attempt3")
        {
            task.AttemptCount = Math.Max(1, task.AttemptCount + 1);
            task.FailureReason = string.IsNullOrWhiteSpace(note) ? "ĐVVC báo giao không thành công — cần giải cứu trước lần 3" : note.Trim();
            task.RescueStatus = "OPEN";
            task.RescueAction = "CSKH gọi xác nhận & gửi ZNS bưu tá";
            task.SlaDeadlineUtc = now.AddHours(4);
        }
        else if (matchedState is "Delivered" or "Settled")
        {
            task.RescueStatus = "RESCUED";
        }
        else if (matchedState == "Cancelled")
        {
            task.RescueStatus = "CANCELLED";
        }

        db.OrderStateHistories.Add(new OrderStateHistory
        {
            OrderCode = orderCode,
            FromState = prev,
            ToState = matchedState,
            ActorRole = "Vận hành OMS",
            Note = string.IsNullOrWhiteSpace(note) ? $"Chuyển trạng thái {prev} -> {matchedState}" : note.Trim(),
            ChangedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        return (true, null, task);
    }

    public async Task<(bool Ok, string? Error, object? Result)> SplitOrderAsync(AppDbContext db, string orderCode, CancellationToken ct)
    {
        var parent = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (parent == null) return (false, $"Không tìm thấy đơn '{orderCode}'.", null);
        if (ClosedStates.Contains(parent.OrderState)) return (false, ClosedError(parent), null);

        var lines =await db.OrderLines.Where(x => x.OrderCode == orderCode).OrderBy(x => x.Id).ToListAsync(ct);
        if (lines.Count < 2)
        {
            return (false, "Cần tối thiểu 2 dòng SKU để tách nhánh có sẵn (A) và đặt trước TQ (B).", null);
        }

        var now = DateTime.UtcNow;
        var codeB = $"{orderCode}-B";
        if (await db.CodRescueTasks.AnyAsync(x => x.OrderCode == codeB, ct))
        {
            return (false, $"Đơn '{orderCode}' đã được tách trước đó ({codeB}).", null);
        }

        var half = Math.Max(1, lines.Count / 2);
        var branchBLines = lines.Skip(half).ToList();
        var branchALines = lines.Take(half).ToList();

        foreach (var l in branchALines) l.SplitGroup = "A_READY";
        foreach (var l in branchBLines)
        {
            l.OrderCode = codeB;
            l.SplitGroup = "B_PREORDER";
        }

        // Cọc chia theo giá trị hàng của từng nhánh; phần đã trả đi theo cả hai nhánh.
        var valueA = branchALines.Sum(x => x.LineTotalVnd);
        var valueB = branchBLines.Sum(x => x.LineTotalVnd);
        var depositB = valueA + valueB > 0m
            ? Math.Round(parent.VietQrDepositAmountVnd * valueB / (valueA + valueB), 0, MidpointRounding.AwayFromZero)
            : 0m;
        var awaitingDeposit = parent.VietQrDepositRequired && !parent.VietQrPaid;
        var payCfg = awaitingDeposit ? await VietQrConfig.GetActiveAsync(db, ct) : null;

        parent.TotalValueVnd = valueA;
        parent.VietQrDepositAmountVnd -= depositB;
        if (awaitingDeposit) parent.VietQrPayload = VietQrConfig.BuildPayload(payCfg, parent.VietQrDepositAmountVnd, orderCode);
        parent.UpdatedAtUtc = now;

        var childB = new CodRescueTask
        {
            OrderCode = codeB,
            CustomerName = parent.CustomerName,
            MaskedPhone = parent.MaskedPhone,
            Channel = parent.Channel,
            Province = parent.Province,
            TotalValueVnd = valueB,
            RiskScore = parent.RiskScore,
            OrderState = awaitingDeposit ? "HoldDeposit" : "Confirmed",
            FailureReason = $"Nhánh B tách từ {orderCode} (chờ lô TQ về)",
            VietQrDepositRequired = parent.VietQrDepositRequired,
            VietQrDepositAmountVnd = depositB,
            VietQrPaid = parent.VietQrPaid,
            VietQrPayload = awaitingDeposit ? VietQrConfig.BuildPayload(payCfg, depositB, codeB) : string.Empty,
            RescueAction = "Tách nhánh Pre-order để nhánh A giao ngay",
            RescueStatus = "OPEN",
            ParentSplitOrderCode = orderCode,
            SlaDeadlineUtc = now.AddHours(24),
            UpdatedAtUtc = now
        };

        db.CodRescueTasks.Add(childB);
        db.OrderStateHistories.Add(new OrderStateHistory
        {
            OrderCode = orderCode,
            FromState = parent.OrderState,
            ToState = parent.OrderState,
            ActorRole = "OMS Split Engine",
            Note = $"Tách {branchBLines.Count} dòng sang sub-order {codeB} để giữ SLA giao nhánh A.",
            ChangedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        return (true, null, new { parentOrder = parent, splitOrder = childB });
    }

    public async Task<(bool Ok, string? Error, object? Result)> MergeOrdersAsync(
        AppDbContext db,
        string primaryOrderCode,
        string secondaryOrderCode,
        CancellationToken ct)
    {
        var primary = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == primaryOrderCode, ct);
        var secondary = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == secondaryOrderCode, ct);
        if (primary == null || secondary == null) return (false, "Không tìm thấy một hoặc cả hai đơn cần gộp.", null);
        if (string.Equals(primary.OrderCode, secondary.OrderCode, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Không thể gộp cùng 1 mã đơn.", null);
        }
        if (ClosedStates.Contains(primary.OrderState)) return (false, ClosedError(primary), null);
        if (ClosedStates.Contains(secondary.OrderState)) return (false, ClosedError(secondary), null);
        if (primary.VietQrPaid != secondary.VietQrPaid
            || (primary.VietQrPaid && primary.VietQrDepositAmountVnd > 0m != secondary.VietQrDepositAmountVnd > 0m))
        {
            return (false, "Hai đơn có tình trạng thanh toán khác nhau nên không gộp được. Hãy thu đủ cọc của cả hai đơn trước.", null);
        }

        var now = DateTime.UtcNow;
        var secLines = await db.OrderLines.Where(x => x.OrderCode == secondaryOrderCode).ToListAsync(ct);
        foreach (var l in secLines)
        {
            l.OrderCode = primary.OrderCode;
            l.SplitGroup = "MERGED";
        }

        primary.TotalValueVnd += secondary.TotalValueVnd;
        primary.VietQrDepositRequired |= secondary.VietQrDepositRequired;
        primary.VietQrDepositAmountVnd += secondary.VietQrDepositAmountVnd;
        if (primary.VietQrDepositRequired && !primary.VietQrPaid)
        {
            primary.VietQrPayload = VietQrConfig.BuildPayload(await VietQrConfig.GetActiveAsync(db, ct), primary.VietQrDepositAmountVnd, primary.OrderCode);
        }
        primary.RescueAction = $"Đã gộp với {secondary.OrderCode} — tiết kiệm 24.000đ ship";
        primary.UpdatedAtUtc = now;

        secondary.MergedIntoOrderCode = primary.OrderCode;
        secondary.OrderState = "Cancelled";
        secondary.RescueStatus = "RESCUED";
        secondary.UpdatedAtUtc = now;

        db.OrderStateHistories.Add(new OrderStateHistory
        {
            OrderCode = primary.OrderCode,
            FromState = primary.OrderState,
            ToState = primary.OrderState,
            ActorRole = "OMS Merge Engine",
            Note = $"Gộp đơn {secondary.OrderCode} vào {primary.OrderCode}, tiết kiệm cước 1 kiện (~24.000đ).",
            ChangedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        return (true, null, new { mergedOrder = primary, archivedOrder = secondary, savedShippingVnd = 24000m });
    }

    public async Task<(bool Ok, string? Error, CodRescueTask? Result)> RequestOrConfirmVietQrDepositAsync(
        AppDbContext db,
        string orderCode,
        bool markPaid,
        CancellationToken ct)
    {
        var task = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (task == null) return (false, $"Không tìm thấy đơn '{orderCode}'.", null);

        if (ClosedStates.Contains(task.OrderState)) return (false, ClosedError(task), null);
        if (task.VietQrPaid) return (false, $"Đơn '{orderCode}' đã thanh toán, không thu cọc lần nữa.", null);
        var payCfg = await VietQrConfig.GetActiveAsync(db, ct);
        if (payCfg == null && !markPaid) return (false, VietQrConfig.NotConfiguredNote, null);

        var now = DateTime.UtcNow;
        task.VietQrDepositRequired = true;
        if (task.VietQrDepositAmountVnd <= 0m)
        {
            task.VietQrDepositAmountVnd = Math.Round(task.TotalValueVnd * 0.20m, 0, MidpointRounding.AwayFromZero);
        }
        task.VietQrPayload = VietQrConfig.BuildPayload(payCfg, task.VietQrDepositAmountVnd, task.OrderCode);
        var beforePicking = task.OrderState is "Draft" or "RiskScored" or "HoldDeposit";

        if (markPaid)
        {
            var prev = task.OrderState;
            task.VietQrPaid = true;
            if (beforePicking) task.OrderState = "Confirmed";
            task.RescueStatus = "DEPOSIT_PAID";
            task.RescueAction = $"Đã nhận cọc 20% VietQR ({task.VietQrDepositAmountVnd:N0}đ)";
            db.OrderStateHistories.Add(new OrderStateHistory
            {
                OrderCode = orderCode,
                FromState = prev,
                ToState = task.OrderState,
                ActorRole = "Vận hành xác nhận",
                Note = task.RescueAction,
                ChangedAtUtc = now
            });
        }
        else
        {
            if (beforePicking || task.OrderState == "Confirmed") task.OrderState = "HoldDeposit";
            task.RescueStatus = "OPEN";
            task.RescueAction = $"Đã tạo mã VietQR cọc 20% ({task.VietQrDepositAmountVnd:N0}đ), chờ gửi khách";
        }

        task.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        return (true, null, task);
    }

    public async Task<(bool Ok, string? Error, CodRescueTask? Result)> ExecuteDeliveryRescueAsync(
        AppDbContext db,
        string orderCode,
        string actionNote,
        CancellationToken ct)
    {
        var task = await db.CodRescueTasks.FirstOrDefaultAsync(x => x.OrderCode == orderCode, ct);
        if (task == null) return (false, $"Không tìm thấy đơn '{orderCode}'.", null);

        if (task.OrderState is not ("InTransit" or "Attempt1" or "DeliveryRescue" or "Attempt3"))
        {
            return (false, $"Chỉ giải cứu được đơn đang giao; đơn '{orderCode}' đang ở trạng thái {task.OrderState}.", null);
        }

        var now = DateTime.UtcNow;
        var prev = task.OrderState;
        task.RescueAction = string.IsNullOrWhiteSpace(actionNote)
            ? "CSKH đã gọi khách chốt khung giao lại & gửi ZNS bưu tá"
            : actionNote.Trim();
        task.RescueStatus = "CALLED_OK";
        task.OrderState = "InTransit";
        task.UpdatedAtUtc = now;

        db.OrderStateHistories.Add(new OrderStateHistory
        {
            OrderCode = orderCode,
            FromState = prev,
            ToState = "InTransit",
            ActorRole = "CSKH Rescue",
            Note = task.RescueAction,
            ChangedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        return (true, null, task);
    }

    public async Task<object> GetProcurementDeepAsync(AppDbContext db, CancellationToken ct)
    {
        var offers = await db.SupplierOffers.AsNoTracking().Take(25).ToListAsync(ct);
        var batches = await db.ShipmentBatches.AsNoTracking().ToListAsync(ct);
        var pos = await db.PurchaseOrders.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        var rmbLedger = await db.RmbPaymentLedgers.AsNoTracking().OrderByDescending(x => x.PaidAtUtc).ToListAsync(ct);
        var parcels = await db.ConsolidationParcels.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);

        var ropSuggestions = offers.Select(o =>
        {
            var batchStock = batches.Where(b => b.SkuCode == o.SkuCode && b.CurrentStage >= 4)
                .Sum(b => Math.Max(0, b.QuantityReceived - b.QuantitySold - b.QuantityDamaged));
            var inTransit = batches.Where(b => b.SkuCode == o.SkuCode && b.CurrentStage < 4).Sum(b => b.QuantityOrdered)
                + pos.Where(p => p.SkuCode == o.SkuCode && p.Status != "Completed").Sum(p => p.QuantityOrdered);
            var safetyStock = Math.Max(40, o.Moq * 8);
            var needsReorder = batchStock + inTransit < safetyStock;
            var suggestedQty = Math.Max(o.Moq, safetyStock * 2 - (batchStock + inTransit));

            return new
            {
                o.SkuCode,
                o.ProductName,
                o.SupplierName,
                o.FactoryPriceCny,
                StockOnHand = batchStock,
                InTransitQty = inTransit,
                SafetyStock = safetyStock,
                NeedsReorder = needsReorder,
                SuggestedPoQty = needsReorder ? suggestedQty : 0
            };
        })
        .OrderByDescending(x => x.NeedsReorder)
        .ThenBy(x => x.StockOnHand)
        .ToList();

        return new
        {
            summary = new
            {
                ropAlertCount = ropSuggestions.Count(x => x.NeedsReorder),
                totalPos = pos.Count,
                totalPoCny = pos.Sum(x => x.TotalCny),
                totalFxVarianceVnd = rmbLedger.Sum(x => x.FxVarianceVnd),
                varianceAlertParcels = parcels.Count(x => x.HasVarianceAlert)
            },
            ropSuggestions,
            purchaseOrders = pos,
            rmbLedger,
            consolidationParcels = parcels
        };
    }

    public async Task<(bool Ok, string? Error, PurchaseOrder? Result)> CreatePurchaseOrderAsync(
        AppDbContext db,
        CreatePurchaseOrderRequest req,
        CancellationToken ct)
    {
        var sku = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == sku, ct);
        var now = DateTime.UtcNow;
        var poCode = $"PO-{now:yyMM}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var qty = Math.Max(1, req.QuantityOrdered);
        var unitCny = req.UnitPriceCny > 0m ? req.UnitPriceCny : (offer?.FactoryPriceCny ?? 30m);
        var spot = req.SpotRateVnd > 0m ? req.SpotRateVnd : 3550m;
        var locked = req.LockedRateVnd > 0m ? req.LockedRateVnd : spot + 35m;
        var totalCny = qty * unitCny;
        var totalVnd = totalCny * locked;

        var po = new PurchaseOrder
        {
            PoCode = poCode,
            SupplierCode = string.IsNullOrWhiteSpace(req.SupplierCode) ? "SUP-1688" : req.SupplierCode.Trim().ToUpperInvariant(),
            SupplierName = !string.IsNullOrWhiteSpace(req.SupplierName) ? req.SupplierName.Trim() : (offer?.SupplierName ?? "Xưởng 1688 OEM"),
            SkuCode = sku,
            ProductName = !string.IsNullOrWhiteSpace(req.ProductName) ? req.ProductName.Trim() : (offer?.ProductName ?? sku),
            QuantityOrdered = qty,
            UnitPriceCny = unitCny,
            SpotRateVnd = spot,
            LockedRateVnd = locked,
            TotalCny = totalCny,
            ForecastLandedCostVnd = Math.Round(unitCny * locked * 1.18m, 0),
            Status = totalVnd > 20_000_000m ? "PendingOwnerApproval" : "Approved",
            ApproverRole = totalVnd > 20_000_000m ? "OWNER (>20tr)" : "SOURCING",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.PurchaseOrders.Add(po);
        await db.SaveChangesAsync(ct);
        return (true, null, po);
    }

    public async Task<(bool Ok, string? Error, PurchaseOrder? Result)> AdvancePurchaseOrderAsync(
        AppDbContext db,
        int id,
        AdvancePoRequest req,
        CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (po == null) return (false, $"Không tìm thấy PO #{id}.", null);

        var now = DateTime.UtcNow;
        if (po.Status is "Draft" or "PendingOwnerApproval")
        {
            po.Status = "Approved";
        }
        else if (po.Status == "Approved")
        {
            po.Status = "Ordered1688";
            po.Order1688Ref = string.IsNullOrWhiteSpace(req.Order1688Ref)
                ? $"1688-{now:yyMMddHHmm}"
                : req.Order1688Ref.Trim();
            if (req.LockedRateVnd > 0m) po.LockedRateVnd = req.LockedRateVnd;

            var depositCny = Math.Round(po.TotalCny * 0.30m, 2);
            var fxVar = Math.Round(depositCny * (po.LockedRateVnd - po.SpotRateVnd), 0);
            db.RmbPaymentLedgers.Add(new RmbPaymentLedger
            {
                PoCode = po.PoCode,
                TrancheLabel = AutoDepositLabel,
                PaymentChannel = "Alipay Đại lý",
                AmountCny = depositCny,
                SpotRateVnd = po.SpotRateVnd,
                LockedRateVnd = po.LockedRateVnd,
                ServiceFeeVnd = Math.Round(depositCny * po.LockedRateVnd * 0.015m, 0),
                FxVarianceVnd = fxVar,
                PaidAtUtc = now
            });
        }
        else if (po.Status == "Ordered1688")
        {
            po.Status = "InConsolidation";
        }
        else
        {
            po.Status = "Completed";
        }

        po.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        return (true, null, po);
    }

    private const string AutoDepositLabel = "Cọc 30% đặt xưởng 1688";

    public async Task<(bool Ok, string? Error, RmbPaymentLedger? Result)> RecordRmbPaymentAsync(
        AppDbContext db,
        int poId,
        CreateRmbPaymentRequest req,
        CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == poId, ct);
        if (po == null) return (false, $"Không tìm thấy PO #{poId}.", null);
        if (po.Status is "Draft" or "PendingOwnerApproval") return (false, $"PO {po.PoCode} chưa được duyệt nên chưa thanh toán được.", null);
        var payments = await db.RmbPaymentLedgers.AsNoTracking().Where(x => x.PoCode == po.PoCode).Select(x => new { x.TrancheLabel, x.AmountCny }).ToListAsync(ct);
        var paidCny = payments.Sum(x => x.AmountCny);
        var remainingCny = po.TotalCny - paidCny;
        if (remainingCny <= 0m) return (false, $"PO {po.PoCode} đã thanh toán đủ {po.TotalCny:N2} CNY.", null);

        var spot = req.SpotRateVnd > 0m ? req.SpotRateVnd : po.SpotRateVnd;
        var locked = req.LockedRateVnd > 0m ? req.LockedRateVnd : po.LockedRateVnd;
        var amountCny = req.AmountCny > 0m ? req.AmountCny : Math.Min(remainingCny, Math.Round(po.TotalCny * 0.70m, 2));
        // shortcut: cọc 30% tự ghi không tính vào trần, vì luồng sẵn có cho trả trọn PO sau bước đặt xưởng; siết theo phần còn lại khi chủ shop chốt cách ghi cọc.
        var manualLeftCny = po.TotalCny - payments.Where(x => x.TrancheLabel != AutoDepositLabel).Sum(x => x.AmountCny);
        if (amountCny > manualLeftCny) return (false, $"Số tiền {amountCny:N2} CNY vượt mức còn được trả {manualLeftCny:N2} CNY của PO {po.PoCode}.", null);
        var variance = Math.Round(amountCny * (locked - spot), 0, MidpointRounding.AwayFromZero);

        var ledger = new RmbPaymentLedger
        {
            PoCode = po.PoCode,
            TrancheLabel = string.IsNullOrWhiteSpace(req.TrancheLabel) ? "Thanh toán 70% xuất xưởng" : req.TrancheLabel.Trim(),
            PaymentChannel = string.IsNullOrWhiteSpace(req.PaymentChannel) ? "Alipay Đại lý" : req.PaymentChannel.Trim(),
            AmountCny = amountCny,
            SpotRateVnd = spot,
            LockedRateVnd = locked,
            ServiceFeeVnd = req.ServiceFeeVnd,
            FxVarianceVnd = variance,
            PaidAtUtc = DateTime.UtcNow
        };
        db.RmbPaymentLedgers.Add(ledger);
        await db.SaveChangesAsync(ct);
        return (true, null, ledger);
    }

    public async Task<(bool Ok, string? Error, ConsolidationParcel? Result)> CreateConsolidationParcelAsync(
        AppDbContext db,
        CreateConsolidationParcelRequest req,
        CancellationToken ct)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.PoCode == req.PoCode.Trim().ToUpperInvariant(), ct);
        if (po == null) return (false, $"Không tìm thấy PO '{req.PoCode}'.", null);
        if (po.Status is "Draft" or "PendingOwnerApproval" or "Completed") return (false, $"PO {po.PoCode} đang ở trạng thái {po.Status}, không gom kiện được.", null);

        var now = DateTime.UtcNow;
        var volWeight = Math.Round((req.LengthCm * req.WidthCm * req.HeightCm) / 6000m, 3, MidpointRounding.AwayFromZero);
        var chargeable = Math.Max(req.ActualWeightKg, volWeight);
        var intlFreight = Math.Round(chargeable * 35000m, 0, MidpointRounding.AwayFromZero);
        var goodsVnd = po.TotalCny * po.LockedRateVnd;
        var customsVnd = req.HasCoFormE ? Math.Round(goodsVnd * 0.08m, 0) : Math.Round(goodsVnd * 0.18m, 0);
        var allocatedUnit = Math.Round((goodsVnd + intlFreight + customsVnd) / Math.Max(1, po.QuantityOrdered), 0, MidpointRounding.AwayFromZero);
        var forecast = po.ForecastLandedCostVnd > 0m ? po.ForecastLandedCostVnd : allocatedUnit;
        var variancePct = forecast > 0m ? Math.Round((allocatedUnit - forecast) * 100m / forecast, 2, MidpointRounding.AwayFromZero) : 0m;
        var alert = Math.Abs(variancePct) > 5m;

        var parcel = new ConsolidationParcel
        {
            ParcelCode = $"BAG-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            PoCode = po.PoCode,
            CnWaybillCodes = req.CnWaybillCodes.Trim(),
            WarehouseHub = string.IsNullOrWhiteSpace(req.WarehouseHub) ? "Đông Hưng" : req.WarehouseHub.Trim(),
            ActualWeightKg = req.ActualWeightKg,
            LengthCm = req.LengthCm,
            WidthCm = req.WidthCm,
            HeightCm = req.HeightCm,
            VolumetricWeightKg = volWeight,
            ChargeableWeightKg = chargeable,
            HasCoFormE = req.HasCoFormE,
            AllocationMethod = string.IsNullOrWhiteSpace(req.AllocationMethod) ? "BY_CHARGEABLE_WEIGHT" : req.AllocationMethod.Trim(),
            TotalIntlFreightVnd = intlFreight,
            AllocatedUnitLandedCostVnd = allocatedUnit,
            ForecastUnitLandedCostVnd = forecast,
            VariancePct = variancePct,
            HasVarianceAlert = alert,
            Status = req.HasCoFormE ? "Thông quan C/O Form E" : "Đang gom TQ",
            UpdatedAtUtc = now
        };

        db.ConsolidationParcels.Add(parcel);
        po.Status = "InConsolidation";
        po.UpdatedAtUtc = now;

        if (alert)
        {
            db.ExceptionInboxItems.Add(new ExceptionInboxItem
            {
                AlertCode = $"EX-PROC-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                Category = "PROCUREMENT",
                Severity = "HIGH",
                Title = $"Kiện {parcel.ParcelCode} lệch Landed Cost {variancePct:+0.00;-0.00}% (>5%)",
                Detail = $"PO {po.PoCode} ({po.SkuCode}): Phân bổ thực {allocatedUnit:N0}đ vs dự toán {forecast:N0}đ.",
                RelatedCode = parcel.ParcelCode,
                SuggestedAction = "Chạy lại Margin Guard cho SKU",
                Status = "OPEN",
                CreatedAtUtc = now
            });
        }

        await db.SaveChangesAsync(ct);
        return (true, null, parcel);
    }

    public async Task<object> GetWmsDeepAsync(AppDbContext db, CancellationToken ct)
    {
        var waves = await db.PickingWaves.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        var returns = await db.ReturnQcInspections.AsNoTracking().OrderByDescending(x => x.InspectedAtUtc).ToListAsync(ct);
        return new
        {
            summary = new
            {
                totalWaves = waves.Count,
                verifiedWaves = waves.Count(w => w.ScanToPackStatus == "VERIFIED"),
                totalNd43Labels = waves.Sum(w => w.Nd43SubLabelCount) + returns.Count(r => r.Nd43SubLabelReprint),
                gradeACount = returns.Count(r => r.QcGrade == "Grade A"),
                gradeBCount = returns.Count(r => r.QcGrade == "Grade B"),
                gradeCCount = returns.Count(r => r.QcGrade == "Grade C")
            },
            waves,
            returnInspections = returns
        };
    }

    public async Task<PickingWave> CreatePickingWaveAsync(AppDbContext db, CreatePickingWaveRequest req, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var carrier = string.IsNullOrWhiteSpace(req.CarrierName) ? "SPX Express" : req.CarrierName.Trim();
        var orders = string.IsNullOrWhiteSpace(req.OrderCodesCsv) ? "DH-261203, DH-261207" : req.OrderCodesCsv.Trim();
        var orderCount = orders.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;

        var wave = new PickingWave
        {
            WaveCode = $"WAVE-{now:HHmm}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            CarrierName = carrier,
            CutOffSlot = string.IsNullOrWhiteSpace(req.CutOffSlot) ? "16:00" : req.CutOffSlot.Trim(),
            OrderCodesCsv = orders,
            TotalOrders = Math.Max(1, orderCount),
            TotalUnits = Math.Max(orderCount, req.TotalUnits > 0 ? req.TotalUnits : orderCount * 2),
            ScannedUnits = 0,
            ScanToPackStatus = "IN_PROGRESS",
            QrSealBatch = $"QR-VN26-{now:MMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            Nd43SubLabelCount = 0,
            Status = "PICKING",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.PickingWaves.Add(wave);
        await db.SaveChangesAsync(ct);
        return wave;
    }

    public async Task<(bool Ok, string? Error, PickingWave? Result)> VerifyScanToPackAsync(
        AppDbContext db,
        int waveId,
        ScanToPackVerifyRequest req,
        CancellationToken ct)
    {
        var wave = await db.PickingWaves.FirstOrDefaultAsync(x => x.Id == waveId, ct);
        if (wave == null) return (false, $"Không tìm thấy Wave #{waveId}.", null);

        var scanned = (req.SkuCode ?? string.Empty).Trim().ToUpperInvariant();
        if (scanned.Length == 0) return (false, "Chưa có mã quét. Hãy quét mã SKU hoặc mã đơn.", null);
        var waveOrders = wave.OrderCodesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToUpperInvariant()).ToList();
        if (!waveOrders.Contains(scanned))
        {
            var waveLines = await db.OrderLines.AsNoTracking().Where(x => waveOrders.Contains(x.OrderCode)).ToListAsync(ct);
            if (!waveLines.Any(l => l.SkuCode == scanned || l.ComboBomJson.Contains($"\"{scanned}\"", StringComparison.OrdinalIgnoreCase)))
            {
                return (false, $"Mã '{scanned}' không thuộc đơn nào trong {wave.WaveCode}.", null);
            }
        }

        var now = DateTime.UtcNow;
        var addUnits = Math.Max(1, req.ScannedUnitsIncrement);
        if (addUnits > wave.TotalUnits - wave.ScannedUnits)
        {
            return (false, $"{wave.WaveCode} chỉ còn {wave.TotalUnits - wave.ScannedUnits} sản phẩm cần quét.", null);
        }
        wave.ScannedUnits += addUnits;
        wave.LastScannedSku = scanned;
        wave.Nd43SubLabelCount += addUnits;
        wave.ScanToPackStatus = wave.ScannedUnits >= wave.TotalUnits ? "VERIFIED" : "IN_PROGRESS";
        wave.Status = wave.ScanToPackStatus == "VERIFIED" ? "PACKED" : "PICKING";
        wave.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        return (true, null, wave);
    }

    public async Task<(bool Ok, string? Error, ReturnQcInspection? Result)> RecordReturnQcAsync(
        AppDbContext db,
        CreateReturnQcRequest req,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sku = req.SkuCode.Trim().ToUpperInvariant();
        var grade = req.QcGrade.Trim();
        var action = grade switch
        {
            "Grade A" => "Nhập lại bán",
            "Grade B" => "Đóng gói lại",
            "Grade C" => "Lỗi xưởng -> Debit Note 1688",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(action))
        {
            return (false, "QcGrade phải là 'Grade A', 'Grade B' hoặc 'Grade C'.", null);
        }

        var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == sku, ct);
        var debitCode = string.Empty;
        var qty = Math.Max(1, req.Quantity);
        var unitCost = req.UnitCostVnd > 0m ? req.UnitCostVnd : (offer != null ? Math.Round(offer.FactoryPriceCny * 3580m, 0) : 140000m);

        if (grade == "Grade C")
        {
            debitCode = $"DN1688-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}";
            var claimCny = Math.Round((unitCost * qty) / 3580m, 2);
            db.SupplierDebitNotes.Add(new SupplierDebitNote
            {
                DebitNoteCode = debitCode,
                SupplierCode = "SUP-1688",
                SupplierName = offer?.SupplierName ?? "Xưởng 1688 OEM",
                RmaCode = req.OrderCode.Trim().ToUpperInvariant(),
                PoCode = "PO-AUTO-QC",
                SkuCode = sku,
                DefectQty = qty,
                ClaimAmountCny = claimCny,
                ClaimAmountVnd = unitCost * qty,
                CnMessageTemplate = $"您好！退货质检发现 {qty} 件 {sku} 属于工厂不良品 (Grade C)，申请在下笔订单扣减 {claimCny} RMB。",
                Status = "DRAFT",
                CreatedAtUtc = now
            });
        }

        var inspection = new ReturnQcInspection
        {
            ReturnCode = $"RQC-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            OrderCode = req.OrderCode.Trim().ToUpperInvariant(),
            TrackingCode = req.TrackingCode.Trim().ToUpperInvariant(),
            SkuCode = sku,
            ProductName = offer?.ProductName ?? sku,
            QcGrade = grade,
            QcAction = action,
            SealQrCode = string.IsNullOrWhiteSpace(req.SealQrCode) ? $"QR-RET-{now:HHmm}" : req.SealQrCode.Trim().ToUpperInvariant(),
            UnboxingVideoNote = req.UnboxingVideoNote.Trim(),
            Nd43SubLabelReprint = grade == "Grade B" || req.Nd43SubLabelReprint,
            Quantity = qty,
            UnitCostVnd = unitCost,
            DebitNoteCode = debitCode,
            InspectedBy = "Kho & Đóng gói",
            InspectedAtUtc = now
        };

        db.ReturnQcInspections.Add(inspection);
        await db.SaveChangesAsync(ct);
        return (true, null, inspection);
    }

    public async Task<object> GetRmaAndDebitNotesAsync(AppDbContext db, CancellationToken ct)
    {
        var rmaCases = await db.RmaCases.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        var debitNotes = await db.SupplierDebitNotes.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        return new
        {
            rmaStates = Rma9States,
            summary = new
            {
                totalRma = rmaCases.Count,
                openRma = rmaCases.Count(x => x.State is not "ClosedRejected" and not "SupplierChargeback" and not "CarrierClaim"),
                totalDebitNotes = debitNotes.Count,
                totalClaimCny = debitNotes.Sum(x => x.ClaimAmountCny),
                totalClaimVnd = debitNotes.Sum(x => x.ClaimAmountVnd)
            },
            rmaCases,
            debitNotes
        };
    }

    public async Task<RmaCase> CreateRmaCaseAsync(AppDbContext db, CreateRmaCaseRequest req, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sku = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == sku, ct);
        var rma = new RmaCase
        {
            RmaCode = $"RMA-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
            OrderCode = req.OrderCode.Trim().ToUpperInvariant(),
            SkuCode = sku,
            ProductName = offer?.ProductName ?? sku,
            CustomerName = req.CustomerName.Trim(),
            MaskedPhone = OrderCodService.MaskPhone(req.Phone),
            State = "ReturnRequested",
            Reason = req.Reason.Trim(),
            QcGrade = string.IsNullOrWhiteSpace(req.QcGrade) ? "Grade B" : req.QcGrade.Trim(),
            RefundAmountVnd = req.RefundAmountVnd,
            EvidenceUrl = $"/verify?code=QR-{sku}",
            UpdatedAtUtc = now
        };
        db.RmaCases.Add(rma);
        await db.SaveChangesAsync(ct);
        return rma;
    }

    public async Task<(bool Ok, string? Error, object? Result)> TransitionRmaCaseAsync(
        AppDbContext db,
        int id,
        TransitionRmaRequest req,
        CancellationToken ct)
    {
        var rma = await db.RmaCases.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (rma == null) return (false, $"Không tìm thấy RMA #{id}.", null);

        var matched = Rma9States.FirstOrDefault(s => string.Equals(s, req.TargetState.Trim(), StringComparison.OrdinalIgnoreCase));
        if (matched == null) return (false, $"Trạng thái RMA '{req.TargetState}' không hợp lệ.", null);

        var now = DateTime.UtcNow;
        rma.State = matched;
        if (!string.IsNullOrWhiteSpace(req.QcGrade)) rma.QcGrade = req.QcGrade.Trim();
        if (req.CreateReplacementOrder && string.IsNullOrWhiteSpace(rma.ReplacementOrderCode))
        {
            rma.ReplacementOrderCode = $"{rma.OrderCode}-RPL";
        }
        rma.UpdatedAtUtc = now;

        SupplierDebitNote? createdDebit = null;
        if (matched == "SupplierChargeback" && !await db.SupplierDebitNotes.AnyAsync(x => x.RmaCode == rma.RmaCode, ct))
        {
            var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == rma.SkuCode, ct);
            var claimVnd = rma.RefundAmountVnd > 0m ? Math.Round(rma.RefundAmountVnd * 0.45m, 0) : 150000m;
            var claimCny = Math.Round(claimVnd / 3580m, 2);
            createdDebit = new SupplierDebitNote
            {
                DebitNoteCode = $"DN1688-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}",
                SupplierCode = "SUP-1688",
                SupplierName = offer?.SupplierName ?? "Xưởng 1688 OEM",
                RmaCode = rma.RmaCode,
                PoCode = "PO-RMA-LINK",
                SkuCode = rma.SkuCode,
                DefectQty = 1,
                ClaimAmountCny = claimCny,
                ClaimAmountVnd = claimVnd,
                CnMessageTemplate = $"您好！售后单 {rma.RmaCode} ({rma.SkuCode}) 确认工厂质量问题，申请补偿 {claimCny} RMB。",
                Status = "DRAFT",
                CreatedAtUtc = now
            };
            db.SupplierDebitNotes.Add(createdDebit);
        }

        await db.SaveChangesAsync(ct);
        return (true, null, new { rma, createdDebit });
    }

    public async Task<(bool Ok, string? Error, SupplierDebitNote? Result)> UpdateDebitNoteStatusAsync(
        AppDbContext db,
        int id,
        string status,
        CancellationToken ct)
    {
        var dn = await db.SupplierDebitNotes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (dn == null) return (false, $"Không tìm thấy Debit Note #{id}.", null);
        dn.Status = status.Trim().ToUpperInvariant();
        await db.SaveChangesAsync(ct);
        return (true, null, dn);
    }

    public async Task<object?> LookupPublicWarrantyQrAsync(AppDbContext db, string code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var key = code.Trim().ToUpperInvariant();

        var (record, matchedTicket, matchedOrder, matchedOffer) = await ResolveOrCreateWarrantyRecordAsync(db, key, ct);
        if (record == null) return null;

        // Luôn làm giàu thông tin phiếu CSKH / Đơn hàng / Nhãn phụ NĐ 43 thật nếu liên kết khớp
        matchedTicket ??= await FindMatchingTicketAsync(db, record.QrCode, key, ct);
        if (matchedOrder == null && matchedTicket != null && !string.IsNullOrWhiteSpace(matchedTicket.OrderCode))
        {
            var ordKey = matchedTicket.OrderCode.Trim().ToUpperInvariant();
            matchedOrder = await db.DropshipOrders.AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderCode.ToUpper() == ordKey, ct);
        }
        matchedOffer ??= await db.SupplierOffers.AsNoTracking()
            .FirstOrDefaultAsync(o => o.SkuCode.ToUpper() == record.SkuCode.ToUpper(), ct);
        var matchedProduct = await db.MasterProducts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.SkuCode.ToUpper() == record.SkuCode.ToUpper(), ct);
        var matchedVideo = await db.RenderedVideoAssets.AsNoTracking()
            // Video khách tự tải lên không được hiện như video chính hãng trên trang xác thực.
            .Where(v => v.CreatedBy != RenderedVideoAsset.GuestCreator)
            .OrderByDescending(v => v.SkuCode.ToUpper() == record.SkuCode.ToUpper())
            .ThenByDescending(v => v.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
        var pdfUrl = matchedTicket != null
            ? $"/api/v1/export/after-sales/{matchedTicket.Id}/warranty.pdf"
            : (matchedOffer != null ? $"/api/v1/export/sku/{matchedOffer.Id}/report.pdf" : string.Empty);

        var customerNameMasked = matchedTicket != null
            ? DropshipOpsSeeder.MaskCustomerName(matchedTicket.CustomerName)
            : (matchedOrder != null ? DropshipOpsSeeder.MaskCustomerName(matchedOrder.CustomerName) : string.Empty);

        var nd43SubLabel = new
        {
            productName = record.ProductName,
            skuCode = record.SkuCode,
            origin = "Trung Quốc (Made in China)",
            importer = record.ImporterName,
            importerAddress = "Tầng 5, Khu Công Nghệ Cao, TP. Thủ Đức, TP. Hồ Chí Minh",
            warehouse = record.WarehouseName,
            hsCode = record.HsCode,
            coFormENo = record.CoFormENo,
            manufacturedDate = record.ManufacturedDate,
            specs = matchedOffer != null
                ? $"Khối lượng tịnh: {matchedOffer.WeightKg:0.##} kg | Ngành hàng: {matchedOffer.Category} ({matchedOffer.SubNiche}) | Kiểm định xuất xưởng."
                : $"Sản phẩm chính hãng phân phối bởi {record.ImporterName}.",
            safetyWarning = "Bảo quản nơi khô ráo, dùng đúng nguồn điện/hướng dẫn đi kèm và giữ nguyên tem QR để hưởng bảo hành 12 tháng.",
            legalCompliance = "Đáp ứng đủ nội dung bắt buộc theo Nghị định 43/2017/NĐ-CP & Nghị định 111/2021/NĐ-CP."
        };

        return new
        {
            found = true,
            authentic = true,
            selfContainedVerifyPath = $"/verify?code={Uri.EscapeDataString(record.QrCode)}",
            qrCode = record.QrCode,
            batchCode = record.BatchCode,
            skuCode = record.SkuCode,
            productName = record.ProductName,
            category = matchedOffer?.Category ?? string.Empty,
            hsCode = record.HsCode,
            coFormENo = record.CoFormENo,
            importerName = record.ImporterName,
            warehouseName = record.WarehouseName,
            manufacturedDate = record.ManufacturedDate,
            warrantyMonths = record.WarrantyMonths,
            guideSummary = record.GuideSummary,
            customerPhoneMasked = !string.IsNullOrWhiteSpace(record.CustomerPhoneMasked)
                ? record.CustomerPhoneMasked
                : (matchedOrder?.MaskedPhone ?? string.Empty),
            activationStatus = record.ActivationStatus,
            activatedAtUtc = record.ActivatedAtUtc,
            ticketCode = matchedTicket?.TicketCode ?? string.Empty,
            orderCode = matchedTicket?.OrderCode ?? matchedOrder?.OrderCode ?? string.Empty,
            customerNameMasked,
            issueType = matchedTicket?.IssueType ?? string.Empty,
            ticketStatus = matchedTicket?.Status ?? string.Empty,
            ticketDescription = matchedTicket?.Description ?? string.Empty,
            orderChannel = matchedOrder?.Channel ?? string.Empty,
            orderProvince = matchedOrder?.Province ?? string.Empty,
            imageUrl = matchedProduct?.ImageUrl ?? string.Empty,
            videoUrl = matchedVideo?.VideoUrl ?? "/media/videos/christmas-gloves-2026-9x16.webm",
            videoTitle = matchedVideo?.Title ?? $"Video hướng dẫn & mở hộp {record.ProductName}",
            pdfUrl,
            nd43SubLabel
        };
    }

    public async Task<(bool Ok, string? Error, object? Result)> ActivatePublicWarrantyAsync(
        AppDbContext db,
        string code,
        string phone,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return (false, "Vui lòng nhập mã tem QR cần kích hoạt.", null);
        if (string.IsNullOrWhiteSpace(phone)) return (false, "Vui lòng nhập số điện thoại kích hoạt bảo hành.", null);

        var key = code.Trim().ToUpperInvariant();
        var (resolved, _, _, _) = await ResolveOrCreateWarrantyRecordAsync(db, key, ct);
        if (resolved == null) return (false, $"Không tìm thấy mã tem '{key}'.", null);

        var tracked = await db.WarrantyQrRecords.FirstOrDefaultAsync(x => x.Id == resolved.Id, ct);
        if (tracked == null) return (false, $"Không tìm thấy mã tem '{key}'.", null);

        // Trang công khai: chỉ nhận đúng mã trên tem, và người kích hoạt sau không ghi đè được người trước.
        if (!string.Equals(tracked.QrCode, key, StringComparison.OrdinalIgnoreCase))
            return (false, "Vui lòng nhập đúng mã in trên tem QR để kích hoạt.", null);
        var masked = OrderCodService.MaskPhone(phone);
        if (tracked.ActivatedAtUtc != null)
            return tracked.CustomerPhoneMasked == masked
                ? (true, null, await LookupPublicWarrantyQrAsync(db, tracked.QrCode, ct))
                : (false, "Tem này đã được kích hoạt bảo hành. Nếu bạn là chủ sản phẩm, vui lòng liên hệ CSKH.", null);
        if (phone.Count(char.IsDigit) is < 9 or > 12) return (false, "Số điện thoại chưa hợp lệ.", null);

        tracked.CustomerPhoneMasked = masked;
        tracked.ActivatedAtUtc = DateTime.UtcNow;
        tracked.ActivationStatus = "ACTIVATED";
        await db.SaveChangesAsync(ct);

        return (true, null, await LookupPublicWarrantyQrAsync(db, tracked.QrCode, ct));
    }

    private static async Task<AfterSalesTicket?> FindMatchingTicketAsync(
        AppDbContext db,
        string qrCode,
        string searchKey,
        CancellationToken ct)
    {
        var qrUpper = qrCode.Trim().ToUpperInvariant();
        return await db.AfterSalesTickets.AsNoTracking()
            .Where(t =>
                t.MiniStampCode.ToUpper() == qrUpper ||
                t.MiniStampCode.ToUpper() == searchKey ||
                t.TicketCode.ToUpper() == searchKey ||
                t.OrderCode.ToUpper() == searchKey)
            .OrderByDescending(t => t.MiniStampCode.ToUpper() == qrUpper ? 2 : 1)
            .ThenByDescending(t => t.UpdatedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    private static async Task<(WarrantyQrRecord? Record, AfterSalesTicket? Ticket, DropshipOrder? Order, SupplierOffer? Offer)>
        ResolveOrCreateWarrantyRecordAsync(AppDbContext db, string keyUpper, CancellationToken ct)
    {
        // 1. Tìm trực tiếp trong WarrantyQrRecords (không phân biệt hoa thường)
        var existing = await db.WarrantyQrRecords.AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.QrCode.ToUpper() == keyUpper ||
                x.BatchCode.ToUpper() == keyUpper ||
                x.SkuCode.ToUpper() == keyUpper, ct);

        if (existing != null)
        {
            return (existing, null, null, null);
        }

        // 2. Tìm trong AfterSalesTickets theo MiniStampCode / OrderCode / TicketCode -> liên kết SupplierOffers & tự lưu WarrantyQrRecord
        var ticket = await db.AfterSalesTickets.AsNoTracking()
            .FirstOrDefaultAsync(t =>
                t.MiniStampCode.ToUpper() == keyUpper ||
                t.OrderCode.ToUpper() == keyUpper ||
                t.TicketCode.ToUpper() == keyUpper, ct);

        if (ticket != null)
        {
            var skuKey = ticket.SkuCode.Trim().ToUpperInvariant();
            var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(o => o.SkuCode.ToUpper() == skuKey, ct);
            var order = !string.IsNullOrWhiteSpace(ticket.OrderCode)
                ? await db.DropshipOrders.AsNoTracking().FirstOrDefaultAsync(o => o.OrderCode.ToUpper() == ticket.OrderCode.ToUpper(), ct)
                : null;
            var batch = await db.ShipmentBatches.AsNoTracking()
                .Where(b => b.SkuCode.ToUpper() == skuKey)
                .OrderByDescending(b => b.UpdatedAtUtc)
                .FirstOrDefaultAsync(ct);

            var stampCode = !string.IsNullOrWhiteSpace(ticket.MiniStampCode)
                ? ticket.MiniStampCode.Trim().ToUpperInvariant()
                : $"MS-2026-{ticket.OrderCode.Trim().ToUpperInvariant()}";

            var byStamp = await db.WarrantyQrRecords.AsNoTracking()
                .FirstOrDefaultAsync(w => w.QrCode.ToUpper() == stampCode, ct);
            if (byStamp != null)
            {
                return (byStamp, ticket, order, offer);
            }

            var productName = !string.IsNullOrWhiteSpace(offer?.ProductName) ? offer.ProductName : ticket.ProductName;
            var maskedName = DropshipOpsSeeder.MaskCustomerName(ticket.CustomerName);
            var guide = $"Đơn hàng {ticket.OrderCode} · Phiếu {ticket.TicketCode} ({ticket.IssueType}) · Khách {maskedName}. " +
                        $"Nhãn phụ NĐ 43/2017 chuẩn chính hãng cho {productName}. " +
                        $"Giữ nguyên tem QR {stampCode} để hưởng bảo hành điện tử 12 tháng & đổi mới 1-1.";
            if (guide.Length > 395) guide = guide[..395];

            var created = new WarrantyQrRecord
            {
                QrCode = stampCode,
                BatchCode = !string.IsNullOrWhiteSpace(batch?.BatchCode)
                    ? batch.BatchCode
                    : DropshipOpsSeeder.DeriveBatchCodeFromStamp(stampCode, skuKey),
                SkuCode = skuKey,
                ProductName = productName,
                HsCode = !string.IsNullOrWhiteSpace(batch?.HsCode)
                    ? batch.HsCode
                    : DropshipOpsSeeder.GuessHsCodeForCategory(offer?.Category),
                CoFormENo = !string.IsNullOrWhiteSpace(batch?.CustomsDeclarationNo)
                    ? batch.CustomsDeclarationNo
                    : $"CO-FE-2612-{DropshipOpsSeeder.DeriveShortSegment(stampCode, skuKey)}",
                ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                WarehouseName = !string.IsNullOrWhiteSpace(batch?.DestinationWarehouse)
                    ? batch.DestinationWarehouse
                    : "Kho Thủ Đức HCM",
                ManufacturedDate = "2026-10",
                WarrantyMonths = 12,
                GuideSummary = guide,
                CustomerPhoneMasked = order?.MaskedPhone ?? string.Empty,
                ActivationStatus = "ACTIVE_UNCLAIMED"
            };

            db.WarrantyQrRecords.Add(created);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.Entry(created).State = EntityState.Detached;
                created = await db.WarrantyQrRecords.AsNoTracking()
                    .FirstAsync(w => w.QrCode.ToUpper() == stampCode, ct);
            }

            return (created, ticket, order, offer);
        }

        // 3. Tìm trong DropshipOrders theo OrderCode -> tự liên kết & lưu WarrantyQrRecord
        var directOrder = await db.DropshipOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderCode.ToUpper() == keyUpper, ct);
        if (directOrder != null)
        {
            var skuKey = directOrder.SkuCode.Trim().ToUpperInvariant();
            var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(o => o.SkuCode.ToUpper() == skuKey, ct);
            var qrCode = $"MS-{directOrder.OrderCode.Trim().ToUpperInvariant()}";
            var byOrderQr = await db.WarrantyQrRecords.AsNoTracking()
                .FirstOrDefaultAsync(w => w.QrCode.ToUpper() == qrCode, ct);
            if (byOrderQr != null)
            {
                return (byOrderQr, null, directOrder, offer);
            }

            var created = new WarrantyQrRecord
            {
                QrCode = qrCode,
                BatchCode = DropshipOpsSeeder.DeriveBatchCodeFromStamp(qrCode, skuKey),
                SkuCode = skuKey,
                ProductName = offer?.ProductName ?? directOrder.ProductName,
                HsCode = DropshipOpsSeeder.GuessHsCodeForCategory(offer?.Category),
                CoFormENo = $"CO-FE-2612-{DropshipOpsSeeder.DeriveShortSegment(qrCode, skuKey)}",
                ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                WarehouseName = "Kho Thủ Đức HCM",
                ManufacturedDate = "2026-10",
                WarrantyMonths = 12,
                GuideSummary = $"Đơn hàng {directOrder.OrderCode} ({directOrder.Channel}) · HDSD chuẩn NĐ 43 cho {offer?.ProductName ?? directOrder.ProductName}.",
                CustomerPhoneMasked = directOrder.MaskedPhone,
                ActivationStatus = "ACTIVE_UNCLAIMED"
            };
            db.WarrantyQrRecords.Add(created);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.Entry(created).State = EntityState.Detached;
                created = await db.WarrantyQrRecords.AsNoTracking().FirstAsync(w => w.QrCode.ToUpper() == qrCode, ct);
            }

            return (created, null, directOrder, offer);
        }

        // 4. Tìm trong SupplierOffers theo SkuCode -> tự lưu WarrantyQrRecord cho SKU
        var directOffer = await db.SupplierOffers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SkuCode.ToUpper() == keyUpper, ct);
        if (directOffer == null) return (null, null, null, null);

        var skuQr = $"QR-{directOffer.SkuCode.ToUpperInvariant()}";
        var bySkuQr = await db.WarrantyQrRecords.AsNoTracking()
            .FirstOrDefaultAsync(w => w.QrCode.ToUpper() == skuQr, ct);
        if (bySkuQr != null)
        {
            return (bySkuQr, null, null, directOffer);
        }

        var skuRecord = new WarrantyQrRecord
        {
            QrCode = skuQr,
            BatchCode = $"LOT-2612-{directOffer.SkuCode.ToUpperInvariant()}",
            SkuCode = directOffer.SkuCode.ToUpperInvariant(),
            ProductName = directOffer.ProductName,
            HsCode = DropshipOpsSeeder.GuessHsCodeForCategory(directOffer.Category),
            CoFormENo = "CO-FE-2612-AUTO",
            ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
            WarehouseName = "Kho Thủ Đức HCM",
            ManufacturedDate = "2026-10",
            WarrantyMonths = 12,
            GuideSummary = $"Hướng dẫn sử dụng chuẩn NĐ 43 cho {directOffer.ProductName}. Kiểm tra nguồn điện và giữ tem QR còn nguyên vẹn.",
            CustomerPhoneMasked = string.Empty,
            ActivationStatus = "ACTIVE_UNCLAIMED"
        };
        db.WarrantyQrRecords.Add(skuRecord);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.Entry(skuRecord).State = EntityState.Detached;
            skuRecord = await db.WarrantyQrRecords.AsNoTracking().FirstAsync(w => w.QrCode.ToUpper() == skuQr, ct);
        }

        return (skuRecord, null, null, directOffer);
    }

    private static List<object> BuildComboBom(string comboSku, string? composition, int parentQty)
    {
        if (!string.IsNullOrWhiteSpace(composition))
        {
            return composition.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(part => (object)new { sku = part, qty = parentQty })
                .ToList();
        }
        return new List<object>
        {
            new { sku = "OFF-LIGHTBAR-PRO", qty = parentQty },
            new { sku = "OFF-STAND-ALU", qty = parentQty },
            new { sku = $"PKG-{comboSku}", qty = parentQty }
        };
    }
}

public sealed class OrderLineInputDto
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal UnitSalePriceVnd { get; set; }
    public string SplitGroup { get; set; } = "MAIN";
}

public sealed class CreateMultiLineOrderRequest
{
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = "Khách hàng mới";
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập số điện thoại khách hàng.")]
    public string Phone { get; set; } = string.Empty;
    public string Channel { get; set; } = "TikTok Shop";
    public string Province { get; set; } = "TP. Hồ Chí Minh";
    public string PaymentMethod { get; set; } = "COD";
    public int PriorReturnCount { get; set; }
    public List<OrderLineInputDto> Lines { get; set; } = new();
}

public sealed class TransitionOrderStateRequest
{
    public string TargetState { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

public sealed class MergeOrdersRequest
{
    public string PrimaryOrderCode { get; set; } = string.Empty;
    public string SecondaryOrderCode { get; set; } = string.Empty;
}

public sealed class VietQrDepositRequest
{
    public bool MarkPaid { get; set; }
}

public sealed class DeliveryRescueRequest
{
    public string ActionNote { get; set; } = string.Empty;
}

public sealed class CreatePurchaseOrderRequest
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public int QuantityOrdered { get; set; } = 100;
    public decimal UnitPriceCny { get; set; }
    public decimal SpotRateVnd { get; set; } = 3550m;
    public decimal LockedRateVnd { get; set; } = 3585m;
}

public sealed class AdvancePoRequest
{
    public string Order1688Ref { get; set; } = string.Empty;
    public decimal LockedRateVnd { get; set; }
}

public sealed class CreateRmbPaymentRequest
{
    public string TrancheLabel { get; set; } = string.Empty;
    public string PaymentChannel { get; set; } = "Alipay Đại lý";
    public decimal AmountCny { get; set; }
    public decimal SpotRateVnd { get; set; }
    public decimal LockedRateVnd { get; set; }
    public decimal ServiceFeeVnd { get; set; }
}

public sealed class CreateConsolidationParcelRequest
{
    public string PoCode { get; set; } = string.Empty;
    public string CnWaybillCodes { get; set; } = string.Empty;
    public string WarehouseHub { get; set; } = "Đông Hưng";
    public decimal ActualWeightKg { get; set; } = 50m;
    public decimal LengthCm { get; set; } = 60m;
    public decimal WidthCm { get; set; } = 50m;
    public decimal HeightCm { get; set; } = 50m;
    public bool HasCoFormE { get; set; } = true;
    public string AllocationMethod { get; set; } = "BY_CHARGEABLE_WEIGHT";
}

public sealed class CreatePickingWaveRequest
{
    public string CarrierName { get; set; } = "SPX Express";
    public string CutOffSlot { get; set; } = "16:00";
    public string OrderCodesCsv { get; set; } = string.Empty;
    public int TotalUnits { get; set; }
}

public sealed class ScanToPackVerifyRequest
{
    public string SkuCode { get; set; } = string.Empty;
    public int ScannedUnitsIncrement { get; set; } = 1;
}

public sealed class CreateReturnQcRequest
{
    public string OrderCode { get; set; } = string.Empty;
    public string TrackingCode { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string QcGrade { get; set; } = "Grade A";
    public string SealQrCode { get; set; } = string.Empty;
    public string UnboxingVideoNote { get; set; } = string.Empty;
    public bool Nd43SubLabelReprint { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitCostVnd { get; set; }
}

public sealed class CreateRmaCaseRequest
{
    public string OrderCode { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string QcGrade { get; set; } = "Grade B";
    public decimal RefundAmountVnd { get; set; }
}

public sealed class TransitionRmaRequest
{
    public string TargetState { get; set; } = string.Empty;
    public string QcGrade { get; set; } = string.Empty;
    public bool CreateReplacementOrder { get; set; }
}

public sealed class UpdateDebitNoteStatusRequest
{
    public string Status { get; set; } = "SENT_1688";
}

public sealed class ActivateWarrantyRequest
{
    public string Phone { get; set; } = string.Empty;
}
