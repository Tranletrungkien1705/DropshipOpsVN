using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Data;

/// <summary>
/// Bộ nạp dữ liệu mẫu idempotent cho Waves 3, 4 và 5 (OMS 15 trạng thái, PO/Gom kiện TQ-VN,
/// WMS Wave/Scan-to-Pack/QC Hoàn, RMA 9 bước, QR /verify nội tại, Margin Guard, Đối soát 3 chiều, TT78 04/SS, Governance).
/// </summary>
public static class DeepOpsSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        await SeedOmsDeepAsync(db, now, ct);
        await SeedProcurementAsync(db, now, ct);
        await SeedWmsAndRmaAsync(db, now, ct);
        await SeedWave4FinanceAsync(db, now, ct);
        await SeedWave5GovernanceAsync(db, now, ct);
    }

    private static async Task SeedOmsDeepAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.CodRescueTasks.AnyAsync(ct))
        {
            var payCfg = await Services.VietQrConfig.GetActiveAsync(db, ct); // null => payload rỗng, không dùng tài khoản mẫu
            var tasks = new List<CodRescueTask>
            {
                new()
                {
                    OrderCode = "DH-261201", CustomerName = "Nguyễn Minh Anh", MaskedPhone = "090***812",
                    Channel = "Facebook Ads", Province = "Cà Mau", TotalValueVnd = 798000m, RiskScore = 82,
                    OrderState = "HoldDeposit", AttemptCount = 0, FailureReason = "COD > 500k + tuyến xa",
                    VietQrDepositRequired = true, VietQrDepositAmountVnd = 160000m,
                    VietQrPayload = Services.VietQrConfig.BuildPayload(payCfg, 160000m, "DH-261201"), VietQrPaid = false,
                    RescueAction = "Gửi ZNS mời cọc 20% VietQR", RescueStatus = "ZNS_SENT",
                    SlaDeadlineUtc = now.AddHours(6), UpdatedAtUtc = now.AddMinutes(-35)
                },
                new()
                {
                    OrderCode = "DH-261202", CustomerName = "Trần Hoàng Phúc", MaskedPhone = "091***445",
                    Channel = "TikTok Shop", Province = "TP. Hồ Chí Minh", TotalValueVnd = 689000m, RiskScore = 71,
                    OrderState = "DeliveryRescue", AttemptCount = 2, FailureReason = "Giao lần 2 không nghe máy",
                    VietQrDepositRequired = true, VietQrDepositAmountVnd = 138000m,
                    VietQrPayload = Services.VietQrConfig.BuildPayload(payCfg, 138000m, "DH-261202"), VietQrPaid = true,
                    RescueAction = "CSKH gọi gấp hẹn khung 18h-20h trước lần 3", RescueStatus = "OPEN",
                    SlaDeadlineUtc = now.AddHours(2), UpdatedAtUtc = now.AddMinutes(-20)
                },
                new()
                {
                    OrderCode = "DH-261203", CustomerName = "Lê Thị Thu Hà", MaskedPhone = "098***219",
                    Channel = "Shopee", Province = "Hà Nội", TotalValueVnd = 458000m, RiskScore = 44,
                    OrderState = "Confirmed", AttemptCount = 0, FailureReason = "",
                    VietQrDepositRequired = false, VietQrDepositAmountVnd = 0m,
                    VietQrPaid = false, RescueAction = "Đủ điều kiện gom Wave Picking", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddHours(10), UpdatedAtUtc = now.AddHours(-1)
                },
                new()
                {
                    OrderCode = "DH-261204", CustomerName = "Phạm Quốc Bảo", MaskedPhone = "093***771",
                    Channel = "Zalo OA", Province = "TP. Hồ Chí Minh", TotalValueVnd = 549000m, RiskScore = 74,
                    OrderState = "DeliveryRescue", AttemptCount = 1, FailureReason = "Khách hẹn lại cuối tuần",
                    VietQrDepositRequired = true, VietQrDepositAmountVnd = 110000m,
                    VietQrPayload = Services.VietQrConfig.BuildPayload(payCfg, 110000m, "DH-261204"), VietQrPaid = false,
                    RescueAction = "ZNS kèm SĐT bưu tá phát lại lần 2", RescueStatus = "OPEN",
                    SlaDeadlineUtc = now.AddHours(3), UpdatedAtUtc = now.AddMinutes(-40)
                },
                new()
                {
                    OrderCode = "DH-261205", CustomerName = "Công ty TNHH Kiến Tạo", MaskedPhone = "090***901",
                    Channel = "B2B", Province = "Bình Dương", TotalValueVnd = 2890000m, RiskScore = 15,
                    OrderState = "Delivered", AttemptCount = 1, FailureReason = "",
                    VietQrDepositRequired = false, VietQrPaid = true,
                    RescueAction = "Đã giao + chờ hết cửa sổ 7 ngày xuất TT78", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddDays(-8), UpdatedAtUtc = now.AddDays(-8)
                },
                new()
                {
                    OrderCode = "DH-261206", CustomerName = "Vũ Ngọc Lan", MaskedPhone = "097***318",
                    Channel = "Facebook Ads", Province = "Đà Nẵng", TotalValueVnd = 619000m, RiskScore = 78,
                    OrderState = "HoldDeposit", AttemptCount = 0, FailureReason = "Risk >= 70 & COD > 500k",
                    VietQrDepositRequired = true, VietQrDepositAmountVnd = 124000m,
                    VietQrPayload = Services.VietQrConfig.BuildPayload(payCfg, 124000m, "DH-261206"), VietQrPaid = false,
                    RescueAction = "Chờ khách quét VietQR cọc 20%", RescueStatus = "OPEN",
                    SlaDeadlineUtc = now.AddHours(8), UpdatedAtUtc = now.AddMinutes(-15)
                },
                new()
                {
                    OrderCode = "DH-261207", CustomerName = "Đặng Thanh Tùng", MaskedPhone = "094***602",
                    Channel = "TikTok Shop", Province = "Cần Thơ", TotalValueVnd = 329000m, RiskScore = 38,
                    OrderState = "Picking", AttemptCount = 0, FailureReason = "",
                    RescueAction = "Đang nhặt hàng Wave 16:00", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddHours(5), UpdatedAtUtc = now.AddMinutes(-50)
                },
                new()
                {
                    OrderCode = "DH-261208", CustomerName = "Bùi Minh Khôi", MaskedPhone = "096***118",
                    Channel = "Shopee", Province = "Hải Phòng", TotalValueVnd = 578000m, RiskScore = 62,
                    OrderState = "Packed", AttemptCount = 0, FailureReason = "",
                    RescueAction = "Đã Scan-to-Pack & dán tem QR + NĐ 43", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddHours(4), UpdatedAtUtc = now.AddMinutes(-45)
                },
                new()
                {
                    OrderCode = "DH-261209", CustomerName = "Hoàng Gia Hân", MaskedPhone = "092***533",
                    Channel = "Lazada", Province = "TP. Hồ Chí Minh", TotalValueVnd = 389000m, RiskScore = 29,
                    OrderState = "InTransit", AttemptCount = 0, FailureReason = "",
                    RescueAction = "Đang trung chuyển J&T", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddHours(18), UpdatedAtUtc = now.AddHours(-3)
                },
                new()
                {
                    OrderCode = "DH-261210", CustomerName = "Ngô Tấn Phát", MaskedPhone = "098***884",
                    Channel = "Facebook Ads", Province = "Hà Giang", TotalValueVnd = 745000m, RiskScore = 88,
                    OrderState = "FullReturn", AttemptCount = 3, FailureReason = "Thuê bao 3 lần -> quay đầu",
                    VietQrDepositRequired = true, VietQrDepositAmountVnd = 149000m,
                    RescueAction = "Đợi hoàn về cổng QC Grade A/B/C", RescueStatus = "OPEN",
                    SlaDeadlineUtc = now.AddHours(-4), UpdatedAtUtc = now.AddHours(-2)
                },
                new()
                {
                    OrderCode = "DH-261211", CustomerName = "Đỗ Phương Thảo", MaskedPhone = "091***209",
                    Channel = "TikTok Shop", Province = "Đồng Nai", TotalValueVnd = 299000m, RiskScore = 25,
                    OrderState = "Settled", AttemptCount = 1, FailureReason = "",
                    RescueAction = "Đã đối soát 3 bên về Bank", RescueStatus = "RESCUED",
                    SlaDeadlineUtc = now.AddDays(-10), UpdatedAtUtc = now.AddDays(-2)
                },
                new()
                {
                    OrderCode = "DH-261212", CustomerName = "Lý Văn Hùng", MaskedPhone = "093***410",
                    Channel = "Zalo OA", Province = "TP. Hồ Chí Minh", TotalValueVnd = 249000m, RiskScore = 40,
                    OrderState = "RiskScored", AttemptCount = 0, FailureReason = "Cùng SĐT với DH-261204 (gợi ý gộp)",
                    RescueAction = "Đủ điều kiện gộp đơn tiết kiệm 24k ship", RescueStatus = "OPEN",
                    SlaDeadlineUtc = now.AddHours(4), UpdatedAtUtc = now.AddMinutes(-10)
                }
            };
            db.CodRescueTasks.AddRange(tasks);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.OrderLines.AnyAsync(ct))
        {
            var lines = new List<OrderLine>
            {
                new()
                {
                    OrderCode = "DH-261201", SkuCode = "COMBO-DESK-PRO", ProductName = "Combo Góc Làm Việc Chống Mỏi Mắt",
                    IsCombo = true, Quantity = 1, UnitSalePriceVnd = 599000m, UnitLandedCostVnd = 238000m, LineTotalVnd = 599000m,
                    ComboBomJson = "[{\"sku\":\"OFF-LIGHTBAR-PRO\",\"qty\":1},{\"sku\":\"OFF-STAND-ALU\",\"qty\":1}]",
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-5)
                },
                new()
                {
                    OrderCode = "DH-261201", SkuCode = "TECH-HUB-USB4", ProductName = "Hub Type-C 7-in-1 Nhôm CNC",
                    IsCombo = false, Quantity = 1, UnitSalePriceVnd = 199000m, UnitLandedCostVnd = 89000m, LineTotalVnd = 199000m,
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-5)
                },
                new()
                {
                    OrderCode = "DH-261202", SkuCode = "TECH-QI2-3IN1", ProductName = "Đế sạc không dây Qi2 3-in-1 Gập gọn",
                    IsCombo = false, Quantity = 1, UnitSalePriceVnd = 489000m, UnitLandedCostVnd = 195000m, LineTotalVnd = 489000m,
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-8)
                },
                new()
                {
                    OrderCode = "DH-261202", SkuCode = "OFF-PEN-SET5", ProductName = "Set 5 Bút Ký Gel & Giá Đỡ Bàn (Cứu Bẫy Đỏ)",
                    IsCombo = true, Quantity = 1, UnitSalePriceVnd = 200000m, UnitLandedCostVnd = 72000m, LineTotalVnd = 200000m,
                    ComboBomJson = "[{\"sku\":\"OFF-TRAP-PEN\",\"qty\":5}]",
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-8)
                },
                new()
                {
                    OrderCode = "DH-261203", SkuCode = "PET-STEAM-BRUSH", ProductName = "Lược Chải Lông Phun Sương Thú Cưng",
                    IsCombo = false, Quantity = 2, UnitSalePriceVnd = 229000m, UnitLandedCostVnd = 68000m, LineTotalVnd = 458000m,
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-3)
                },
                new()
                {
                    OrderCode = "DH-261204", SkuCode = "CARE-EMS-NECK", ProductName = "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm",
                    IsCombo = false, Quantity = 1, UnitSalePriceVnd = 549000m, UnitLandedCostVnd = 205000m, LineTotalVnd = 549000m,
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddHours(-6)
                },
                new()
                {
                    OrderCode = "DH-261205", SkuCode = "OFF-B2B-GIFTSET", ProductName = "Bộ Quà Tặng Doanh Nghiệp Tech B2B",
                    IsCombo = true, Quantity = 5, UnitSalePriceVnd = 578000m, UnitLandedCostVnd = 245000m, LineTotalVnd = 2890000m,
                    ComboBomJson = "[{\"sku\":\"OFF-LIGHTBAR-PRO\",\"qty\":5},{\"sku\":\"TECH-QI2-3IN1\",\"qty\":5}]",
                    SplitGroup = "MAIN", CreatedAtUtc = now.AddDays(-9)
                }
            };
            db.OrderLines.AddRange(lines);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.OrderStateHistories.AnyAsync(ct))
        {
            db.OrderStateHistories.AddRange(
                new OrderStateHistory { OrderCode = "DH-261201", FromState = "Draft", ToState = "RiskScored", ActorRole = "Hệ thống", Note = "Chấm RiskScore 82đ (COD > 500k + FB Ads + Cà Mau)", ChangedAtUtc = now.AddHours(-5) },
                new OrderStateHistory { OrderCode = "DH-261201", FromState = "RiskScored", ToState = "HoldDeposit", ActorRole = "Automation", Note = "Tự động tạo yêu cầu cọc 20% VietQR (160.000đ) & gửi ZNS", ChangedAtUtc = now.AddHours(-4) },
                new OrderStateHistory { OrderCode = "DH-261202", FromState = "InTransit", ToState = "DeliveryRescue", ActorRole = "Webhook SPX", Note = "Giao thất bại lần 2 (Không nghe máy) — mở SLA cứu đơn 4h", ChangedAtUtc = now.AddMinutes(-20) },
                new OrderStateHistory { OrderCode = "DH-261205", FromState = "InTransit", ToState = "Delivered", ActorRole = "Webhook VTP", Note = "Giao thành công — mở đếm ngược 7 ngày xuất TT78", ChangedAtUtc = now.AddDays(-8) }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedProcurementAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.PurchaseOrders.AnyAsync(ct))
        {
            db.PurchaseOrders.AddRange(
                new PurchaseOrder
                {
                    PoCode = "PO-2612-001", SupplierCode = "SUP-SZ-OPT", SupplierName = "Shenzhen Baseus Lighting OEM (Đầu Trâu)",
                    SkuCode = "OFF-LIGHTBAR-PRO", ProductName = "Đèn Treo Màn Hình LED Chống Chói Pro",
                    QuantityOrdered = 300, UnitPriceCny = 34.5m, SpotRateVnd = 3550m, LockedRateVnd = 3610m,
                    TotalCny = 10350m, ForecastLandedCostVnd = 148500m, Status = "Ordered1688",
                    Order1688Ref = "1688-4429108852", ApproverRole = "OWNER", CreatedAtUtc = now.AddDays(-6), UpdatedAtUtc = now.AddDays(-1)
                },
                new PurchaseOrder
                {
                    PoCode = "PO-2612-002", SupplierCode = "SUP-YW-HOME", SupplierName = "Yiwu Smart Pet & Home Factory",
                    SkuCode = "PET-STEAM-BRUSH", ProductName = "Lược Chải Lông Phun Sương Thú Cưng",
                    QuantityOrdered = 500, UnitPriceCny = 12.8m, SpotRateVnd = 3550m, LockedRateVnd = 3590m,
                    TotalCny = 6400m, ForecastLandedCostVnd = 62000m, Status = "InConsolidation",
                    Order1688Ref = "1688-4429991204", ApproverRole = "OWNER", CreatedAtUtc = now.AddDays(-9), UpdatedAtUtc = now.AddHours(-6)
                },
                new PurchaseOrder
                {
                    PoCode = "PO-2612-003", SupplierCode = "SUP-GZ-TECH", SupplierName = "Guangzhou Qi2 Power Solutions",
                    SkuCode = "TECH-QI2-3IN1", ProductName = "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn",
                    QuantityOrdered = 250, UnitPriceCny = 46.0m, SpotRateVnd = 3550m, LockedRateVnd = 3620m,
                    TotalCny = 11500m, ForecastLandedCostVnd = 192000m, Status = "PendingOwnerApproval",
                    Order1688Ref = "", ApproverRole = "OWNER (>20tr)", CreatedAtUtc = now.AddDays(-1), UpdatedAtUtc = now.AddHours(-2)
                },
                new PurchaseOrder
                {
                    PoCode = "PO-2612-004", SupplierCode = "SUP-SZ-OPT", SupplierName = "Shenzhen Baseus Lighting OEM (Đầu Trâu)",
                    SkuCode = "CARE-EMS-NECK", ProductName = "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm",
                    QuantityOrdered = 150, UnitPriceCny = 38.0m, SpotRateVnd = 3550m, LockedRateVnd = 3580m,
                    TotalCny = 5700m, ForecastLandedCostVnd = 168000m, Status = "Approved",
                    Order1688Ref = "", ApproverRole = "SOURCING", CreatedAtUtc = now.AddHours(-12), UpdatedAtUtc = now.AddHours(-3)
                }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.RmbPaymentLedgers.AnyAsync(ct))
        {
            db.RmbPaymentLedgers.AddRange(
                new RmbPaymentLedger
                {
                    PoCode = "PO-2612-001", TrancheLabel = "Cọc 30% sản xuất", PaymentChannel = "Alipay Đại lý",
                    AmountCny = 3105m, SpotRateVnd = 3550m, LockedRateVnd = 3610m, ServiceFeeVnd = 165000m,
                    FxVarianceVnd = 186300m, PaidAtUtc = now.AddDays(-5)
                },
                new RmbPaymentLedger
                {
                    PoCode = "PO-2612-002", TrancheLabel = "100% Escrowed 1688", PaymentChannel = "Vietcombank TT",
                    AmountCny = 6400m, SpotRateVnd = 3550m, LockedRateVnd = 3590m, ServiceFeeVnd = 220000m,
                    FxVarianceVnd = 256000m, PaidAtUtc = now.AddDays(-8)
                }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ConsolidationParcels.AnyAsync(ct))
        {
            db.ConsolidationParcels.AddRange(
                new ConsolidationParcel
                {
                    ParcelCode = "BAG-DH-2612-01", PoCode = "PO-2612-001",
                    CnWaybillCodes = "SF148892011, SF148892012, ZTO77319022",
                    WarehouseHub = "Đông Hưng", ActualWeightKg = 112.5m, LengthCm = 80m, WidthCm = 60m, HeightCm = 75m,
                    VolumetricWeightKg = 60.0m, ChargeableWeightKg = 112.5m, HasCoFormE = true,
                    AllocationMethod = "BY_CHARGEABLE_WEIGHT", TotalIntlFreightVnd = 3937500m,
                    AllocatedUnitLandedCostVnd = 158200m, ForecastUnitLandedCostVnd = 148500m,
                    VariancePct = 6.53m, HasVarianceAlert = true, Status = "Thông quan C/O Form E", UpdatedAtUtc = now.AddHours(-4)
                },
                new ConsolidationParcel
                {
                    ParcelCode = "BAG-BT-2612-02", PoCode = "PO-2612-002",
                    CnWaybillCodes = "YTO88120341, YTO88120342",
                    WarehouseHub = "Bằng Tường", ActualWeightKg = 84.0m, LengthCm = 90m, WidthCm = 70m, HeightCm = 90m,
                    VolumetricWeightKg = 94.5m, ChargeableWeightKg = 94.5m, HasCoFormE = true,
                    AllocationMethod = "BY_VOLUME_CBM", TotalIntlFreightVnd = 3307500m,
                    AllocatedUnitLandedCostVnd = 64200m, ForecastUnitLandedCostVnd = 62000m,
                    VariancePct = 3.55m, HasVarianceAlert = false, Status = "Đang gom TQ", UpdatedAtUtc = now.AddHours(-2)
                }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedWmsAndRmaAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.PickingWaves.AnyAsync(ct))
        {
            db.PickingWaves.AddRange(
                new PickingWave
                {
                    WaveCode = "WAVE-SPX-1100", CarrierName = "SPX Express", CutOffSlot = "11:00",
                    OrderCodesCsv = "DH-261203, DH-261207, DH-261208", TotalOrders = 3, TotalUnits = 5, ScannedUnits = 5,
                    ScanToPackStatus = "VERIFIED", LastScannedSku = "PET-STEAM-BRUSH",
                    QrSealBatch = "QR-VN26-1208-A", Nd43SubLabelCount = 5, Status = "PACKED",
                    CreatedAtUtc = now.AddHours(-6), UpdatedAtUtc = now.AddHours(-2)
                },
                new PickingWave
                {
                    WaveCode = "WAVE-GHN-1600", CarrierName = "GHN Express", CutOffSlot = "16:00",
                    OrderCodesCsv = "DH-261202, DH-261209", TotalOrders = 2, TotalUnits = 3, ScannedUnits = 1,
                    ScanToPackStatus = "IN_PROGRESS", LastScannedSku = "TECH-QI2-3IN1",
                    QrSealBatch = "QR-VN26-1208-B", Nd43SubLabelCount = 1, Status = "PICKING",
                    CreatedAtUtc = now.AddHours(-2), UpdatedAtUtc = now.AddMinutes(-30)
                }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ReturnQcInspections.AnyAsync(ct))
        {
            db.ReturnQcInspections.AddRange(
                new ReturnQcInspection
                {
                    ReturnCode = "RQC-2612-01", OrderCode = "DH-261190", TrackingCode = "SPXVN0998123",
                    SkuCode = "OFF-LIGHTBAR-PRO", ProductName = "Đèn Treo Màn Hình LED Chống Chói Pro",
                    QcGrade = "Grade A", QcAction = "Nhập lại bán", SealQrCode = "QR-LB-2611-001",
                    UnboxingVideoNote = "Còn nguyên seal hộp + tem QR nguyên vẹn", Nd43SubLabelReprint = false,
                    Quantity = 1, UnitCostVnd = 148500m, InspectedBy = "Kho Thủ Đức", InspectedAtUtc = now.AddDays(-2)
                },
                new ReturnQcInspection
                {
                    ReturnCode = "RQC-2612-02", OrderCode = "DH-261194", TrackingCode = "GHN88271002",
                    SkuCode = "TECH-QI2-3IN1", ProductName = "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn",
                    QcGrade = "Grade B", QcAction = "Đóng gói lại", SealQrCode = "QR-QI2-2611-019",
                    UnboxingVideoNote = "Móp vỏ hộp ngoài, máy test sạc bình thường -> in lại nhãn NĐ43",
                    Nd43SubLabelReprint = true, Quantity = 1, UnitCostVnd = 195000m, InspectedBy = "Kho Thủ Đức", InspectedAtUtc = now.AddDays(-1)
                },
                new ReturnQcInspection
                {
                    ReturnCode = "RQC-2612-03", OrderCode = "DH-261210", TrackingCode = "VTP77100291",
                    SkuCode = "CARE-EMS-NECK", ProductName = "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm",
                    QcGrade = "Grade C", QcAction = "Lỗi xưởng -> Debit Note 1688", SealQrCode = "QR-EMS-2611-088",
                    UnboxingVideoNote = "Lỗi mạch xung điện NSX từ lô PO-2612-004 -> lập Debit Note 1688",
                    Nd43SubLabelReprint = false, Quantity = 2, UnitCostVnd = 168000m, DebitNoteCode = "DN1688-2612-01",
                    InspectedBy = "Kỹ thuật QC", InspectedAtUtc = now.AddHours(-5)
                }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.RmaCases.AnyAsync(ct))
        {
            db.RmaCases.AddRange(
                new RmaCase
                {
                    RmaCode = "RMA-2612-01", OrderCode = "DH-261198", SkuCode = "CARE-EMS-NECK",
                    ProductName = "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm", CustomerName = "Nguyễn Hải Yến",
                    MaskedPhone = "090***552", State = "SupplierChargeback", Reason = "Không lên nguồn sau 2 ngày dùng",
                    QcGrade = "Grade C", ReplacementOrderCode = "DH-261198-RPL", RefundAmountVnd = 0m,
                    EvidenceUrl = "/verify?code=QR-EMS-2611-088", UpdatedAtUtc = now.AddHours(-4)
                },
                new RmaCase
                {
                    RmaCode = "RMA-2612-02", OrderCode = "DH-261195", SkuCode = "OFF-LIGHTBAR-PRO",
                    ProductName = "Đèn Treo Màn Hình LED Chống Chói Pro", CustomerName = "Lê Minh Khoa",
                    MaskedPhone = "091***338", State = "WarehouseQC", Reason = "Khách đổi màu vỏ đen sang bạc",
                    QcGrade = "Grade A", ReplacementOrderCode = "", RefundAmountVnd = 0m,
                    EvidenceUrl = "/verify?code=QR-LB-2611-001", UpdatedAtUtc = now.AddHours(-2)
                },
                new RmaCase
                {
                    RmaCode = "RMA-2612-03", OrderCode = "DH-261199", SkuCode = "TECH-QI2-3IN1",
                    ProductName = "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn", CustomerName = "Trần Thị Mai",
                    MaskedPhone = "098***712", State = "EvidenceReview", Reason = "Vỡ góc hộp do ĐVVC chèn ép",
                    QcGrade = "Grade B", ReplacementOrderCode = "", RefundAmountVnd = 489000m,
                    EvidenceUrl = "/verify?code=QR-QI2-2611-019", UpdatedAtUtc = now.AddMinutes(-35)
                }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.SupplierDebitNotes.AnyAsync(ct))
        {
            db.SupplierDebitNotes.Add(new SupplierDebitNote
            {
                DebitNoteCode = "DN1688-2612-01",
                SupplierCode = "SUP-SZ-OPT",
                SupplierName = "Shenzhen Baseus Lighting OEM (Đầu Trâu)",
                RmaCode = "RMA-2612-01",
                PoCode = "PO-2612-004",
                SkuCode = "CARE-EMS-NECK",
                DefectQty = 2,
                ClaimAmountCny = 76m,
                ClaimAmountVnd = 272080m,
                CnMessageTemplate = "您好！订单 PO-2612-004 收到2件 CARE-EMS-NECK 无法开机（不良品Grade C），请核对开箱视频并在下笔订单扣减 76 RMB。谢谢！",
                Status = "SENT_1688",
                CreatedAtUtc = now.AddHours(-4)
            });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.WarrantyQrRecords.AnyAsync(ct))
        {
            db.WarrantyQrRecords.AddRange(
                new WarrantyQrRecord
                {
                    QrCode = "QR-LB-2611-001", BatchCode = "LOT-2611-LIGHTBAR", SkuCode = "OFF-LIGHTBAR-PRO",
                    ProductName = "Đèn Treo Màn Hình LED Chống Chói Pro", HsCode = "9405.42.90",
                    CoFormENo = "CO-FE-2611-88912", ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                    WarehouseName = "Kho Thủ Đức HCM", ManufacturedDate = "2026-10", WarrantyMonths = 12,
                    GuideSummary = "Kẹp nhẹ lên cạnh trên màn hình dày 0.8-3cm, cấp nguồn USB-C 5V-2A, chạm cảm ứng đổi 3 nhiệt màu 3000K/4500K/6500K.",
                    CustomerPhoneMasked = "", ActivationStatus = "ACTIVE_UNCLAIMED"
                },
                new WarrantyQrRecord
                {
                    QrCode = "QR-QI2-2611-019", BatchCode = "LOT-2611-QI2", SkuCode = "TECH-QI2-3IN1",
                    ProductName = "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn", HsCode = "8504.40.90",
                    CoFormENo = "CO-FE-2611-88945", ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                    WarehouseName = "Kho Long Biên HN", ManufacturedDate = "2026-10", WarrantyMonths = 12,
                    GuideSummary = "Dùng củ sạc PD >= 30W để đạt công suất chuẩn Qi2 15W cho điện thoại + đồng hồ + tai nghe cùng lúc.",
                    CustomerPhoneMasked = "098***712", ActivatedAtUtc = now.AddDays(-5), ActivationStatus = "ACTIVATED"
                },
                new WarrantyQrRecord
                {
                    QrCode = "QR-EMS-2611-088", BatchCode = "LOT-2611-EMS", SkuCode = "CARE-EMS-NECK",
                    ProductName = "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm", HsCode = "9019.10.10",
                    CoFormENo = "CO-FE-2611-89001", ImporterName = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN",
                    WarehouseName = "Kho Thủ Đức HCM", ManufacturedDate = "2026-09", WarrantyMonths = 12,
                    GuideSummary = "Lau ẩm nhẹ vùng da cổ trước khi đeo, giữ nút nguồn 2 giây để bật chế độ sưởi ấm 42°C và xung nhẹ.",
                    CustomerPhoneMasked = "090***552", ActivatedAtUtc = now.AddDays(-12), ActivationStatus = "RMA_OPEN"
                }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedWave4FinanceAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.ChannelListings.AnyAsync(ct))
        {
            var listings = new List<ChannelListing>
            {
                BuildListing("LST-TT-LIGHT", "OFF-LIGHTBAR-PRO", "Đèn Treo Màn Hình LED Chống Chói Pro", "TikTok Shop", "DeskPro Official", "Đèn treo màn hình decor góc làm việc bảo vệ mắt USB-C", 180, 10, 419000m, 148500m, 10.5m, 55000m, false, false, now),
                BuildListing("LST-SP-LIGHT", "OFF-LIGHTBAR-PRO", "Đèn Treo Màn Hình LED Chống Chói Pro", "Shopee", "DeskPro Mall", "Đèn treo màn hình máy tính chống chói Lightbar Pro", 180, 15, 429000m, 148500m, 12.0m, 45000m, false, false, now),
                BuildListing("LST-LZ-LIGHT", "OFF-LIGHTBAR-PRO", "Đèn Treo Màn Hình LED Chống Chói Pro", "Lazada", "DeskPro Flagship", "Đèn LED treo màn hình văn phòng cao cấp", 180, 20, 415000m, 148500m, 11.0m, 42000m, false, false, now),
                BuildListing("LST-TT-QI2", "TECH-QI2-3IN1", "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn", "TikTok Shop", "TechGear VN", "Sạc không dây từ tính Qi2 3in1 gập du lịch", 95, 8, 489000m, 195000m, 10.5m, 115000m, false, false, now),
                BuildListing("LST-SP-PEN", "OFF-TRAP-PEN", "Bút Gel Văn Phòng Tối Giản (Bẫy giá lẻ)", "Shopee", "DeskPro Mall", "Bút gel ký tên mực đen ngòi 0.5mm", 620, 20, 29000m, 14500m, 14.0m, 12000m, false, false, now),
                BuildListing("LST-TT-PET", "PET-STEAM-BRUSH", "Lược Chải Lông Phun Sương Thú Cưng", "TikTok Shop", "PetCare Studio", "Lược phun sương chải lông mèo chó massage hơi nước", 210, 10, 229000m, 64200m, 10.5m, 48000m, false, false, now),
                BuildListing("LST-B2B-GIFT", "OFF-B2B-GIFTSET", "Bộ Quà Tặng Doanh Nghiệp Tech B2B", "B2B", "B2B Direct", "Combo Set Quà Doanh Nghiệp Đèn + Sạc Qi2", 75, 5, 689000m, 245000m, 2.0m, 20000m, false, true, now),
                BuildListing("LST-TT-EMS", "CARE-EMS-NECK", "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm", "TikTok Shop", "CarePlus VN", "Máy massage cổ vai gáy xung điện EMS chườm ấm", 88, 10, 399000m, 168000m, 10.5m, 138000m, false, false, now),
                BuildListing("LST-SP-EMS", "CARE-EMS-NECK", "Máy Massage Cổ Xung Điện EMS Nhiệt Ấm", "Shopee", "CarePlus Mall", "Đai massage cổ EMS nhiệt ấm 42 độ", 88, 12, 419000m, 168000m, 12.0m, 110000m, false, false, now),
                BuildListing("LST-LZ-QI2", "TECH-QI2-3IN1", "Đế Sạc Không Dây Qi2 3-in-1 Gập Gọn", "Lazada", "TechGear Flagship", "Đế sạc nhanh từ tính 3 thiết bị Qi2", 95, 15, 479000m, 195000m, 11.0m, 95000m, false, false, now),
                BuildListing("LST-SP-PET", "PET-STEAM-BRUSH", "Lược Chải Lông Phun Sương Thú Cưng", "Shopee", "PetCare Mall", "Bàn chải hơi nước giảm rụng lông chó mèo", 210, 15, 239000m, 64200m, 12.0m, 44000m, false, false, now),
                BuildListing("LST-TT-HUB", "TECH-HUB-USB4", "Hub Type-C 7-in-1 Nhôm CNC", "TikTok Shop", "TechGear VN", "Bộ chia cổng Type-C 7in1 HDMI 4K PD 100W", 140, 10, 249000m, 89000m, 10.5m, 65000m, false, false, now)
            };
            db.ChannelListings.AddRange(listings);
            await db.SaveChangesAsync(ct);

            foreach (var l in listings.Where(x => x.GuardZone is "YELLOW" or "RED"))
            {
                db.MarginGuardAlerts.Add(new MarginGuardAlert
                {
                    ListingCode = l.ListingCode,
                    SkuCode = l.SkuCode,
                    ChannelName = l.ChannelName,
                    Severity = l.GuardZone,
                    TriggerReason = l.GuardZone == "RED"
                        ? $"Biên ròng tụt xuống {l.ProjectedNetMarginPct:0.0}% (<5%) do CPA Ads + Phí sàn 2026"
                        : $"Biên ròng ở vùng cảnh báo {l.ProjectedNetMarginPct:0.0}% (5–15%)",
                    CurrentMarginPct = l.ProjectedNetMarginPct,
                    CurrentProfitVnd = l.ProjectedNetProfitVnd,
                    SuggestedAction = l.GuardZone == "RED"
                        ? "Áp Combo B2B cứu Bẫy Đỏ hoặc Tạm dừng Ads"
                        : "Tăng giá bán +6% hoặc cắt Voucher đồng tài trợ",
                    Status = "OPEN",
                    CreatedAtUtc = now.AddMinutes(-30)
                });
            }
            await db.SaveChangesAsync(ct);
        }

        if (!await db.SettlementBatches.AnyAsync(ct))
        {
            var batches = new List<SettlementBatch>
            {
                new() { BatchCode = "STL-TT-2612-01", SourceType = "PLATFORM", ChannelOrCarrier = "TikTok Shop", OrderCode = "DH-261205", TrackingCode = "SPXVN261205", ExpectedNetPayoutVnd = 2540000m, PlatformSettledVnd = 2540000m, BankCreditedVnd = 2540000m, DiscrepancyVnd = 0m, ExpectedWeightKg = 2.4m, BilledWeightKg = 2.4m, WeightPenaltyVnd = 0m, ReconcileStatus = "MATCHED", SettledAtUtc = now.AddDays(-2) },
                new() { BatchCode = "STL-SP-2612-02", SourceType = "PLATFORM", ChannelOrCarrier = "Shopee", OrderCode = "DH-261203", TrackingCode = "SPXVN261203", ExpectedNetPayoutVnd = 392000m, PlatformSettledVnd = 358000m, BankCreditedVnd = 358000m, DiscrepancyVnd = -34000m, ExpectedWeightKg = 0.55m, BilledWeightKg = 1.80m, WeightPenaltyVnd = 34000m, ReconcileStatus = "WEIGHT_OVERCHARGE", SettledAtUtc = now.AddDays(-1) },
                new() { BatchCode = "STL-COD-2612-03", SourceType = "CARRIER_COD", ChannelOrCarrier = "GHN Express", OrderCode = "DH-261202", TrackingCode = "GHN261202", ExpectedNetPayoutVnd = 645000m, PlatformSettledVnd = 645000m, BankCreditedVnd = 0m, DiscrepancyVnd = -645000m, ExpectedWeightKg = 0.70m, BilledWeightKg = 0.70m, WeightPenaltyVnd = 0m, ReconcileStatus = "UNCREDITED_ESCROW", SettledAtUtc = now.AddHours(-12) },
                new() { BatchCode = "STL-TT-2612-04", SourceType = "PLATFORM", ChannelOrCarrier = "TikTok Shop", OrderCode = "DH-261211", TrackingCode = "JT261211", ExpectedNetPayoutVnd = 259000m, PlatformSettledVnd = 259000m, BankCreditedVnd = 259000m, DiscrepancyVnd = 0m, ExpectedWeightKg = 0.35m, BilledWeightKg = 0.35m, WeightPenaltyVnd = 0m, ReconcileStatus = "MATCHED", SettledAtUtc = now.AddDays(-3) },
                new() { BatchCode = "STL-COD-2612-05", SourceType = "CARRIER_COD", ChannelOrCarrier = "Viettel Post", OrderCode = "DH-261198", TrackingCode = "VTP261198", ExpectedNetPayoutVnd = 498000m, PlatformSettledVnd = 472000m, BankCreditedVnd = 472000m, DiscrepancyVnd = -26000m, ExpectedWeightKg = 0.48m, BilledWeightKg = 1.40m, WeightPenaltyVnd = 26000m, ReconcileStatus = "WEIGHT_OVERCHARGE", SettledAtUtc = now.AddDays(-1) },
                new() { BatchCode = "STL-LZ-2612-06", SourceType = "PLATFORM", ChannelOrCarrier = "Lazada", OrderCode = "DH-261209", TrackingCode = "LEX261209", ExpectedNetPayoutVnd = 335000m, PlatformSettledVnd = 319000m, BankCreditedVnd = 319000m, DiscrepancyVnd = -16000m, ExpectedWeightKg = 0.42m, BilledWeightKg = 0.42m, WeightPenaltyVnd = 0m, ReconcileStatus = "FEE_VARIANCE", SettledAtUtc = now.AddHours(-18) }
            };
            db.SettlementBatches.AddRange(batches);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.CarrierDisputeTickets.AnyAsync(ct))
        {
            db.CarrierDisputeTickets.Add(new CarrierDisputeTicket
            {
                DisputeCode = "DSP-2612-01",
                SettlementBatchCode = "STL-SP-2612-02",
                ChannelOrCarrier = "Shopee / SPX Express",
                OrderCode = "DH-261203",
                DisputeType = "WEIGHT_OVERCHARGE",
                ClaimAmountVnd = 34000m,
                EvidenceSummary = "Cân nặng Master SKU = 0.55kg, SPX tính 1.80kg (+34.000đ) — Đính kèm log Scan-to-Pack",
                Status = "SUBMITTED",
                CreatedAtUtc = now.AddHours(-10)
            });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.EInvoiceDocuments.AnyAsync(ct))
        {
            db.EInvoiceDocuments.AddRange(
                new EInvoiceDocument
                {
                    InvoiceNo = "00001021", SeriesCode = "1C26TYY", OrderCode = "DH-261205",
                    CustomerName = "Công ty TNHH Kiến Tạo", BuyerTaxCode = "0317665544",
                    TotalPreTaxVnd = 2675926m, VatRatePct = 8m, VatAmountVnd = 214074m, TotalAmountVnd = 2890000m,
                    DeliveredAtUtc = now.AddDays(-8), EligibleIssueAtUtc = now.AddDays(-1),
                    Status = "DRAFT_READY", XmlType = "TT78_ORIGINAL", UpdatedAtUtc = now.AddHours(-4)
                },
                new EInvoiceDocument
                {
                    InvoiceNo = "00001018", SeriesCode = "1C26TYY", OrderCode = "DH-261198",
                    CustomerName = "Nguyễn Hải Yến", BuyerTaxCode = "0000000000",
                    TotalPreTaxVnd = 508333m, VatRatePct = 8m, VatAmountVnd = 40667m, TotalAmountVnd = 549000m,
                    DeliveredAtUtc = now.AddDays(-11), EligibleIssueAtUtc = now.AddDays(-4),
                    Status = "ISSUED_HILO", AdjustmentReason = "Phát sinh RMA-2612-01 trả hàng trễ sau khi đã chốt số hóa đơn",
                    OriginalInvoiceNo = "00001018", XmlType = "TT78_04SS_ADJUST", UpdatedAtUtc = now.AddHours(-2)
                },
                new EInvoiceDocument
                {
                    InvoiceNo = "00001022", SeriesCode = "1C26TYY", OrderCode = "DH-261211",
                    CustomerName = "Đỗ Phương Thảo", BuyerTaxCode = "0000000000",
                    TotalPreTaxVnd = 276852m, VatRatePct = 8m, VatAmountVnd = 22148m, TotalAmountVnd = 299000m,
                    DeliveredAtUtc = now.AddDays(-9), EligibleIssueAtUtc = now.AddDays(-2),
                    Status = "ISSUED_HILO", XmlType = "TT78_ORIGINAL", UpdatedAtUtc = now.AddDays(-1)
                }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedWave5GovernanceAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        if (!await db.WorkspaceOnboardings.AnyAsync(ct))
        {
            db.WorkspaceOnboardings.Add(new WorkspaceOnboarding
            {
                WorkspaceCode = "PUBLIC-SANDBOX-01",
                ShopName = "DropshipOps VN Store",
                EntityType = "Công ty TNHH",
                TaxRegime2026 = "CORP_SMALL_17",
                TaxCode = "0318262026",
                InvoiceSeries = "1C26TYY",
                DefaultWarehouse = "Kho Thủ Đức HCM",
                ActiveChannelsCsv = "TikTok Shop,Shopee,Lazada,B2B",
                DefaultCarrier = "SPX Express",
                StarterPack = "Desk Setup & Gia dụng Thông minh",
                OnboardingCompleted = true,
                UpdatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ShopRoleMembers.AnyAsync(ct))
        {
            db.ShopRoleMembers.AddRange(
                new ShopRoleMember { MemberCode = "MEM-01", FullName = "Nguyễn Minh Quân", RoleCode = "OWNER", RoleName = "Chủ Shop", ApprovalLimitVnd = 500_000_000m, HideFactoryCost = false, AllowedModulesCsv = "ALL", Status = "Active", UpdatedAtUtc = now },
                new ShopRoleMember { MemberCode = "MEM-02", FullName = "Trần Thị Thu Hương", RoleCode = "SOURCING", RoleName = "Mua hàng TQ", ApprovalLimitVnd = 20_000_000m, HideFactoryCost = false, AllowedModulesCsv = "Sourcing,PO,Consolidation,Suppliers", Status = "Active", UpdatedAtUtc = now },
                new ShopRoleMember { MemberCode = "MEM-03", FullName = "Lê Hoàng Nam", RoleCode = "WAREHOUSE", RoleName = "Kho & Đóng gói", ApprovalLimitVnd = 500_000m, HideFactoryCost = true, AllowedModulesCsv = "WMS,WavePicking,ScanToPack,ReturnQC", Status = "Active", UpdatedAtUtc = now },
                new ShopRoleMember { MemberCode = "MEM-04", FullName = "Phạm Ngọc Diệp", RoleCode = "CSKH", RoleName = "CSKH/Chốt đơn", ApprovalLimitVnd = 300_000m, HideFactoryCost = true, AllowedModulesCsv = "OMS,CodRescue,RMA,VerifyQR", Status = "Active", UpdatedAtUtc = now },
                new ShopRoleMember { MemberCode = "MEM-05", FullName = "Vũ Thị Thanh Mai", RoleCode = "ACCOUNTANT", RoleName = "Kế toán", ApprovalLimitVnd = 50_000_000m, HideFactoryCost = false, AllowedModulesCsv = "Reconcile,Cashflow6Jars,TT78,BIReports", Status = "Active", UpdatedAtUtc = now },
                new ShopRoleMember { MemberCode = "MEM-06", FullName = "Đặng Gia Huy", RoleCode = "MARKETING_KOC", RoleName = "Marketing/KOC", ApprovalLimitVnd = 2_000_000m, HideFactoryCost = true, AllowedModulesCsv = "Listings,MarginGuard,VideoStudio,KOC", Status = "Active", UpdatedAtUtc = now }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.AutomationRules.AnyAsync(ct))
        {
            db.AutomationRules.AddRange(
                new AutomationRule { RuleCode = "AUTO-COD-01", RuleName = "Chặn bom COD & Gửi VietQR cọc 20%", TriggerEvent = "OnOrderCreated", ConditionText = "Payment==COD AND (Total>500k OR Risk>=70)", ActionText = "Chuyển HoldDeposit + Sinh VietQR 20% + Gửi ZNS", IsEnabled = true, RunCount = 12, LastRunSummary = "Đã giữ 2 đơn COD rủi ro cao chờ cọc VietQR", LastRunAtUtc = now.AddMinutes(-25) },
                new AutomationRule { RuleCode = "AUTO-RESCUE-02", RuleName = "Giải cứu giao thất bại trước lần 3", TriggerEvent = "OnCarrierWebhook", ConditionText = "Attempt >= 1 AND State == DeliveryRescue", ActionText = "Tạo SLA 4h cho CSKH gọi & gửi ZNS bưu tá", IsEnabled = true, RunCount = 8, LastRunSummary = "Phát hiện 2 đơn giao hỏng cần CSKH xử lý gấp", LastRunAtUtc = now.AddMinutes(-20) },
                new AutomationRule { RuleCode = "AUTO-STOCK-03", RuleName = "Quét ROP đề xuất tái đặt PO 1688", TriggerEvent = "CronDaily_0800", ConditionText = "Stock + InTransit < SafetyStock", ActionText = "Sinh đề xuất ROP & cảnh báo Mua hàng TQ", IsEnabled = true, RunCount = 5, LastRunSummary = "Phát hiện SKU cần đặt bù hàng 1688", LastRunAtUtc = now.AddHours(-2) },
                new AutomationRule { RuleCode = "AUTO-MARGIN-04", RuleName = "Margin Guard vùng Đỏ < 5% / Bẫy giá", TriggerEvent = "OnFxOrFeeChanged", ConditionText = "ProjectedNetMarginPct < 5%", ActionText = "Gắn cờ RED + Đề xuất Combo B2B hoặc Tạm dừng Ads", IsEnabled = true, RunCount = 14, LastRunSummary = "Đã phát hiện listing vùng Đỏ cần cứu biên", LastRunAtUtc = now.AddMinutes(-30) },
                new AutomationRule { RuleCode = "AUTO-RECON-05", RuleName = "Bắt phạt cân nặng ĐVVC & COD chưa về Bank", TriggerEvent = "OnSettlementImport", ConditionText = "WeightPenalty > 0 OR Discrepancy < 0", ActionText = "Đẩy Exception Inbox & mở nháp Dispute Ticket", IsEnabled = true, RunCount = 7, LastRunSummary = "Phát hiện 3 phiên đối soát lệch cần khiếu nại", LastRunAtUtc = now.AddHours(-1) },
                new AutomationRule { RuleCode = "AUTO-TT78-06", RuleName = "Tự động nháp TT78 sau Delivered + 7d & 04/SS", TriggerEvent = "CronHourly_Invoice", ConditionText = "Delivered >= 7d OR LateRMA == true", ActionText = "Tạo nháp TT78 hoặc XML 04/SS điều chỉnh giảm", IsEnabled = true, RunCount = 9, LastRunSummary = "Đã chuẩn bị nháp TT78 & 04/SS sẵn sàng ký số", LastRunAtUtc = now.AddHours(-1) }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ExceptionInboxItems.AnyAsync(ct))
        {
            db.ExceptionInboxItems.AddRange(
                new ExceptionInboxItem { AlertCode = "EX-OMS-01", Category = "OMS", Severity = "CRITICAL", Title = "Đơn DH-261202 giao thất bại lần 2 — Nguy cơ hoàn lần 3", Detail = "Khách không nghe máy 2 lần tại TP.HCM. Cần CSKH gọi chốt khung giờ giao trong 2h.", RelatedCode = "DH-261202", SuggestedAction = "Mở OMS Rescue & gọi khách", Status = "OPEN", CreatedAtUtc = now.AddMinutes(-20) },
                new ExceptionInboxItem { AlertCode = "EX-MARGIN-02", Category = "MARGIN", Severity = "CRITICAL", Title = "Bẫy Đỏ: OFF-TRAP-PEN (Shopee) biên ròng âm", Detail = "Giá bán 29.000đ không đủ bù phí cố định + Ads CPA 12.000đ.", RelatedCode = "LST-SP-PEN", SuggestedAction = "Áp Combo B2B cứu Bẫy Đỏ", Status = "OPEN", CreatedAtUtc = now.AddMinutes(-30) },
                new ExceptionInboxItem { AlertCode = "EX-PROC-03", Category = "PROCUREMENT", Severity = "HIGH", Title = "Kiện gom BAG-DH-2612-01 lệch Landed Cost +6.53% (>5%)", Detail = "Giá vốn phân bổ thực 158.200đ vượt dự toán 148.500đ do tỷ giá khóa lệnh 3.610đ.", RelatedCode = "BAG-DH-2612-01", SuggestedAction = "Chạy lại Margin Guard", Status = "OPEN", CreatedAtUtc = now.AddHours(-4) },
                new ExceptionInboxItem { AlertCode = "EX-RECON-04", Category = "RECONCILE", Severity = "HIGH", Title = "Đơn DH-261203 bị SPX tính lệch cân 1.80kg (phạt +34.000đ)", Detail = "Cân nặng chuẩn Master SKU là 0.55kg.", RelatedCode = "STL-SP-2612-02", SuggestedAction = "Tạo Carrier Dispute Ticket", Status = "OPEN", CreatedAtUtc = now.AddDays(-1) },
                new ExceptionInboxItem { AlertCode = "EX-TT78-05", Category = "TT78", Severity = "MEDIUM", Title = "HĐĐT 00001018 phát sinh RMA-2612-01 cần xuất 04/SS", Detail = "Khách trả hàng trễ sau khi đã cấp mã CQT, cần xuất XML 04/SS điều chỉnh giảm.", RelatedCode = "00001018", SuggestedAction = "Tải XML 04/SS-HĐĐT", Status = "OPEN", CreatedAtUtc = now.AddHours(-2) }
            );
            await db.SaveChangesAsync(ct);
        }

        if (!await db.WorkspaceAuditLogs.AnyAsync(ct))
        {
            db.WorkspaceAuditLogs.AddRange(
                new WorkspaceAuditLog { ActorName = "Hệ thống", RoleName = "Automation", ActionType = "WORKSPACE_INIT", EntityRef = "PUBLIC-SANDBOX-01", DetailSummary = "Khởi tạo Workspace Public tự trị (Công ty TNHH · TT 133 · Series 1C26TYY)", Severity = "INFO", CreatedAtUtc = now.AddDays(-2) },
                new WorkspaceAuditLog { ActorName = "Nguyễn Minh Quân", RoleName = "Chủ Shop", ActionType = "PO_APPROVE_LIMIT", EntityRef = "PO-2612-001", DetailSummary = "Phê duyệt PO > 20 triệu (10.350 CNY) & khóa tỷ giá 3.610đ", Severity = "HIGH", CreatedAtUtc = now.AddDays(-1) },
                new WorkspaceAuditLog { ActorName = "Vũ Thị Thanh Mai", RoleName = "Kế toán", ActionType = "TT78_04SS_DRAFT", EntityRef = "00001018", DetailSummary = "Khởi tạo bản nháp điều chỉnh 04/SS-HĐĐT cho RMA-2612-01", Severity = "INFO", CreatedAtUtc = now.AddHours(-2) }
            );
            await db.SaveChangesAsync(ct);
        }
    }

    public static ChannelListing BuildListing(
        string code,
        string sku,
        string productName,
        string channel,
        string storeName,
        string title,
        int avail,
        int buffer,
        decimal salePrice,
        decimal landedCost,
        decimal feePct,
        decimal adsCpa,
        bool adsPaused,
        bool comboApplied,
        DateTime now)
    {
        var pushable = Math.Max(0, avail - buffer);
        var effectiveAds = adsPaused ? 0m : adsCpa;
        var platformFee = Math.Round(salePrice * feePct / 100m, 0, MidpointRounding.AwayFromZero);
        var fixedPerOrderFee = channel is "TikTok Shop" or "Shopee" or "Lazada" ? 5000m : 0m;
        var profit = salePrice - landedCost - platformFee - fixedPerOrderFee - effectiveAds;
        var marginPct = salePrice > 0m ? Math.Round(profit * 100m / salePrice, 2, MidpointRounding.AwayFromZero) : 0m;
        var zone = marginPct < 5m ? "RED" : (marginPct < 15m ? "YELLOW" : "GREEN");

        return new ChannelListing
        {
            ListingCode = code,
            SkuCode = sku,
            ProductName = productName,
            ChannelName = channel,
            StoreName = storeName,
            ChannelTitle = title,
            AvailableStock = avail,
            StockBufferQty = buffer,
            PushableStock = pushable,
            SalePriceVnd = salePrice,
            LandedCostVnd = landedCost,
            PlatformFeePct = feePct,
            AdsCpaVnd = adsCpa,
            ProjectedNetProfitVnd = profit,
            ProjectedNetMarginPct = marginPct,
            GuardZone = zone,
            AdsPaused = adsPaused,
            ComboApplied = comboApplied,
            UpdatedAtUtc = now
        };
    }
}
