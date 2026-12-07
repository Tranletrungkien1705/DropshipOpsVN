using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Lô hàng nhập khẩu chính ngạch / tiểu ngạch gắn với một SKU, theo dõi xuyên suốt 7 bước từ xưởng TQ tới P&amp;L thực nhận.
/// </summary>
public class ShipmentBatch
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string BatchCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string HsCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string ImportMode { get; set; } = "Chính ngạch C/O Form E";

    [Required, MaxLength(32)]
    public string TaxEntityType { get; set; } = "CORP_SMALL_17";

    public bool HasCoFormE { get; set; } = true;

    [Range(1, 1000000)]
    public int QuantityOrdered { get; set; }

    [Range(0, 1000000)]
    public int QuantityReceived { get; set; }

    [Range(0, 1000000)]
    public int QuantitySold { get; set; }

    [Range(0, 1000000)]
    public int QuantityDamaged { get; set; }

    [Range(0, 10000000)]
    public decimal FactoryUnitPriceCny { get; set; }

    [Range(1000, 10000)]
    public decimal CnyRate { get; set; } = 3550m;

    [Range(0, 10000000000)]
    public decimal DomesticCnFreightVnd { get; set; }

    [Range(0, 10000000000)]
    public decimal InternationalFreightVnd { get; set; }

    [Range(0, 10000000000)]
    public decimal CustomsBrokerFeeVnd { get; set; }

    [Range(0, 200)]
    public decimal ImportDutyRatePct { get; set; } = 10m;

    [Range(0, 100)]
    public decimal ImportVatRatePct { get; set; } = 8m;

    [Range(0, 1000000000)]
    public decimal ExpectedUnitSalePriceVnd { get; set; }

    [Range(0, 100)]
    public decimal PlatformFeePct { get; set; } = 10m;

    [Range(0, 10000000000)]
    public decimal AdsBudgetVnd { get; set; }

    [Range(0, 100)]
    public decimal ReturnRatePct { get; set; } = 8m;

    [Range(1, 7)]
    public int CurrentStage { get; set; } = 1;

    [MaxLength(160)]
    public string OriginHubName { get; set; } = string.Empty;

    public double OriginLat { get; set; }
    public double OriginLng { get; set; }

    [MaxLength(160)]
    public string BorderGateName { get; set; } = string.Empty;

    public double BorderLat { get; set; }
    public double BorderLng { get; set; }

    [MaxLength(160)]
    public string CurrentLocationName { get; set; } = string.Empty;

    public double CurrentLat { get; set; }
    public double CurrentLng { get; set; }

    [MaxLength(160)]
    public string DestinationWarehouse { get; set; } = string.Empty;

    public double DestLat { get; set; }
    public double DestLng { get; set; }

    [MaxLength(120)]
    public string CarrierName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string TrackingCode { get; set; } = string.Empty;

    [MaxLength(80)]
    public string CustomsDeclarationNo { get; set; } = string.Empty;

    [MaxLength(80)]
    public string MiniStampBatchCode { get; set; } = string.Empty;

    [Range(0, 1000000)]
    public int MiniStampQuantity { get; set; }

    [MaxLength(300)]
    public string MiniStampVerifyUrl { get; set; } = string.Empty;

    [MaxLength(80)]
    public string InvoiceNumber { get; set; } = string.Empty;

    [MaxLength(60)]
    public string InvoiceStatus { get; set; } = "Chưa phát hành";

    public DateTime OrderDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime CustomsDeadlineUtc { get; set; } = DateTime.UtcNow.AddDays(7);
    public DateTime WarehouseDeadlineUtc { get; set; } = DateTime.UtcNow.AddDays(10);
    public DateTime TargetSelloutDeadlineUtc { get; set; } = DateTime.UtcNow.AddDays(45);

    [MaxLength(600)]
    public string Notes { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ShipmentExpenseItem
{
    public int Id { get; set; }
    public int BatchId { get; set; }

    [Required, MaxLength(80)]
    public string ExpenseType { get; set; } = string.Empty;

    [MaxLength(240)]
    public string Description { get; set; } = string.Empty;

    [Range(0, 10000000000)]
    public decimal AmountVnd { get; set; }

    public bool HasVatInvoice { get; set; }
    public DateTime IncurredAtUtc { get; set; } = DateTime.UtcNow;
}

public class WarehouseMovementLog
{
    public int Id { get; set; }
    public int BatchId { get; set; }

    [Required, MaxLength(40)]
    public string MovementType { get; set; } = "NHẬP KHO";

    [Required, MaxLength(160)]
    public string WarehouseName { get; set; } = string.Empty;

    [Range(1, 1000000)]
    public int Quantity { get; set; }

    [MaxLength(80)]
    public string ReferenceCode { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Note { get; set; } = string.Empty;

    public DateTime MovedAtUtc { get; set; } = DateTime.UtcNow;
}

public class TaxAndPnlBreakdownDto
{
    public decimal FactoryTotalVnd { get; set; }
    public decimal DomesticCnFreightVnd { get; set; }
    public decimal InternationalFreightVnd { get; set; }
    public decimal CifValueVnd { get; set; }
    public decimal ImportDutyVnd { get; set; }
    public decimal ImportVatVnd { get; set; }
    public decimal CustomsBrokerFeeVnd { get; set; }
    public decimal TotalIncidentalExpensesVnd { get; set; }
    public decimal ExpenseInputVatVnd { get; set; }
    public decimal TotalLandedBatchCostVnd { get; set; }
    public int SellableUnits { get; set; }
    public decimal LandedCostPerUnitVnd { get; set; }
    public decimal ProjectedRevenueVnd { get; set; }
    public decimal RealizedRevenueVnd { get; set; }
    public decimal PlatformFeeVnd { get; set; }
    public decimal AdsCostVnd { get; set; }
    public decimal CodReturnLossVnd { get; set; }
    public string TaxEntityType { get; set; } = "CORP_SMALL_17";
    public bool HasCoFormE { get; set; }
    public decimal CoFormEDutySavingsVnd { get; set; }
    public decimal DomesticOutputVatVnd { get; set; }
    public decimal DeductibleInputVatVnd { get; set; }
    public decimal NetVatPayableVnd { get; set; }
    public decimal IncomeTaxVnd { get; set; }
    public decimal TotalTaxPayableVnd { get; set; }
    public decimal NetRevenueExVatVnd { get; set; }
    public decimal CogsExVatVnd { get; set; }
    public decimal EbitVnd { get; set; }
    public decimal GrossProfitVnd { get; set; }
    public decimal NetProfitAfterTaxVnd { get; set; }
    public decimal NetMarginAfterTaxPct { get; set; }
    public decimal RoiPct { get; set; }
    public int BreakEvenUnits { get; set; }

    public string ActivityType { get; set; } = "GOODS";
    public bool IncludeForeignAdsFct { get; set; }
    public decimal ForeignAdsFctTaxVnd { get; set; }
    public decimal ForeignAdsFctVatVnd { get; set; }
    public decimal ForeignAdsFctCitVnd { get; set; }
    public string TaxRegimeLabel { get; set; } = string.Empty;
    public string TaxLawReference { get; set; } = string.Empty;
    public string PlatformWithholdingNote { get; set; } = string.Empty;
    public string FctWarning { get; set; } = string.Empty;
    public List<string> LegalNotes { get; set; } = new();
}

public class AccountingJournalEntryDto
{
    public int LineNo { get; set; }
    public string VoucherCode { get; set; } = string.Empty;
    public string StageLabel { get; set; } = string.Empty;
    public string DebitAccount { get; set; } = string.Empty;
    public string CreditAccount { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal AmountVnd { get; set; }
}

public class WorkflowStageStatusDto
{
    public int Stage { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "Chờ xử lý";
    public string PartnerAppName { get; set; } = string.Empty;
    public string PartnerAppUrl { get; set; } = string.Empty;
    public string PartnerReferenceCode { get; set; } = string.Empty;
    public string ActionSummary { get; set; } = string.Empty;
}

public class RouteWaypointDto
{
    public int Order { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class ShipmentBatchEvaluatedDto
{
    public int Id { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string HsCode { get; set; } = string.Empty;
    public string ImportMode { get; set; } = string.Empty;
    public string TaxEntityType { get; set; } = string.Empty;
    public bool HasCoFormE { get; set; }
    public int QuantityOrdered { get; set; }
    public int QuantityReceived { get; set; }
    public int QuantitySold { get; set; }
    public int QuantityDamaged { get; set; }
    public int StockAvailable { get; set; }
    public decimal FactoryUnitPriceCny { get; set; }
    public decimal CnyRate { get; set; }
    public decimal DomesticCnFreightVnd { get; set; }
    public decimal InternationalFreightVnd { get; set; }
    public decimal CustomsBrokerFeeVnd { get; set; }
    public decimal ImportDutyRatePct { get; set; }
    public decimal ImportVatRatePct { get; set; }
    public decimal ExpectedUnitSalePriceVnd { get; set; }
    public decimal PlatformFeePct { get; set; }
    public decimal AdsBudgetVnd { get; set; }
    public decimal ReturnRatePct { get; set; }
    public int CurrentStage { get; set; }
    public string CurrentStageLabel { get; set; } = string.Empty;
    public string OriginHubName { get; set; } = string.Empty;
    public double OriginLat { get; set; }
    public double OriginLng { get; set; }
    public string BorderGateName { get; set; } = string.Empty;
    public double BorderLat { get; set; }
    public double BorderLng { get; set; }
    public string CurrentLocationName { get; set; } = string.Empty;
    public double CurrentLat { get; set; }
    public double CurrentLng { get; set; }
    public string DestinationWarehouse { get; set; } = string.Empty;
    public double DestLat { get; set; }
    public double DestLng { get; set; }
    public string CarrierName { get; set; } = string.Empty;
    public string TrackingCode { get; set; } = string.Empty;
    public string CustomsDeclarationNo { get; set; } = string.Empty;
    public string MiniStampBatchCode { get; set; } = string.Empty;
    public int MiniStampQuantity { get; set; }
    public string MiniStampVerifyUrl { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceStatus { get; set; } = string.Empty;
    public DateTime OrderDateUtc { get; set; }
    public DateTime CustomsDeadlineUtc { get; set; }
    public DateTime WarehouseDeadlineUtc { get; set; }
    public DateTime TargetSelloutDeadlineUtc { get; set; }
    public string SlaStatus { get; set; } = "Đúng hạn";
    public string SlaDetail { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }

    public TaxAndPnlBreakdownDto Breakdown { get; set; } = new();
    public List<ShipmentExpenseItem> Expenses { get; set; } = new();
    public List<WarehouseMovementLog> Movements { get; set; } = new();
    public List<AccountingJournalEntryDto> AccountingEntries { get; set; } = new();
    public List<WorkflowStageStatusDto> WorkflowStages { get; set; } = new();
    public List<RouteWaypointDto> RouteWaypoints { get; set; } = new();
}

public class LedgerOverviewResponse
{
    public bool WarmingUp { get; set; }
    public string? LastError { get; set; }
    public int TotalBatches { get; set; }
    public int InTransitCount { get; set; }
    public int CustomsCount { get; set; }
    public int CompletedCount { get; set; }
    public int OverdueSlaCount { get; set; }
    public decimal TotalLandedCapitalVnd { get; set; }
    public decimal TotalProjectedRevenueVnd { get; set; }
    public decimal TotalNetProfitAfterTaxVnd { get; set; }
    public decimal TotalTaxPayableVnd { get; set; }
    public decimal TotalCoFormESavingsVnd { get; set; }
    public int TotalStockAvailable { get; set; }
    public List<ShipmentBatchEvaluatedDto> Batches { get; set; } = new();
}

public class CreateShipmentBatchRequest
{
    [Required, MaxLength(60)]
    public string BatchCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Category { get; set; } = "Vật dụng văn phòng";

    [MaxLength(180)]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string HsCode { get; set; } = "8504.40.90";

    [MaxLength(60)]
    public string ImportMode { get; set; } = "Chính ngạch C/O Form E";

    [Required, MaxLength(32)]
    public string TaxEntityType { get; set; } = "CORP_SMALL_17";

    public bool HasCoFormE { get; set; } = true;

    [Range(1, 1000000)]
    public int QuantityOrdered { get; set; } = 100;

    [Range(0, 1000000)]
    public int QuantityDamaged { get; set; }

    [Range(0, 10000000)]
    public decimal FactoryUnitPriceCny { get; set; }

    [Range(1000, 10000)]
    public decimal CnyRate { get; set; } = 3550m;

    [Range(0, 10000000000)]
    public decimal DomesticCnFreightVnd { get; set; }

    [Range(0, 10000000000)]
    public decimal InternationalFreightVnd { get; set; }

    [Range(0, 10000000000)]
    public decimal CustomsBrokerFeeVnd { get; set; }

    [Range(0, 200)]
    public decimal ImportDutyRatePct { get; set; } = 10m;

    [Range(0, 100)]
    public decimal ImportVatRatePct { get; set; } = 8m;

    [Range(1, 1000000000)]
    public decimal ExpectedUnitSalePriceVnd { get; set; }

    [Range(0, 100)]
    public decimal PlatformFeePct { get; set; } = 10m;

    [Range(0, 10000000000)]
    public decimal AdsBudgetVnd { get; set; }

    [Range(0, 100)]
    public decimal ReturnRatePct { get; set; } = 8m;

    [Range(1, 7)]
    public int CurrentStage { get; set; } = 1;

    [MaxLength(160)]
    public string OriginHubName { get; set; } = "Thâm Quyến (Quảng Đông)";

    public double OriginLat { get; set; } = 22.5431;
    public double OriginLng { get; set; } = 114.0579;

    [MaxLength(160)]
    public string BorderGateName { get; set; } = "Cửa khẩu Hữu Nghị (Lạng Sơn)";

    public double BorderLat { get; set; } = 21.9736;
    public double BorderLng { get; set; } = 106.7126;

    [MaxLength(160)]
    public string CurrentLocationName { get; set; } = "Thâm Quyến (Quảng Đông)";

    public double CurrentLat { get; set; } = 22.5431;
    public double CurrentLng { get; set; } = 114.0579;

    [MaxLength(160)]
    public string DestinationWarehouse { get; set; } = "Kho Thủ Đức - TP.HCM";

    public double DestLat { get; set; } = 10.8494;
    public double DestLng { get; set; } = 106.7718;

    [MaxLength(120)]
    public string CarrierName { get; set; } = "VietLog Chính Ngạch";

    [MaxLength(80)]
    public string TrackingCode { get; set; } = string.Empty;

    [MaxLength(600)]
    public string Notes { get; set; } = string.Empty;
}

public class AddShipmentExpenseRequest
{
    [Required, MaxLength(80)]
    public string ExpenseType { get; set; } = string.Empty;

    [MaxLength(240)]
    public string Description { get; set; } = string.Empty;

    [Range(1, 10000000000)]
    public decimal AmountVnd { get; set; }

    public bool HasVatInvoice { get; set; } = true;
}

public class AddWarehouseMovementRequest
{
    [Required, MaxLength(40)]
    public string MovementType { get; set; } = "XUẤT BÁN";

    [MaxLength(160)]
    public string WarehouseName { get; set; } = string.Empty;

    [Range(1, 1000000)]
    public int Quantity { get; set; }

    [MaxLength(80)]
    public string ReferenceCode { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Note { get; set; } = string.Empty;
}

public class AdvanceStageRequest
{
    [Range(1, 7)]
    public int? TargetStage { get; set; }

    [MaxLength(80)]
    public string? CustomsDeclarationNo { get; set; }

    [MaxLength(80)]
    public string? MiniStampBatchCode { get; set; }

    [MaxLength(80)]
    public string? InvoiceNumber { get; set; }

    [MaxLength(160)]
    public string? CurrentLocationName { get; set; }

    public double? CurrentLat { get; set; }
    public double? CurrentLng { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }
}

public class SimulateTaxPnlRequest
{
    [MaxLength(60)]
    public string SkuCode { get; set; } = "OFF-LIGHTBAR-PRO";

    [MaxLength(200)]
    public string ProductName { get; set; } = "Sản phẩm mô phỏng lô hàng";

    [Required, MaxLength(32)]
    public string TaxEntityType { get; set; } = "CORP_SMALL_17";

    public bool HasCoFormE { get; set; } = true;

    [Range(1, 1000000)]
    public int QuantityOrdered { get; set; } = 200;

    [Range(0, 1000000)]
    public int QuantityDamaged { get; set; }

    [Range(0, 10000000)]
    public decimal FactoryUnitPriceCny { get; set; } = 32m;

    [Range(1000, 10000)]
    public decimal CnyRate { get; set; } = 3550m;

    [Range(0, 10000000000)]
    public decimal DomesticCnFreightVnd { get; set; } = 850000m;

    [Range(0, 10000000000)]
    public decimal InternationalFreightVnd { get; set; } = 3800000m;

    [Range(0, 10000000000)]
    public decimal CustomsBrokerFeeVnd { get; set; } = 1500000m;

    [Range(0, 200)]
    public decimal ImportDutyRatePct { get; set; } = 10m;

    [Range(0, 100)]
    public decimal ImportVatRatePct { get; set; } = 8m;

    [Range(1, 1000000000)]
    public decimal ExpectedUnitSalePriceVnd { get; set; } = 449000m;

    [Range(0, 100)]
    public decimal PlatformFeePct { get; set; } = 10m;

    [Range(0, 10000000000)]
    public decimal AdsBudgetVnd { get; set; } = 7000000m;

    [Range(0, 100)]
    public decimal ReturnRatePct { get; set; } = 8m;

    [Range(0, 10000000000)]
    public decimal IncidentalExpensesVnd { get; set; } = 1800000m;

    public bool IncidentalExpensesHasVat { get; set; } = true;

    [MaxLength(40)]
    public string ActivityType { get; set; } = "GOODS";

    public bool IncludeForeignAdsFct { get; set; }
}

public class SimulateTaxPnlResponse
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string TaxEntityType { get; set; } = "CORP_SMALL_17";
    public string ActivityType { get; set; } = "GOODS";
    public bool HasCoFormE { get; set; }
    public bool IncludeForeignAdsFct { get; set; }
    public TaxAndPnlBreakdownDto Breakdown { get; set; } = new();
    public TaxAndPnlBreakdownDto HkdComparison { get; set; } = new();
    public TaxAndPnlBreakdownDto CorpComparison { get; set; } = new();
    public List<AccountingJournalEntryDto> AccountingEntries { get; set; } = new();
}

public class TaxRegimeComparisonItemDto
{
    public string RegimeCode { get; set; } = string.Empty;
    public string RegimeName { get; set; } = string.Empty;
    public string RevenueTierLabel { get; set; } = string.Empty;
    public string LawCitation { get; set; } = string.Empty;
    public bool VatDeductionEligible { get; set; }
    public bool IsHighestNetProfit { get; set; }
    public decimal NetProfitDiffVsWorstVnd { get; set; }
    public decimal TaxSavingsVsHighestTaxVnd { get; set; }
    public TaxAndPnlBreakdownDto Breakdown { get; set; } = new();
}

public class CompareTaxRegimesResponse
{
    public string SkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string ActivityType { get; set; } = "GOODS";
    public bool HasCoFormE { get; set; }
    public bool IncludeForeignAdsFct { get; set; }
    public string BestRegimeCode { get; set; } = string.Empty;
    public string BestRegimeName { get; set; } = string.Empty;
    public decimal BestNetProfitAfterTaxVnd { get; set; }
    public string HighestTaxRegimeCode { get; set; } = string.Empty;
    public decimal BestRegimeTaxSavingsVnd { get; set; }
    public decimal NetProfitAdvantageVnd { get; set; }
    public List<TaxRegimeComparisonItemDto> Regimes { get; set; } = new();
}

public class TaxPlaybookStepDto
{
    public int StepOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public string LawReference { get; set; } = string.Empty;
    public string PracticalExample { get; set; } = string.Empty;
}

public class TaxPlaybookDto
{
    public string Code { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> LegalCitations { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
    public string QuickFormulaOrRule { get; set; } = string.Empty;
    public string EcosystemAppName { get; set; } = string.Empty;
    public string EcosystemAppUrl { get; set; } = string.Empty;
    public List<TaxPlaybookStepDto> Steps { get; set; } = new();
    public List<string> CommonPitfalls { get; set; } = new();
}

public class TaxPlaybooksResponse
{
    public int Total { get; set; }
    public List<TaxPlaybookDto> Playbooks { get; set; } = new();
}
