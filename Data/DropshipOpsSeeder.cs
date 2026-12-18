using System.Text.Json;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Data;

/// <summary>
/// Bộ nạp dữ liệu mẫu đầy đủ, idempotent cho toàn bộ 6 phân hệ DropshipOpsVN (120 SKU, 6 Workflows, 25 Đơn hàng, 12 KOC, 15 Tickets CSKH, 8 Lô hàng).
/// </summary>
public static class DropshipOpsSeeder
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(AppDbContext db, OrderCodService codService, CancellationToken ct = default)
    {
        await SourcingSeeder.SeedAsync(db, ct);
        await ShipmentLedgerSeeder.SeedAsync(db, ct);
        await MasterDataSeeder.SeedAsync(db, ct);

        var now = DateTime.UtcNow;
        await SeedWorkflowsAsync(db, now, ct);
        await SeedOrdersAsync(db, codService, now, ct);
        await SeedKocCampaignsAsync(db, now, ct);
        await SeedAfterSalesTicketsAsync(db, now, ct);
        await DeepOpsSeeder.SeedAsync(db, ct);
        await EnsureTicketStampWarrantyRecordsAsync(db, ct);
        await EnsureSeededRenderedVideosAsync(db, ct);
        await SeedBiGovernanceAsync(db, now, ct);
    }

    private static async Task SeedWorkflowsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existingCodes = new HashSet<string>(
            await db.DropshipWorkflows.AsNoTracking().Select(x => x.Code).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var definitions = new List<DropshipWorkflow>
        {
            new()
            {
                Code = "DS-WF-01",
                Name = "Săn nguồn 1688 & Test Mẫu 14 Ngày TikTok Shop",
                TriggerEvent = "Khi thêm SKU tiềm năng mới",
                Channel = "TikTok Shop Affiliate",
                TargetSkuCode = "OFF-LIGHTBAR-PRO",
                DefaultMonthlyOrders = 220,
                ThresholdRule = "Trust >= 4.7★; Biên ròng >= 15%; Hệ số giá >= 1.95x",
                Description = "Lọc xưởng Đầu Trâu 1688, tính Landed Cost trừ hao hoàn COD 15%, đặt 10 mẫu test video 9:16 trong 14 ngày trước khi gom lô.",
                IsActive = true,
                TotalRuns = 14,
                LastRunAtUtc = now.AddHours(-4),
                CreatedAtUtc = now.AddDays(-20),
                UpdatedAtUtc = now.AddHours(-4),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Lọc Xưởng Đầu Trâu / Thực lực 1688", OwnerRole = "Sourcing", ActionType = "SAMPLE_SOURCING", RuleHint = "Trust >= 4.7★ & Repeat >= 28%", SlaHours = 4 },
                    new() { StepOrder = 2, Title = "Tính Landed Cost & Trừ hao COD 15%", OwnerRole = "Tài chính", ActionType = "CHECK_KPI", RuleHint = "Biên ròng >= 15%", SlaHours = 2 },
                    new() { StepOrder = 3, Title = "Nhập 10 mẫu test & Quay 3 góc Video 9:16", OwnerRole = "Creative", ActionType = "SAMPLE_VIDEO", RuleHint = "CTR > 2.5%, giữ chân 3s đầu > 25%", SlaHours = 72 },
                    new() { StepOrder = 4, Title = "Chốt quyết định Scale Lô > 500kg hay Cắt lỗ", OwnerRole = "Chủ shop", ActionType = "PO_DECISION", RuleHint = "Hòa vốn mẫu <= 25 đơn", SlaHours = 24 }
                }, JsonOpts)
            },
            new()
            {
                Code = "DS-WF-02",
                Name = "Xử lý Đơn Đa Kênh & Chống Bom COD Tự Động (Điểm rủi ro > 60 -> ZNS/VietQR)",
                TriggerEvent = "Khi phát sinh đơn hàng mới đa kênh",
                Channel = "Đa kênh (TikTok + Shopee + Facebook Ads)",
                TargetSkuCode = "TECH-QI2-3IN1",
                DefaultMonthlyOrders = 350,
                ThresholdRule = "Điểm rủi ro COD > 60 => Gửi ZNS + Voucher 15k đổi VietQR",
                Description = "Tự động chấm điểm bom hàng COD 0–100 cho mọi đơn hàng, chặn xuất kho đơn rủi ro cao chưa xác nhận ZNS và thúc đẩy chuyển khoản VietQR.",
                IsActive = true,
                TotalRuns = 42,
                LastRunAtUtc = now.AddHours(-1),
                CreatedAtUtc = now.AddDays(-18),
                UpdatedAtUtc = now.AddHours(-1),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Chấm điểm rủi ro COD (0–100)", OwnerRole = "Hệ thống", ActionType = "COD_RISK_SCORE", RuleHint = "COD +35, >500k +20, FB Ads +20, Hoàn cũ *25", SlaHours = 1 },
                    new() { StepOrder = 2, Title = "Gửi ZNS xác nhận & Voucher 15k đổi VietQR", OwnerRole = "CSKH", ActionType = "COD_ZNS_CONVERT", RuleHint = "Kích hoạt ngay khi RiskScore > 60", SlaHours = 2 },
                    new() { StepOrder = 3, Title = "QC ngoại quan + Dán QR HDSD chống hoàn nhầm", OwnerRole = "Kho đóng gói", ActionType = "CHECK_KPI", RuleHint = "100% đơn kiểm đủ phụ kiện", SlaHours = 4 },
                    new() { StepOrder = 4, Title = "Theo dõi giao thất bại lần 1 & Chốt P&L COD", OwnerRole = "Vận hành", ActionType = "COD_RECOVERY", RuleHint = "Giữ tỷ lệ hoàn COD <= 8%", SlaHours = 24 }
                }, JsonOpts)
            },
            new()
            {
                Code = "DS-WF-03",
                Name = "Nhập Chính Ngạch C/O Form E (0%) ➔ Nhập Kho ➔ Gán Nhãn Phụ NĐ 43 & Tem QR",
                TriggerEvent = "Khi tạo lô nhập khẩu > 500kg",
                Channel = "Logistics Chính ngạch TQ-VN",
                TargetSkuCode = "OFF-LIGHTBAR-PRO",
                DefaultMonthlyOrders = 200,
                ThresholdRule = "Bắt buộc C/O Form E (thuế NK 0%) + Nhãn phụ NĐ 43/2017",
                Description = "Kiểm soát quy trình thông quan chính ngạch qua cửa khẩu Hữu Nghị, đối chiếu PNK MiniWMS, in nhãn phụ Tiếng Việt NĐ 43 và dải tem QR MiniStamp.",
                IsActive = true,
                TotalRuns = 9,
                LastRunAtUtc = now.AddHours(-6),
                CreatedAtUtc = now.AddDays(-16),
                UpdatedAtUtc = now.AddHours(-6),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Kiểm tra HS Code, Invoice & C/O Form E (0%)", OwnerRole = "Xuất nhập khẩu", ActionType = "CO_FORM_E", RuleHint = "Khớp 100% tên hàng & HS 6 số", SlaHours = 24 },
                    new() { StepOrder = 2, Title = "Thông quan & Nhập kho MiniWMS (PNK)", OwnerRole = "Kho vận", ActionType = "CHECK_KPI", RuleHint = "Đối chiếu số thực nhận vs Tờ khai", SlaHours = 12 },
                    new() { StepOrder = 3, Title = "In & Dán Nhãn Phụ Tiếng Việt chuẩn NĐ 43/2017", OwnerRole = "Kho đóng gói", ActionType = "CO_FORM_E", RuleHint = "Đủ Xuất xứ, Đơn vị NK, HDSD, Cảnh báo", SlaHours = 8 },
                    new() { StepOrder = 4, Title = "Cấp dải Tem QR chống giả & Bảo hành MiniStamp", OwnerRole = "Vận hành", ActionType = "CO_FORM_E", RuleHint = "100% sản phẩm xuất kho có QR xác thực", SlaHours = 4 }
                }, JsonOpts)
            },
            new()
            {
                Code = "DS-WF-04",
                Name = "Cảnh báo Tồn Kho Thấp & Tự Động Lập PO Đặt Xưởng 1688",
                TriggerEvent = "Khi tồn kho khả dụng <= 50 sản phẩm",
                Channel = "Kho Thủ Đức & Kho Long Biên",
                TargetSkuCode = "PET-STEAM-BRUSH",
                DefaultMonthlyOrders = 450,
                ThresholdRule = "Tồn kho <= 50 sp hoặc < 14 ngày bán => Lập PO tái nhập",
                Description = "Theo dõi tồn kho khả dụng các lô đang chạy, tính toán số lượng đặt gối đầu theo tốc độ bán và lập dự toán ngân sách PO gửi xưởng 1688.",
                IsActive = true,
                TotalRuns = 18,
                LastRunAtUtc = now.AddHours(-3),
                CreatedAtUtc = now.AddDays(-14),
                UpdatedAtUtc = now.AddHours(-3),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Quét tồn kho khả dụng tại 2 kho HN & HCM", OwnerRole = "MiniWMS", ActionType = "PO_STOCK_CHECK", RuleHint = "Cảnh báo nếu tồn <= 50 sp", SlaHours = 1 },
                    new() { StepOrder = 2, Title = "Tính sản lượng đặt PO gối đầu 14 ngày", OwnerRole = "Supply Chain", ActionType = "PO_REORDER", RuleHint = "Tối thiểu >= MOQ xưởng & tối ưu cước lô", SlaHours = 2 },
                    new() { StepOrder = 3, Title = "Chốt đơn giá CNY & Cọc xưởng 1688", OwnerRole = "Sourcing", ActionType = "PO_SUBMIT", RuleHint = "Kiểm tra tỷ giá CNY/VND Live trước khi chuyển tiền", SlaHours = 12 }
                }, JsonOpts)
            },
            new()
            {
                Code = "DS-WF-05",
                Name = "Hậu Mãi, Đổi Trả 7 Ngày & Bảo Hành Điện Tử Sau Bán",
                TriggerEvent = "Khi có Ticket CSKH / Yêu cầu đổi trả / Tráo hàng hoàn",
                Channel = "CSKH Đa kênh & MiniStamp",
                TargetSkuCode = "CARE-EMS-NECK",
                DefaultMonthlyOrders = 180,
                ThresholdRule = "SLA phản hồi <= 24h; Tỷ lệ lỗi SKU > 3% => Claim xưởng TQ",
                Description = "Tiếp nhận yêu cầu đổi mới 7 ngày, kiểm tra mã tem QR MiniStamp đối với đơn hoàn COD nghi vấn tráo hàng và tổng hợp tỷ lệ lỗi đòi bồi hoàn xưởng.",
                IsActive = true,
                TotalRuns = 21,
                LastRunAtUtc = now.AddHours(-5),
                CreatedAtUtc = now.AddDays(-12),
                UpdatedAtUtc = now.AddHours(-5),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Phân loại Ticket & Quét QR MiniStamp xác thực", OwnerRole = "CSKH", ActionType = "AFTERSALES_TRIAGE", RuleHint = "Đối chiếu mã QR chống tráo hàng hoàn COD", SlaHours = 4 },
                    new() { StepOrder = 2, Title = "Xử lý Đổi mới 7 ngày / Bảo hành 12 tháng", OwnerRole = "Kỹ thuật QC", ActionType = "AFTERSALES_WARRANTY", RuleHint = "Hoàn tất đổi mới trong 24–48h", SlaHours = 24 },
                    new() { StepOrder = 3, Title = "Tổng hợp tỷ lệ lỗi theo SKU & Claim xưởng TQ", OwnerRole = "Sourcing", ActionType = "AFTERSALES_CLAIM", RuleHint = "Yêu cầu bù hàng lô sau nếu lỗi NSX > 2%", SlaHours = 72 }
                }, JsonOpts)
            },
            new()
            {
                Code = "DS-WF-06",
                Name = "Chốt Đối Soát Sàn TMĐT, Xuất HĐĐT NĐ 70 & Kê Khai 7 Chế Độ Thuế 2026",
                TriggerEvent = "Định kỳ cuối tuần / Chốt kỳ thuế tháng",
                Channel = "Tài chính & Kế toán",
                TargetSkuCode = "OFF-B2B-GIFTSET",
                DefaultMonthlyOrders = 150,
                ThresholdRule = "Khớp 100% doanh thu ví sàn & Thuế KOC (7% / 10%) & FCT Ads",
                Description = "Đối soát tiền giải ngân sàn TMĐT sau khấu trừ NĐ 117/2025, xuất HĐĐT máy tính tiền NĐ 70/2025, tính khấu trừ thuế KOC và tối ưu lựa chọn 7 chế độ thuế 2026.",
                IsActive = true,
                TotalRuns = 11,
                LastRunAtUtc = now.AddHours(-2),
                CreatedAtUtc = now.AddDays(-10),
                UpdatedAtUtc = now.AddHours(-2),
                StepsJson = JsonSerializer.Serialize(new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Đối soát sao kê sàn & Thuế khấu trừ NĐ 117/2025", OwnerRole = "Kế toán", ActionType = "TAX_RECONCILE", RuleHint = "Tách riêng Hàng hóa 1.5% vs Affiliate 7%", SlaHours = 8 },
                    new() { StepOrder = 2, Title = "Xuất HĐĐT NĐ 70/2025 & HĐ Điều chỉnh Hoàn COD", OwnerRole = "Kế toán", ActionType = "TAX_INVOICE", RuleHint = "Khớp 100% đơn giao thành công & đơn hoàn", SlaHours = 12 },
                    new() { StepOrder = 3, Title = "So sánh 7 Chế độ Thuế 2026 & Khấu trừ FCT Ads", OwnerRole = "Tài chính", ActionType = "TAX_OPTIMIZE", RuleHint = "Tối ưu VAT đầu vào TK 1331 & TNDN 15%/17%", SlaHours = 24 }
                }, JsonOpts)
            }
        };

        var toAdd = definitions.Where(w => !existingCodes.Contains(w.Code)).ToList();
        if (toAdd.Count > 0)
        {
            db.DropshipWorkflows.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.DropshipWorkflowRunLogs.AnyAsync(ct))
        {
            var wfMap = await db.DropshipWorkflows.AsNoTracking().ToDictionaryAsync(w => w.Code, ct);
            var initialLogs = new List<DropshipWorkflowRunLog>();

            if (wfMap.TryGetValue("DS-WF-01", out var wf1))
            {
                initialLogs.Add(new DropshipWorkflowRunLog
                {
                    WorkflowId = wf1.Id,
                    WorkflowCode = wf1.Code,
                    WorkflowName = wf1.Name,
                    SkuCode = "OFF-LIGHTBAR-PRO",
                    MonthlyOrders = 220,
                    EstimatedRevenueVnd = 86926400m,
                    EstimatedNetProfitVnd = 25080000m,
                    EstimatedTaxOrSavingsVnd = 6160000m,
                    PoBudgetVnd = 14850000m,
                    Status = "Success",
                    Summary = "Thực thi DS-WF-01 trên OFF-LIGHTBAR-PRO: Đạt chuẩn Winner (biên ròng 25.4%, lãi tháng 25.080.000đ).",
                    StepTraceJson = "[]",
                    DurationMs = 145,
                    ExecutedAtUtc = now.AddHours(-4)
                });
            }

            if (wfMap.TryGetValue("DS-WF-02", out var wf2))
            {
                initialLogs.Add(new DropshipWorkflowRunLog
                {
                    WorkflowId = wf2.Id,
                    WorkflowCode = wf2.Code,
                    WorkflowName = wf2.Name,
                    SkuCode = "TECH-QI2-3IN1",
                    MonthlyOrders = 350,
                    EstimatedRevenueVnd = 169092000m,
                    EstimatedNetProfitVnd = 46200000m,
                    EstimatedTaxOrSavingsVnd = 12586000m,
                    PoBudgetVnd = 28800000m,
                    Status = "Success",
                    Summary = "Thực thi DS-WF-02 trên TECH-QI2-3IN1: Xử lý 6 đơn COD rủi ro cao qua ZNS/VietQR, tiết kiệm ~12.586.000đ.",
                    StepTraceJson = "[]",
                    DurationMs = 132,
                    ExecutedAtUtc = now.AddHours(-1)
                });
            }

            if (initialLogs.Count > 0)
            {
                db.DropshipWorkflowRunLogs.AddRange(initialLogs);
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static async Task SeedOrdersAsync(AppDbContext db, OrderCodService codService, DateTime now, CancellationToken ct)
    {
        var existingCodes = new HashSet<string>(
            await db.DropshipOrders.AsNoTracking().Select(x => x.OrderCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var offers = await db.SupplierOffers.AsNoTracking().ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        var seedSpecs = new (string Code, string Channel, string Customer, string Phone, string Province, string Sku, int Qty, string Pay, int PriorRet, string Status, bool Zns, string Carrier, int HoursAgo)[]
        {
            ("DH-2612-001", "TikTok Shop", "Nguyễn Minh Anh", "0903112881", "TP. Hồ Chí Minh", "OFF-LIGHTBAR-PRO", 1, "VietQR", 0, "Giao thành công", true, "SPX Express", 72),
            ("DH-2612-002", "Facebook Ads", "Trần Quốc Bảo", "0918445902", "Cà Mau", "TECH-QI2-3IN1", 2, "COD", 1, "Chờ xác nhận ZNS", false, "GHN", 2),
            ("DH-2612-003", "Shopee", "Lê Thảo Vy", "0937228410", "Hà Nội", "PET-STEAM-BRUSH", 2, "COD", 0, "Đã đóng gói", true, "SPX Express", 18),
            ("DH-2612-004", "B2B Doanh nghiệp", "Công ty CP Kiến Trúc Nam Việt", "0283822190", "TP. Hồ Chí Minh", "OFF-B2B-GIFTSET", 20, "VietQR", 0, "Giao thành công", true, "VietLog B2B", 96),
            ("DH-2612-005", "Facebook Ads", "Phạm Văn Hùng", "0982334129", "Hà Giang", "AUTO-VAC-12KPA", 1, "COD", 1, "Hoàn COD", true, "GHTK", 65),
            ("DH-2612-006", "TikTok Shop", "Hoàng Ngọc Mai", "0971556234", "Đà Nẵng", "CARE-EMS-NECK", 1, "COD", 0, "Chờ xác nhận ZNS", false, "J&T Express", 3),
            ("DH-2612-007", "Zalo OA", "Vũ Đình Khang", "0909667812", "Bình Dương", "TECH-GAN-65W", 2, "VietQR", 0, "Đang giao", true, "GHN", 12),
            ("DH-2612-008", "TikTok Shop", "Đỗ Thu Hương", "0945123778", "Hải Phòng", "HOME-VAC-MINI", 1, "COD", 0, "Giao thành công", true, "SPX Express", 54),
            ("DH-2612-009", "Facebook Ads", "Bùi Tấn Phát", "0963889012", "Kiên Giang", "DIY-LASER-MEASURE", 2, "COD", 0, "Chờ xác nhận ZNS", false, "GHTK", 4),
            ("DH-2612-010", "Shopee", "Ngô Thanh Tâm", "0912774509", "Cần Thơ", "OFF-LABEL-BT", 1, "COD", 0, "Đang giao", true, "SPX Express", 22),
            ("DH-2612-011", "TikTok Shop", "Trịnh Hải Yến", "0934998120", "TP. Hồ Chí Minh", "DECOR-SUNSET-APP", 2, "VietQR", 0, "Giao thành công", true, "J&T Express", 48),
            ("DH-2612-012", "Facebook Ads", "Lý Gia Huy", "0978441290", "Đồng Nai", "TECH-KB68-HOTSWAP", 1, "COD", 2, "Mới tạo", false, "GHN", 1),
            ("DH-2612-013", "Shopee", "Đặng Bảo Châu", "0905332819", "Huế", "STEM-MAG-64PC", 1, "COD", 0, "Đã đóng gói", true, "SPX Express", 14),
            ("DH-2612-014", "Zalo OA", "Phan Minh Tuấn", "0988776114", "Hà Nội", "OFF-LIGHTBAR-PRO", 3, "VietQR", 0, "Giao thành công", true, "AhaMove", 80),
            ("DH-2612-015", "TikTok Shop", "Tô Ngọc Bích", "0919223451", "Nghệ An", "CARE-EMS-NECK", 1, "COD", 1, "Chờ xác nhận ZNS", false, "J&T Express", 5),
            ("DH-2612-016", "B2B Doanh nghiệp", "Công ty TNHH TechSpace VN", "0243778899", "Hà Nội", "TECH-GAN-65W", 15, "VietQR", 0, "Đã đóng gói", true, "VietLog B2B", 26),
            ("DH-2612-017", "Shopee", "Võ Hoàng Long", "0932667091", "Bà Rịa - Vũng Tàu", "CAMP-AIR-PUMP-PRO", 2, "COD", 0, "Giao thành công", true, "SPX Express", 60),
            ("DH-2612-018", "Facebook Ads", "Châu Mỹ Linh", "0975112004", "Long An", "HOME-VAC-MINI", 2, "COD", 0, "Mới tạo", false, "GHTK", 2),
            ("DH-2612-019", "TikTok Shop", "Huỳnh Tấn Đạt", "0908554321", "TP. Hồ Chí Minh", "TECH-COOLER-MAG", 1, "VietQR", 0, "Giao thành công", true, "SPX Express", 42),
            ("DH-2612-020", "Shopee", "Lâm Khánh Chi", "0942887654", "Thanh Hóa", "STEM-CUBE-SPEED", 2, "COD", 0, "Đang giao", true, "J&T Express", 19),
            ("DH-2612-021", "Facebook Ads", "Dương Quốc Việt", "0967332198", "Cao Bằng", "AUTO-VAC-12KPA", 1, "COD", 0, "Chờ xác nhận ZNS", false, "GHN", 6),
            ("DH-2612-022", "Zalo OA", "Mai Phương Thảo", "0914556789", "Đà Nẵng", "PET-STEAM-BRUSH", 3, "VietQR", 0, "Giao thành công", true, "GHN", 88),
            ("DH-2612-023", "TikTok Shop", "Nguyễn Đức Thịnh", "0939110293", "Bắc Ninh", "OFF-LABEL-BT", 1, "COD", 1, "Hoàn COD", true, "SPX Express", 70),
            ("DH-2612-024", "Shopee", "Trần Hà My", "0973665432", "Khánh Hòa", "DECOR-SUNSET-APP", 1, "COD", 0, "Đang giao", true, "SPX Express", 16),
            ("DH-2612-025", "TikTok Shop", "Phạm Gia Bảo", "0902778901", "TP. Hồ Chí Minh", "TECH-QI2-3IN1", 1, "VietQR", 0, "Đã đóng gói", true, "SPX Express", 8)
        };

        var toAdd = new List<DropshipOrder>();
        foreach (var s in seedSpecs)
        {
            if (existingCodes.Contains(s.Code)) continue;

            offers.TryGetValue(s.Sku, out var offer);
            var productName = offer?.ProductName ?? s.Sku;
            var unitSale = offer != null && offer.TargetSalePriceVnd > 0 ? offer.TargetSalePriceVnd : 399000m;
            var unitLanded = offer != null
                ? (offer.LocalWholesaleVnd > 0 && offer.FactoryPriceCny <= 0
                    ? offer.LocalWholesaleVnd
                    : Math.Round((offer.FactoryPriceCny + offer.DomesticCnShipCny) * 3550m * 1.02m + offer.WeightKg * 30000m, 0, MidpointRounding.AwayFromZero))
                : 150000m;

            var totalVal = unitSale * s.Qty;
            var landedTotal = unitLanded * s.Qty;
            var feeRate = s.Channel.Contains("Facebook") ? 0.28m : (s.Channel.Contains("B2B") ? 0.04m : 0.16m);
            var shipFee = s.Channel.Contains("B2B") ? 45000m : 22000m;
            var platformAndShip = Math.Round(totalVal * feeRate + shipFee, 0, MidpointRounding.AwayFromZero);
            var netProfit = s.Status == "Hoàn COD"
                ? -(28000m + Math.Round(totalVal * 0.08m, 0))
                : totalVal - landedTotal - platformAndShip;

            var risk = codService.EvaluateCodRisk(s.Pay, totalVal, s.Channel, s.PriorRet, s.Province);

            toAdd.Add(new DropshipOrder
            {
                OrderCode = s.Code,
                Channel = s.Channel,
                CustomerName = s.Customer,
                MaskedPhone = OrderCodService.MaskPhone(s.Phone),
                Province = s.Province,
                SkuCode = s.Sku,
                ProductName = productName,
                Quantity = s.Qty,
                UnitSalePriceVnd = unitSale,
                TotalValueVnd = totalVal,
                LandedCostTotalVnd = landedTotal,
                PlatformAndShipCostVnd = platformAndShip,
                NetProfitVnd = netProfit,
                PaymentMethod = s.Pay,
                PriorReturnCount = s.PriorRet,
                RiskScore = risk.RiskScore,
                RiskLevel = risk.RiskLevel,
                RecommendedAction = risk.RecommendedAction,
                Status = s.Status,
                ZnsConfirmed = s.Zns,
                CarrierName = s.Carrier,
                Notes = s.Status == "Hoàn COD" ? "Đã lập phiếu hoàn nhập kho & đối chiếu QR." : "Đơn hàng đồng bộ đa kênh.",
                CreatedAtUtc = now.AddHours(-s.HoursAgo),
                UpdatedAtUtc = now.AddHours(-Math.Max(0, s.HoursAgo - 1))
            });
        }

        if (toAdd.Count > 0)
        {
            db.DropshipOrders.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedKocCampaignsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existingCodes = new HashSet<string>(
            await db.KocCampaigns.AsNoTracking().Select(x => x.CampaignCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var offers = await db.SupplierOffers.AsNoTracking().ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        var specs = new (string Code, string Name, string Handle, string Platform, string Sku, decimal Booking, decimal Sample, decimal CommPct, decimal Gmv, int Orders, string Status, int DaysAgo)[]
        {
            ("KOC-2612-01", "Minh Setup Lab", "@minhsetuplab", "TikTok Shop", "OFF-LIGHTBAR-PRO", 2500000m, 180000m, 15m, 48941000m, 109, "Đã đối soát", 20),
            ("KOC-2612-02", "Linh Góc Nhỏ Decor", "@linhgocnho", "TikTok Shop", "DECOR-SUNSET-APP", 1500000m, 110000m, 18m, 27888000m, 112, "Đang chạy Ads", 14),
            ("KOC-2612-03", "Khang Review Tech", "@khangtechvn", "YouTube Shorts", "TECH-QI2-3IN1", 4000000m, 220000m, 12m, 64782000m, 118, "Đã đối soát", 18),
            ("KOC-2612-04", "Mẹ Sóc Đáng Yêu", "@mesocreview", "Shopee Live", "STEM-MAG-64PC", 1800000m, 190000m, 15m, 32175000m, 75, "Đang chạy Ads", 10),
            ("KOC-2612-05", "Hoàng Mèo Béo Pet", "@hoangmeobeo", "TikTok Shop", "PET-STEAM-BRUSH", 800000m, 85000m, 20m, 37180000m, 220, "Đã đối soát", 22),
            ("KOC-2612-06", "Tuấn Xe Hơi Channel", "@tuanxehoi", "TikTok Shop", "AUTO-VAC-12KPA", 3000000m, 250000m, 14m, 41930000m, 70, "Đang lên video", 7),
            ("KOC-2612-07", "Trang Bếp Gọn", "@trangbepgon", "Shopee Live", "HOME-VAC-MINI", 1200000m, 125000m, 16m, 22865000m, 85, "Đã đối soát", 16),
            ("KOC-2612-08", "Duy Coder Desk", "@duycoder.vn", "TikTok Shop", "TECH-KB68-HOTSWAP", 3500000m, 420000m, 12m, 53400000m, 60, "Đang chạy Ads", 11),
            ("KOC-2612-09", "Vy Sống Khỏe", "@vysongkhoe", "TikTok Shop", "CARE-EMS-NECK", 2200000m, 210000m, 15m, 34220000m, 58, "Đang lên video", 6),
            ("KOC-2612-10", "Hùng Phượt Thủ", "@hungphuot", "YouTube Shorts", "CAMP-AIR-PUMP-PRO", 0m, 140000m, 20m, 15950000m, 50, "Đang chạy Ads", 9),
            ("KOC-2612-11", "Nam B2B Sourcing", "@namb2b.vn", "B2B Reviewer", "OFF-B2B-GIFTSET", 5000000m, 320000m, 8m, 97000000m, 200, "Đã đối soát", 25),
            ("KOC-2612-12", "An DIY Workshop", "@andiyvn", "TikTok Shop", "DIY-LASER-MEASURE", 1600000m, 175000m, 15m, 8980000m, 20, "Đã gửi mẫu", 3)
        };

        var toAdd = new List<KocCampaign>();
        foreach (var s in specs)
        {
            if (existingCodes.Contains(s.Code)) continue;

            offers.TryGetValue(s.Sku, out var offer);
            var camp = BuildKocEntity(
                s.Code, s.Name, s.Handle, s.Platform, s.Sku,
                offer?.ProductName ?? s.Sku,
                s.Booking, s.Sample, s.CommPct, s.Gmv, s.Orders, s.Status,
                "Khớp chứng từ khấu trừ thuế NĐ 117/2025 (7%) & TT 111/2013 (10% TNCN booking >= 2tr).",
                now.AddDays(-s.DaysAgo));
            toAdd.Add(camp);
        }

        if (toAdd.Count > 0)
        {
            db.KocCampaigns.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    public static KocCampaign BuildKocEntity(
        string code,
        string kocName,
        string handle,
        string platform,
        string skuCode,
        string productName,
        decimal bookingFeeVnd,
        decimal sampleCostVnd,
        decimal commissionPct,
        decimal gmvVnd,
        int ordersGenerated,
        string status,
        string notes,
        DateTime timestampUtc)
    {
        var commissionVnd = Math.Round(gmvVnd * (commissionPct / 100m), 0, MidpointRounding.AwayFromZero);
        var totalCostVnd = bookingFeeVnd + sampleCostVnd + commissionVnd;
        var roiPct = totalCostVnd > 0m
            ? Math.Round(((gmvVnd - totalCostVnd) * 100m) / totalCostVnd, 1, MidpointRounding.AwayFromZero)
            : 0m;

        // NĐ 117/2025: 5% GTGT + 2% TNCN = 7% trên hoa hồng Affiliate
        var affiliateTax7Pct = Math.Round(commissionVnd * 0.07m, 0, MidpointRounding.AwayFromZero);

        // TT 111/2013: Khấu trừ bắt buộc 10% TNCN khi booking cá nhân >= 2.000.000đ/lần
        var bookingPit10Pct = bookingFeeVnd >= 2_000_000m
            ? Math.Round(bookingFeeVnd * 0.10m, 0, MidpointRounding.AwayFromZero)
            : 0m;

        var netPayout = Math.Max(0m, (bookingFeeVnd - bookingPit10Pct) + (commissionVnd - affiliateTax7Pct));

        return new KocCampaign
        {
            CampaignCode = code,
            KocName = kocName,
            KocHandle = handle,
            Platform = platform,
            SkuCode = skuCode,
            ProductName = productName,
            BookingFeeVnd = bookingFeeVnd,
            SampleCostVnd = sampleCostVnd,
            CommissionPct = commissionPct,
            GmvVnd = gmvVnd,
            OrdersGenerated = ordersGenerated,
            CommissionVnd = commissionVnd,
            RoiPct = roiPct,
            AffiliateTax7PctVnd = affiliateTax7Pct,
            BookingPit10PctVnd = bookingPit10Pct,
            NetPayoutToKocVnd = netPayout,
            Status = status,
            Notes = notes,
            CreatedAtUtc = timestampUtc,
            UpdatedAtUtc = timestampUtc
        };
    }

    private static async Task SeedAfterSalesTicketsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existingCodes = new HashSet<string>(
            await db.AfterSalesTickets.AsNoTracking().Select(x => x.TicketCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var offers = await db.SupplierOffers.AsNoTracking().ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        var specs = new (string Code, string OrderCode, string Sku, string Customer, string IssueType, string Stamp, string Priority, string Status, decimal Claim, int Sla, int ResHours, string Desc, int HoursAgo)[]
        {
            ("TK-2612-01", "DH-2612-001", "OFF-LIGHTBAR-PRO", "Nguyễn Minh Anh", "Tư vấn HDSD", "MS-2026-LB01-018", "Thấp", "Đã hoàn tất", 0m, 12, 2, "Khách hỏi cách ghép remote xoay không dây với đèn.", 48),
            ("TK-2612-02", "DH-2612-005", "AUTO-VAC-12KPA", "Phạm Văn Hùng", "Đối chiếu tráo hàng QR", "MS-2026-AC05-002", "Cao", "Yêu cầu xưởng đền bù", 599000m, 24, 18, "Đơn hoàn COD mất tem QR MiniStamp nghi tráo đầu hút cũ, đã lập biên bản đối chiếu bưu tá.", 36),
            ("TK-2612-03", "DH-2612-008", "HOME-VAC-MINI", "Đỗ Thu Hương", "Đổi mới 7 ngày", "MS-2026-HV09-044", "Cao", "Chờ gửi đổi mới", 269000m, 24, 0, "Máy hút yếu nhẹ do ron cao su hở, duyệt đổi mới 1-1 miễn phí.", 10),
            ("TK-2612-04", "DH-2612-011", "DECOR-SUNSET-APP", "Trịnh Hải Yến", "Bảo hành điện tử 12T", "MS-2026-DS03-012", "Trung bình", "Đã hoàn tất", 0m, 24, 14, "Hỗ trợ reset Bluetooth App đèn hoàng hôn qua video call.", 60),
            ("TK-2612-05", "DH-2612-023", "OFF-LABEL-BT", "Nguyễn Đức Thịnh", "Đối chiếu tráo hàng QR", "MS-2026-LB04-089", "Cao", "Đang kiểm tra QC", 399000m, 24, 0, "Kiểm tra seal niêm phong hộp máy in khi hoàn COD từ Bắc Ninh.", 16),
            ("TK-2612-06", "DH-2612-014", "OFF-LIGHTBAR-PRO", "Phan Minh Tuấn", "Bảo hành điện tử 12T", "MS-2026-LB01-112", "Trung bình", "Mới tiếp nhận", 449000m, 24, 0, "1 trong 3 đèn bị nhấp nháy cảm ứng sau 3 ngày dùng.", 4),
            ("TK-2612-07", "DH-2612-004", "OFF-B2B-GIFTSET", "Công ty CP Kiến Trúc Nam Việt", "Bồi hoàn xưởng TQ", "MS-2026-B2B2-007", "Trung bình", "Đã hoàn tất", 485000m, 48, 30, "Hộp nam châm 1 set bị trầy góc, đã đổi ngay và trừ công nợ lô sau với xưởng Nghĩa Ô.", 90),
            ("TK-2612-08", "DH-2612-019", "TECH-COOLER-MAG", "Huỳnh Tấn Đạt", "Tư vấn HDSD", "MS-2026-CM02-031", "Thấp", "Đã hoàn tất", 0m, 12, 1, "Hướng dẫn dán vòng từ tính vào ốp lưng iPhone.", 32),
            ("TK-2612-09", "DH-2612-017", "CAMP-AIR-PUMP-PRO", "Võ Hoàng Long", "Đổi mới 7 ngày", "MS-2026-CA01-015", "Trung bình", "Đang kiểm tra QC", 319000m, 24, 0, "Cổng sạc Type-C hơi lỏng khi cắm dây công suất lớn.", 8),
            ("TK-2612-10", "DH-2612-022", "PET-STEAM-BRUSH", "Mai Phương Thảo", "Tư vấn HDSD", "MS-2026-PET8-204", "Thấp", "Đã hoàn tất", 0m, 12, 3, "Hướng dẫn châm nước ấm đúng vạch tránh tắc vòi phun sương.", 74),
            ("TK-2612-11", "DH-2612-007", "TECH-GAN-65W", "Vũ Đình Khang", "Bảo hành điện tử 12T", "MS-2026-GN01-056", "Cao", "Chờ gửi đổi mới", 419000m, 24, 0, "Cổng C2 sụt công suất xuống 20W, đã duyệt đổi củ mới.", 12),
            ("TK-2612-12", "DH-2612-013", "STEM-MAG-64PC", "Đặng Bảo Châu", "Đổi mới 7 ngày", "MS-2026-SM02-077", "Trung bình", "Đã hoàn tất", 85000m, 24, 16, "Thiếu 2 mảnh tam giác trong hộp, đã gửi bù hỏa tốc trong ngày.", 52),
            ("TK-2612-13", "DH-2612-010", "OFF-LABEL-BT", "Ngô Thanh Tâm", "Tư vấn HDSD", "MS-2026-LB04-041", "Thấp", "Mới tiếp nhận", 0m, 12, 0, "Hướng dẫn kết nối app in đơn TikTok Shop khổ 50x50mm.", 2),
            ("TK-2612-14", "DH-2612-025", "TECH-QI2-3IN1", "Phạm Gia Bảo", "Bồi hoàn xưởng TQ", "MS-2026-QI03-199", "Trung bình", "Yêu cầu xưởng đền bù", 549000m, 48, 0, "Lô 300 chiếc phát hiện 3 chiếc lỗi cuộn sạc đồng hồ lúc QC đầu vào.", 28),
            ("TK-2612-15", "DH-2612-020", "STEM-CUBE-SPEED", "Lâm Khánh Chi", "Đổi mới 7 ngày", "MS-2026-SC01-019", "Trung bình", "Mới tiếp nhận", 289000m, 24, 0, "Khách phản hồi nút bật nguồn hơi cứng, chờ video kiểm tra.", 5)
        };

        var toAdd = new List<AfterSalesTicket>();
        foreach (var s in specs)
        {
            if (existingCodes.Contains(s.Code)) continue;
            offers.TryGetValue(s.Sku, out var offer);
            toAdd.Add(new AfterSalesTicket
            {
                TicketCode = s.Code,
                OrderCode = s.OrderCode,
                SkuCode = s.Sku,
                ProductName = offer?.ProductName ?? s.Sku,
                CustomerName = s.Customer,
                IssueType = s.IssueType,
                MiniStampCode = s.Stamp,
                Priority = s.Priority,
                Status = s.Status,
                RefundOrClaimVnd = s.Claim,
                SlaTargetHours = s.Sla,
                ResolutionHours = s.ResHours,
                Description = s.Desc,
                ResolutionNote = s.Status == "Đã hoàn tất" ? "Đã xử lý xong đúng cam kết SLA & cập nhật lịch sử MiniStamp." : string.Empty,
                CreatedAtUtc = now.AddHours(-s.HoursAgo),
                UpdatedAtUtc = now.AddHours(-Math.Max(0, s.HoursAgo - 1))
            });
        }

        if (toAdd.Count > 0)
        {
            db.AfterSalesTickets.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Idempotent boot-time sync: bảo đảm 100% tem MiniStamp trong AfterSalesTickets (bao gồm MS-2026-LB04-041)
    /// đều có bản ghi WarrantyQrRecord thực trong DB (PostgreSQL &amp; SQLite đang chạy live).
    /// </summary>
    public static async Task EnsureTicketStampWarrantyRecordsAsync(AppDbContext db, CancellationToken ct = default)
    {
        var tickets = await db.AfterSalesTickets
            .AsNoTracking()
            .Where(t => t.MiniStampCode != null && t.MiniStampCode != "")
            .ToListAsync(ct);

        if (tickets.Count == 0) return;

        var existingQrCodes = new HashSet<string>(
            await db.WarrantyQrRecords.AsNoTracking().Select(w => w.QrCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var offers = await db.SupplierOffers.AsNoTracking()
            .ToDictionaryAsync(o => o.SkuCode, StringComparer.OrdinalIgnoreCase, ct);

        var orders = await db.DropshipOrders.AsNoTracking()
            .ToDictionaryAsync(o => o.OrderCode, StringComparer.OrdinalIgnoreCase, ct);

        var batches = (await db.ShipmentBatches.AsNoTracking().ToListAsync(ct))
            .GroupBy(b => b.SkuCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedAtUtc).First(), StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<WarrantyQrRecord>();
        foreach (var t in tickets)
        {
            var stamp = t.MiniStampCode.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(stamp) || existingQrCodes.Contains(stamp)) continue;

            existingQrCodes.Add(stamp);
            offers.TryGetValue(t.SkuCode, out var offer);
            orders.TryGetValue(t.OrderCode, out var order);
            batches.TryGetValue(t.SkuCode, out var batch);

            var productName = !string.IsNullOrWhiteSpace(offer?.ProductName) ? offer.ProductName : t.ProductName;
            var batchCode = !string.IsNullOrWhiteSpace(batch?.BatchCode)
                ? batch.BatchCode
                : DeriveBatchCodeFromStamp(stamp, t.SkuCode);
            var hsCode = !string.IsNullOrWhiteSpace(batch?.HsCode)
                ? batch.HsCode
                : GuessHsCodeForCategory(offer?.Category);
            var coFormE = !string.IsNullOrWhiteSpace(batch?.CustomsDeclarationNo)
                ? batch.CustomsDeclarationNo
                : $"CO-FE-2612-{DeriveShortSegment(stamp, t.SkuCode)}";
            var warehouse = !string.IsNullOrWhiteSpace(batch?.DestinationWarehouse)
                ? batch.DestinationWarehouse
                : "Kho Thủ Đức HCM";

            var maskedName = MaskCustomerName(t.CustomerName);
            var maskedPhone = order?.MaskedPhone ?? string.Empty;
            var guide = $"Đơn hàng {t.OrderCode} · Phiếu {t.TicketCode} ({t.IssueType}) · Khách {maskedName}. " +
                        $"Nhãn phụ NĐ 43/2017 chuẩn chính hãng cho {productName}. " +
                        $"Giữ nguyên tem QR {stamp} để hưởng bảo hành điện tử 12 tháng & đổi mới 1-1.";
            if (guide.Length > 395) guide = guide[..395];

            toAdd.Add(new WarrantyQrRecord
            {
                QrCode = stamp,
                BatchCode = batchCode,
                SkuCode = t.SkuCode.Trim().ToUpperInvariant(),
                ProductName = productName,
                HsCode = hsCode,
                CoFormENo = coFormE,
                ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                WarehouseName = warehouse,
                ManufacturedDate = "2026-10",
                WarrantyMonths = 12,
                GuideSummary = guide,
                CustomerPhoneMasked = maskedPhone,
                ActivationStatus = "ACTIVE_UNCLAIMED"
            });
        }

        if (toAdd.Count > 0)
        {
            db.WarrantyQrRecords.AddRange(toAdd);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Idempotent boot-time seed cho thư viện Video .webm đã render (Bao tay Giáng Sinh 9:16).
    /// </summary>
    public static async Task EnsureSeededRenderedVideosAsync(AppDbContext db, CancellationToken ct = default)
    {
        const string seedCode = "VID-2612-XMAS01";
        const string relUrl = "/media/videos/christmas-gloves-2026-9x16.webm";

        long fileSize = ResolveSeededVideoFileSize("christmas-gloves-2026-9x16.webm");
        var existing = await db.RenderedVideoAssets.FirstOrDefaultAsync(x => x.VideoCode == seedCode, ct);
        if (existing != null)
        {
            if (fileSize > 0 && existing.FileSizeBytes != fileSize)
            {
                existing.FileSizeBytes = fileSize;
                await db.SaveChangesAsync(ct);
            }
            return;
        }

        db.RenderedVideoAssets.Add(new RenderedVideoAsset
        {
            VideoCode = seedCode,
            SkuCode = "XMAS-GLOVES-2026",
            ProductName = "Bao tay Giáng Sinh giữ ấm mùa đông 2026 (Combo quà Noel)",
            Title = "Video AI 9:16 — Bao tay Giáng Sinh (MC AI + Cảnh sản phẩm)",
            Format = "9:16 (TikTok / Reels)",
            DurationSec = 18.0,
            FileSizeBytes = fileSize > 0 ? fileSize : 2_051_917L,
            VideoUrl = relUrl,
            MimeType = "video/webm",
            ScriptSummary = "MC AI mở đầu hook 3 giây giữ ấm mùa Noel, quay cận chất len lông cừu chống gió kèm chốt đơn combo quà Giáng Sinh.",
            CreatedBy = "AI Video Studio 9:16",
            CreatedAtUtc = new DateTime(2026, 12, 11, 16, 15, 0, DateTimeKind.Utc)
        });
        await db.SaveChangesAsync(ct);
    }

    private static long ResolveSeededVideoFileSize(string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "media", "videos", fileName),
            Path.Combine(AppContext.BaseDirectory, "wwwroot", "media", "videos", fileName),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "wwwroot", "media", "videos", fileName))
        };
        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                return new FileInfo(path).Length;
            }
        }
        return 0L;
    }

    internal static string DeriveBatchCodeFromStamp(string stamp, string sku)
    {
        var parts = stamp.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 3)
        {
            return $"LOT-2612-{parts[2].ToUpperInvariant()}";
        }
        var cleanSku = (sku ?? "SKU").Trim().ToUpperInvariant();
        return $"LOT-2612-{(cleanSku.Length > 12 ? cleanSku[..12] : cleanSku)}";
    }

    internal static string DeriveShortSegment(string stamp, string sku)
    {
        var parts = stamp.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 4) return $"{parts[2]}{parts[3]}".ToUpperInvariant();
        if (parts.Length >= 3) return parts[2].ToUpperInvariant();
        return (sku ?? "AUTO").Replace("-", "").ToUpperInvariant();
    }

    internal static string MaskCustomerName(string? fullName)
    {
        var t = (fullName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(t)) return string.Empty;
        var words = t.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 1) return words[0].Length <= 2 ? words[0] : $"{words[0][0]}***{words[0][^1]}";
        if (words.Length == 2) return $"{words[0]} ***";
        return $"{words[0]} *** {words[^1]}";
    }

    internal static string GuessHsCodeForCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "8504.40.90";
        if (category.Contains("Văn phòng", StringComparison.OrdinalIgnoreCase)) return "8443.32.39";
        if (category.Contains("Công nghệ", StringComparison.OrdinalIgnoreCase) || category.Contains("Livestream", StringComparison.OrdinalIgnoreCase)) return "8504.40.90";
        if (category.Contains("Gia dụng", StringComparison.OrdinalIgnoreCase)) return "8422.30.00";
        if (category.Contains("Ô tô", StringComparison.OrdinalIgnoreCase)) return "8508.11.00";
        if (category.Contains("Chăm sóc", StringComparison.OrdinalIgnoreCase)) return "9019.10.10";
        if (category.Contains("Decor", StringComparison.OrdinalIgnoreCase)) return "9405.42.90";
        return "3926.90.99";
    }

    private static async Task SeedBiGovernanceAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.ReportPulseSubscriptions.AnyAsync(ct))
        {
            db.ReportPulseSubscriptions.AddRange(
                new ReportPulseSubscription
                {
                    Code = "PULSE-PNL-DAILY",
                    Name = "Báo cáo nhanh Doanh thu & Lãi ròng P&L 08:00 sáng",
                    ReportKey = "revenue-pnl",
                    ChannelFilter = "Tất cả",
                    CategoryFilter = "Tất cả",
                    Cadence = "DAILY",
                    ScheduleTimeUtc = "01:00",
                    DayOfWeek = "MON",
                    DeliveryChannel = "ZALO_ZNS",
                    RecipientTarget = "Chủ Shop · Zalo OA 0903***881",
                    IsEnabled = true,
                    SendCount = 14,
                    LastSentAtUtc = now.AddHours(-6),
                    NextRunAtUtc = now.AddHours(18),
                    LastDigestSummary = "Doanh thu đã xác nhận 25 đơn · Lãi ròng sau phí sàn & ship đạt 24.6% · 2 đơn rủi ro COD cần gọi xác nhận.",
                    CreatedAtUtc = now.AddDays(-14),
                    UpdatedAtUtc = now.AddHours(-6)
                },
                new ReportPulseSubscription
                {
                    Code = "PULSE-COD-WEEKLY",
                    Name = "Tổng hợp Hoàn COD & Chuyển đổi VietQR đầu tuần",
                    ReportKey = "cod-fulfillment",
                    ChannelFilter = "Facebook Ads",
                    CategoryFilter = "Tất cả",
                    Cadence = "WEEKLY",
                    ScheduleTimeUtc = "01:30",
                    DayOfWeek = "MON",
                    DeliveryChannel = "EMAIL",
                    RecipientTarget = "ops-lead@dropshipopsvn.vn",
                    IsEnabled = true,
                    SendCount = 4,
                    LastSentAtUtc = now.AddDays(-2),
                    NextRunAtUtc = now.AddDays(5),
                    LastDigestSummary = "Tỷ lệ hoàn COD toàn shop 11.8% (Facebook Ads cao nhất) · 6 đơn đã chuyển đổi VietQR thành công.",
                    CreatedAtUtc = now.AddDays(-28),
                    UpdatedAtUtc = now.AddDays(-2)
                },
                new ReportPulseSubscription
                {
                    Code = "PULSE-STOCK-HOURLY",
                    Name = "Cảnh báo Tồn kho Sắp Cạn & Biên SKU 5 Kênh",
                    ReportKey = "inventory-aging",
                    ChannelFilter = "Tất cả",
                    CategoryFilter = "Công nghệ & Desk Setup",
                    Cadence = "HOURLY",
                    ScheduleTimeUtc = "00:00",
                    DayOfWeek = "MON",
                    DeliveryChannel = "IN_APP",
                    RecipientTarget = "Kho Thủ Đức + Supply Chain",
                    IsEnabled = true,
                    SendCount = 32,
                    LastSentAtUtc = now.AddMinutes(-45),
                    NextRunAtUtc = now.AddMinutes(15),
                    LastDigestSummary = "2 lô hàng dưới ngưỡng an toàn <= 50 sản phẩm · Tỷ giá CNY/VND 3.550đ.",
                    CreatedAtUtc = now.AddDays(-7),
                    UpdatedAtUtc = now.AddMinutes(-45)
                });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ThresholdAlertRules.AnyAsync(ct))
        {
            var rules = new List<ThresholdAlertRule>
            {
                new()
                {
                    Code = "RULE-COD-RETURN",
                    RuleName = "Cảnh báo Tỷ lệ Hoàn COD vượt ngưỡng 10%",
                    MetricType = "COD_RETURN_RATE",
                    ComparisonOp = "GT",
                    ThresholdValue = 10.0m,
                    ChannelFilter = "Tất cả",
                    Severity = "CRITICAL",
                    CooldownMinutes = 60,
                    IsEnabled = true,
                    TriggerCount = 3,
                    LastEvaluatedAtUtc = now.AddMinutes(-20),
                    LastTriggeredAtUtc = now.AddHours(-2),
                    CreatedAtUtc = now.AddDays(-14),
                    UpdatedAtUtc = now.AddHours(-2)
                },
                new()
                {
                    Code = "RULE-MARGIN-DROP",
                    RuleName = "Cảnh báo Biên Lãi Ròng SKU tụt dưới 15%",
                    MetricType = "MARGIN_DROP",
                    ComparisonOp = "LT",
                    ThresholdValue = 15.0m,
                    ChannelFilter = "TikTok Shop",
                    Severity = "HIGH",
                    CooldownMinutes = 120,
                    IsEnabled = true,
                    TriggerCount = 2,
                    LastEvaluatedAtUtc = now.AddMinutes(-20),
                    LastTriggeredAtUtc = now.AddHours(-5),
                    CreatedAtUtc = now.AddDays(-12),
                    UpdatedAtUtc = now.AddHours(-5)
                },
                new()
                {
                    Code = "RULE-SKU-STOCKOUT",
                    RuleName = "Cảnh báo Cạn tồn kho Lô hàng (<= 55 sản phẩm)",
                    MetricType = "SKU_STOCKOUT",
                    ComparisonOp = "LTE",
                    ThresholdValue = 55m,
                    ChannelFilter = "Tất cả",
                    Severity = "HIGH",
                    CooldownMinutes = 90,
                    IsEnabled = true,
                    TriggerCount = 4,
                    LastEvaluatedAtUtc = now.AddMinutes(-20),
                    LastTriggeredAtUtc = now.AddHours(-1),
                    CreatedAtUtc = now.AddDays(-10),
                    UpdatedAtUtc = now.AddHours(-1)
                }
            };
            db.ThresholdAlertRules.AddRange(rules);
            await db.SaveChangesAsync(ct);

            if (!await db.ThresholdAlertEvents.AnyAsync(ct))
            {
                db.ThresholdAlertEvents.AddRange(
                    new ThresholdAlertEvent
                    {
                        EventCode = "EVT-COD-2612-01",
                        RuleId = rules[0].Id,
                        RuleCode = rules[0].Code,
                        RuleName = rules[0].RuleName,
                        MetricType = "COD_RETURN_RATE",
                        ActualValue = 11.8m,
                        ThresholdValue = 10.0m,
                        Severity = "CRITICAL",
                        EntityRef = "Facebook Ads / COD",
                        Summary = "Tỷ lệ hoàn COD hiện tại đạt 11.8% (vượt ngưỡng 10.0%). Kênh Facebook Ads & đơn tỉnh xa có điểm rủi ro cao.",
                        Recommendation = "Bật lọc ZNS xác nhận đơn RiskScore > 60 và tặng voucher 15.000đ chuyển VietQR trước khi xuất kho.",
                        Status = "OPEN",
                        TriggeredAtUtc = now.AddHours(-2)
                    },
                    new ThresholdAlertEvent
                    {
                        EventCode = "EVT-MRG-2612-02",
                        RuleId = rules[1].Id,
                        RuleCode = rules[1].Code,
                        RuleName = rules[1].RuleName,
                        MetricType = "MARGIN_DROP",
                        ActualValue = 11.4m,
                        ThresholdValue = 15.0m,
                        Severity = "HIGH",
                        EntityRef = "AUTO-VAC-12KPA",
                        Summary = "SKU AUTO-VAC-12KPA có biên ròng dự kiến giảm còn 11.4% (< 15.0%) do phí sàn TikTok Shop + phí hoàn COD.",
                        Recommendation = "Tăng giá bán lên 449.000đ hoặc đóng gói combo phụ kiện để nâng AOV & giữ biên >= 18%.",
                        Status = "OPEN",
                        TriggeredAtUtc = now.AddHours(-5)
                    },
                    new ThresholdAlertEvent
                    {
                        EventCode = "EVT-STK-2612-03",
                        RuleId = rules[2].Id,
                        RuleCode = rules[2].Code,
                        RuleName = rules[2].RuleName,
                        MetricType = "SKU_STOCKOUT",
                        ActualValue = 38m,
                        ThresholdValue = 55m,
                        Severity = "HIGH",
                        EntityRef = "PET-STEAM-BRUSH",
                        Summary = "Lô PET-STEAM-BRUSH tại Kho Thủ Đức còn 38 sản phẩm (<= 55 sp), dự kiến hết hàng trong 4 ngày.",
                        Recommendation = "Lập PO tái đặt hàng 300 chiếc với xưởng 1688 ngay hôm nay theo đường chính ngạch C/O Form E.",
                        Status = "ACKNOWLEDGED",
                        TriggeredAtUtc = now.AddHours(-1)
                    });
                await db.SaveChangesAsync(ct);
            }
        }

        if (!await db.SavedBiViews.AnyAsync(ct))
        {
            db.SavedBiViews.AddRange(
                new SavedBiView
                {
                    ViewCode = "VIEW-TIKTOK-PNL",
                    Name = "Lãi ròng TikTok Shop (Chuẩn 2026)",
                    ScreenKey = "reports",
                    ReportKey = "revenue-pnl",
                    FiltersJson = "{\"channel\":\"TikTok Shop\",\"category\":\"Tất cả\",\"q\":\"\"}",
                    CrossFiltersJson = "[{\"dimension\":\"channel\",\"value\":\"TikTok Shop\",\"label\":\"Kênh: TikTok Shop\"}]",
                    IsPinned = true,
                    OwnerKey = "public-workspace",
                    CreatedAtUtc = now.AddDays(-5),
                    UpdatedAtUtc = now.AddDays(-1)
                },
                new SavedBiView
                {
                    ViewCode = "VIEW-COD-FBADS",
                    Name = "Soi đơn Hoàn COD · Facebook Ads",
                    ScreenKey = "reports",
                    ReportKey = "cod-fulfillment",
                    FiltersJson = "{\"channel\":\"Facebook Ads\",\"category\":\"Tất cả\",\"q\":\"\"}",
                    CrossFiltersJson = "[{\"dimension\":\"channel\",\"value\":\"Facebook Ads\",\"label\":\"Kênh: Facebook Ads\"}]",
                    IsPinned = true,
                    OwnerKey = "public-workspace",
                    CreatedAtUtc = now.AddDays(-4),
                    UpdatedAtUtc = now.AddHours(-10)
                },
                new SavedBiView
                {
                    ViewCode = "VIEW-DASH-EXEC",
                    Name = "Tổng quan Điều hành · Tồn kho & Đơn rủi ro",
                    ScreenKey = "overview",
                    ReportKey = "revenue-pnl",
                    FiltersJson = "{\"channel\":\"Tất cả\",\"category\":\"Công nghệ & Desk Setup\"}",
                    CrossFiltersJson = "[{\"dimension\":\"category\",\"value\":\"Công nghệ & Desk Setup\",\"label\":\"Ngành: Công nghệ & Desk Setup\"}]",
                    IsPinned = false,
                    OwnerKey = "public-workspace",
                    CreatedAtUtc = now.AddDays(-3),
                    UpdatedAtUtc = now.AddHours(-6)
                });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.SharedSnapshots.AnyAsync(ct))
        {
            db.SharedSnapshots.Add(new SharedSnapshot
            {
                SnapshotCode = "SNAP-2612-DEMO",
                Title = "Báo cáo Điều hành Tuần — Doanh thu & Biên Ròng DropshipOpsVN",
                ReportKey = "revenue-pnl",
                FiltersJson = "{\"channel\":\"Tất cả\",\"category\":\"Tất cả\"}",
                SummaryJson = "{\"totalOrders\":25,\"revenueVnd\":19450000,\"netProfitVnd\":4820000,\"codReturnRatePct\":11.8}",
                PayloadJson = "{\"note\":\"Ảnh chụp dữ liệu đối soát nội bộ tuần 50/2026.\"}",
                CreatedBy = "Chủ Shop Public",
                ExpiresAtUtc = now.AddDays(30),
                CreatedAtUtc = now.AddHours(-3),
                ViewCount = 2,
                IsRevoked = false
            });
            await db.SaveChangesAsync(ct);
        }
    }
}
