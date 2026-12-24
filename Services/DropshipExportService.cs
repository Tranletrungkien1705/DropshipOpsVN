using ClosedXML.Excel;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>
/// Dịch vụ xuất báo cáo Excel (.xlsx via ClosedXML) và PDF (.pdf via PdfSharpCore) chuẩn Tiếng Việt trên Windows &amp; Linux Docker.
/// </summary>
public sealed class DropshipExportService
{
    private const string BrandTeal = "#0F766E";
    private const string BrandTealSoft = "#F0FDFA";
    private const string BrandTealBorder = "#99F6E4";
    private const string SlateDark = "#0F172A";
    private const string SlateMuted = "#475569";
    private const string BorderLight = "#CBD5E1";
    private const string ZebraBg = "#F8FAFC";
    private const string SuccessBg = "#ECFDF5";
    private const string SuccessText = "#065F46";
    private const string WarningBg = "#FFFBEB";
    private const string WarningText = "#92400E";
    private const string DangerBg = "#FEF2F2";
    private const string DangerText = "#991B1B";

    private static readonly string[] CategoryOrder =
    {
        "Vật dụng văn phòng",
        "Công nghệ & Desk Setup",
        "Gia dụng thông minh",
        "Chăm sóc cá nhân",
        "Phụ kiện Ô tô & Du lịch",
        "Thú cưng & Học tập",
        "Mẹ & Bé",
        "Sức khỏe & Thể thao",
        "Thời trang & Phụ kiện (Không size)",
        "Smart Home & Decor",
        "Cắm trại & Outdoor",
        "Dụng cụ DIY & Sửa chữa",
        "Thiết bị Livestream & Creator",
        "Quà tặng Doanh nghiệp B2B",
        "Đồ chơi Giáo dục & STEM"
    };

    private readonly ISourcingCalculatorService _calc;
    private readonly SourcingIntelligenceService _intelligence;
    private readonly IShipmentLedgerService _ledger;
    private readonly OrderCodService _codService;

    public DropshipExportService(
        ISourcingCalculatorService calc,
        SourcingIntelligenceService intelligence,
        IShipmentLedgerService ledger,
        OrderCodService codService)
    {
        _calc = calc;
        _intelligence = intelligence;
        _ledger = ledger;
        _codService = codService;
    }

