using System.Diagnostics;
using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>
/// Dịch vụ quản trị và thực thi Quy trình Dropshipping cấu hình động (CRUD, bật/tắt, tùy biến bước và chạy live theo SKU).
/// </summary>
public sealed class DropshipWorkflowService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<(List<DropshipWorkflowDto> Workflows, List<DropshipWorkflowRunLogDto> RecentLogs)> GetAllAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        var entities = await db.DropshipWorkflows
            .AsNoTracking()
            .OrderBy(x => x.Code)
            .ThenBy(x => x.Id)
            .ToListAsync(ct);

        var logs = await db.DropshipWorkflowRunLogs
            .AsNoTracking()
            .OrderByDescending(x => x.ExecutedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(ct);

        return (entities.Select(ToDto).ToList(), logs.Select(ToLogDto).ToList());
    }

    public async Task<DropshipWorkflowDto> CreateAsync(
        AppDbContext db,
        UpsertDropshipWorkflowRequest req,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var code = string.IsNullOrWhiteSpace(req.Code)
            ? $"DS-WF-{now:HHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : req.Code.Trim().ToUpperInvariant();

        var normalizedSteps = NormalizeSteps(req.Steps);

        var entity = new DropshipWorkflow
        {
            Code = code,
            Name = req.Name.Trim(),
            TriggerEvent = req.TriggerEvent.Trim(),
            Channel = req.Channel.Trim(),
            TargetSkuCode = string.IsNullOrWhiteSpace(req.TargetSkuCode) ? "OFF-LIGHTBAR-PRO" : req.TargetSkuCode.Trim().ToUpperInvariant(),
            DefaultMonthlyOrders = Math.Clamp(req.DefaultMonthlyOrders, 1, 100000),
            ThresholdRule = req.ThresholdRule.Trim(),
            Description = req.Description.Trim(),
            StepsJson = JsonSerializer.Serialize(normalizedSteps, JsonOpts),
            IsActive = req.IsActive,
            TotalRuns = 0,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.DropshipWorkflows.Add(entity);
        await db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<DropshipWorkflowDto?> UpdateAsync(
        AppDbContext db,
        int id,
        UpsertDropshipWorkflowRequest req,
        CancellationToken ct = default)
    {
        var entity = await db.DropshipWorkflows.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return null;

        if (!string.IsNullOrWhiteSpace(req.Code))
        {
            entity.Code = req.Code.Trim().ToUpperInvariant();
        }
        entity.Name = req.Name.Trim();
        entity.TriggerEvent = req.TriggerEvent.Trim();
        entity.Channel = req.Channel.Trim();
        entity.TargetSkuCode = string.IsNullOrWhiteSpace(req.TargetSkuCode)
            ? entity.TargetSkuCode
            : req.TargetSkuCode.Trim().ToUpperInvariant();
        entity.DefaultMonthlyOrders = Math.Clamp(req.DefaultMonthlyOrders, 1, 100000);
        entity.ThresholdRule = req.ThresholdRule.Trim();
        entity.Description = req.Description.Trim();
        entity.IsActive = req.IsActive;
        entity.StepsJson = JsonSerializer.Serialize(NormalizeSteps(req.Steps), JsonOpts);
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<DropshipWorkflowDto?> ToggleAsync(AppDbContext db, int id, CancellationToken ct = default)
    {
        var entity = await db.DropshipWorkflows.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return null;

        entity.IsActive = !entity.IsActive;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<bool> DeleteAsync(AppDbContext db, int id, CancellationToken ct = default)
    {
        var entity = await db.DropshipWorkflows.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return false;

        db.DropshipWorkflows.Remove(entity);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<(bool Found, string? Error, DropshipWorkflowRunResultDto? Result)> ExecuteWorkflowAsync(
        AppDbContext db,
        int workflowId,
        RunDropshipWorkflowRequest? req,
        ISourcingCalculatorService calc,
        LiveFxRateService fxService,
        CancellationToken ct = default)
    {
        var workflow = await db.DropshipWorkflows.FirstOrDefaultAsync(x => x.Id == workflowId, ct);
        if (workflow == null) return (false, null, null);

        var sw = Stopwatch.StartNew();

        var skuCode = string.IsNullOrWhiteSpace(req?.SkuCode)
            ? workflow.TargetSkuCode
            : req.SkuCode.Trim().ToUpperInvariant();

        var offer = await db.SupplierOffers.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.SkuCode == skuCode, ct)
                    ?? await db.SupplierOffers.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);

        if (offer == null)
        {
            return (true, "Chưa có dữ liệu nguồn hàng SKU để thực thi quy trình.", null);
        }

        var cnyRate = req?.CnyRate;
        if (!cnyRate.HasValue)
        {
            var fx = await fxService.GetLiveFxAsync(false, ct);
            cnyRate = fx.CnyToVnd;
        }

        var defaultChannel = workflow.Channel.Contains("Ads", StringComparison.OrdinalIgnoreCase)
            ? "ads_landing"
            : "tiktok_affiliate";

        var evalOpts = calc.NormalizeOptions(
            cnyRate,
            req?.Mode ?? (workflow.Code == "DS-WF-03" ? "bulk" : "retail"),
            req?.Channel ?? defaultChannel,
            req?.ReturnRatePct ?? 12m);

        var eval = calc.Evaluate(offer, evalOpts);
        var monthlyOrders = Math.Clamp(req?.MonthlyOrders ?? workflow.DefaultMonthlyOrders, 1, 100000);

        var salePrice = eval.TargetSalePriceVnd > 0 ? eval.TargetSalePriceVnd : eval.MarketPriceTikTokVn;
        var deliveredOrders = Math.Round(monthlyOrders * (1m - evalOpts.ReturnRatePct / 100m), 0, MidpointRounding.AwayFromZero);
        var estimatedRevenue = Math.Round(deliveredOrders * salePrice, 0, MidpointRounding.AwayFromZero);
        var estimatedNetProfit = Math.Round(monthlyOrders * eval.NetProfitVnd, 0, MidpointRounding.AwayFromZero);
        var poQty = Math.Max(offer.Moq, Math.Min(monthlyOrders, Math.Max(30, monthlyOrders / 2)));
        var poBudget = Math.Round(poQty * eval.LandedCostBulkVnd, 0, MidpointRounding.AwayFromZero);

        var codHighRiskCount = await db.DropshipOrders.CountAsync(o => o.RiskScore > 60 && o.Status != "Giao thành công", ct);
        var lowStockBatches = await db.ShipmentBatches
            .AsNoTracking()
            .Where(b => b.QuantityReceived > 0 && (b.QuantityReceived - b.QuantitySold - b.QuantityDamaged) <= 50)
            .CountAsync(ct);
        var openTickets = await db.AfterSalesTickets.CountAsync(t => t.Status != "Đã hoàn tất", ct);

        // Tính thuế / tiết kiệm theo ngữ cảnh quy trình
        var wfEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, evalOpts.Channel);
        var estimatedTaxOrSavings = workflow.Code switch
        {
            "DS-WF-02" => Math.Round(monthlyOrders * 0.05m * (28000m + salePrice * wfEcon.AdsPct), 0, MidpointRounding.AwayFromZero), // Tiết kiệm chống bom COD giảm 5% hoàn
            "DS-WF-03" => Math.Round(poQty * eval.LandedCostBulkVnd * 0.10m, 0, MidpointRounding.AwayFromZero), // Tiết kiệm thuế NK 10% nhờ C/O Form E
            "DS-WF-06" => Math.Round(estimatedRevenue * 0.015m, 0, MidpointRounding.AwayFromZero), // Thuế HKD 1.5% tham chiếu
            _ => Math.Max(0m, Math.Round((eval.LandedCostRetailVnd - eval.LandedCostBulkVnd) * poQty, 0, MidpointRounding.AwayFromZero))
        };

        var configuredSteps = ParseSteps(workflow.StepsJson);
        var trace = new List<WorkflowStepExecutionTraceDto>(configuredSteps.Count);

        foreach (var step in configuredSteps)
        {
            var (output, statusTag) = ComputeStepExecution(
                workflow, step, offer, eval, evalOpts, monthlyOrders, deliveredOrders,
                estimatedRevenue, estimatedNetProfit, estimatedTaxOrSavings, poQty, poBudget,
                codHighRiskCount, lowStockBatches, openTickets);

            trace.Add(new WorkflowStepExecutionTraceDto
            {
                StepOrder = step.StepOrder,
                Title = step.Title,
                OwnerRole = step.OwnerRole,
                ActionType = step.ActionType,
                RuleApplied = string.IsNullOrWhiteSpace(step.RuleHint) ? workflow.ThresholdRule : step.RuleHint,
                LiveOutput = output,
                StatusTag = statusTag
            });
        }

        sw.Stop();
        var now = DateTime.UtcNow;

        var summary = $"Thực thi '{workflow.Name}' trên SKU {offer.SkuCode} ({monthlyOrders:N0} đơn/tháng, tỷ giá {evalOpts.CnyRate:N0}đ): Doanh thu {estimatedRevenue:N0}đ, Lãi ròng {estimatedNetProfit:N0}đ ({eval.NetMarginPct:0.0}%), Ngân sách PO {poBudget:N0}đ.";
        if (summary.Length > 600) summary = summary[..600];

        var runLog = new DropshipWorkflowRunLog
        {
            WorkflowId = workflow.Id,
            WorkflowCode = workflow.Code,
            WorkflowName = workflow.Name,
            SkuCode = offer.SkuCode,
            MonthlyOrders = monthlyOrders,
            EstimatedRevenueVnd = estimatedRevenue,
            EstimatedNetProfitVnd = estimatedNetProfit,
            EstimatedTaxOrSavingsVnd = estimatedTaxOrSavings,
            PoBudgetVnd = poBudget,
            Status = eval.Verdict == "LOẠI" ? "Warning" : "Success",
            Summary = summary,
            StepTraceJson = JsonSerializer.Serialize(trace, JsonOpts),
            DurationMs = Math.Max(1, (int)sw.ElapsedMilliseconds),
            ExecutedAtUtc = now
        };

        workflow.TotalRuns += 1;
        workflow.LastRunAtUtc = now;
        workflow.UpdatedAtUtc = now;

        db.DropshipWorkflowRunLogs.Add(runLog);
        await db.SaveChangesAsync(ct);

        // Giữ tối đa 40 nhật ký chạy quy trình gần nhất để tránh phình DB trên Neon
        var staleLogs = await db.DropshipWorkflowRunLogs
            .OrderByDescending(x => x.Id)
            .Skip(40)
            .ToListAsync(ct);
        if (staleLogs.Count > 0)
        {
            db.DropshipWorkflowRunLogs.RemoveRange(staleLogs);
            await db.SaveChangesAsync(ct);
        }

        return (true, null, new DropshipWorkflowRunResultDto
        {
            Workflow = ToDto(workflow),
            RunLog = ToLogDto(runLog),
            CnyRateUsed = evalOpts.CnyRate,
            UnitLandedCostVnd = eval.ActiveLandedCostVnd,
            UnitSalePriceVnd = salePrice,
            UnitNetProfitVnd = eval.NetProfitVnd,
            NetMarginPct = eval.NetMarginPct,
            Verdict = eval.Verdict
        });
    }

    private static (string LiveOutput, string StatusTag) ComputeStepExecution(
        DropshipWorkflow wf,
        WorkflowStepConfigDto step,
        SupplierOffer offer,
        SupplierOfferEvaluatedDto eval,
        SourcingEvalOptions opts,
        int monthlyOrders,
        decimal deliveredOrders,
        decimal estimatedRevenue,
        decimal estimatedNetProfit,
        decimal estimatedTaxOrSavings,
        int poQty,
        decimal poBudget,
        int codHighRiskCount,
        int lowStockBatches,
        int openTickets)
    {
        var action = (step.ActionType ?? string.Empty).Trim().ToUpperInvariant();
        var titleLower = step.Title.ToLowerInvariant();

        if (action is "COD_RISK_GATE" or "COD_RISK_SCORE" || action.Contains("COD") || titleLower.Contains("cod") || titleLower.Contains("bom") || titleLower.Contains("zns"))
        {
            return ($"Phát hiện {codHighRiskCount} đơn rủi ro cao (>60 điểm). Chuyển VietQR/ZNS giúp giảm hoàn về 7% và tiết kiệm ~{estimatedTaxOrSavings:N0}đ/tháng.",
                codHighRiskCount > 0 ? "Cần gửi ZNS" : "An toàn");
        }

        if (action is "CUSTOMS_CO_CHECK" || action.Contains("CUSTOMS") || action.Contains("CO_FORM_E") || titleLower.Contains("chính ngạch") || titleLower.Contains("c/o") || titleLower.Contains("nhãn phụ"))
        {
            return ($"Nhập {poQty:N0} sp {offer.SkuCode}: C/O Form E miễn thuế NK 0% tiết kiệm ~{estimatedTaxOrSavings:N0}đ + Cấp {poQty:N0} nhãn phụ NĐ 43 & tem QR MiniStamp.",
                "Đạt chuẩn NĐ 43");
        }

        if (action is "PO_REORDER" or "PO_STOCK_CHECK" || action.Contains("PO") || titleLower.Contains("tồn kho") || titleLower.Contains("po") || titleLower.Contains("đặt xưởng"))
        {
            return ($"Cảnh báo {lowStockBatches} lô tồn kho thấp. Đề xuất lập PO {poQty:N0} sp tại {offer.SupplierName}: Ngân sách lô {poBudget:N0}đ (giá vốn lô {eval.LandedCostBulkVnd:N0}đ/sp).",
                lowStockBatches > 0 ? "Cần đặt PO ngay" : "Đủ tồn kho");
        }

        if (action is "WARRANTY_CSKH" || action.Contains("WARRANTY") || action.Contains("CSKH") || action.Contains("AFTERSALES") || titleLower.Contains("hậu mãi") || titleLower.Contains("đổi trả") || titleLower.Contains("bảo hành"))
        {
            return ($"Đang mở {openTickets} phiếu CSKH/Bảo hành. Lũy kế dự phòng hao hụt hoàn/lỗi {eval.ReturnLossPerOrderVnd:N0}đ/đơn (tỷ lệ {opts.ReturnRatePct:0}%).",
                openTickets > 5 ? "Theo dõi SLA" : "Đạt chuẩn SLA");
        }

        if (action is "VIDEO_CONTENT" || action.Contains("VIDEO") || titleLower.Contains("video") || titleLower.Contains("koc") || titleLower.Contains("content"))
        {
            return ($"Triển khai kịch bản Video 9:16 & Seeding KOC cho {offer.SkuCode}: Giá bán mục tiêu {eval.TargetSalePriceVnd:N0}đ, biên ròng {eval.NetMarginPct:0.0}% đủ ngân sách test Ads/Affiliate.",
                eval.NetMarginPct >= 15m ? "Sẵn sàng quay 9:16" : "Tối ưu Hook/Combo");
        }

        if (action is "TAX_INVOICE" or "TAX_RECONCILE" || action.Contains("TAX") || titleLower.Contains("thuế") || titleLower.Contains("hđđt") || titleLower.Contains("đối soát"))
        {
            return ($"Doanh thu thực {estimatedRevenue:N0}đ ({deliveredOrders:N0} đơn thành công) | Thuế HKD 1.5% tham chiếu {Math.Round(estimatedRevenue * 0.015m, 0):N0}đ | Lãi ròng dự phóng {estimatedNetProfit:N0}đ.",
                estimatedNetProfit > 0 ? "Lãi dương" : "Cảnh báo lỗ");
        }

        if (action is "SOURCING_SCAN" || action.Contains("SOURCING") || action.Contains("SAMPLE") || titleLower.Contains("mẫu") || titleLower.Contains("1688") || titleLower.Contains("săn nguồn"))
        {
            var sampleQty = Math.Max(offer.Moq, 10);
            var sampleCost = Math.Round(sampleQty * eval.LandedCostRetailVnd + 500000m, 0, MidpointRounding.AwayFromZero);
            return ($"Nguồn {offer.BadgeTier} ({offer.TrustScore:0.0}★): Giá vốn lẻ {eval.LandedCostRetailVnd:N0}đ, ngân sách test {sampleQty} mẫu ~{sampleCost:N0}đ. Kết luận: {eval.Verdict}.",
                eval.Verdict == "NÊN LÀM" ? "Đạt chuẩn Winner" : (eval.Verdict == "LOẠI" ? "Bẫy đỏ - Dừng" : "Cần Combo/Gom lô"));
        }

        if (action is "CHECK_KPI" or "CHECK_SKU")
        {
            return ($"Kiểm định KPI '{wf.Code}' cho {offer.SkuCode} ({monthlyOrders:N0} đơn/tháng): Lãi đơn vị {eval.NetProfitVnd:N0}đ ({eval.NetMarginPct:0.0}%), Lãi tháng {estimatedNetProfit:N0}đ.",
                eval.NetMarginPct >= 15m ? "Hoàn tất" : "Cần tối ưu");
        }

        return ($"Áp dụng quy trình '{wf.Code}' cho {offer.SkuCode} ({monthlyOrders:N0} đơn/tháng): Lãi đơn vị {eval.NetProfitVnd:N0}đ ({eval.NetMarginPct:0.0}%), Lãi tháng {estimatedNetProfit:N0}đ.",
            eval.NetMarginPct >= 15m ? "Hoàn tất" : "Cần tối ưu");
    }

    private static List<WorkflowStepConfigDto> NormalizeSteps(List<WorkflowStepConfigDto>? steps)
    {
        if (steps == null || steps.Count == 0)
        {
            return new List<WorkflowStepConfigDto>
            {
                new() { StepOrder = 1, Title = "Kiểm định SKU & Tồn kho", OwnerRole = "Vận hành", ActionType = "CHECK_SKU", RuleHint = "Biên ròng >= 15%", SlaHours = 4 },
                new() { StepOrder = 2, Title = "Thực thi nghiệp vụ & Đối soát", OwnerRole = "Tài chính", ActionType = "TAX_RECONCILE", RuleHint = "Khớp hóa đơn NĐ 70/2025", SlaHours = 12 }
            };
        }

        return steps
            .Select((s, idx) => new WorkflowStepConfigDto
            {
                StepOrder = idx + 1,
                Title = string.IsNullOrWhiteSpace(s.Title) ? $"Bước {idx + 1}" : s.Title.Trim(),
                OwnerRole = string.IsNullOrWhiteSpace(s.OwnerRole) ? "Vận hành" : s.OwnerRole.Trim(),
                ActionType = string.IsNullOrWhiteSpace(s.ActionType) ? "CHECK_KPI" : s.ActionType.Trim(),
                RuleHint = s.RuleHint?.Trim() ?? string.Empty,
                SlaHours = Math.Clamp(s.SlaHours, 0, 720)
            })
            .ToList();
    }

    private static List<WorkflowStepConfigDto> ParseSteps(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<WorkflowStepConfigDto>>(json, JsonOpts) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static DropshipWorkflowDto ToDto(DropshipWorkflow e) => new()
    {
        Id = e.Id,
        Code = e.Code,
        Name = e.Name,
        TriggerEvent = e.TriggerEvent,
        Channel = e.Channel,
        TargetSkuCode = e.TargetSkuCode,
        DefaultMonthlyOrders = e.DefaultMonthlyOrders,
        ThresholdRule = e.ThresholdRule,
        Description = e.Description,
        IsActive = e.IsActive,
        TotalRuns = e.TotalRuns,
        LastRunAtUtc = e.LastRunAtUtc,
        CreatedAtUtc = e.CreatedAtUtc,
        UpdatedAtUtc = e.UpdatedAtUtc,
        Steps = ParseSteps(e.StepsJson)
    };

    public static DropshipWorkflowRunLogDto ToLogDto(DropshipWorkflowRunLog l)
    {
        List<WorkflowStepExecutionTraceDto> trace;
        try
        {
            trace = JsonSerializer.Deserialize<List<WorkflowStepExecutionTraceDto>>(l.StepTraceJson, JsonOpts) ?? new();
        }
        catch
        {
            trace = new();
        }

        return new DropshipWorkflowRunLogDto
        {
            Id = l.Id,
            WorkflowId = l.WorkflowId,
            WorkflowCode = l.WorkflowCode,
            WorkflowName = l.WorkflowName,
            SkuCode = l.SkuCode,
            MonthlyOrders = l.MonthlyOrders,
            EstimatedRevenueVnd = l.EstimatedRevenueVnd,
            EstimatedNetProfitVnd = l.EstimatedNetProfitVnd,
            EstimatedTaxOrSavingsVnd = l.EstimatedTaxOrSavingsVnd,
            PoBudgetVnd = l.PoBudgetVnd,
            Status = l.Status,
            Summary = l.Summary,
            DurationMs = l.DurationMs,
            ExecutedAtUtc = l.ExecutedAtUtc,
            StepTrace = trace
        };
    }
}
