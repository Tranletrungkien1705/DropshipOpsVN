using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Dòng hàng chi tiết trong đơn hàng đa dòng + hỗ trợ phân rã Combo BOM &amp; tách đơn.</summary>
public class OrderLine
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    public bool IsCombo { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitSalePriceVnd { get; set; }
    public decimal UnitLandedCostVnd { get; set; }
    public decimal LineTotalVnd { get; set; }

    [MaxLength(1200)]
    public string ComboBomJson { get; set; } = "[]";

    [MaxLength(24)]
    public string SplitGroup { get; set; } = "MAIN";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Lịch sử chuyển trạng thái đơn hàng theo máy 15 trạng thái chuẩn production.</summary>
public class OrderStateHistory
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string FromState { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string ToState { get; set; } = string.Empty;

    [MaxLength(60)]
    public string ActorRole { get; set; } = "Hệ thống";

    [MaxLength(400)]
    public string Note { get; set; } = string.Empty;

    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Hàng đợi chống bom COD (cọc 20% VietQR) và giải cứu giao hỏng trước lần 3.</summary>
public class CodRescueTask
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string MaskedPhone { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Channel { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Province { get; set; } = string.Empty;

    public decimal TotalValueVnd { get; set; }
    public int RiskScore { get; set; }

    [Required, MaxLength(40)]
    public string OrderState { get; set; } = "Draft";

    public int AttemptCount { get; set; }

    [MaxLength(160)]
    public string FailureReason { get; set; } = string.Empty;

    public bool VietQrDepositRequired { get; set; }
    public decimal VietQrDepositAmountVnd { get; set; }

    [MaxLength(240)]
    public string VietQrPayload { get; set; } = string.Empty;

    public bool VietQrPaid { get; set; }

    [MaxLength(120)]
    public string RescueAction { get; set; } = string.Empty;

    [MaxLength(32)]
    public string RescueStatus { get; set; } = "OPEN";

    public DateTime SlaDeadlineUtc { get; set; } = DateTime.UtcNow.AddHours(4);

    [MaxLength(40)]
    public string MergedIntoOrderCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string ParentSplitOrderCode { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Đơn đặt hàng xưởng 1688/Taobao (PO) gắn ROP &amp; phê duyệt hạn mức.</summary>
public class PurchaseOrder
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string PoCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SupplierCode { get; set; } = string.Empty;

    [MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    public int QuantityOrdered { get; set; }
    public decimal UnitPriceCny { get; set; }
    public decimal SpotRateVnd { get; set; } = 3550m;
    public decimal LockedRateVnd { get; set; } = 3585m;
    public decimal TotalCny { get; set; }
    public decimal ForecastLandedCostVnd { get; set; }

    [MaxLength(40)]
    public string Status { get; set; } = "Draft";

    [MaxLength(80)]
    public string Order1688Ref { get; set; } = string.Empty;

    [MaxLength(60)]
    public string ApproverRole { get; set; } = "SOURCING";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Sổ khóa tỷ giá &amp; thanh toán Alipay/RMB theo phân kỳ (Cọc 30% / 70%).</summary>
public class RmbPaymentLedger
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string PoCode { get; set; } = string.Empty;

    [MaxLength(80)]
    public string TrancheLabel { get; set; } = "Cọc 30%";

    [MaxLength(80)]
    public string PaymentChannel { get; set; } = "Alipay Đại lý";

    public decimal AmountCny { get; set; }
    public decimal SpotRateVnd { get; set; }
    public decimal LockedRateVnd { get; set; }
    public decimal ServiceFeeVnd { get; set; }
    public decimal FxVarianceVnd { get; set; }
    public DateTime PaidAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Kiện gom TQ-VN: theo dõi nhiều vận đơn nội địa TQ, cân nặng thực vs quy đổi L*W*H/6000, C/O Form E &amp; phân bổ Landed Cost.</summary>
public class ConsolidationParcel
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string ParcelCode { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string PoCode { get; set; } = string.Empty;

    [MaxLength(300)]
    public string CnWaybillCodes { get; set; } = string.Empty;

    [MaxLength(80)]
    public string WarehouseHub { get; set; } = "Đông Hưng";

    public decimal ActualWeightKg { get; set; }
    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    public decimal VolumetricWeightKg { get; set; }
    public decimal ChargeableWeightKg { get; set; }
    public bool HasCoFormE { get; set; } = true;

    [MaxLength(40)]
    public string AllocationMethod { get; set; } = "BY_CHARGEABLE_WEIGHT";

    public decimal TotalIntlFreightVnd { get; set; }
    public decimal AllocatedUnitLandedCostVnd { get; set; }
    public decimal ForecastUnitLandedCostVnd { get; set; }
    public decimal VariancePct { get; set; }
    public bool HasVarianceAlert { get; set; }

    [MaxLength(40)]
    public string Status { get; set; } = "Đang gom TQ";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Sóng nhặt hàng theo giờ cắt ĐVVC + bàn Scan-to-Pack &amp; nhật ký dải tem NĐ43/111.</summary>
public class PickingWave
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string WaveCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string CarrierName { get; set; } = "SPX Express";

    [MaxLength(24)]
    public string CutOffSlot { get; set; } = "16:00";

    [MaxLength(500)]
    public string OrderCodesCsv { get; set; } = string.Empty;

    public int TotalOrders { get; set; }
    public int TotalUnits { get; set; }
    public int ScannedUnits { get; set; }

    [MaxLength(32)]
    public string ScanToPackStatus { get; set; } = "PENDING";

    [MaxLength(60)]
    public string LastScannedSku { get; set; } = string.Empty;

    [MaxLength(60)]
    public string QrSealBatch { get; set; } = string.Empty;

    public int Nd43SubLabelCount { get; set; }

    [MaxLength(32)]
    public string Status { get; set; } = "OPEN";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Kiểm định QC hàng hoàn 3 hạng (Grade A / B / C -> Debit Note 1688).</summary>
public class ReturnQcInspection
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string ReturnCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string TrackingCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string QcGrade { get; set; } = "Grade A";

    [MaxLength(120)]
    public string QcAction { get; set; } = "Nhập lại bán";

    [MaxLength(80)]
    public string SealQrCode { get; set; } = string.Empty;

    [MaxLength(240)]
    public string UnboxingVideoNote { get; set; } = string.Empty;

    public bool Nd43SubLabelReprint { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitCostVnd { get; set; }

    [MaxLength(40)]
    public string DebitNoteCode { get; set; } = string.Empty;

    [MaxLength(80)]
    public string InspectedBy { get; set; } = "Kho & Đóng gói";

    public DateTime InspectedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Hồ sơ đổi trả RMA 9 trạng thái khép kín.</summary>
public class RmaCase
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string RmaCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string OrderCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(120)]
    public string CustomerName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string MaskedPhone { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string State { get; set; } = "ReturnRequested";

    [MaxLength(240)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(20)]
    public string QcGrade { get; set; } = "Grade B";

    [MaxLength(40)]
    public string ReplacementOrderCode { get; set; } = string.Empty;

    public decimal RefundAmountVnd { get; set; }

    [MaxLength(240)]
    public string EvidenceUrl { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Phiếu đòi bồi hoàn / khấu trừ công nợ xưởng 1688 khi hàng lỗi NSX.</summary>
public class SupplierDebitNote
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string DebitNoteCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SupplierCode { get; set; } = string.Empty;

    [MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(40)]
    public string RmaCode { get; set; } = string.Empty;

    [MaxLength(40)]
    public string PoCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    public int DefectQty { get; set; } = 1;
    public decimal ClaimAmountCny { get; set; }
    public decimal ClaimAmountVnd { get; set; }

    [MaxLength(400)]
    public string CnMessageTemplate { get; set; } = string.Empty;

    [MaxLength(32)]
    public string Status { get; set; } = "DRAFT";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Kho mã QR xác thực &amp; bảo hành nội tại (/verify) tự trị 100% trong DropshipOpsVN.</summary>
public class WarrantyQrRecord
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string QrCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string BatchCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string HsCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string CoFormENo { get; set; } = string.Empty;

    [MaxLength(180)]
    public string ImporterName { get; set; } = "CÔNG TY TNHH TMĐT DROPSHIPOPSVN";

    [MaxLength(120)]
    public string WarehouseName { get; set; } = "Kho Thủ Đức HCM";

    [MaxLength(32)]
    public string ManufacturedDate { get; set; } = "2026-09";

    public int WarrantyMonths { get; set; } = 12;

    [MaxLength(400)]
    public string GuideSummary { get; set; } = string.Empty;

    [MaxLength(32)]
    public string CustomerPhoneMasked { get; set; } = string.Empty;

    public DateTime? ActivatedAtUtc { get; set; }

    [MaxLength(32)]
    public string ActivationStatus { get; set; } = "ACTIVE_UNCLAIMED";
}