    // -------------------------------------------------------------------------
    // 1. SOURCING EXCEL (.xlsx - 3 Sheets)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportSourcingWorkbookAsync(
        AppDbContext db,
        decimal? cnyRate,
        string? mode,
        string? channel,
        decimal? returnRatePct,
        string? category,
        string? verdict,
        string? search,
        CancellationToken ct = default)
    {
        var options = _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct);
        var allOffers = await db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var allEvaluated = allOffers.Select(o => _calc.Evaluate(o, options)).ToList();

        IEnumerable<SupplierOfferEvaluatedDto> filtered = allEvaluated;
        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category.Trim(), "Tất cả", StringComparison.OrdinalIgnoreCase))
        {
            var catTrim = category.Trim();
            filtered = filtered.Where(x => string.Equals(x.Category, catTrim, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(verdict) && !string.Equals(verdict.Trim(), "Tất cả", StringComparison.OrdinalIgnoreCase))
        {
            var verdictTrim = verdict.Trim();
            filtered = filtered.Where(x => string.Equals(x.Verdict, verdictTrim, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(x =>
                x.SkuCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SupplierName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SupplierRegion.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SubNiche.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SearchKeywordCn.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var items = filtered
            .OrderBy(x => x.ActiveLandedCostVnd)
            .ThenByDescending(x => x.NetMarginPct)
            .ToList();

        using var wb = new XLWorkbook();

        // Sheet 1: NguonHang_1688
        var ws1 = wb.Worksheets.Add("NguonHang_1688");
        var headers1 = new[]
        {
            "SKU", "Tên SP", "Ngành", "Xưởng 1688", "Uy tín", "Giá xưởng ¥",
            "Ship nội địa ¥/kiện", "Vốn lẻ VNĐ", "Vốn lô >500kg", "Giá TikTok VN",
            "Giá mục tiêu", "Hệ số", "Lãi ròng", "Biên ròng %", "Kết luận",
            "Kênh tối ưu", "Chiến lược Combo"
        };
        var widths1 = new double[] { 20, 36, 24, 28, 12, 13, 16, 16, 16, 16, 16, 10, 16, 13, 18, 28, 42 };
        SetupSheetHeader(ws1, headers1, widths1);

        var row = 2;
        foreach (var item in items)
        {
            ws1.Cell(row, 1).Value = item.SkuCode;
            ws1.Cell(row, 2).Value = item.ProductName;
            ws1.Cell(row, 3).Value = item.Category;
            ws1.Cell(row, 4).Value = item.SupplierName;
            ws1.Cell(row, 5).Value = $"{item.TrustScore:0.0}★ ({item.YearsInBusiness}y)";
            SetCnyCell(ws1.Cell(row, 6), item.FactoryPriceCny);
            SetCnyCell(ws1.Cell(row, 7), item.DomesticCnShipCny);
            SetVndCell(ws1.Cell(row, 8), item.LandedCostRetailVnd);
            SetVndCell(ws1.Cell(row, 9), item.LandedCostBulkVnd);
            SetVndCell(ws1.Cell(row, 10), item.MarketPriceTikTokVn);
            SetVndCell(ws1.Cell(row, 11), item.TargetSalePriceVnd);
            ws1.Cell(row, 12).Value = (double)item.PriceMultiple;
            ws1.Cell(row, 12).Style.NumberFormat.Format = "0.00\"x\"";
            SetVndCell(ws1.Cell(row, 13), item.NetProfitVnd);
            SetPctCell(ws1.Cell(row, 14), item.NetMarginPct);
            ws1.Cell(row, 15).Value = item.Verdict;
            ws1.Cell(row, 16).Value = string.Join(", ", item.BestPlatforms);
            ws1.Cell(row, 17).Value = string.IsNullOrWhiteSpace(item.ComboIdea) ? item.CostDownStrategy : item.ComboIdea;

            StyleDataRow(ws1, row, headers1.Length);
            ApplyVerdictCellStyle(ws1.Cell(row, 15), item.Verdict);
            row++;
        }

        // Sheet 2: SoSanh_6San
        var ws2 = wb.Worksheets.Add("SoSanh_6San");
        var headers2 = new[]
        {
            "SKU", "Tên SP", "Ngành", "Sàn / Nguồn (6 Nền tảng)", "Vai trò",
            "Giá ước tính VNĐ", "Thời gian / Lead Time", "Độ tin cậy / Biên", "Ghi chú chi tiết"
        };
        var widths2 = new double[] { 20, 34, 22, 32, 24, 18, 22, 26, 48 };
        SetupSheetHeader(ws2, headers2, widths2);

        row = 2;
        foreach (var item in items)
        {
            foreach (var pb in item.PlatformBenchmarks)
            {
                ws2.Cell(row, 1).Value = item.SkuCode;
                ws2.Cell(row, 2).Value = item.ProductName;
                ws2.Cell(row, 3).Value = item.Category;
                ws2.Cell(row, 4).Value = pb.PlatformName;
                ws2.Cell(row, 5).Value = pb.RoleLabel;
                SetVndCell(ws2.Cell(row, 6), pb.EstimatedPriceVnd);
                ws2.Cell(row, 7).Value = pb.LeadTimeLabel;
                ws2.Cell(row, 8).Value = pb.TrustLevel;
                ws2.Cell(row, 9).Value = pb.Note;
                StyleDataRow(ws2, row, headers2.Length);
                row++;
            }
        }

        // Sheet 3: TongHop_15Nganh
        var ws3 = wb.Worksheets.Add("TongHop_15Nganh");
        var headers3 = new[]
        {
            "Ngành hàng", "Tổng SKU", "NÊN LÀM", "COMBO / GOM LÔ", "LOẠI (Bẫy đỏ)",
            "Tỷ lệ Thắng %", "Vốn thấp nhất", "Biên ròng tốt nhất %", "Biên ròng TB %",
            "Hệ số TB", "Kênh tối ưu", "Playbook khuyến nghị"
        };
        var widths3 = new double[] { 28, 11, 11, 15, 14, 14, 16, 18, 15, 11, 34, 48 };
        SetupSheetHeader(ws3, headers3, widths3);

        var categorySummaries = BuildCategorySummaries(items.Count > 0 ? items : allEvaluated);
        row = 2;
        foreach (var cat in categorySummaries)
        {
            ws3.Cell(row, 1).Value = cat.Category;
            ws3.Cell(row, 2).Value = cat.TotalOffers;
            ws3.Cell(row, 3).Value = cat.WinnerCount;
            ws3.Cell(row, 4).Value = cat.ComboOrBulkCount;
            ws3.Cell(row, 5).Value = cat.TrapCount;
            SetPctCell(ws3.Cell(row, 6), cat.WinnerRatePct);
            SetVndCell(ws3.Cell(row, 7), cat.CheapestLandedCostVnd);
            SetPctCell(ws3.Cell(row, 8), cat.BestNetMarginPct);
            SetPctCell(ws3.Cell(row, 9), cat.AvgNetMarginPct);
            ws3.Cell(row, 10).Value = (double)cat.AvgPriceMultiple;
            ws3.Cell(row, 10).Style.NumberFormat.Format = "0.00\"x\"";
            ws3.Cell(row, 11).Value = cat.BestChannels;
            ws3.Cell(row, 12).Value = cat.RecommendedPlaybook;
            StyleDataRow(ws3, row, headers3.Length);
            row++;
        }

        return SaveWorkbookToBytes(wb);
    }

    // -------------------------------------------------------------------------
    // 2. SKU 360° REPORT PDF (.pdf)
    // -------------------------------------------------------------------------
    public async Task<byte[]?> ExportSkuReportPdfAsync(
        AppDbContext db,
        int id,
        decimal? cnyRate,
        string? mode,
        string? channel,
        decimal? returnRatePct,
        CancellationToken ct = default)
    {
        var offer = await db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (offer == null) return null;

        var opt = _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct);
        var dto = _calc.Evaluate(offer, opt);
        var ma = dto.MultiAngle;
        var comp = ma.ComplianceOps;

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · BÁO CÁO PHÂN TÍCH SKU 360°",
            $"{dto.SkuCode} — {dto.ProductName}",
            $"Ngành: {dto.Category} ({dto.SubNiche}) · Xưởng: {dto.SupplierName} ({dto.BadgeTier} {dto.TrustScore:0.0}★) · Tỷ giá {opt.CnyRate:N0}đ/¥ · Hoàn {opt.ReturnRatePct:0}%",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Phân tích SKU {dto.SkuCode}",
            landscape: false,
            badgeText: dto.Verdict);

        pdf.AddKpiRow(
        [
            ("Vốn lẻ / Vốn lô >500kg", $"{FmtVnd(dto.LandedCostRetailVnd)} / {FmtVnd(dto.LandedCostBulkVnd)}", $"Lô mẫu {dto.SampleOrderQtyUsed} sp · MOQ {dto.Moq}", "teal"),
            ("Giá TikTok / Mục tiêu", $"{FmtVnd(dto.MarketPriceTikTokVn)} / {FmtVnd(dto.TargetSalePriceVnd)}", $"Hệ số {dto.PriceMultiple:0.00}x · Biên gộp {dto.GrossMarginPct:0.0}%", "ink"),
            ("Lãi ròng & Biên ròng", $"{FmtSignedVnd(dto.NetProfitVnd)} ({dto.NetMarginPct:0.0}%)", $"Phí sàn {dto.PlatformFeePctApplied:0.#}% + {FmtVnd(dto.FixedOrderFeeVnd)}", dto.NetProfitVnd >= 0 ? "ok" : "danger"),
            ("Kênh tối ưu & Kết luận", dto.Verdict, dto.BestPlatforms.Count > 0 ? dto.BestPlatforms[0] : opt.Channel, GetVerdictTone(dto.Verdict))
        ]);

        pdf.AddParagraph(dto.VerdictReason, italic: true);

        pdf.AddSectionHeading("1. Bảng Đối chiếu 6 Sàn TMĐT & Nguồn hàng (1688 -> Tổng kho VN)");
        pdf.AddTable(
            ["Nền tảng", "Vai trò", "Giá ước tính", "Thời gian / Tin cậy", "Ghi chú & Phí sàn"],
            [2.2f, 1.5f, 1.3f, 1.7f, 3.3f],
            dto.PlatformBenchmarks.Select(pb => (IReadOnlyList<string>)
            [
                pb.PlatformName,
                pb.RoleLabel,
                FmtVnd(pb.EstimatedPriceVnd),
                $"{pb.LeadTimeLabel}\n{pb.TrustLevel}",
                pb.Note
            ]).ToList(),
            [false, false, true, false, false]);

        pdf.AddSectionHeading("2. Ma trận 4 Kịch bản P&L (Bán lẻ / Combo / C/O Form E / B2B)");
        pdf.AddTable(
            ["Kịch bản", "SL", "Vốn/đơn", "Giá bán", "Phí & Ads", "Lãi ròng (Biên)", "Kết luận"],
            [2.3f, 0.7f, 1.3f, 1.3f, 1.4f, 1.4f, 1.6f],
            ma.Scenarios.Select(sc => (IReadOnlyList<string>)
            [
                sc.Title,
                $"{sc.PackSize}",
                FmtVnd(sc.UnitLandedCostVnd),
                FmtVnd(sc.SalePriceVnd),
                FmtVnd(sc.PlatformAndAdsCostVnd + sc.ReturnLossVnd),
                $"{FmtSignedVnd(sc.NetProfitPerOrderVnd)} ({sc.NetMarginPct:0.0}%)",
                sc.Verdict
            ]).ToList(),
            [false, true, true, true, true, true, false]);

        pdf.AddSectionHeading("3. Bảng Đối thủ Định danh tại Việt Nam (2025–2026)");
        pdf.AddTable(
            ["Đối thủ", "Kênh", "Khoảng giá", "Lợi thế của họ", "Khe hở ta đánh vào"],
            [2.1f, 1.4f, 1.7f, 2.4f, 2.4f],
            ma.Competitors.Select(cp => (IReadOnlyList<string>)
            [
                cp.CompetitorName,
                cp.Channel,
                $"{cp.PriceRangeLabel} ({cp.TypicalPackSize})",
                cp.EdgeOverUs,
                cp.WeaknessToExploit
            ]).ToList());

        pdf.AddSectionHeading("4. Phản biện Bull vs Bear & Điểm nghẽn Đánh giá 1–2★");
        var bullLines = ma.BullCase.Select(b => $"• {b}").ToList();
        if (!string.IsNullOrWhiteSpace(ma.GoCriteria)) bullLines.Add($"Điều kiện GO: {ma.GoCriteria}");
        var bearLines = ma.BearCase.Select(b => $"• {b}").ToList();
        if (!string.IsNullOrWhiteSpace(ma.StopLossCriteria)) bearLines.Add($"Cắt lỗ / STOP: {ma.StopLossCriteria}");
        pdf.AddTwoColumnInfoBoxes(
            "KỊCH BẢN LẠC QUAN (BULL CASE)", bullLines,
            "KỊCH BẢN RỦI RO (BEAR CASE)", bearLines,
            leftTone: "ok", rightTone: "danger");

        if (ma.BuyerPainPoints.Count > 0)
        {
            pdf.AddTable(
                ["Nỗi đau Khách hàng (1–2★)", "Tần suất", "Giải pháp hóa giải & Tăng điểm 5★"],
                [3.5f, 1.7f, 4.8f],
                ma.BuyerPainPoints.Select(pp => (IReadOnlyList<string>)
                [
                    pp.Complaint, pp.FrequencyLabel, pp.WinningCounterMove
                ]).ToList());
        }

        pdf.AddSectionHeading("5. Khung Pháp lý: HS Code, C/O Form E & Phí sàn 2026");
        pdf.AddBulletBox(string.Empty,
        [
            $"• Mã HS tham chiếu: {comp.HsCodeHint}",
            $"• Thuế NK MFN vs C/O Form E: {comp.ImportDutyMfnVsFormE}",
            $"• Kiểm tra chuyên ngành / Hợp quy: {comp.SpecializedInspection}",
            $"• Phí sàn 2026 — Shopee: {comp.ShopeeFee2026} | TikTok: {comp.TikTokFee2026} | Lazada: {comp.LazadaFee2026}",
            $"• Tỷ lệ hoàn COD ngành: {comp.TypicalCodReturnBand} · Đóng gói & Bảo hành: {comp.PackagingAndWarrantyNote}"
        ], tone: "slate");

        pdf.AddSectionHeading("6. Chiến lược Cost-Down & Combo B2B");
        var strategyLines = new List<string>
        {
            $"• Chiến lược Cost-Down: {(string.IsNullOrWhiteSpace(dto.CostDownStrategy) ? "Đàm phán OEM trắng bỏ hộp màu, ghép lô >500kg đi line chính ngạch." : dto.CostDownStrategy)}",
            $"• Ý tưởng Combo / B2B: {(string.IsNullOrWhiteSpace(dto.ComboIdea) ? "Ghép bộ 2–3 món nâng AOV > 250.000đ giảm tỷ trọng phí hạ tầng 3.000đ." : dto.ComboIdea)}"
        };
        if (!string.IsNullOrWhiteSpace(dto.Notes)) strategyLines.Add($"• Ghi chú vận hành: {dto.Notes}");
        pdf.AddBulletBox(string.Empty, strategyLines, tone: "teal");

        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 3. SHIPMENT LEDGER EXCEL (.xlsx - 4 Sheets)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportLedgerWorkbookAsync(AppDbContext db, CancellationToken ct = default)
    {
        var overview = await _ledger.GetOverviewAsync(db, null, null, null, ct);
        var batches = overview.Batches;

        using var wb = new XLWorkbook();

        // Sheet 1: LoHang_TongHop
        var ws1 = wb.Worksheets.Add("LoHang_TongHop");
        var headers1 = new[]
        {
            "Mã lô", "SKU", "Tên sản phẩm", "Nhà cung cấp", "HS Code", "Chế độ thuế",
            "C/O Form E", "SL đặt", "Thực nhận", "Đã bán", "Hỏng", "Tồn khả dụng",
            "Tổng vốn Landed", "Vốn/SP", "Doanh thu dự kiến", "Tổng thuế phải nộp",
            "Tiết kiệm C/O", "Lãi ròng sau thuế", "Biên ròng %", "ROI %", "Trạng thái SLA"
        };
        var widths1 = new double[] { 18, 18, 30, 24, 14, 24, 12, 10, 10, 10, 9, 13, 18, 14, 18, 18, 16, 18, 13, 11, 16 };
        SetupSheetHeader(ws1, headers1, widths1);

        var row = 2;
        foreach (var b in batches)
        {
            ws1.Cell(row, 1).Value = b.BatchCode;
            ws1.Cell(row, 2).Value = b.SkuCode;
            ws1.Cell(row, 3).Value = b.ProductName;
            ws1.Cell(row, 4).Value = b.SupplierName;
            ws1.Cell(row, 5).Value = b.HsCode;
            ws1.Cell(row, 6).Value = string.IsNullOrWhiteSpace(b.Breakdown.TaxRegimeLabel) ? b.TaxEntityType : b.Breakdown.TaxRegimeLabel;
            ws1.Cell(row, 7).Value = b.HasCoFormE ? "Có (0% NK)" : "Không";
            ws1.Cell(row, 8).Value = b.QuantityOrdered;
            ws1.Cell(row, 9).Value = b.QuantityReceived;
            ws1.Cell(row, 10).Value = b.QuantitySold;
            ws1.Cell(row, 11).Value = b.QuantityDamaged;
            ws1.Cell(row, 12).Value = b.StockAvailable;
            SetVndCell(ws1.Cell(row, 13), b.Breakdown.TotalLandedBatchCostVnd);
            SetVndCell(ws1.Cell(row, 14), b.Breakdown.LandedCostPerUnitVnd);
            SetVndCell(ws1.Cell(row, 15), b.Breakdown.ProjectedRevenueVnd);
            SetVndCell(ws1.Cell(row, 16), b.Breakdown.TotalTaxPayableVnd);
            SetVndCell(ws1.Cell(row, 17), b.Breakdown.CoFormEDutySavingsVnd);
            SetVndCell(ws1.Cell(row, 18), b.Breakdown.NetProfitAfterTaxVnd);
            SetPctCell(ws1.Cell(row, 19), b.Breakdown.NetMarginAfterTaxPct);
            SetPctCell(ws1.Cell(row, 20), b.Breakdown.RoiPct);
            ws1.Cell(row, 21).Value = b.SlaStatus;
            StyleDataRow(ws1, row, headers1.Length);
            row++;
        }

        // Sheet 2: SoSanh_7CheDoThue
        var ws2 = wb.Worksheets.Add("SoSanh_7CheDoThue");
        var headers2 = new[]
        {
            "Mã lô", "SKU", "Mã chế độ", "Tên chế độ thuế 2026", "Ngưỡng doanh thu",
            "Khấu trừ VAT", "Thuế NK + VAT NK", "VAT nội địa nộp", "Thuế TN/HKD",
            "Tổng thuế phải nộp", "Lãi ròng sau thuế", "Biên ròng %", "Tối ưu nhất", "Căn cứ pháp lý"
        };
        var widths2 = new double[] { 18, 18, 22, 36, 16, 14, 17, 17, 16, 18, 18, 13, 13, 36 };
        SetupSheetHeader(ws2, headers2, widths2);

        row = 2;
        foreach (var b in batches)
        {
            var simReq = BuildSimReqFromBatch(b);
            var cmp = _ledger.CompareAllRegimes(simReq);
            foreach (var r in cmp.Regimes)
            {
                ws2.Cell(row, 1).Value = b.BatchCode;
                ws2.Cell(row, 2).Value = b.SkuCode;
                ws2.Cell(row, 3).Value = r.RegimeCode;
                ws2.Cell(row, 4).Value = r.RegimeName;
                ws2.Cell(row, 5).Value = r.RevenueTierLabel;
                ws2.Cell(row, 6).Value = r.VatDeductionEligible ? "Được khấu trừ" : "Không";
                SetVndCell(ws2.Cell(row, 7), r.Breakdown.ImportDutyVnd + r.Breakdown.ImportVatVnd);
                SetVndCell(ws2.Cell(row, 8), r.Breakdown.NetVatPayableVnd);
                SetVndCell(ws2.Cell(row, 9), r.Breakdown.IncomeTaxVnd);
                SetVndCell(ws2.Cell(row, 10), r.Breakdown.TotalTaxPayableVnd);
                SetVndCell(ws2.Cell(row, 11), r.Breakdown.NetProfitAfterTaxVnd);
                SetPctCell(ws2.Cell(row, 12), r.Breakdown.NetMarginAfterTaxPct);
                ws2.Cell(row, 13).Value = r.IsHighestNetProfit ? "TỐI ƯU NHẤT" : string.Empty;
                ws2.Cell(row, 14).Value = r.LawCitation;
                StyleDataRow(ws2, row, headers2.Length);
                row++;
            }
        }

        // Sheet 3: ButToanKep_TT133
        var ws3 = wb.Worksheets.Add("ButToanKep_TT133");
        var headers3 = new[]
        {
            "Mã lô", "SKU", "STT", "Số chứng từ", "Chặng nghiệp vụ",
            "Tài khoản Nợ", "Tài khoản Có", "Diễn giải hạch toán TT 133", "Số tiền VNĐ"
        };
        var widths3 = new double[] { 18, 18, 7, 18, 28, 16, 16, 46, 18 };
        SetupSheetHeader(ws3, headers3, widths3);

        row = 2;
        foreach (var b in batches)
        {
            foreach (var je in b.AccountingEntries)
            {
                ws3.Cell(row, 1).Value = b.BatchCode;
                ws3.Cell(row, 2).Value = b.SkuCode;
                ws3.Cell(row, 3).Value = je.LineNo;
                ws3.Cell(row, 4).Value = je.VoucherCode;
                ws3.Cell(row, 5).Value = je.StageLabel;
                ws3.Cell(row, 6).Value = je.DebitAccount;
                ws3.Cell(row, 7).Value = je.CreditAccount;
                ws3.Cell(row, 8).Value = je.Description;
                SetVndCell(ws3.Cell(row, 9), je.AmountVnd);
                StyleDataRow(ws3, row, headers3.Length);
                row++;
            }
        }

        // Sheet 4: ChiPhi_TonKho
        var ws4 = wb.Worksheets.Add("ChiPhi_TonKho");
        var headers4 = new[]
        {
            "Mã lô", "SKU", "Loại dữ liệu", "Kho / Hạng mục chi phí", "Số lượng / VAT",
            "Số tiền VNĐ", "Mã tham chiếu", "Ghi chú / Diễn giải", "Thời gian (UTC)"
        };
        var widths4 = new double[] { 18, 18, 16, 28, 16, 18, 20, 42, 18 };
        SetupSheetHeader(ws4, headers4, widths4);

        row = 2;
        foreach (var b in batches)
        {
            foreach (var exp in b.Expenses)
            {
                ws4.Cell(row, 1).Value = b.BatchCode;
                ws4.Cell(row, 2).Value = b.SkuCode;
                ws4.Cell(row, 3).Value = "Chi phí lô";
                ws4.Cell(row, 4).Value = exp.ExpenseType;
                ws4.Cell(row, 5).Value = exp.HasVatInvoice ? "Có HĐ VAT" : "Không VAT";
                SetVndCell(ws4.Cell(row, 6), exp.AmountVnd);
                ws4.Cell(row, 7).Value = b.InvoiceNumber;
                ws4.Cell(row, 8).Value = exp.Description;
                ws4.Cell(row, 9).Value = exp.IncurredAtUtc.ToString("yyyy-MM-dd HH:mm");
                StyleDataRow(ws4, row, headers4.Length);
                row++;
            }

            foreach (var mv in b.Movements)
            {
                ws4.Cell(row, 1).Value = b.BatchCode;
                ws4.Cell(row, 2).Value = b.SkuCode;
                ws4.Cell(row, 3).Value = $"Kho: {mv.MovementType}";
                ws4.Cell(row, 4).Value = mv.WarehouseName;
                ws4.Cell(row, 5).Value = $"{mv.Quantity} sp";
                SetVndCell(ws4.Cell(row, 6), mv.Quantity * b.Breakdown.LandedCostPerUnitVnd);
                ws4.Cell(row, 7).Value = mv.ReferenceCode;
                ws4.Cell(row, 8).Value = mv.Note;
                ws4.Cell(row, 9).Value = mv.MovedAtUtc.ToString("yyyy-MM-dd HH:mm");
                StyleDataRow(ws4, row, headers4.Length);
                row++;
            }
        }

        return SaveWorkbookToBytes(wb);
    }

    // -------------------------------------------------------------------------
    // 4. BATCH P&L & 7 TAX REGIMES PDF (.pdf)
    // -------------------------------------------------------------------------
    public async Task<byte[]?> ExportBatchPnlPdfAsync(AppDbContext db, int id, CancellationToken ct = default)
    {
        var batch = await _ledger.GetBatchByIdAsync(db, id, ct);
        if (batch == null) return null;

        var br = batch.Breakdown;
        var cmp = _ledger.CompareAllRegimes(BuildSimReqFromBatch(batch));

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · PHIẾU QUYẾT TOÁN LÔ HÀNG, P&L 7 CHẾ ĐỘ THUẾ 2026 & 7 BÚT TOÁN KÉP",
            $"{batch.BatchCode} — {batch.ProductName}",
            $"SKU: {batch.SkuCode} · NCC: {batch.SupplierName} · HS Code: {batch.HsCode} · {(batch.HasCoFormE ? "Có C/O Form E (0% NK)" : "Không C/O Form E")} · Tờ khai: {batch.CustomsDeclarationNo}",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Quyết toán lô {batch.BatchCode}",
            landscape: false,
            badgeText: batch.SlaStatus);

        pdf.AddKpiRow(
        [
            ("Tổng vốn Landed Lô", FmtVnd(br.TotalLandedBatchCostVnd), $"Vốn/SP: {FmtVnd(br.LandedCostPerUnitVnd)} ({br.SellableUnits} sp bán)", "teal"),
            ("Doanh thu dự kiến", FmtVnd(br.ProjectedRevenueVnd), $"Thực thu: {FmtVnd(br.RealizedRevenueVnd)} · Đã bán {batch.QuantitySold}/{batch.QuantityOrdered}", "ink"),
            ("Tổng Thuế phải nộp", FmtVnd(br.TotalTaxPayableVnd), $"Tiết kiệm C/O Form E: {FmtVnd(br.CoFormEDutySavingsVnd)}", "warn"),
            ("Lãi ròng sau thuế", FmtSignedVnd(br.NetProfitAfterTaxVnd), $"Biên ròng {br.NetMarginAfterTaxPct:0.0}% · ROI {br.RoiPct:0.0}% · Hòa vốn {br.BreakEvenUnits} sp", br.NetProfitAfterTaxVnd >= 0 ? "ok" : "danger")
        ]);

        pdf.AddSectionHeading($"1. Quyết toán Giá vốn & P&L Chế độ hiện hành ({br.TaxRegimeLabel})");
        pdf.AddTable(
            ["Khoản mục quyết toán", "Giá trị VNĐ", "Diễn giải / Tham chiếu"],
            [4.3f, 2.3f, 3.4f],
            [
                ["Tiền hàng tại xưởng TQ", FmtVnd(br.FactoryTotalVnd), $"{batch.QuantityOrdered} sp × {batch.FactoryUnitPriceCny:0.##}¥ × {batch.CnyRate:N0}đ"],
                ["Cước nội địa TQ + Cước quốc tế + Thủ tục HQ", FmtVnd(br.DomesticCnFreightVnd + br.InternationalFreightVnd + br.CustomsBrokerFeeVnd), $"CIF: {FmtVnd(br.CifValueVnd)}"],
                ["Thuế Nhập khẩu & Thuế VAT khâu NK", FmtVnd(br.ImportDutyVnd + br.ImportVatVnd), $"NK {FmtVnd(br.ImportDutyVnd)} · VAT NK {FmtVnd(br.ImportVatVnd)}"],
                ["Chi phí phát sinh kho / kiểm định / tem", FmtVnd(br.TotalIncidentalExpensesVnd), $"VAT đầu vào chi phí: {FmtVnd(br.ExpenseInputVatVnd)}"],
                ["Phí sàn TMĐT + Ads + Tổn thất hoàn COD", FmtVnd(br.PlatformFeeVnd + br.AdsCostVnd + br.CodReturnLossVnd), $"Sàn {batch.PlatformFeePct:0.#}% · Hoàn {batch.ReturnRatePct:0.#}%"],
                ["VAT nội địa phải nộp (sau khấu trừ)", FmtVnd(br.NetVatPayableVnd), $"VAT ra {FmtVnd(br.DomesticOutputVatVnd)} - VAT khấu trừ {FmtVnd(br.DeductibleInputVatVnd)}"],
                ["Thuế Thu nhập (TNDN / TNCN HKD)", FmtVnd(br.IncomeTaxVnd), br.TaxLawReference],
                ["LÃI RÒNG SAU THUẾ THỰC NHẬN", FmtSignedVnd(br.NetProfitAfterTaxVnd), $"Biên ròng {br.NetMarginAfterTaxPct:0.0}% · ROI {br.RoiPct:0.0}%"]
            ],
            [false, true, false]);

        pdf.AddSectionHeading("2. Đối chiếu 7 Chế độ Thuế Việt Nam 2026 (Tối ưu cấu trúc pháp nhân)");
        pdf.AddTable(
            ["Chế độ thuế 2026", "Ngưỡng DT", "Thuế NK/VAT", "Tổng thuế", "Lãi ròng", "Ghi chú"],
            [3.1f, 1.4f, 1.5f, 1.4f, 1.6f, 1.0f],
            cmp.Regimes.Select(r => (IReadOnlyList<string>)
            [
                r.RegimeName,
                r.RevenueTierLabel,
                FmtVnd(r.Breakdown.ImportDutyVnd + r.Breakdown.NetVatPayableVnd),
                FmtVnd(r.Breakdown.TotalTaxPayableVnd),
                $"{FmtSignedVnd(r.Breakdown.NetProfitAfterTaxVnd)} ({r.Breakdown.NetMarginAfterTaxPct:0.0}%)",
                r.IsHighestNetProfit ? "Tối ưu" : (r.VatDeductionEligible ? "Khấu trừ" : "Trực tiếp")
            ]).ToList(),
            [false, false, true, true, true, false]);

        pdf.AddSectionHeading("3. 7 Bút toán Hạch toán Kép Chuẩn Thông tư 133/2016/TT-BTC");
        pdf.AddTable(
            ["#", "Chứng từ", "Chặng", "Nợ", "Có", "Diễn giải", "Số tiền"],
            [0.5f, 1.5f, 2.2f, 0.9f, 0.9f, 2.6f, 1.4f],
            batch.AccountingEntries.Select(je => (IReadOnlyList<string>)
            [
                $"{je.LineNo}", je.VoucherCode, je.StageLabel, je.DebitAccount, je.CreditAccount, je.Description, FmtVnd(je.AmountVnd)
            ]).ToList(),
            [true, false, false, true, true, false, true]);

        if (br.LegalNotes.Count > 0)
        {
            pdf.AddBulletBox("LƯU Ý PHÁP LÝ & KIỂM TOÁN THUẾ 2026", br.LegalNotes.Select(n => $"• {n}").ToList(), tone: "teal");
        }

        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 5. ORDERS EXCEL (.xlsx - 1 Sheet)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportOrdersWorkbookAsync(AppDbContext db, CancellationToken ct = default)
    {
        var orders = await db.DropshipOrders
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DonHang_COD");
        var headers = new[]
        {
            "Mã đơn", "Kênh", "Khách", "SĐT", "Tỉnh/TP", "SKU", "SL",
            "Doanh thu", "Giá vốn", "Phí sàn/Ads", "Lãi ròng", "Rủi ro COD /100",
            "Thanh toán", "Trạng thái"
        };
        var widths = new double[] { 20, 18, 22, 14, 18, 20, 7, 16, 16, 16, 16, 16, 13, 18 };
        SetupSheetHeader(ws, headers, widths);

        var row = 2;
        foreach (var o in orders)
        {
            ws.Cell(row, 1).Value = o.OrderCode;
            ws.Cell(row, 2).Value = o.Channel;
            ws.Cell(row, 3).Value = PublicPrivacy.Name(o.CustomerName);
            ws.Cell(row, 4).Value = o.MaskedPhone;
            ws.Cell(row, 5).Value = o.Province;
            ws.Cell(row, 6).Value = o.SkuCode;
            ws.Cell(row, 7).Value = o.Quantity;
            SetVndCell(ws.Cell(row, 8), o.TotalValueVnd);
            SetVndCell(ws.Cell(row, 9), o.LandedCostTotalVnd);
            SetVndCell(ws.Cell(row, 10), o.PlatformAndShipCostVnd);
            SetVndCell(ws.Cell(row, 11), o.NetProfitVnd);
            ws.Cell(row, 12).Value = $"{o.RiskScore}/100 ({o.RiskLevel})";
            ws.Cell(row, 13).Value = o.PaymentMethod;
            ws.Cell(row, 14).Value = o.Status;
            StyleDataRow(ws, row, headers.Length);
            row++;
        }

        return SaveWorkbookToBytes(wb);
    }

    // -------------------------------------------------------------------------
    // 6. ORDER PACKING SLIP & COD RISK PDF (.pdf)
    // -------------------------------------------------------------------------
    public async Task<byte[]?> ExportOrderSlipPdfAsync(AppDbContext db, int id, CancellationToken ct = default)
    {
        var order = await db.DropshipOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (order == null) return null;

        var risk = _codService.EvaluateCodRisk(order.PaymentMethod, order.TotalValueVnd, order.Channel, order.PriorReturnCount, order.Province);
        var miniStampCode = $"MS-2026-{order.SkuCode.ToUpperInvariant()}";

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · PHIẾU GIAO HÀNG, ĐÓNG GÓI & CẢNH BÁO RỦI RO COD",
            $"Đơn hàng {order.OrderCode} — {order.Channel}",
            $"ĐVVC: {order.CarrierName} · Thanh toán: {order.PaymentMethod} · Trạng thái: {order.Status} · Ngày tạo: {order.CreatedAtUtc:dd/MM/yyyy HH:mm} UTC",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Phiếu giao {order.OrderCode}",
            landscape: false,
            badgeText: order.RiskLevel);

        pdf.AddTwoColumnInfoBoxes(
            "THÔNG TIN NGƯỜI NHẬN",
            [
                $"• Khách hàng: {DropshipOpsSeeder.MaskCustomerName(order.CustomerName)}",
                $"• Số điện thoại: {order.MaskedPhone}",
                $"• Tỉnh / TP giao: {order.Province}",
                $"• Lịch sử hoàn trước đó: {order.PriorReturnCount} lần · ZNS: {(order.ZnsConfirmed ? "Đã xác nhận" : "Chưa xác nhận")}"
            ],
            "THÔNG TIN VẬN ĐƠN & THU HỘ",
            [
                $"• Mã đơn: {order.OrderCode}",
                $"• Hãng vận chuyển: {order.CarrierName}",
                $"• Phương thức: {order.PaymentMethod}",
                $"• Thu hộ COD: {(order.PaymentMethod == "COD" ? FmtVnd(order.TotalValueVnd) : "0đ (Đã thanh toán VietQR)")}"
            ],
            leftTone: "slate", rightTone: "teal");

        pdf.AddSectionHeading("1. Chi tiết Sản phẩm Xuất kho & Tem QR MiniStamp");
        pdf.AddTable(
            ["Mã SKU", "Tên sản phẩm & Quy cách tem", "SL", "Đơn giá", "Thành tiền"],
            [2.0f, 4.0f, 0.8f, 1.6f, 1.6f],
            [
                [order.SkuCode, $"{order.ProductName}\nTem QR MiniStamp: {miniStampCode}", $"{order.Quantity}", FmtVnd(order.UnitSalePriceVnd), FmtVnd(order.TotalValueVnd)]
            ],
            [false, false, true, true, true]);

        pdf.AddSectionHeading("2. Waterfall P&L Đơn hàng");
        pdf.AddTable(
            ["Khoản mục", "Số tiền VNĐ", "Ghi chú"],
            [4.5f, 2.5f, 3.0f],
            [
                ["(+) Doanh thu đơn hàng", FmtVnd(order.TotalValueVnd), $"{order.Quantity} sp × {FmtVnd(order.UnitSalePriceVnd)}"],
                ["(-) Giá vốn hàng hóa (Landed Cost)", $"-{FmtVnd(order.LandedCostTotalVnd)}", "Giá nhập TQ/Kho VN về tay"],
                ["(-) Phí sàn, Ads & Vận chuyển", $"-{FmtVnd(order.PlatformAndShipCostVnd)}", $"Kênh {order.Channel} · {order.CarrierName}"],
                ["(=) LÃI RÒNG ĐƠN HÀNG", FmtSignedVnd(order.NetProfitVnd), order.Status == "Hoàn COD" ? "Đã trừ thiệt hại hoàn COD" : "Dự kiến khi giao thành công"]
            ],
            [false, true, false]);

        var riskTone = order.RiskScore > 60 ? "danger" : (order.RiskScore >= 35 ? "warn" : "ok");
        pdf.AddSectionHeading("3. Đánh giá & Cảnh báo Rủi ro Bom COD");
        var riskLines = new List<string> { $"Điểm rủi ro COD: {order.RiskScore}/100 ({order.RiskLevel}) — {order.RecommendedAction}" };
        riskLines.AddRange(risk.RiskFactors.Select(f => $"• {f}"));
        pdf.AddBulletBox(string.Empty, riskLines, tone: riskTone);

        pdf.AddBulletBox(
            "LƯU Ý BẮT BUỘC KHI ĐÓNG GÓI — NHÃN PHỤ NĐ 43/2017 & TEM QR MINISTAMP",
            [
                "1. Kiểm tra đủ nhãn phụ tiếng Việt (Tên hàng, Xuất xứ TQ, Đơn vị NK & PP, HDSD, Cảnh báo an toàn) theo NĐ 43/2017 & NĐ 111/2021.",
                $"2. Dán tem QR niêm phong {miniStampCode} trên mép hộp và quay clip đóng gói rõ mã vận đơn để chống tráo hoàn."
            ],
            tone: "teal");

        pdf.AddSignatureRow(["Người lập phiếu", "Kho đóng gói (QC)", "ĐVVC bàn giao", "Khách hàng ký nhận"]);

        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 7. KOC AFFILIATE EXCEL (.xlsx - 1 Sheet)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportKocWorkbookAsync(AppDbContext db, CancellationToken ct = default)
    {
        var campaigns = (await db.KocCampaigns
            .AsNoTracking()
            .ToListAsync(ct))
            .OrderByDescending(x => x.GmvVnd)
            .ThenByDescending(x => x.Id)
            .ToList();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("KOC_Affiliate_Thue");
        var headers = new[]
        {
            "Mã chiến dịch", "KOC", "Handle", "Kênh", "SKU", "GMV", "Đơn",
            "Hoa hồng %", "Chi phí KOC", "ROAS", "ROI %",
            "Thuế NĐ 117 7% / TNCN 10%", "Trạng thái"
        };
        var widths = new double[] { 20, 22, 20, 16, 20, 16, 9, 13, 16, 10, 12, 24, 16 };
        SetupSheetHeader(ws, headers, widths);

        var row = 2;
        foreach (var k in campaigns)
        {
            var totalCost = k.BookingFeeVnd + k.SampleCostVnd + k.CommissionVnd;
            var roas = totalCost > 0m ? Math.Round(k.GmvVnd / totalCost, 2, MidpointRounding.AwayFromZero) : 0m;
            var totalTax = k.AffiliateTax7PctVnd + k.BookingPit10PctVnd;

            ws.Cell(row, 1).Value = k.CampaignCode;
            ws.Cell(row, 2).Value = PublicPrivacy.Name(k.KocName);
            ws.Cell(row, 3).Value = k.KocHandle;
            ws.Cell(row, 4).Value = k.Platform;
            ws.Cell(row, 5).Value = k.SkuCode;
            SetVndCell(ws.Cell(row, 6), k.GmvVnd);
            ws.Cell(row, 7).Value = k.OrdersGenerated;
            SetPctCell(ws.Cell(row, 8), k.CommissionPct);
            SetVndCell(ws.Cell(row, 9), totalCost);
            ws.Cell(row, 10).Value = (double)roas;
            ws.Cell(row, 10).Style.NumberFormat.Format = "0.00\"x\"";
            SetPctCell(ws.Cell(row, 11), k.RoiPct);
            SetVndCell(ws.Cell(row, 12), totalTax);
            ws.Cell(row, 13).Value = k.Status;
            StyleDataRow(ws, row, headers.Length);
            row++;
        }

        return SaveWorkbookToBytes(wb);
    }

    // -------------------------------------------------------------------------
    // 8. KOC TAX STATEMENT PDF (.pdf)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportKocTaxStatementPdfAsync(AppDbContext db, CancellationToken ct = default)
    {
        var campaigns = (await db.KocCampaigns
            .AsNoTracking()
            .ToListAsync(ct))
            .OrderByDescending(x => x.GmvVnd)
            .ThenByDescending(x => x.Id)
            .ToList();

        var totalGmv = campaigns.Sum(x => x.GmvVnd);
        var totalComm = campaigns.Sum(x => x.CommissionVnd);
        var totalAff7 = campaigns.Sum(x => x.AffiliateTax7PctVnd);
        var totalPit10 = campaigns.Sum(x => x.BookingPit10PctVnd);
        var totalNet = campaigns.Sum(x => x.NetPayoutToKocVnd);
        var totalBooking = campaigns.Sum(x => x.BookingFeeVnd);

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · BẢNG KÊ ĐỐI SOÁT CHIẾN DỊCH KOC & CHỨNG TỪ KHẤU TRỪ THUẾ 2026",
            "Quyết toán Hoa hồng Affiliate 7% (NĐ 117/2025) & TNCN Booking 10% (TT 111/2013)",
            $"Tổng số chiến dịch: {campaigns.Count} · Kỳ đối soát: {DateTime.UtcNow:MM/yyyy} · Tuân thủ NĐ 117/2025/NĐ-CP & Điều 25 TT 111/2013/TT-BTC",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            "DropshipOpsVN · Đối soát thuế KOC 2026",
            landscape: false,
            badgeText: "ĐỐI SOÁT THUẾ 2026");

        pdf.AddKpiRow(
        [
            ("Tổng GMV KOC mang về", FmtVnd(totalGmv), $"{campaigns.Sum(x => x.OrdersGenerated)} đơn hàng phát sinh", "teal"),
            ("Tổng Booking & Hoa hồng", FmtVnd(totalBooking + totalComm), $"Booking: {FmtVnd(totalBooking)} · HH: {FmtVnd(totalComm)}", "ink"),
            ("Tổng Thuế khấu trừ", FmtVnd(totalAff7 + totalPit10), $"NĐ117 (7%): {FmtVnd(totalAff7)} · TT111 (10%): {FmtVnd(totalPit10)}", "warn"),
            ("Thực chi KOC sau thuế", FmtVnd(totalNet), "Số tiền thanh toán ròng qua chuyển khoản", "ok")
        ]);

        pdf.AddSectionHeading("1. Bảng kê Chi tiết Chiến dịch & Nghĩa vụ Khấu trừ Thuế KOC");
        pdf.AddTable(
            ["Mã CD", "KOC / Kênh", "SKU", "GMV / Đơn", "Booking / HH", "Thuế 7% NĐ117", "TNCN 10% TT111", "Thực chi KOC"],
            [1.3f, 1.8f, 1.2f, 1.3f, 1.3f, 1.1f, 1.1f, 1.3f],
            campaigns.Select(k => (IReadOnlyList<string>)
            [
                k.CampaignCode,
                $"{PublicPrivacy.Name(k.KocName)} ({k.KocHandle} · {k.Platform})",
                k.SkuCode,
                $"{FmtVnd(k.GmvVnd)} ({k.OrdersGenerated} đơn)",
                $"{FmtVnd(k.BookingFeeVnd)} / HH: {FmtVnd(k.CommissionVnd)}",
                FmtVnd(k.AffiliateTax7PctVnd),
                FmtVnd(k.BookingPit10PctVnd),
                FmtVnd(k.NetPayoutToKocVnd)
            ]).ToList(),
            [false, false, false, true, true, true, true, true]);

        pdf.AddBulletBox(
            "CĂN CỨ KHẤU TRỪ & NỘP THAY THUẾ 2026",
            [
                "• Nghị định 117/2025/NĐ-CP: Hoa hồng Affiliate KOC chịu thuế 5% GTGT + 2% TNCN = 7% trên doanh thu hoa hồng.",
                "• Điều 25 Thông tư 111/2013/TT-BTC: Chi trả phí booking/review cho cá nhân không ký HĐLĐ từ 2.000.000đ/lần trở lên bắt buộc khấu trừ 10% TNCN tại nguồn.",
                "• Doanh nghiệp lập chứng từ khấu trừ thuế TNCN điện tử theo NĐ 70/2025/NĐ-CP cho các khoản đã khấu trừ 10%."
            ],
            tone: "teal");

        pdf.AddSignatureRow(["Người lập bảng kê", "Kế toán thuế", "Giám đốc duyệt chi"]);

        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 9. AFTER-SALES EXCEL (.xlsx - 1 Sheet)
    // -------------------------------------------------------------------------
    public async Task<byte[]> ExportAfterSalesWorkbookAsync(AppDbContext db, CancellationToken ct = default)
    {
        var tickets = await db.AfterSalesTickets
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("HauMai_BaoHanh_SLA");
        var headers = new[]
        {
            "Mã phiếu", "Mã đơn", "Khách", "SKU", "Phân loại",
            "Ưu tiên", "SLA giờ", "Trạng thái", "Hướng xử lý"
        };
        var widths = new double[] { 20, 20, 22, 20, 24, 13, 12, 22, 46 };
        SetupSheetHeader(ws, headers, widths);

        var row = 2;
        foreach (var tk in tickets)
        {
            ws.Cell(row, 1).Value = tk.TicketCode;
            ws.Cell(row, 2).Value = tk.OrderCode;
            ws.Cell(row, 3).Value = PublicPrivacy.Name(tk.CustomerName);
            ws.Cell(row, 4).Value = tk.SkuCode;
            ws.Cell(row, 5).Value = tk.IssueType;
            ws.Cell(row, 6).Value = tk.Priority;
            ws.Cell(row, 7).Value = tk.SlaTargetHours;
            ws.Cell(row, 8).Value = tk.Status;
            ws.Cell(row, 9).Value = string.IsNullOrWhiteSpace(tk.ResolutionNote) ? tk.Description : tk.ResolutionNote;
            StyleDataRow(ws, row, headers.Length);
            row++;
        }

        return SaveWorkbookToBytes(wb);
    }

    // -------------------------------------------------------------------------
    // 10. AFTER-SALES WARRANTY & ND 43 SUB-LABEL PDF (.pdf)
    // -------------------------------------------------------------------------
    public async Task<byte[]?> ExportWarrantyPdfAsync(AppDbContext db, int id, CancellationToken ct = default)
    {
        var ticket = await db.AfterSalesTickets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (ticket == null) return null;

        var offer = await db.SupplierOffers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SkuCode == ticket.SkuCode, ct);

        var batch = await db.ShipmentBatches.AsNoTracking()
            .Where(b => b.SkuCode == ticket.SkuCode)
            .OrderByDescending(b => b.UpdatedAtUtc)
            .FirstOrDefaultAsync(ct);

        var hsCode = !string.IsNullOrWhiteSpace(batch?.HsCode)
            ? batch.HsCode
            : GuessHsCode(offer?.Category ?? string.Empty);

        var stampCode = !string.IsNullOrWhiteSpace(ticket.MiniStampCode)
            ? ticket.MiniStampCode
            : (!string.IsNullOrWhiteSpace(batch?.MiniStampBatchCode) ? batch.MiniStampBatchCode : $"MS-2026-{ticket.SkuCode}");

        var specs = offer != null
            ? $"Khối lượng tịnh: {offer.WeightKg:0.##} kg | Ngành hàng: {offer.Category} ({offer.SubNiche}) | Chất liệu chuẩn kiểm định xưởng."
            : $"Mã SKU: {ticket.SkuCode} | Sản phẩm chính hãng nhập khẩu chính ngạch.";

        var usage = $"Kiểm tra đủ phụ kiện cho '{ticket.ProductName}', dùng đúng nguồn điện khuyến nghị và quét mã QR MiniStamp ({stampCode}) để kích hoạt bảo hành 12 tháng.";
        var safety = "Bảo quản nơi khô ráo, tránh ẩm ướt/nguồn nhiệt cao; tuân thủ hướng dẫn an toàn đi kèm sản phẩm.";

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · PHIẾU TIẾP NHẬN BẢO HÀNH / ĐỔI TRẢ 1-1 & THÔNG TIN NHÃN PHỤ NĐ 43/2017",
            $"Phiếu {ticket.TicketCode} — {ticket.ProductName}",
            $"Mã đơn: {ticket.OrderCode} · Khách hàng: {DropshipOpsSeeder.MaskCustomerName(ticket.CustomerName)} · Phân loại: {ticket.IssueType} · Ưu tiên: {ticket.Priority} · SLA: {ticket.SlaTargetHours}h",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Phiếu bảo hành {ticket.TicketCode}",
            landscape: false,
            badgeText: ticket.Status);

        pdf.AddKpiRow(
        [
            ("Phân loại & Ưu tiên", ticket.IssueType, $"Mức độ: {ticket.Priority} · Trạng thái: {ticket.Status}", "teal"),
            ("Cam kết SLA Xử lý", $"Mục tiêu {ticket.SlaTargetHours} giờ", ticket.ResolutionHours > 0 ? $"Đã xử lý trong {ticket.ResolutionHours}h" : "Đang theo dõi tiến độ SLA", "ink"),
            ("Mã Tem QR MiniStamp", stampCode, $"Đơn gốc: {(string.IsNullOrWhiteSpace(ticket.OrderCode) ? "—" : ticket.OrderCode)}", "teal"),
            ("Giá trị Bồi hoàn / Claim", FmtVnd(ticket.RefundOrClaimVnd), "Chính sách đổi mới 1-1 trong 7 ngày", "warn")
        ]);

        pdf.AddSectionHeading("1. Chi tiết Phản hồi Khách hàng & Phương án Xử lý");
        pdf.AddBulletBox(string.Empty,
        [
            $"• Mô tả tình trạng tiếp nhận: {(string.IsNullOrWhiteSpace(ticket.Description) ? "Chưa có mô tả chi tiết." : ticket.Description)}",
            $"• Hướng xử lý / Ghi chú QC: {(string.IsNullOrWhiteSpace(ticket.ResolutionNote) ? "Kiểm tra ngoại quan & tem QR MiniStamp -> ưu tiên đổi mới 1-1 hoặc khiếu nại xưởng TQ theo lô." : ticket.ResolutionNote)}",
            $"• Thời điểm tạo phiếu: {ticket.CreatedAtUtc:dd/MM/yyyy HH:mm} UTC · Cập nhật: {ticket.UpdatedAtUtc:dd/MM/yyyy HH:mm} UTC"
        ], tone: "slate");

        pdf.AddSectionHeading("2. Thông tin Nhãn phụ Tiếng Việt Chuẩn Pháp lý (NĐ 43/2017 & NĐ 111/2021)");
        pdf.AddBulletBox(
            "NHÃN PHỤ HÀNG HÓA NHẬP KHẨU (NĐ 43/2017/NĐ-CP & NĐ 111/2021/NĐ-CP)",
            [
                $"• Tên hàng hóa: {ticket.ProductName}",
                "• Xuất xứ: Trung Quốc (Made in China)",
                "• Đơn vị nhập khẩu & phân phối: Công ty TNHH Thương mại DropshipOpsVN — Tầng 5, Khu Công Nghệ Cao, TP. Thủ Đức, TP. Hồ Chí Minh",
                $"• Mã SKU: {ticket.SkuCode} | Mã HS: {hsCode} | Năm sản xuất: 2026",
                $"• Thông số / Thành phần: {specs}",
                $"• Hướng dẫn sử dụng: {usage}",
                $"• Cảnh báo an toàn: {safety}",
                $"• Mã xác thực QR MiniStamp: {stampCode} ({AppUrls.MiniStampVerify(stampCode)})"
            ],
            tone: "white",
            thickBorder: true);

        pdf.AddSignatureRow(["Nhân viên CSKH tiếp nhận", "Kỹ thuật QC kiểm định", "Khách hàng xác nhận"]);

        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 11. MASTER DATA EXCEL & PDF EXPORTS (10 TABLES)
    // -------------------------------------------------------------------------
    public byte[] ExportMasterWorkbook(MasterExportDataset dataset)
    {
        using var wb = new XLWorkbook();
        var sheetName = SanitizeWorksheetName($"Master_{dataset.Key}");
        var ws = wb.Worksheets.Add(sheetName);

        var cols = dataset.Columns.Where(c => c.Type != "image").ToList(); // ảnh không xuất ra Excel
        var headers = cols.Select(c => c.Label).ToArray();
        var widths = cols.Select(c => Math.Clamp(c.Width, 10, 48)).ToArray();
        SetupSheetHeader(ws, headers, widths);

        var rowIdx = 2;
        foreach (var row in dataset.Rows)
        {
            for (var c = 0; c < cols.Count; c++)
            {
                var col = cols[c];
                var cell = ws.Cell(rowIdx, c + 1);
                row.TryGetValue(col.Key, out var rawVal);
                WriteTypedExcelCell(cell, rawVal is string s ? PublicPrivacy.Field(col.Key, s) : rawVal, col.Type);
            }
            StyleDataRow(ws, rowIdx, cols.Count);
            rowIdx++;
        }

        return SaveWorkbookToBytes(wb);
    }

    public byte[] ExportMasterPdf(MasterExportDataset dataset)
    {
        var exportable = dataset.Columns.Where(c => c.Type != "image").ToList();
        var visibleCols = exportable.Where(c => !c.HideInTable).Take(10).ToList();
        if (visibleCols.Count == 0) visibleCols = exportable.Take(10).ToList();

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · DANH MỤC MASTER DATA",
            $"DANH MỤC MASTER: {dataset.Title}",
            dataset.Description,
            [$"Tổng số bản ghi: {dataset.Rows.Count:N0}", $"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Master {dataset.Title}",
            landscape: true,
            badgeText: "MASTER DATA");

        var headers = visibleCols.Select(c => c.Label).ToArray();
        var weights = visibleCols.Select(c => (float)Math.Max(1.0, c.Width / 12.0)).ToArray();
        var rightAlign = visibleCols.Select(c => c.Type is "money" or "pct" or "number").ToArray();
        var rows = dataset.Rows.Take(80).Select(row => (IReadOnlyList<string>)visibleCols.Select(c =>
        {
            row.TryGetValue(c.Key, out var raw);
            return FormatPdfValue(raw is string s ? PublicPrivacy.Field(c.Key, s) : raw, c.Type);
        }).ToArray()).ToList();

        pdf.AddTable(headers, weights, rows, rightAlign);
        return pdf.Build();
    }

    // -------------------------------------------------------------------------
    // 12. BI REPORTS EXCEL & PDF EXPORTS (8 REPORTS)
    // -------------------------------------------------------------------------
    public byte[] ExportBiReportWorkbook(BiReportResult report)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: TongHop_KPI
        var wsSum = wb.Worksheets.Add("TongHop_KPI");
        SetupSheetHeader(wsSum, new[] { "Chỉ tiêu KPI", "Giá trị hiển thị", "Giá trị số", "Diễn giải" }, new double[] { 34, 24, 20, 44 });
        var r = 2;
        foreach (var kpi in report.Kpis)
        {
            wsSum.Cell(r, 1).Value = kpi.Label;
            wsSum.Cell(r, 2).Value = SafeExcelText(kpi.Value);
            wsSum.Cell(r, 3).Value = (double)kpi.RawValue;
            wsSum.Cell(r, 3).Style.NumberFormat.Format = "#,##0.##";
            wsSum.Cell(r, 4).Value = SafeExcelText(kpi.Sub);
            StyleDataRow(wsSum, r, 4);
            r++;
        }

        if (report.ChartSeries.Count > 0)
        {
            r += 1;
            wsSum.Cell(r, 1).Value = report.PrimaryChartTitle;
            wsSum.Cell(r, 1).Style.Font.Bold = true;
            r++;
            foreach (var pt in report.ChartSeries)
            {
                wsSum.Cell(r, 1).Value = SafeExcelText(pt.Label);
                wsSum.Cell(r, 2).Value = (double)pt.PrimaryValue;
                wsSum.Cell(r, 2).Style.NumberFormat.Format = "#,##0.##";
                wsSum.Cell(r, 3).Value = (double)pt.SecondaryValue;
                wsSum.Cell(r, 3).Style.NumberFormat.Format = "#,##0.##";
                wsSum.Cell(r, 4).Value = $"{pt.Pct:0.0}%";
                StyleDataRow(wsSum, r, 4);
                r++;
            }
        }

        // Sheet 2: ChiTiet_DuLieu
        var wsDetail = wb.Worksheets.Add(SanitizeWorksheetName($"ChiTiet_{report.ReportKey}"));
        var cols = report.Columns;
        SetupSheetHeader(
            wsDetail,
            cols.Select(c => c.Label).ToArray(),
            cols.Select(c => Math.Clamp(c.Width, 10, 48)).ToArray());

        var rowIdx = 2;
        foreach (var row in report.AllRows)
        {
            for (var c = 0; c < cols.Count; c++)
            {
                var col = cols[c];
                row.TryGetValue(col.Key, out var rawVal);
                WriteTypedExcelCell(wsDetail.Cell(rowIdx, c + 1), rawVal, col.Format);
            }
            StyleDataRow(wsDetail, rowIdx, cols.Count);
            rowIdx++;
        }

        return SaveWorkbookToBytes(wb);
    }

    public byte[] ExportBiReportPdf(BiReportResult report)
    {
        var visibleCols = report.Columns.Take(10).ToList();

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · BÁO CÁO QUẢN TRỊ & BI 2026",
            report.Title,
            $"{report.Subtitle} · Tổng dòng dữ liệu: {report.TotalItems:N0} · Kênh: {report.Filters.GetValueOrDefault("channel") ?? "Tất cả"} · Ngành: {report.Filters.GetValueOrDefault("category") ?? "Tất cả"}",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · BI {report.ReportKey}",
            landscape: true,
            badgeText: "BI REPORT 2026");

        if (report.Kpis.Count > 0)
        {
            pdf.AddKpiRow(report.Kpis.Take(5).Select(kpi =>
            {
                var tone = kpi.Tone switch
                {
                    "ok" => "ok",
                    "danger" => "danger",
                    "warn" => "warn",
                    _ => "teal"
                };
                return (kpi.Label, kpi.Value, kpi.Sub, tone);
            }).ToList());
        }

        if (report.ChartSeries.Count > 0)
        {
            pdf.AddSectionHeading(report.PrimaryChartTitle);
            pdf.AddTable(
                ["Nhóm / Trục phân tích", "Chỉ số chính", "Chỉ số đối chiếu", "Tỷ lệ"],
                [2.5f, 1.5f, 1.5f, 1.0f],
                report.ChartSeries.Take(8).Select(pt => (IReadOnlyList<string>)
                [
                    pt.Label, $"{pt.PrimaryValue:N0}", $"{pt.SecondaryValue:N0}", $"{pt.Pct:0.0}%"
                ]).ToList(),
                [false, true, true, true]);
        }

        pdf.AddSectionHeading($"Bảng dữ liệu chi tiết ({Math.Min(report.AllRows.Count, 80)}/{report.AllRows.Count} dòng)");
        pdf.AddTable(
            visibleCols.Select(c => c.Label).ToArray(),
            visibleCols.Select(c => (float)Math.Max(1.0, c.Width / 12.0)).ToArray(),
            report.AllRows.Take(80).Select(row => (IReadOnlyList<string>)visibleCols.Select(c =>
            {
                row.TryGetValue(c.Key, out var raw);
                return FormatPdfValue(raw, c.Format);
            }).ToArray()).ToList(),
            visibleCols.Select(c => c.Format is "money" or "pct" or "number").ToArray());

        return pdf.Build();
    }

    private static string SanitizeWorksheetName(string raw)
    {
        var cleaned = new string(raw.Where(ch => ch != ':' && ch != '\\' && ch != '/' && ch != '?' && ch != '*' && ch != '[' && ch != ']').ToArray());
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static string SafeExcelText(string? val)
    {
        if (string.IsNullOrEmpty(val)) return string.Empty;
        return val[0] is '=' or '+' or '-' or '@' ? "'" + val : val;
    }

    private static void WriteTypedExcelCell(IXLCell cell, object? rawVal, string type)
    {
        if (rawVal == null)
        {
            cell.Value = string.Empty;
            return;
        }

        if (rawVal is bool b)
        {
            cell.Value = b ? "Có / Bật" : "Không";
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            return;
        }

        if (rawVal is int or long or decimal or double or float)
        {
            var dec = Convert.ToDecimal(rawVal);
            if (type == "money")
            {
                SetVndCell(cell, dec);
            }
            else if (type == "pct")
            {
                SetPctCell(cell, dec);
            }
            else
            {
                cell.Value = (double)dec;
                cell.Style.NumberFormat.Format = dec % 1 == 0 ? "#,##0" : "#,##0.##";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            }
            return;
        }

        cell.Value = SafeExcelText(Convert.ToString(rawVal));
    }

    private static string FormatPdfValue(object? rawVal, string type)
    {
        if (rawVal == null) return "—";
        if (rawVal is bool b) return b ? "Đang bật" : "Không";
        if (rawVal is int or long or decimal or double or float)
        {
            var dec = Convert.ToDecimal(rawVal);
            return type switch
            {
                "money" => FmtVnd(dec),
                "pct" => $"{dec:0.0}%",
                _ => dec % 1 == 0 ? $"{dec:N0}" : $"{dec:0.##}"
            };
        }
        return Convert.ToString(rawVal) ?? string.Empty;
    }

    // -------------------------------------------------------------------------
    // SHARED HELPERS (ClosedXML & PdfSharpCore)
    // -------------------------------------------------------------------------
    private static void SetupSheetHeader(IXLWorksheet ws, string[] headers, double[] widths)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            var colIndex = i + 1;
            ws.Column(colIndex).Width = widths[i];
            var cell = ws.Cell(1, colIndex);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(BrandTeal);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 10.5;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#0D5E57");
        }

        ws.Row(1).Height = 28;
        ws.SheetView.FreezeRows(1);
    }

    private static void StyleDataRow(IXLWorksheet ws, int row, int colCount)
    {
        var range = ws.Range(row, 1, row, colCount);
        range.Style.Alignment.WrapText = true;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        range.Style.Font.FontSize = 10;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorderColor = XLColor.FromHtml(BorderLight);
        range.Style.Border.OutsideBorderColor = XLColor.FromHtml(BorderLight);

        if (row % 2 == 1)
        {
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(ZebraBg);
        }
    }

    private static void SetVndCell(IXLCell cell, decimal value)
    {
        cell.Value = (double)Math.Round(value, 0, MidpointRounding.AwayFromZero);
        cell.Style.NumberFormat.Format = "#,##0\"đ\"";
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void SetCnyCell(IXLCell cell, decimal value)
    {
        cell.Value = (double)value;
        cell.Style.NumberFormat.Format = "#,##0.00\"¥\"";
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void SetPctCell(IXLCell cell, decimal pctValue)
    {
        cell.Value = (double)(pctValue / 100m);
        cell.Style.NumberFormat.Format = "0.0%";
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void ApplyVerdictCellStyle(IXLCell cell, string verdict)
    {
        cell.Style.Font.Bold = true;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        if (string.Equals(verdict, "NÊN LÀM", StringComparison.OrdinalIgnoreCase))
        {
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(SuccessBg);
            cell.Style.Font.FontColor = XLColor.FromHtml(SuccessText);
        }
        else if (string.Equals(verdict, "LOẠI", StringComparison.OrdinalIgnoreCase))
        {
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(DangerBg);
            cell.Style.Font.FontColor = XLColor.FromHtml(DangerText);
        }
        else
        {
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(WarningBg);
            cell.Style.Font.FontColor = XLColor.FromHtml(WarningText);
        }
    }

    private static byte[] SaveWorkbookToBytes(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private List<SourcingCategorySummaryDto> BuildCategorySummaries(List<SupplierOfferEvaluatedDto> evaluated)
    {
        return evaluated
            .GroupBy(x => x.Category)
            .Select(g =>
            {
                var list = g.ToList();
                var winCount = list.Count(x => x.Verdict == "NÊN LÀM");
                var comboCount = list.Count(x => x.Verdict == "COMBO / GOM LÔ");
                var trapCount = list.Count(x => x.Verdict == "LOẠI");
                var nonTrap = list.Where(x => !x.IsRedOceanTrap).ToList();
                var metricPool = nonTrap.Count > 0 ? nonTrap : list;

                var dto = new SourcingCategorySummaryDto
                {
                    Category = g.Key,
                    TotalOffers = list.Count,
                    WinnerCount = winCount,
                    ComboOrBulkCount = comboCount,
                    TrapCount = trapCount,
                    WinnerRatePct = list.Count > 0
                        ? Math.Round((winCount * 100m) / list.Count, 1, MidpointRounding.AwayFromZero)
                        : 0m,
                    CheapestLandedCostVnd = list.Min(x => x.ActiveLandedCostVnd),
                    BestNetMarginPct = list.Max(x => x.NetMarginPct),
                    AvgNetMarginPct = Math.Round(metricPool.Average(x => x.NetMarginPct), 1, MidpointRounding.AwayFromZero),
                    AvgPriceMultiple = Math.Round(metricPool.Average(x => x.PriceMultiple), 2, MidpointRounding.AwayFromZero)
                };
                _intelligence.EnrichCategorySummary(dto);
                return dto;
            })
            .OrderBy(c =>
            {
                var idx = Array.IndexOf(CategoryOrder, c.Category);
                return idx >= 0 ? idx : 99;
            })
            .ThenBy(c => c.Category)
            .ToList();
    }

    private static SimulateTaxPnlRequest BuildSimReqFromBatch(ShipmentBatchEvaluatedDto batch)
    {
        var incidentalTotal = batch.Expenses.Sum(e => e.AmountVnd);
        var hasVatIncidental = batch.Expenses.Any(e => e.HasVatInvoice);

        return new SimulateTaxPnlRequest
        {
            SkuCode = batch.SkuCode,
            ProductName = batch.ProductName,
            TaxEntityType = batch.TaxEntityType,
            HasCoFormE = batch.HasCoFormE,
            QuantityOrdered = batch.QuantityOrdered,
            QuantityDamaged = batch.QuantityDamaged,
            FactoryUnitPriceCny = batch.FactoryUnitPriceCny,
            CnyRate = batch.CnyRate,
            DomesticCnFreightVnd = batch.DomesticCnFreightVnd,
            InternationalFreightVnd = batch.InternationalFreightVnd,
            CustomsBrokerFeeVnd = batch.CustomsBrokerFeeVnd,
            ImportDutyRatePct = batch.ImportDutyRatePct,
            ImportVatRatePct = batch.ImportVatRatePct,
            ExpectedUnitSalePriceVnd = batch.ExpectedUnitSalePriceVnd > 0 ? batch.ExpectedUnitSalePriceVnd : 100000m,
            PlatformFeePct = batch.PlatformFeePct,
            AdsBudgetVnd = batch.AdsBudgetVnd,
            ReturnRatePct = batch.ReturnRatePct,
            IncidentalExpensesVnd = incidentalTotal,
            IncidentalExpensesHasVat = hasVatIncidental || incidentalTotal == 0m,
            ActivityType = string.IsNullOrWhiteSpace(batch.Breakdown.ActivityType) ? "GOODS" : batch.Breakdown.ActivityType,
            IncludeForeignAdsFct = batch.Breakdown.IncludeForeignAdsFct
        };
    }

    private static string FmtVnd(decimal val) => $"{Math.Round(val, 0, MidpointRounding.AwayFromZero):N0}đ";

    private static string FmtSignedVnd(decimal val)
    {
        var rounded = Math.Round(val, 0, MidpointRounding.AwayFromZero);
        return rounded > 0 ? $"+{rounded:N0}đ" : $"{rounded:N0}đ";
    }

    private static string GetVerdictTone(string verdict)
    {
        if (string.Equals(verdict, "NÊN LÀM", StringComparison.OrdinalIgnoreCase)) return "ok";
        if (string.Equals(verdict, "LOẠI", StringComparison.OrdinalIgnoreCase)) return "danger";
        return "warn";
    }

    private static string GuessHsCode(string category)
    {
        if (category.Contains("Công nghệ", StringComparison.OrdinalIgnoreCase) || category.Contains("Livestream", StringComparison.OrdinalIgnoreCase))
            return "8504.40.90";
        if (category.Contains("Gia dụng", StringComparison.OrdinalIgnoreCase))
            return "8422.30.00";
        if (category.Contains("Ô tô", StringComparison.OrdinalIgnoreCase))
            return "8508.11.00";
        if (category.Contains("Chăm sóc", StringComparison.OrdinalIgnoreCase))
            return "9019.10.10";
        if (category.Contains("Decor", StringComparison.OrdinalIgnoreCase))
            return "9405.42.90";
        return "3926.90.99";
    }

    // -------------------------------------------------------------------------
    // WAVE 3-5 DEEP OPERATIONS EXCEL & PDF EXPORTS
    // -------------------------------------------------------------------------
    public async Task<byte[]?> ExportOpsDeepWorkbookAsync(AppDbContext db, string section, CancellationToken ct = default)
    {
        var key = (section ?? "all").Trim().ToLowerInvariant();
        var (title, _, kpis, headers, rows) = await BuildOpsDeepDatasetAsync(db, key, ct);
        if (title == null) return null;

        using var wb = new XLWorkbook();

        var wsSummary = wb.Worksheets.Add("TongHop_KPI");
        SetupSheetHeader(wsSummary, new[] { "Chỉ số vận hành", "Giá trị", "Ghi chú" }, new double[] { 34, 24, 48 });
        var r = 2;
        foreach (var (kLabel, kVal, kSub) in kpis)
        {
            wsSummary.Cell(r, 1).Value = kLabel;
            wsSummary.Cell(r, 2).Value = kVal;
            wsSummary.Cell(r, 3).Value = kSub;
            StyleDataRow(wsSummary, r, 3);
            r++;
        }

        var wsData = wb.Worksheets.Add(SanitizeSheetName(title));
        var widths = headers.Select(_ => 22d).ToArray();
        SetupSheetHeader(wsData, headers, widths);
        r = 2;
        foreach (var rowVals in rows)
        {
            for (var c = 0; c < headers.Length; c++)
            {
                wsData.Cell(r, c + 1).Value = c < rowVals.Length ? (rowVals[c] ?? string.Empty) : string.Empty;
            }
            StyleDataRow(wsData, r, headers.Length);
            r++;
        }

        return SaveWorkbookToBytes(wb);
    }

    public async Task<byte[]?> ExportOpsDeepPdfAsync(AppDbContext db, string section, CancellationToken ct = default)
    {
        var key = (section ?? "all").Trim().ToLowerInvariant();
        var (title, subtitle, kpis, headers, rows) = await BuildOpsDeepDatasetAsync(db, key, ct);
        if (title == null) return null;

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · BÁO CÁO VẬN HÀNH CHUYÊN SÂU",
            title,
            $"{subtitle} · Phân hệ: {key.ToUpperInvariant()} · Dữ liệu trực tiếp từ DB DropshipOpsVN",
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}"],
            $"DropshipOpsVN · Ops Deep {key.ToUpperInvariant()}",
            landscape: true,
            badgeText: "OPS DEEP v2");

        pdf.AddKpiRow(kpis.Take(4).Select(k => (k.Label, k.Value, k.Sub, "teal")).ToList());
        pdf.AddSectionHeading($"Chi tiết dữ liệu ({rows.Count} dòng)");
        pdf.AddTable(
            headers,
            headers.Select(_ => 1.0f).ToArray(),
            rows.Take(45).Select(r => (IReadOnlyList<string>)r).ToList());

        return pdf.Build();
    }

    private static string SanitizeSheetName(string name)
    {
        var clean = new string(name.Where(ch => ch is not ('[' or ']' or '*' or '?' or '/' or '\\' or ':')).ToArray());
        return clean.Length > 28 ? clean[..28] : (string.IsNullOrWhiteSpace(clean) ? "ChiTiet" : clean);
    }

    private static async Task<(string? Title, string Subtitle, List<(string Label, string Value, string Sub)> Kpis, string[] Headers, List<string[]> Rows)> BuildOpsDeepDatasetAsync(
        AppDbContext db,
        string key,
        CancellationToken ct)
    {
        switch (key)
        {
            case "oms":
            {
                var tasks = await db.CodRescueTasks.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
                var lines = await db.OrderLines.AsNoTracking().ToListAsync(ct);
                return (
                    "OMS 15 Trạng thái & Giải cứu COD",
                    "Đơn đa dòng, tách/gộp đơn, VietQR cọc 20% & hàng đợi cứu giao hỏng",
                    new List<(string, string, string)>
                    {
                        ("Tổng đơn OMS", tasks.Count.ToString(), "Đơn đa dòng"),
                        ("Chờ cọc VietQR", tasks.Count(x => x.OrderState == "HoldDeposit").ToString(), "COD >500k / Risk>=70"),
                        ("Cần giải cứu COD", tasks.Count(x => x.OrderState == "DeliveryRescue").ToString(), "Trước lần giao 3"),
                        ("Tổng dòng SKU", lines.Count.ToString(), $"{lines.Count(l => l.IsCombo)} dòng Combo BOM")
                    },
                    new[] { "Mã đơn", "Khách hàng", "Kênh", "Tỉnh/TP", "Giá trị", "Risk", "Trạng thái 15", "Cọc VietQR", "Hành động giải cứu" },
                    tasks.Select(t => new[]
                    {
                        t.OrderCode, PublicPrivacy.Name(t.CustomerName), t.Channel, t.Province, FmtVnd(t.TotalValueVnd),
                        $"{t.RiskScore}đ", t.OrderState, t.VietQrDepositRequired ? FmtVnd(t.VietQrDepositAmountVnd) : "Không", t.RescueAction
                    }).ToList());
            }
            case "procurement":
            {
                var pos = await db.PurchaseOrders.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
                var parcels = await db.ConsolidationParcels.AsNoTracking().ToListAsync(ct);
                return (
                    "Thu mua PO 1688 & Gom kiện TQ-VN",
                    "Đơn đặt xưởng PO, khóa tỷ giá RMB & phân bổ Landed Cost kiện gom",
                    new List<(string, string, string)>
                    {
                        ("Tổng số PO", pos.Count.ToString(), "Xưởng 1688/Taobao"),
                        ("Tổng giá trị CNY", $"{pos.Sum(p => p.TotalCny):N0}¥", "Đã khóa tỷ giá"),
                        ("Số kiện gom TQ-VN", parcels.Count.ToString(), "Theo dõi C/O Form E"),
                        ("Kiện lệch vốn >5%", parcels.Count(p => p.HasVarianceAlert).ToString(), "Cần rà soát Margin")
                    },
                    new[] { "Mã PO", "SKU", "Xưởng 1688", "SL", "Đơn giá ¥", "Tỷ giá khóa", "Dự toán vốn", "Trạng thái" },
                    pos.Select(p => new[]
                    {
                        p.PoCode, p.SkuCode, p.SupplierName, p.QuantityOrdered.ToString(),
                        $"{p.UnitPriceCny:N2}¥", $"{p.LockedRateVnd:N0}đ", FmtVnd(p.ForecastLandedCostVnd), p.Status
                    }).ToList());
            }
            case "wms":
            {
                var waves = await db.PickingWaves.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
                var qcs = await db.ReturnQcInspections.AsNoTracking().OrderByDescending(x => x.InspectedAtUtc).ToListAsync(ct);
                return (
                    "WMS Wave Picking, Scan-to-Pack & QC Hoàn",
                    "Sóng nhặt hàng theo ĐVVC, xác thực mã vạch & phân hạng QC A/B/C",
                    new List<(string, string, string)>
                    {
                        ("Sóng nhặt hàng", waves.Count.ToString(), "Wave Picking"),
                        ("Đã Scan-to-Pack", waves.Count(w => w.ScanToPackStatus == "VERIFIED").ToString(), "Khớp 100%"),
                        ("Tem NĐ 43 đã in", waves.Sum(w => w.Nd43SubLabelCount).ToString(), "Dải QR nội bộ"),
                        ("Phiếu QC hàng hoàn", qcs.Count.ToString(), $"Grade C: {qcs.Count(q => q.QcGrade == "Grade C")}")
                    },
                    new[] { "Mã Wave / QC", "ĐVVC / Đơn", "Chi tiết SKU", "Tiến độ / Hạng QC", "Tem NĐ43 / Debit Note", "Trạng thái" },
                    waves.Select(w => new[]
                    {
                        w.WaveCode, $"{w.CarrierName} ({w.CutOffSlot})", w.OrderCodesCsv,
                        $"{w.ScannedUnits}/{w.TotalUnits} ({w.ScanToPackStatus})", $"{w.Nd43SubLabelCount} tem", w.Status
                    }).Concat(qcs.Select(q => new[]
                    {
                        q.ReturnCode, q.OrderCode, q.SkuCode, $"{q.QcGrade} · {q.QcAction}",
                        string.IsNullOrEmpty(q.DebitNoteCode) ? q.SealQrCode : q.DebitNoteCode, "Đã QC"
                    })).ToList());
            }
            case "rma":
            {
                var rmas = await db.RmaCases.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
                var notes = await db.SupplierDebitNotes.AsNoTracking().ToListAsync(ct);
                return (
                    "RMA 9 Trạng thái & Debit Note 1688",
                    "Xử lý đổi trả RMA, đơn đổi mới 0đ & đòi bồi hoàn xưởng 1688",
                    new List<(string, string, string)>
                    {
                        ("Hồ sơ RMA", rmas.Count.ToString(), "Quy trình 9 bước"),
                        ("Đơn đổi mới 0đ", rmas.Count(r => !string.IsNullOrEmpty(r.ReplacementOrderCode)).ToString(), "Replacement"),
                        ("Debit Note 1688", notes.Count.ToString(), "Đòi bồi hoàn xưởng"),
                        ("Tổng đòi xưởng", $"{notes.Sum(n => n.ClaimAmountCny):N1}¥", FmtVnd(notes.Sum(n => n.ClaimAmountVnd)))
                    },
                    new[] { "Mã RMA", "Đơn hàng", "SKU", "Khách hàng", "Trạng thái RMA", "Hạng QC", "Đơn đổi mới", "Hoàn tiền" },
                    rmas.Select(r => new[]
                    {
                        r.RmaCode, r.OrderCode, r.SkuCode, PublicPrivacy.Name(r.CustomerName), r.State, r.QcGrade, r.ReplacementOrderCode, FmtVnd(r.RefundAmountVnd)
                    }).ToList());
            }
            case "listings":
            {
                var listings = (await db.ChannelListings.AsNoTracking().ToListAsync(ct))
                    .OrderBy(x => x.ProjectedNetMarginPct)
                    .ToList();
                return (
                    "Niêm yết Đa sàn & Real-Time Margin Guard",
                    "Đồng bộ tồn đệm đa kênh & bảo vệ biên lợi nhuận vùng Vàng/Đỏ",
                    new List<(string, string, string)>
                    {
                        ("Tổng Listing", listings.Count.ToString(), "TikTok/Shopee/Lazada/B2B"),
                        ("Vùng Xanh (>=15%)", listings.Count(l => l.GuardZone == "GREEN").ToString(), "An toàn scale"),
                        ("Vùng Vàng (5-15%)", listings.Count(l => l.GuardZone == "YELLOW").ToString(), "Cảnh báo biên"),
                        ("Vùng Đỏ (<5%)", listings.Count(l => l.GuardZone == "RED").ToString(), "Cần Combo B2B/Tạm Ads")
                    },
                    new[] { "Mã Listing", "SKU", "Kênh", "Tồn đẩy sàn", "Giá bán", "Giá vốn", "Ads CPA", "Biên ròng %", "Vùng" },
                    listings.Select(l => new[]
                    {
                        l.ListingCode, l.SkuCode, l.ChannelName, l.PushableStock.ToString(),
                        FmtVnd(l.SalePriceVnd), FmtVnd(l.LandedCostVnd), FmtVnd(l.AdsCpaVnd), $"{l.ProjectedNetMarginPct:0.0}%", l.GuardZone
                    }).ToList());
            }
            case "reconciliation":
            case "cashflow":
            {
                var batches = await db.SettlementBatches.AsNoTracking().OrderByDescending(x => x.SettledAtUtc).ToListAsync(ct);
                var disputes = await db.CarrierDisputeTickets.AsNoTracking().ToListAsync(ct);
                return (
                    "Đối soát 3 Chiều & Khiếu nại Cước",
                    "Khớp Sao kê Sàn/ĐVVC <-> Đơn OMS <-> Tiền về Bank",
                    new List<(string, string, string)>
                    {
                        ("Phiên đối soát", batches.Count.ToString(), "Sàn & COD"),
                        ("Tổng chênh lệch", FmtVnd(batches.Sum(b => b.DiscrepancyVnd)), "Bank - Kỳ vọng"),
                        ("Phạt cân nặng ĐVVC", FmtVnd(batches.Sum(b => b.WeightPenaltyVnd)), "Lệch kg tính cước"),
                        ("Phiếu khiếu nại", disputes.Count.ToString(), "Carrier/Platform Disputes")
                    },
                    new[] { "Mã phiên", "Kênh / ĐVVC", "Đơn hàng", "Kỳ vọng", "Bank về", "Chênh lệch", "Kg thực/ĐVVC", "Trạng thái" },
                    batches.Select(b => new[]
                    {
                        b.BatchCode, b.ChannelOrCarrier, b.OrderCode, FmtVnd(b.ExpectedNetPayoutVnd),
                        FmtVnd(b.BankCreditedVnd), FmtVnd(b.DiscrepancyVnd), $"{b.ExpectedWeightKg:0.2}/{b.BilledWeightKg:0.2}", b.ReconcileStatus
                    }).ToList());
            }
            case "tt78":
            {
                var docs = await db.EInvoiceDocuments.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
                return (
                    "Hàng đợi TT78 & Điều chỉnh 04/SS-HĐĐT",
                    "Tự động nháp HĐĐT sau Delivered + 7d và XML 04/SS khi hoàn trễ",
                    new List<(string, string, string)>
                    {
                        ("Tổng HĐĐT", docs.Count.ToString(), "Series 1C26TYY"),
                        ("Chờ phát hành", docs.Count(d => d.Status == "DRAFT_READY").ToString(), "Delivered + 7d"),
                        ("Đã chốt số (chưa gửi cổng thuế)", docs.Count(d => d.Status == "ISSUED_HILO").ToString(), "HĐ gốc"),
                        ("Hồ sơ 04/SS", docs.Count(d => d.XmlType == "TT78_04SS_ADJUST").ToString(), "Điều chỉnh giảm")
                    },
                    new[] { "Số HĐ", "Ký hiệu", "Mã đơn", "Khách hàng", "MST", "Trước thuế", "VAT", "Tổng thanh toán", "Trạng thái" },
                    docs.Select(d => new[]
                    {
                        d.InvoiceNo, d.SeriesCode, d.OrderCode, PublicPrivacy.Name(d.CustomerName), d.BuyerTaxCode,
                        FmtVnd(d.TotalPreTaxVnd), FmtVnd(d.VatAmountVnd), FmtVnd(d.TotalAmountVnd), $"{d.Status switch { "DRAFT_READY" => "Chờ phát hành", "ISSUED_HILO" => "Đã chốt số", "ADJUSTED_04SS" => "Đã lập điều chỉnh", var x => x }} ({d.XmlType})"
                    }).ToList());
            }
            case "workspace":
            case "all":
            {
                var rules = await db.AutomationRules.AsNoTracking().ToListAsync(ct);
                var inbox = await db.ExceptionInboxItems.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
                var members = await db.ShopRoleMembers.AsNoTracking().ToListAsync(ct);
                return (
                    "Quản trị SaaS, RBAC 6 Vai trò & Exception Inbox",
                    "Quy tắc tự động hóa If-Then, phân quyền nhân sự & cảnh báo ngoại lệ",
                    new List<(string, string, string)>
                    {
                        ("Thành viên RBAC", members.Count.ToString(), "6 vai trò chuẩn"),
                        ("Rules If-Then", rules.Count.ToString(), $"{rules.Count(r => r.IsEnabled)} đang bật"),
                        ("Cảnh báo đang mở", inbox.Count(i => i.Status == "OPEN").ToString(), "Exception Inbox"),
                        ("Mức CRITICAL", inbox.Count(i => i.Severity == "CRITICAL").ToString(), "Ưu tiên xử lý")
                    },
                    new[] { "Mã cảnh báo / Rule", "Phân hệ", "Mức độ", "Tiêu đề", "Hành động đề xuất", "Trạng thái" },
                    inbox.Select(i => new[]
                    {
                        i.AlertCode, i.Category, i.Severity, i.Title, i.SuggestedAction, i.Status
                    }).Concat(rules.Select(r => new[]
                    {
                        r.RuleCode, r.TriggerEvent, r.IsEnabled ? "ENABLED" : "PAUSED", r.RuleName, r.LastRunSummary, $"Runs: {r.RunCount}"
                    })).ToList());
            }
            default:
                return (null, string.Empty, new(), Array.Empty<string>(), new());
        }
    }

    // -------------------------------------------------------------------------
    // 11. GENERIC CONTEXT-AWARE TABLE EXPORT (Excel & PDF via PdfSharpCore)
    // -------------------------------------------------------------------------
    public byte[] ExportTableWorkbook(DropshipExportTableRequest request)
    {
        var title = string.IsNullOrWhiteSpace(request.Title) ? "Báo cáo Vận hành DropshipOpsVN" : request.Title.Trim();
        var columns = (request.Columns ?? [])
            .Select(c => string.IsNullOrWhiteSpace(c) ? "Cột" : c.Trim())
            .ToArray();
        if (columns.Length == 0) columns = ["Thông tin"];

        var rows = request.Rows ?? [];
        var sheetName = SanitizeWorksheetName(string.IsNullOrWhiteSpace(request.SheetName) ? title : request.SheetName.Trim());
        if (string.IsNullOrWhiteSpace(sheetName)) sheetName = "DuLieu";

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        var widths = columns.Select((col, idx) =>
        {
            var maxCell = rows.Take(80)
                .Select(r => idx < r.Count ? (r[idx] ?? string.Empty).Length : 0)
                .DefaultIfEmpty(0)
                .Max();
            return Math.Clamp(Math.Max(col.Length + 6, maxCell + 4), 14d, 48d);
        }).ToArray();

        SetupSheetHeader(ws, columns, widths);
        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Length; c++)
            {
                var raw = c < row.Count ? (row[c] ?? string.Empty) : string.Empty;
                ws.Cell(rowIndex, c + 1).Value = SafeExcelText(raw);
            }
            StyleDataRow(ws, rowIndex, columns.Length);
            rowIndex++;
        }

        if (rows.Count == 0)
        {
            ws.Cell(2, 1).Value = "Chưa có dữ liệu hiển thị theo bộ lọc hiện tại.";
            ws.Range(2, 1, 2, columns.Length).Merge();
            StyleDataRow(ws, 2, columns.Length);
        }

        return SaveWorkbookToBytes(wb);
    }

    public byte[] ExportTablePdf(DropshipExportTableRequest request)
    {
        var title = string.IsNullOrWhiteSpace(request.Title) ? "Báo cáo Vận hành DropshipOpsVN" : request.Title.Trim();
        var subtitle = string.IsNullOrWhiteSpace(request.Subtitle)
            ? $"Dữ liệu trực quan xuất từ DropshipOpsVN · Tổng số dòng: {request.Rows?.Count ?? 0:N0}"
            : $"{request.Subtitle.Trim()} · Tổng số dòng: {request.Rows?.Count ?? 0:N0}";

        var allColumns = (request.Columns ?? [])
            .Select(c => string.IsNullOrWhiteSpace(c) ? "Cột" : c.Trim())
            .Take(10)
            .ToArray();
        if (allColumns.Length == 0) allColumns = ["Thông tin"];

        var rows = (request.Rows ?? [])
            .Take(180)
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, allColumns.Length)
                .Select(i => i < r.Count ? (r[i] ?? "—") : "—")
                .ToArray())
            .ToList();

        var weights = Enumerable.Repeat(1.0f, allColumns.Length).ToArray();
        var landscape = request.Landscape ?? (allColumns.Length > 5);

        using var pdf = new PdfLayoutWriter(
            "DROPSHIPOPS VN · BÁO CÁO VẬN HÀNH PUBLIC",
            title,
            subtitle,
            [$"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}", $"Số dòng in: {rows.Count}"],
            "DropshipOpsVN · Tự trị 100% Public",
            landscape: landscape,
            badgeText: "PDF LIVE");

        pdf.AddSectionHeading($"Chi tiết {title} ({rows.Count} dòng)");
        pdf.AddTable(allColumns, weights, rows);

        return pdf.Build();
    }
}

public sealed class DropshipExportTableRequest
{
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? SheetName { get; set; }
    public string? FileName { get; set; }
    public bool? Landscape { get; set; }
    public List<string> Columns { get; set; } = [];
    public List<List<string>> Rows { get; set; } = [];
}
