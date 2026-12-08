using ClosedXML.Excel;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DropshipOpsVN.Services;

/// <summary>
/// Dịch vụ xuất báo cáo Excel (.xlsx via ClosedXML) và PDF (.pdf via QuestPDF) chuẩn Tiếng Việt trên Windows &amp; Linux Docker.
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

    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";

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

    static DropshipExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => RenderReportHeader(
                    h,
                    "BÁO CÁO PHÂN TÍCH SKU 360°",
                    $"{dto.SkuCode} — {dto.ProductName}",
                    $"Ngành: {dto.Category} ({dto.SubNiche}) · Xưởng: {dto.SupplierName} ({dto.BadgeTier} {dto.TrustScore:0.0}★) · Tỷ giá {opt.CnyRate:N0}đ/¥ · Hoàn {opt.ReturnRatePct:0}%",
                    dto.Verdict));

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // 4 KPI Cards
                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Vốn lẻ / Vốn lô >500kg",
                            $"{FmtVnd(dto.LandedCostRetailVnd)} / {FmtVnd(dto.LandedCostBulkVnd)}",
                            $"Lô mẫu {dto.SampleOrderQtyUsed} sp · MOQ {dto.Moq}", BrandTeal));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Giá TikTok / Mục tiêu",
                            $"{FmtVnd(dto.MarketPriceTikTokVn)} / {FmtVnd(dto.TargetSalePriceVnd)}",
                            $"Hệ số {dto.PriceMultiple:0.00}x · Biên gộp {dto.GrossMarginPct:0.0}%", SlateDark));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Lãi ròng & Biên ròng",
                            $"{FmtSignedVnd(dto.NetProfitVnd)} ({dto.NetMarginPct:0.0}%)",
                            $"Phí sàn {dto.PlatformFeePctApplied:0.#}% + {FmtVnd(dto.FixedOrderFeeVnd)}",
                            dto.NetProfitVnd >= 0 ? SuccessText : DangerText));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Kênh tối ưu & Kết luận",
                            dto.Verdict,
                            dto.BestPlatforms.Count > 0 ? dto.BestPlatforms[0] : opt.Channel,
                            GetVerdictTextColor(dto.Verdict)));
                    });

                    col.Item().Text(dto.VerdictReason).FontSize(8.8f).Italic().FontColor(SlateMuted);

                    // 6 Platform Benchmarks Table
                    col.Item().Element(s => RenderSectionTitle(s, "1. Bảng Đối chiếu 6 Sàn TMĐT & Nguồn hàng (1688 -> Tổng kho VN)"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.4f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(3.1f);
                        });
                        AddTableHeader(t, "Nền tảng", "Vai trò", "Giá ước tính", "Thời gian / Tin cậy", "Ghi chú & Phí sàn");
                        foreach (var pb in dto.PlatformBenchmarks)
                        {
                            AddTableRow(t, pb.PlatformName, pb.RoleLabel, FmtVnd(pb.EstimatedPriceVnd), $"{pb.LeadTimeLabel}\n{pb.TrustLevel}", pb.Note);
                        }
                    });

                    // 4 Economics Scenarios
                    col.Item().Element(s => RenderSectionTitle(s, "2. Ma trận 4 Kịch bản P&L (Bán lẻ / Combo / C/O Form E / B2B)"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.3f);
                            c.RelativeColumn(0.8f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.6f);
                        });
                        AddTableHeader(t, "Kịch bản", "SL", "Vốn/đơn", "Giá bán", "Phí & Ads", "Lãi ròng (Biên)", "Kết luận");
                        foreach (var sc in ma.Scenarios)
                        {
                            AddTableRow(t,
                                sc.Title,
                                $"{sc.PackSize}",
                                FmtVnd(sc.UnitLandedCostVnd),
                                FmtVnd(sc.SalePriceVnd),
                                FmtVnd(sc.PlatformAndAdsCostVnd + sc.ReturnLossVnd),
                                $"{FmtSignedVnd(sc.NetProfitPerOrderVnd)} ({sc.NetMarginPct:0.0}%)",
                                sc.Verdict);
                        }
                    });

                    // Competitors
                    col.Item().Element(s => RenderSectionTitle(s, "3. Bảng Đối thủ Định danh tại Việt Nam (2025–2026)"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.2f);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.7f);
                            c.RelativeColumn(2.3f);
                            c.RelativeColumn(2.3f);
                        });
                        AddTableHeader(t, "Đối thủ", "Kênh", "Khoảng giá", "Lợi thế của họ", "Khe hở ta đánh vào");
                        foreach (var cp in ma.Competitors)
                        {
                            AddTableRow(t, cp.CompetitorName, cp.Channel, $"{cp.PriceRangeLabel}\n({cp.TypicalPackSize})", cp.EdgeOverUs, cp.WeaknessToExploit);
                        }
                    });

                    // Bull vs Bear + 1-2 Star Pain Points
                    col.Item().Element(s => RenderSectionTitle(s, "4. Phản biện Bull vs Bear & Điểm nghẽn Đánh giá 1–2★"));
                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Border(1).BorderColor(BrandTealBorder).Background(SuccessBg).Padding(8).Column(bc =>
                        {
                            bc.Spacing(3);
                            bc.Item().Text("KỊCH BẢN LẠC QUAN (BULL CASE)").Bold().FontSize(9f).FontColor(SuccessText);
                            foreach (var b in ma.BullCase)
                            {
                                bc.Item().Text($"• {b}").FontSize(8.5f);
                            }
                            if (!string.IsNullOrWhiteSpace(ma.GoCriteria))
                            {
                                bc.Item().PaddingTop(3).Text($"Điều kiện GO: {ma.GoCriteria}").Bold().FontSize(8.2f).FontColor(SuccessText);
                            }
                        });
                        r.RelativeItem().Border(1).BorderColor("#FECACA").Background(DangerBg).Padding(8).Column(br =>
                        {
                            br.Spacing(3);
                            br.Item().Text("KỊCH BẢN RỦI RO (BEAR CASE)").Bold().FontSize(9f).FontColor(DangerText);
                            foreach (var b in ma.BearCase)
                            {
                                br.Item().Text($"• {b}").FontSize(8.5f);
                            }
                            if (!string.IsNullOrWhiteSpace(ma.StopLossCriteria))
                            {
                                br.Item().PaddingTop(3).Text($"Cắt lỗ / STOP: {ma.StopLossCriteria}").Bold().FontSize(8.2f).FontColor(DangerText);
                            }
                        });
                    });

                    if (ma.BuyerPainPoints.Count > 0)
                    {
                        col.Item().Table(t =>
                        {
                            t.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(3.5f);
                                c.RelativeColumn(1.7f);
                                c.RelativeColumn(4.8f);
                            });
                            AddTableHeader(t, "Nỗi đau Khách hàng (1–2★)", "Tần suất", "Giải pháp hóa giải & Tăng điểm 5★");
                            foreach (var pp in ma.BuyerPainPoints)
                            {
                                AddTableRow(t, pp.Complaint, pp.FrequencyLabel, pp.WinningCounterMove);
                            }
                        });
                    }

                    // Legal & Compliance 2026
                    col.Item().Element(s => RenderSectionTitle(s, "5. Khung Pháp lý: HS Code, C/O Form E & Phí sàn 2026"));
                    col.Item().Border(1).BorderColor(BorderLight).Background(ZebraBg).Padding(8).Column(lc =>
                    {
                        lc.Spacing(3);
                        lc.Item().Text($"• Mã HS tham chiếu: {comp.HsCodeHint}").FontSize(8.7f);
                        lc.Item().Text($"• Thuế NK MFN vs C/O Form E: {comp.ImportDutyMfnVsFormE}").FontSize(8.7f);
                        lc.Item().Text($"• Kiểm tra chuyên ngành / Hợp quy: {comp.SpecializedInspection}").FontSize(8.7f);
                        lc.Item().Text($"• Phí sàn 2026 — Shopee: {comp.ShopeeFee2026} | TikTok: {comp.TikTokFee2026} | Lazada: {comp.LazadaFee2026}").FontSize(8.7f);
                        lc.Item().Text($"• Tỷ lệ hoàn COD ngành: {comp.TypicalCodReturnBand} · Đóng gói & Bảo hành: {comp.PackagingAndWarrantyNote}").FontSize(8.7f);
                    });

                    // Cost-Down & Combo Strategy
                    col.Item().Element(s => RenderSectionTitle(s, "6. Chiến lược Cost-Down & Combo B2B"));
                    col.Item().Border(1).BorderColor(BrandTealBorder).Background(BrandTealSoft).Padding(8).Column(sc =>
                    {
                        sc.Spacing(3);
                        sc.Item().Text($"• Chiến lược Cost-Down: {(string.IsNullOrWhiteSpace(dto.CostDownStrategy) ? "Đàm phán OEM trắng bỏ hộp màu, ghép lô >500kg đi line chính ngạch." : dto.CostDownStrategy)}").FontSize(8.8f);
                        sc.Item().Text($"• Ý tưởng Combo / B2B: {(string.IsNullOrWhiteSpace(dto.ComboIdea) ? "Ghép bộ 2–3 món nâng AOV > 250.000đ giảm tỷ trọng phí hạ tầng 3.000đ." : dto.ComboIdea)}").FontSize(8.8f);
                        if (!string.IsNullOrWhiteSpace(dto.Notes))
                        {
                            sc.Item().Text($"• Ghi chú vận hành: {dto.Notes}").FontSize(8.5f).FontColor(SlateMuted);
                        }
                    });
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => RenderReportHeader(
                    h,
                    "PHIẾU QUYẾT TOÁN LÔ HÀNG, P&L 7 CHẾ ĐỘ THUẾ 2026 & 7 BÚT TOÁN KÉP",
                    $"{batch.BatchCode} — {batch.ProductName}",
                    $"SKU: {batch.SkuCode} · NCC: {batch.SupplierName} · HS Code: {batch.HsCode} · {(batch.HasCoFormE ? "Có C/O Form E (0% NK)" : "Không C/O Form E")} · Tờ khai: {batch.CustomsDeclarationNo}",
                    batch.SlaStatus));

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // 4 KPI Cards
                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Tổng vốn Landed Lô",
                            FmtVnd(br.TotalLandedBatchCostVnd),
                            $"Vốn/SP: {FmtVnd(br.LandedCostPerUnitVnd)} ({br.SellableUnits} sp bán)", BrandTeal));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Doanh thu dự kiến",
                            FmtVnd(br.ProjectedRevenueVnd),
                            $"Thực thu: {FmtVnd(br.RealizedRevenueVnd)} · Đã bán {batch.QuantitySold}/{batch.QuantityOrdered}", SlateDark));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Tổng Thuế phải nộp",
                            FmtVnd(br.TotalTaxPayableVnd),
                            $"Tiết kiệm C/O Form E: {FmtVnd(br.CoFormEDutySavingsVnd)}", WarningText));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Lãi ròng sau thuế",
                            FmtSignedVnd(br.NetProfitAfterTaxVnd),
                            $"Biên ròng {br.NetMarginAfterTaxPct:0.0}% · ROI {br.RoiPct:0.0}% · Hòa vốn {br.BreakEvenUnits} sp",
                            br.NetProfitAfterTaxVnd >= 0 ? SuccessText : DangerText));
                    });

                    // P&L Waterfall
                    col.Item().Element(s => RenderSectionTitle(s, $"1. Quyết toán Giá vốn & P&L Chế độ hiện hành ({br.TaxRegimeLabel})"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(4.5f);
                            c.RelativeColumn(2.5f);
                            c.RelativeColumn(3.0f);
                        });
                        AddTableHeader(t, "Khoản mục quyết toán", "Giá trị VNĐ", "Diễn giải / Tham chiếu");
                        AddTableRow(t, "Tiền hàng tại xưởng TQ", FmtVnd(br.FactoryTotalVnd), $"{batch.QuantityOrdered} sp × {batch.FactoryUnitPriceCny:0.##}¥ × {batch.CnyRate:N0}đ");
                        AddTableRow(t, "Cước nội địa TQ + Cước quốc tế + Thủ tục HQ", FmtVnd(br.DomesticCnFreightVnd + br.InternationalFreightVnd + br.CustomsBrokerFeeVnd), $"CIF: {FmtVnd(br.CifValueVnd)}");
                        AddTableRow(t, "Thuế Nhập khẩu & Thuế VAT khâu NK", FmtVnd(br.ImportDutyVnd + br.ImportVatVnd), $"NK {FmtVnd(br.ImportDutyVnd)} · VAT NK {FmtVnd(br.ImportVatVnd)}");
                        AddTableRow(t, "Chi phí phát sinh kho / kiểm định / tem", FmtVnd(br.TotalIncidentalExpensesVnd), $"VAT đầu vào chi phí: {FmtVnd(br.ExpenseInputVatVnd)}");
                        AddTableRow(t, "Phí sàn TMĐT + Ads + Tổn thất hoàn COD", FmtVnd(br.PlatformFeeVnd + br.AdsCostVnd + br.CodReturnLossVnd), $"Sàn {batch.PlatformFeePct:0.#}% · Hoàn {batch.ReturnRatePct:0.#}%");
                        AddTableRow(t, "VAT nội địa phải nộp (sau khấu trừ)", FmtVnd(br.NetVatPayableVnd), $"VAT ra {FmtVnd(br.DomesticOutputVatVnd)} - VAT khấu trừ {FmtVnd(br.DeductibleInputVatVnd)}");
                        AddTableRow(t, "Thuế Thu nhập (TNDN / TNCN HKD)", FmtVnd(br.IncomeTaxVnd), br.TaxLawReference);
                        AddTableRow(t, "LÃI RÒNG SAU THUẾ THỰC NHẬN", FmtSignedVnd(br.NetProfitAfterTaxVnd), $"Biên ròng {br.NetMarginAfterTaxPct:0.0}% · ROI {br.RoiPct:0.0}%");
                    });

                    // 7 Tax Regimes Comparison
                    col.Item().Element(s => RenderSectionTitle(s, "2. Đối chiếu 7 Chế độ Thuế Việt Nam 2026 (Tối ưu cấu trúc pháp nhân)"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3.2f);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(1.0f);
                        });
                        AddTableHeader(t, "Chế độ thuế 2026", "Ngưỡng DT", "Thuế NK/VAT", "Tổng thuế", "Lãi ròng", "Ghi chú");
                        foreach (var r in cmp.Regimes)
                        {
                            AddTableRow(t,
                                r.RegimeName,
                                r.RevenueTierLabel,
                                FmtVnd(r.Breakdown.ImportDutyVnd + r.Breakdown.NetVatPayableVnd),
                                FmtVnd(r.Breakdown.TotalTaxPayableVnd),
                                $"{FmtSignedVnd(r.Breakdown.NetProfitAfterTaxVnd)} ({r.Breakdown.NetMarginAfterTaxPct:0.0}%)",
                                r.IsHighestNetProfit ? "Tối ưu" : (r.VatDeductionEligible ? "Khấu trừ" : "Trực tiếp"));
                        }
                    });

                    // 7 Accounting Double Entries
                    col.Item().Element(s => RenderSectionTitle(s, "3. 7 Bút toán Hạch toán Kép Chuẩn Thông tư 133/2016/TT-BTC"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(0.6f);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(2.2f);
                            c.RelativeColumn(1.0f);
                            c.RelativeColumn(1.0f);
                            c.RelativeColumn(2.4f);
                            c.RelativeColumn(1.3f);
                        });
                        AddTableHeader(t, "#", "Chứng từ", "Chặng", "Nợ", "Có", "Diễn giải", "Số tiền");
                        foreach (var je in batch.AccountingEntries)
                        {
                            AddTableRow(t, $"{je.LineNo}", je.VoucherCode, je.StageLabel, je.DebitAccount, je.CreditAccount, je.Description, FmtVnd(je.AmountVnd));
                        }
                    });

                    if (br.LegalNotes.Count > 0)
                    {
                        col.Item().Border(1).BorderColor(BrandTealBorder).Background(BrandTealSoft).Padding(8).Column(ln =>
                        {
                            ln.Spacing(2);
                            ln.Item().Text("LƯU Ý PHÁP LÝ & KIỂM TOÁN THUẾ 2026").Bold().FontSize(8.8f).FontColor(BrandTeal);
                            foreach (var note in br.LegalNotes)
                            {
                                ln.Item().Text($"• {note}").FontSize(8.4f);
                            }
                        });
                    }
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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
            ws.Cell(row, 3).Value = o.CustomerName;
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => RenderReportHeader(
                    h,
                    "PHIẾU GIAO HÀNG, ĐÓNG GÓI & CẢNH BÁO RỦI RO COD",
                    $"Đơn hàng {order.OrderCode} — {order.Channel}",
                    $"ĐVVC: {order.CarrierName} · Thanh toán: {order.PaymentMethod} · Trạng thái: {order.Status} · Ngày tạo: {order.CreatedAtUtc:dd/MM/yyyy HH:mm} UTC",
                    order.RiskLevel));

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // Customer & Delivery Info
                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Border(1).BorderColor(BorderLight).Background(ZebraBg).Padding(9).Column(c =>
                        {
                            c.Spacing(3);
                            c.Item().Text("THÔNG TIN NGƯỜI NHẬN").Bold().FontSize(9f).FontColor(BrandTeal);
                            c.Item().Text($"• Khách hàng: {order.CustomerName}").FontSize(9f);
                            c.Item().Text($"• Số điện thoại: {order.MaskedPhone}").FontSize(9f);
                            c.Item().Text($"• Tỉnh / TP giao: {order.Province}").FontSize(9f);
                            c.Item().Text($"• Lịch sử hoàn trước đó: {order.PriorReturnCount} lần · ZNS: {(order.ZnsConfirmed ? "Đã xác nhận" : "Chưa xác nhận")}").FontSize(8.8f);
                        });
                        r.RelativeItem().Border(1).BorderColor(BorderLight).Background(ZebraBg).Padding(9).Column(c =>
                        {
                            c.Spacing(3);
                            c.Item().Text("THÔNG TIN VẬN ĐƠN & THU HỘ").Bold().FontSize(9f).FontColor(BrandTeal);
                            c.Item().Text($"• Mã đơn: {order.OrderCode}").FontSize(9f);
                            c.Item().Text($"• Hãng vận chuyển: {order.CarrierName}").FontSize(9f);
                            c.Item().Text($"• Phương thức: {order.PaymentMethod}").FontSize(9f);
                            c.Item().Text($"• Thu hộ COD: {(order.PaymentMethod == "COD" ? FmtVnd(order.TotalValueVnd) : "0đ (Đã thanh toán VietQR)")}").Bold().FontSize(9.5f).FontColor(BrandTeal);
                        });
                    });

                    // Product Table
                    col.Item().Element(s => RenderSectionTitle(s, "1. Chi tiết Sản phẩm Xuất kho & Tem QR MiniStamp"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.0f);
                            c.RelativeColumn(4.0f);
                            c.RelativeColumn(0.8f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1.6f);
                        });
                        AddTableHeader(t, "Mã SKU", "Tên sản phẩm & Quy cách tem", "SL", "Đơn giá", "Thành tiền");
                        AddTableRow(t, order.SkuCode, $"{order.ProductName}\nTem QR MiniStamp: {miniStampCode}", $"{order.Quantity}", FmtVnd(order.UnitSalePriceVnd), FmtVnd(order.TotalValueVnd));
                    });

                    // Waterfall P&L
                    col.Item().Element(s => RenderSectionTitle(s, "2. Waterfall P&L Đơn hàng"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(4.5f);
                            c.RelativeColumn(2.5f);
                            c.RelativeColumn(3.0f);
                        });
                        AddTableHeader(t, "Khoản mục", "Số tiền VNĐ", "Ghi chú");
                        AddTableRow(t, "(+) Doanh thu đơn hàng", FmtVnd(order.TotalValueVnd), $"{order.Quantity} sp × {FmtVnd(order.UnitSalePriceVnd)}");
                        AddTableRow(t, "(-) Giá vốn hàng hóa (Landed Cost)", $"-{FmtVnd(order.LandedCostTotalVnd)}", "Giá nhập TQ/Kho VN về tay");
                        AddTableRow(t, "(-) Phí sàn, Ads & Vận chuyển", $"-{FmtVnd(order.PlatformAndShipCostVnd)}", $"Kênh {order.Channel} · {order.CarrierName}");
                        AddTableRow(t, "(=) LÃI RÒNG ĐƠN HÀNG", FmtSignedVnd(order.NetProfitVnd), order.Status == "Hoàn COD" ? "Đã trừ thiệt hại hoàn COD" : "Dự kiến khi giao thành công");
                    });

                    // Anti-COD-Bomb Alert
                    var riskBg = order.RiskScore > 60 ? DangerBg : (order.RiskScore >= 35 ? WarningBg : SuccessBg);
                    var riskColor = order.RiskScore > 60 ? DangerText : (order.RiskScore >= 35 ? WarningText : SuccessText);
                    col.Item().Element(s => RenderSectionTitle(s, "3. Đánh giá & Cảnh báo Rủi ro Bom COD"));
                    col.Item().Border(1).BorderColor(riskColor).Background(riskBg).Padding(9).Column(rc =>
                    {
                        rc.Spacing(3);
                        rc.Item().Text($"Điểm rủi ro COD: {order.RiskScore}/100 ({order.RiskLevel}) — {order.RecommendedAction}").Bold().FontSize(9.2f).FontColor(riskColor);
                        foreach (var f in risk.RiskFactors)
                        {
                            rc.Item().Text($"• {f}").FontSize(8.6f);
                        }
                    });

                    // ND43 Label Reminder & Signatures
                    col.Item().Border(1).BorderColor(BrandTealBorder).Background(BrandTealSoft).Padding(8).Column(nd =>
                    {
                        nd.Spacing(2);
                        nd.Item().Text("LƯU Ý BẮT BUỘC KHI ĐÓNG GÓI — NHÃN PHỤ NĐ 43/2017 & TEM QR MINISTAMP").Bold().FontSize(8.8f).FontColor(BrandTeal);
                        nd.Item().Text("1. Kiểm tra đủ nhãn phụ tiếng Việt (Tên hàng, Xuất xứ TQ, Đơn vị NK & PP, HDSD, Cảnh báo an toàn) theo NĐ 43/2017 & NĐ 111/2021.").FontSize(8.4f);
                        nd.Item().Text($"2. Dán tem QR niêm phong {miniStampCode} trên mép hộp và quay clip đóng gói rõ mã vận đơn để chống tráo hoàn.").FontSize(8.4f);
                    });

                    col.Item().Element(s => RenderSignatureRow(s, new[] { "Người lập phiếu", "Kho đóng gói (QC)", "ĐVVC bàn giao", "Khách hàng ký nhận" }));
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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
            ws.Cell(row, 2).Value = k.KocName;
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => RenderReportHeader(
                    h,
                    "BẢNG KÊ ĐỐI SOÁT CHIẾN DỊCH KOC & CHỨNG TỪ KHẤU TRỪ THUẾ 2026",
                    "Quyết toán Hoa hồng Affiliate 7% (NĐ 117/2025) & TNCN Booking 10% (TT 111/2013)",
                    $"Tổng số chiến dịch: {campaigns.Count} · Kỳ đối soát: {DateTime.UtcNow:MM/yyyy} · Tuân thủ NĐ 117/2025/NĐ-CP & Điều 25 TT 111/2013/TT-BTC",
                    "ĐỐI SOÁT THUẾ 2026"));

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Tổng GMV KOC mang về",
                            FmtVnd(totalGmv),
                            $"{campaigns.Sum(x => x.OrdersGenerated)} đơn hàng phát sinh", BrandTeal));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Tổng Booking & Hoa hồng",
                            FmtVnd(totalBooking + totalComm),
                            $"Booking: {FmtVnd(totalBooking)} · HH: {FmtVnd(totalComm)}", SlateDark));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Tổng Thuế khấu trừ tại nguồn",
                            FmtVnd(totalAff7 + totalPit10),
                            $"NĐ 117 (7%): {FmtVnd(totalAff7)} · TT 111 (10%): {FmtVnd(totalPit10)}", WarningText));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Thực chi cho KOC sau thuế",
                            FmtVnd(totalNet),
                            "Số tiền thanh toán ròng qua chuyển khoản", SuccessText));
                    });

                    col.Item().Element(s => RenderSectionTitle(s, "1. Bảng kê Chi tiết Chiến dịch & Nghĩa vụ Khấu trừ Thuế KOC"));
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(1.8f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.3f);
                        });
                        AddTableHeader(t, "Mã CD", "KOC / Kênh", "SKU", "GMV / Đơn", "Booking / HH", "Thuế 7% NĐ117", "TNCN 10% TT111", "Thực chi KOC");
                        foreach (var k in campaigns)
                        {
                            AddTableRow(t,
                                k.CampaignCode,
                                $"{k.KocName}\n({k.KocHandle} · {k.Platform})",
                                k.SkuCode,
                                $"{FmtVnd(k.GmvVnd)}\n({k.OrdersGenerated} đơn)",
                                $"{FmtVnd(k.BookingFeeVnd)}\nHH: {FmtVnd(k.CommissionVnd)}",
                                FmtVnd(k.AffiliateTax7PctVnd),
                                FmtVnd(k.BookingPit10PctVnd),
                                FmtVnd(k.NetPayoutToKocVnd));
                        }
                    });

                    col.Item().Border(1).BorderColor(BrandTealBorder).Background(BrandTealSoft).Padding(8).Column(ln =>
                    {
                        ln.Spacing(3);
                        ln.Item().Text("CĂN CỨ KHẤU TRỪ & NỘP THAY THUẾ 2026").Bold().FontSize(9f).FontColor(BrandTeal);
                        ln.Item().Text("• Nghị định 117/2025/NĐ-CP: Hoa hồng Affiliate KOC chịu thuế 5% GTGT + 2% TNCN = 7% trên doanh thu hoa hồng.").FontSize(8.5f);
                        ln.Item().Text("• Điều 25 Thông tư 111/2013/TT-BTC: Chi trả phí booking/review cho cá nhân không ký HĐLĐ từ 2.000.000đ/lần trở lên bắt buộc khấu trừ 10% TNCN tại nguồn.").FontSize(8.5f);
                        ln.Item().Text("• Doanh nghiệp lập chứng từ khấu trừ thuế TNCN điện tử theo NĐ 70/2025/NĐ-CP cho các khoản đã khấu trừ 10%.").FontSize(8.5f);
                    });

                    col.Item().Element(s => RenderSignatureRow(s, new[] { "Người lập bảng kê", "Kế toán thuế", "Giám đốc duyệt chi" }));
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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
            ws.Cell(row, 3).Value = tk.CustomerName;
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => RenderReportHeader(
                    h,
                    "PHIẾU TIẾP NHẬN BẢO HÀNH / ĐỔI TRẢ 1-1 & THÔNG TIN NHÃN PHỤ NĐ 43/2017",
                    $"Phiếu {ticket.TicketCode} — {ticket.ProductName}",
                    $"Mã đơn: {ticket.OrderCode} · Khách hàng: {ticket.CustomerName} · Phân loại: {ticket.IssueType} · Ưu tiên: {ticket.Priority} · SLA: {ticket.SlaTargetHours}h",
                    ticket.Status));

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // Ticket & SLA Cards
                    col.Item().Row(r =>
                    {
                        r.Spacing(8);
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Phân loại & Ưu tiên",
                            ticket.IssueType,
                            $"Mức độ: {ticket.Priority} · Trạng thái: {ticket.Status}", BrandTeal));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Cam kết SLA Xử lý",
                            $"Mục tiêu {ticket.SlaTargetHours} giờ",
                            ticket.ResolutionHours > 0 ? $"Đã xử lý trong {ticket.ResolutionHours}h" : "Đang theo dõi tiến độ SLA", SlateDark));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Mã Tem QR MiniStamp",
                            stampCode,
                            $"Đơn gốc: {(string.IsNullOrWhiteSpace(ticket.OrderCode) ? "—" : ticket.OrderCode)}", BrandTeal));
                        r.RelativeItem().Element(c => RenderKpiBox(c, "Giá trị Bồi hoàn / Claim",
                            FmtVnd(ticket.RefundOrClaimVnd),
                            "Chính sách đổi mới 1-1 trong 7 ngày", WarningText));
                    });

                    // Issue & Resolution Details
                    col.Item().Element(s => RenderSectionTitle(s, "1. Chi tiết Phản hồi Khách hàng & Phương án Xử lý"));
                    col.Item().Border(1).BorderColor(BorderLight).Background(ZebraBg).Padding(9).Column(dc =>
                    {
                        dc.Spacing(4);
                        dc.Item().Text($"• Mô tả tình trạng tiếp nhận: {(string.IsNullOrWhiteSpace(ticket.Description) ? "Chưa có mô tả chi tiết." : ticket.Description)}").FontSize(9f);
                        dc.Item().Text($"• Hướng xử lý / Ghi chú QC: {(string.IsNullOrWhiteSpace(ticket.ResolutionNote) ? "Kiểm tra ngoại quan & tem QR MiniStamp -> ưu tiên đổi mới 1-1 hoặc khiếu nại xưởng TQ theo lô." : ticket.ResolutionNote)}").FontSize(9f);
                        dc.Item().Text($"• Thời điểm tạo phiếu: {ticket.CreatedAtUtc:dd/MM/yyyy HH:mm} UTC · Cập nhật: {ticket.UpdatedAtUtc:dd/MM/yyyy HH:mm} UTC").FontSize(8.5f).FontColor(SlateMuted);
                    });

                    // ND 43/2017 & 111/2021 Sub-label
                    col.Item().Element(s => RenderSectionTitle(s, "2. Thông tin Nhãn phụ Tiếng Việt Chuẩn Pháp lý (NĐ 43/2017 & NĐ 111/2021)"));
                    col.Item().Border(1.5f).BorderColor(SlateDark).Background("#FFFFFF").Padding(10).Column(lb =>
                    {
                        lb.Spacing(4);
                        lb.Item().Text("NHÃN PHỤ HÀNG HÓA NHẬP KHẨU (NĐ 43/2017/NĐ-CP & NĐ 111/2021/NĐ-CP)").Bold().FontSize(9.5f).FontColor(BrandTeal);
                        lb.Item().LineHorizontal(1).LineColor(BorderLight);
                        lb.Item().Text($"• Tên hàng hóa: {ticket.ProductName}").FontSize(8.8f);
                        lb.Item().Text("• Xuất xứ: Trung Quốc (Made in China)").FontSize(8.8f);
                        lb.Item().Text("• Đơn vị nhập khẩu & phân phối: Công ty TNHH Thương mại DropshipOpsVN — Tầng 5, Khu Công Nghệ Cao, TP. Thủ Đức, TP. Hồ Chí Minh").FontSize(8.8f);
                        lb.Item().Text($"• Mã SKU: {ticket.SkuCode} | Mã HS: {hsCode} | Năm sản xuất: 2026").FontSize(8.8f);
                        lb.Item().Text($"• Thông số / Thành phần: {specs}").FontSize(8.8f);
                        lb.Item().Text($"• Hướng dẫn sử dụng: {usage}").FontSize(8.8f);
                        lb.Item().Text($"• Cảnh báo an toàn: {safety}").FontSize(8.8f);
                        lb.Item().Text($"• Mã xác thực QR MiniStamp: {stampCode} (https://ministamp.onrender.com/Verify?batch={Uri.EscapeDataString(stampCode)})").Bold().FontSize(8.6f).FontColor(BrandTeal);
                    });

                    col.Item().Element(s => RenderSignatureRow(s, new[] { "Nhân viên CSKH tiếp nhận", "Kỹ thuật QC kiểm định", "Khách hàng xác nhận" }));
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
    }

    // -------------------------------------------------------------------------
    // 11. MASTER DATA EXCEL & PDF EXPORTS (10 TABLES)
    // -------------------------------------------------------------------------
    public byte[] ExportMasterWorkbook(MasterExportDataset dataset)
    {
        using var wb = new XLWorkbook();
        var sheetName = SanitizeWorksheetName($"Master_{dataset.Key}");
        var ws = wb.Worksheets.Add(sheetName);

        var cols = dataset.Columns;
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
                WriteTypedExcelCell(cell, rawVal, col.Type);
            }
            StyleDataRow(ws, rowIdx, cols.Count);
            rowIdx++;
        }

        return SaveWorkbookToBytes(wb);
    }

    public byte[] ExportMasterPdf(MasterExportDataset dataset)
    {
        var visibleCols = dataset.Columns.Where(c => !c.HideInTable).Take(10).ToList();
        if (visibleCols.Count == 0) visibleCols = dataset.Columns.Take(10).ToList();

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor(SlateDark));

                page.Header().Element(h => RenderReportHeader(
                    h,
                    $"DANH MỤC MASTER: {dataset.Title}",
                    dataset.Description,
                    $"Tổng số bản ghi: {dataset.Rows.Count:N0} · Chuẩn hóa DropshipOpsVN 2026",
                    "MASTER DATA"));

                page.Content().PaddingTop(8).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cd =>
                        {
                            foreach (var c in visibleCols)
                            {
                                cd.RelativeColumn((float)Math.Max(1.0, c.Width / 12.0));
                            }
                        });

                        AddTableHeader(table, visibleCols.Select(c => c.Label).ToArray());

                        foreach (var row in dataset.Rows.Take(80))
                        {
                            var vals = visibleCols.Select(c =>
                            {
                                row.TryGetValue(c.Key, out var raw);
                                return FormatPdfValue(raw, c.Type);
                            }).ToArray();
                            AddTableRow(table, vals);
                        }
                    });
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor(SlateDark));

                page.Header().Element(h => RenderReportHeader(
                    h,
                    report.Title,
                    report.Subtitle,
                    $"Tổng dòng dữ liệu: {report.TotalItems:N0} · Kênh: {report.Filters.GetValueOrDefault("channel") ?? "Tất cả"} · Ngành: {report.Filters.GetValueOrDefault("category") ?? "Tất cả"}",
                    "BI REPORT 2026"));

                page.Content().PaddingTop(8).Column(col =>
                {
                    col.Spacing(8);

                    if (report.Kpis.Count > 0)
                    {
                        col.Item().Row(row =>
                        {
                            row.Spacing(8);
                            foreach (var kpi in report.Kpis.Take(5))
                            {
                                var hex = kpi.Tone switch
                                {
                                    "ok" => SuccessText,
                                    "danger" => DangerText,
                                    "warn" => WarningText,
                                    _ => BrandTeal
                                };
                                row.RelativeItem().Element(box => RenderKpiBox(box, kpi.Label, kpi.Value, kpi.Sub, hex));
                            }
                        });
                    }

                    if (report.ChartSeries.Count > 0)
                    {
                        col.Item().Element(s => RenderSectionTitle(s, report.PrimaryChartTitle));
                        col.Item().Table(t =>
                        {
                            t.ColumnsDefinition(cd =>
                            {
                                cd.RelativeColumn(2.5f);
                                cd.RelativeColumn(1.5f);
                                cd.RelativeColumn(1.5f);
                                cd.RelativeColumn(1.0f);
                            });
                            AddTableHeader(t, "Nhóm / Trục phân tích", "Chỉ số chính", "Chỉ số đối chiếu", "Tỷ lệ");
                            foreach (var pt in report.ChartSeries.Take(8))
                            {
                                AddTableRow(t, pt.Label, $"{pt.PrimaryValue:N0}", $"{pt.SecondaryValue:N0}", $"{pt.Pct:0.0}%");
                            }
                        });
                    }

                    col.Item().Element(s => RenderSectionTitle(s, $"Bảng dữ liệu chi tiết ({Math.Min(report.AllRows.Count, 80)}/{report.AllRows.Count} dòng)"));
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cd =>
                        {
                            foreach (var c in visibleCols)
                            {
                                cd.RelativeColumn((float)Math.Max(1.0, c.Width / 12.0));
                            }
                        });

                        AddTableHeader(table, visibleCols.Select(c => c.Label).ToArray());

                        foreach (var row in report.AllRows.Take(80))
                        {
                            var vals = visibleCols.Select(c =>
                            {
                                row.TryGetValue(c.Key, out var raw);
                                return FormatPdfValue(raw, c.Format);
                            }).ToArray();
                            AddTableRow(table, vals);
                        }
                    });
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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
    // SHARED HELPERS (ClosedXML & QuestPDF)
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

    private static void ConfigureA4Page(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(24);
        page.PageColor(Colors.White);
        page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor(SlateDark));
    }

    private static void RenderReportHeader(
        IContainer container,
        string docTitle,
        string mainHeading,
        string subLine,
        string badgeText)
    {
        container.Column(col =>
        {
            col.Item().Row(r =>
            {
                r.RelativeItem().Column(left =>
                {
                    left.Item().Text("DROPSHIPOPS VN · BÁO CÁO VẬN HÀNH & TÀI CHÍNH").Bold().FontSize(8.2f).FontColor(BrandTeal);
                    left.Item().Text(docTitle).Bold().FontSize(13f).FontColor(SlateDark);
                    left.Item().Text(mainHeading).SemiBold().FontSize(10.5f).FontColor(BrandTeal);
                    left.Item().Text(subLine).FontSize(8.2f).FontColor(SlateMuted);
                });
                r.ConstantItem(115).AlignRight().AlignMiddle().Border(1).BorderColor(BrandTealBorder).Background(BrandTealSoft).Padding(6).AlignCenter().Text(badgeText).Bold().FontSize(8.8f).FontColor(BrandTeal);
            });
            col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandTeal);
        });
    }

    private static void RenderReportFooter(IContainer container)
    {
        container.PaddingTop(6).Row(r =>
        {
            r.RelativeItem().Text($"DropshipOpsVN · Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm} (GMT+7)").FontSize(8f).FontColor(SlateMuted);
            r.RelativeItem().AlignRight().Text(x =>
            {
                x.Span("Trang ").FontSize(8f).FontColor(SlateMuted);
                x.CurrentPageNumber().FontSize(8f).FontColor(SlateMuted);
                x.Span(" / ").FontSize(8f).FontColor(SlateMuted);
                x.TotalPages().FontSize(8f).FontColor(SlateMuted);
            });
        });
    }

    private static void RenderKpiBox(IContainer container, string label, string value, string sub, string valueHex)
    {
        container.Border(1).BorderColor(BorderLight).Background(ZebraBg).Padding(7).Column(col =>
        {
            col.Spacing(2);
            col.Item().Text(label).FontSize(7.8f).FontColor(SlateMuted).SemiBold();
            col.Item().Text(value).Bold().FontSize(10.2f).FontColor(valueHex);
            col.Item().Text(sub).FontSize(7.5f).FontColor(SlateMuted);
        });
    }

    private static void RenderSectionTitle(IContainer container, string title)
    {
        container.PaddingTop(2).BorderBottom(1).BorderColor(BrandTealBorder).PaddingBottom(2).Text(title).Bold().FontSize(10f).FontColor(BrandTeal);
    }

    private static void AddTableHeader(TableDescriptor table, params string[] headers)
    {
        table.Header(header =>
        {
            foreach (var h in headers)
            {
                header.Cell().Background(BrandTeal).Border(0.5f).BorderColor("#0D5E57").Padding(4).Text(h).Bold().FontSize(8.2f).FontColor(Colors.White);
            }
        });
    }

    private static void AddTableRow(TableDescriptor table, params string[] values)
    {
        foreach (var v in values)
        {
            table.Cell().Border(0.5f).BorderColor(BorderLight).Padding(4).Text(v ?? string.Empty).FontSize(8.2f);
        }
    }

    private static void RenderSignatureRow(IContainer container, string[] roles)
    {
        container.PaddingTop(8).Row(r =>
        {
            r.Spacing(10);
            foreach (var role in roles)
            {
                r.RelativeItem().Border(0.5f).BorderColor(BorderLight).Padding(8).Column(c =>
                {
                    c.Item().AlignCenter().Text(role).Bold().FontSize(8.5f);
                    c.Item().PaddingTop(2).AlignCenter().Text("(Ký & ghi rõ họ tên)").Italic().FontSize(7.5f).FontColor(SlateMuted);
                    c.Item().PaddingTop(26).Text(string.Empty);
                });
            }
        });
    }

    private static string FmtVnd(decimal val) => $"{Math.Round(val, 0, MidpointRounding.AwayFromZero):N0}đ";

    private static string FmtSignedVnd(decimal val)
    {
        var rounded = Math.Round(val, 0, MidpointRounding.AwayFromZero);
        return rounded > 0 ? $"+{rounded:N0}đ" : $"{rounded:N0}đ";
    }

    private static string GetVerdictTextColor(string verdict)
    {
        if (string.Equals(verdict, "NÊN LÀM", StringComparison.OrdinalIgnoreCase)) return SuccessText;
        if (string.Equals(verdict, "LOẠI", StringComparison.OrdinalIgnoreCase)) return DangerText;
        return WarningText;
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.8f).FontColor(SlateDark));

                page.Header().Element(c => RenderReportHeader(
                    c,
                    title,
                    subtitle,
                    $"Phân hệ: {key.ToUpperInvariant()} · Dữ liệu trực tiếp từ DB DropshipOpsVN",
                    "OPS DEEP v2"));

                page.Content().PaddingVertical(8).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        foreach (var (kLabel, kVal, kSub) in kpis.Take(4))
                        {
                            row.RelativeItem().Element(k => RenderKpiBox(k, kLabel, kVal, kSub, BrandTeal));
                        }
                    });

                    col.Item().Element(s => RenderSectionTitle(s, $"Chi tiết dữ liệu ({rows.Count} dòng)"));
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            foreach (var _ in headers)
                            {
                                cols.RelativeColumn();
                            }
                        });
                        AddTableHeader(table, headers);
                        foreach (var r in rows.Take(45))
                        {
                            AddTableRow(table, r);
                        }
                    });
                });

                page.Footer().Element(RenderReportFooter);
            });
        });

        return doc.GeneratePdf();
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
                        t.OrderCode, t.CustomerName, t.Channel, t.Province, FmtVnd(t.TotalValueVnd),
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
                        r.RmaCode, r.OrderCode, r.SkuCode, r.CustomerName, r.State, r.QcGrade, r.ReplacementOrderCode, FmtVnd(r.RefundAmountVnd)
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
                        FmtVnd(l.SalePriceVnd), FmtVnd(l.LandedCostVnd), FmtVnd(l.AdsCpaVnd), $"{l.ProjectedNetMarginPct:0.1}%", l.GuardZone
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
                        ("Đã cấp mã Hilo", docs.Count(d => d.Status == "ISSUED_HILO").ToString(), "HĐ gốc"),
                        ("Hồ sơ 04/SS", docs.Count(d => d.XmlType == "TT78_04SS_ADJUST").ToString(), "Điều chỉnh giảm")
                    },
                    new[] { "Số HĐ", "Ký hiệu", "Mã đơn", "Khách hàng", "MST", "Trước thuế", "VAT", "Tổng thanh toán", "Trạng thái" },
                    docs.Select(d => new[]
                    {
                        d.InvoiceNo, d.SeriesCode, d.OrderCode, d.CustomerName, d.BuyerTaxCode,
                        FmtVnd(d.TotalPreTaxVnd), FmtVnd(d.VatAmountVnd), FmtVnd(d.TotalAmountVnd), $"{d.Status} ({d.XmlType})"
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
}
