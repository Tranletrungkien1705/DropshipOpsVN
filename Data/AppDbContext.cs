using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DropshipOpsVN.Data;

/// <summary>
/// Ngữ cảnh cơ sở dữ liệu EF Core 8 hỗ trợ đồng thời Neon PostgreSQL (schema dropshipops) và SQLite (dropshipops.db).
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<SupplierOffer> SupplierOffers => Set<SupplierOffer>();
    public DbSet<MarketScanLog> MarketScanLogs => Set<MarketScanLog>();
    public DbSet<MarketTrendAlert> MarketTrendAlerts => Set<MarketTrendAlert>();
    public DbSet<DropshipWorkflow> DropshipWorkflows => Set<DropshipWorkflow>();
    public DbSet<DropshipWorkflowRunLog> DropshipWorkflowRunLogs => Set<DropshipWorkflowRunLog>();
    public DbSet<DropshipOrder> DropshipOrders => Set<DropshipOrder>();
    public DbSet<KocCampaign> KocCampaigns => Set<KocCampaign>();
    public DbSet<AfterSalesTicket> AfterSalesTickets => Set<AfterSalesTicket>();
    public DbSet<ShipmentBatch> ShipmentBatches => Set<ShipmentBatch>();
    public DbSet<ShipmentExpenseItem> ShipmentExpenseItems => Set<ShipmentExpenseItem>();
    public DbSet<WarehouseMovementLog> WarehouseMovementLogs => Set<WarehouseMovementLog>();

    // 10 Master Data Entities
    public DbSet<MasterProduct> MasterProducts => Set<MasterProduct>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<MasterCategory> MasterCategories => Set<MasterCategory>();
    public DbSet<MasterSupplier> MasterSuppliers => Set<MasterSupplier>();
    public DbSet<MasterWarehouse> MasterWarehouses => Set<MasterWarehouse>();
    public DbSet<MasterSalesChannel> MasterSalesChannels => Set<MasterSalesChannel>();
    public DbSet<MasterCustomer> MasterCustomers => Set<MasterCustomer>();
    public DbSet<MasterKocCreator> MasterKocCreators => Set<MasterKocCreator>();
    public DbSet<MasterPriceCombo> MasterPriceCombos => Set<MasterPriceCombo>();
    public DbSet<MasterTaxFxRule> MasterTaxFxRules => Set<MasterTaxFxRule>();
    public DbSet<MasterReturnSlaTemplate> MasterReturnSlaTemplates => Set<MasterReturnSlaTemplate>();

    // Wave 3 - Deep Operational Core
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OrderStateHistory> OrderStateHistories => Set<OrderStateHistory>();
    public DbSet<CodRescueTask> CodRescueTasks => Set<CodRescueTask>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<RmbPaymentLedger> RmbPaymentLedgers => Set<RmbPaymentLedger>();
    public DbSet<ConsolidationParcel> ConsolidationParcels => Set<ConsolidationParcel>();
    public DbSet<PickingWave> PickingWaves => Set<PickingWave>();
    public DbSet<ReturnQcInspection> ReturnQcInspections => Set<ReturnQcInspection>();
    public DbSet<RmaCase> RmaCases => Set<RmaCase>();
    public DbSet<SupplierDebitNote> SupplierDebitNotes => Set<SupplierDebitNote>();
    public DbSet<WarrantyQrRecord> WarrantyQrRecords => Set<WarrantyQrRecord>();

    // Wave 4 - Merchandising, Margin Guard, 3-Way Reconciliation & TT78 04/SS
    public DbSet<ChannelListing> ChannelListings => Set<ChannelListing>();
    public DbSet<MarginGuardAlert> MarginGuardAlerts => Set<MarginGuardAlert>();
    public DbSet<SettlementBatch> SettlementBatches => Set<SettlementBatch>();
    public DbSet<CarrierDisputeTicket> CarrierDisputeTickets => Set<CarrierDisputeTicket>();
    public DbSet<EInvoiceDocument> EInvoiceDocuments => Set<EInvoiceDocument>();

    // Wave 5 - Public SaaS Governance
    public DbSet<WorkspaceOnboarding> WorkspaceOnboardings => Set<WorkspaceOnboarding>();
    public DbSet<ShopRoleMember> ShopRoleMembers => Set<ShopRoleMember>();
    public DbSet<WorkspaceAuditLog> WorkspaceAuditLogs => Set<WorkspaceAuditLog>();
    public DbSet<AutomationRule> AutomationRules => Set<AutomationRule>();
    public DbSet<ExceptionInboxItem> ExceptionInboxItems => Set<ExceptionInboxItem>();
    public DbSet<OrgPaymentSetting> OrgPaymentSettings => Set<OrgPaymentSetting>();
    public DbSet<RenderedVideoAsset> RenderedVideoAssets => Set<RenderedVideoAsset>();

    // Wave 6 - BI Scheduled Pulse, Threshold Alerts, Saved BI Views & Signed Snapshots
    public DbSet<ReportPulseSubscription> ReportPulseSubscriptions => Set<ReportPulseSubscription>();
    public DbSet<ThresholdAlertRule> ThresholdAlertRules => Set<ThresholdAlertRule>();
    public DbSet<ThresholdAlertEvent> ThresholdAlertEvents => Set<ThresholdAlertEvent>();
    public DbSet<SavedBiView> SavedBiViews => Set<SavedBiView>();
    public DbSet<SharedSnapshot> SharedSnapshots => Set<SharedSnapshot>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        if (Database.IsNpgsql())
        {
            modelBuilder.HasDefaultSchema("dropshipops");
        }

        modelBuilder.Entity<SupplierOffer>(e =>
        {
            e.ToTable("SupplierOffers");
            e.HasIndex(x => x.SkuCode).IsUnique();
            e.HasIndex(x => x.Category);
            e.HasIndex(x => x.SourcePlatform);
            e.Property(x => x.TrustScore).HasPrecision(4, 2);
            e.Property(x => x.RepeatBuyerRatePct).HasPrecision(6, 2);
            e.Property(x => x.FactoryPriceCny).HasPrecision(18, 2);
            e.Property(x => x.DomesticCnShipCny).HasPrecision(18, 2);
            e.Property(x => x.LocalWholesaleVnd).HasPrecision(18, 2);
            e.Property(x => x.WeightKg).HasPrecision(10, 3);
            e.Property(x => x.MarketPriceTikTokVn).HasPrecision(18, 2);
            e.Property(x => x.TargetSalePriceVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<MarketScanLog>(e =>
        {
            e.ToTable("MarketScanLogs");
            e.HasIndex(x => x.ScannedAtUtc);
            e.Property(x => x.CnyRateUsed).HasPrecision(18, 2);
            e.Property(x => x.UsdRateUsed).HasPrecision(18, 2);
            e.Property(x => x.AvgWinnerMarginPct).HasPrecision(8, 2);
        });

        modelBuilder.Entity<MarketTrendAlert>(e =>
        {
            e.ToTable("MarketTrendAlerts");
            e.HasIndex(x => x.PublishedAtUtc);
            e.HasIndex(x => x.SignalCategory);
        });

        modelBuilder.Entity<DropshipWorkflow>(e =>
        {
            e.ToTable("DropshipWorkflows");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.IsActive);
        });

        modelBuilder.Entity<DropshipWorkflowRunLog>(e =>
        {
            e.ToTable("DropshipWorkflowRunLogs");
            e.HasIndex(x => x.WorkflowId);
            e.HasIndex(x => x.ExecutedAtUtc);
            e.Property(x => x.EstimatedRevenueVnd).HasPrecision(18, 2);
            e.Property(x => x.EstimatedNetProfitVnd).HasPrecision(18, 2);
            e.Property(x => x.EstimatedTaxOrSavingsVnd).HasPrecision(18, 2);
            e.Property(x => x.PoBudgetVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<DropshipOrder>(e =>
        {
            e.ToTable("DropshipOrders");
            e.HasIndex(x => x.OrderCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Channel);
            e.HasIndex(x => x.RiskLevel);
            e.Property(x => x.UnitSalePriceVnd).HasPrecision(18, 2);
            e.Property(x => x.TotalValueVnd).HasPrecision(18, 2);
            e.Property(x => x.LandedCostTotalVnd).HasPrecision(18, 2);
            e.Property(x => x.PlatformAndShipCostVnd).HasPrecision(18, 2);
            e.Property(x => x.NetProfitVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<KocCampaign>(e =>
        {
            e.ToTable("KocCampaigns");
            e.HasIndex(x => x.CampaignCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.Property(x => x.BookingFeeVnd).HasPrecision(18, 2);
            e.Property(x => x.SampleCostVnd).HasPrecision(18, 2);
            e.Property(x => x.CommissionPct).HasPrecision(6, 2);
            e.Property(x => x.GmvVnd).HasPrecision(18, 2);
            e.Property(x => x.CommissionVnd).HasPrecision(18, 2);
            e.Property(x => x.RoiPct).HasPrecision(10, 2);
            e.Property(x => x.AffiliateTax7PctVnd).HasPrecision(18, 2);
            e.Property(x => x.BookingPit10PctVnd).HasPrecision(18, 2);
            e.Property(x => x.NetPayoutToKocVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<AfterSalesTicket>(e =>
        {
            e.ToTable("AfterSalesTickets");
            e.HasIndex(x => x.TicketCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.SkuCode);
            e.Property(x => x.RefundOrClaimVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ShipmentBatch>(e =>
        {
            e.ToTable("ShipmentBatches");
            e.HasIndex(x => x.BatchCode).IsUnique();
            e.HasIndex(x => x.SkuCode);
            e.HasIndex(x => x.CurrentStage);
            e.Property(x => x.FactoryUnitPriceCny).HasPrecision(18, 2);
            e.Property(x => x.CnyRate).HasPrecision(18, 2);
            e.Property(x => x.DomesticCnFreightVnd).HasPrecision(18, 2);
            e.Property(x => x.InternationalFreightVnd).HasPrecision(18, 2);
            e.Property(x => x.CustomsBrokerFeeVnd).HasPrecision(18, 2);
            e.Property(x => x.ImportDutyRatePct).HasPrecision(8, 2);
            e.Property(x => x.ImportVatRatePct).HasPrecision(8, 2);
            e.Property(x => x.ExpectedUnitSalePriceVnd).HasPrecision(18, 2);
            e.Property(x => x.PlatformFeePct).HasPrecision(8, 2);
            e.Property(x => x.AdsBudgetVnd).HasPrecision(18, 2);
            e.Property(x => x.ReturnRatePct).HasPrecision(8, 2);
        });

        modelBuilder.Entity<ShipmentExpenseItem>(e =>
        {
            e.ToTable("ShipmentExpenseItems");
            e.HasIndex(x => x.BatchId);
            e.Property(x => x.AmountVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<WarehouseMovementLog>(e =>
        {
            e.ToTable("WarehouseMovementLogs");
            e.HasIndex(x => x.BatchId);
            e.HasIndex(x => x.MovedAtUtc);
        });

        modelBuilder.Entity<MasterProduct>(e =>
        {
            e.ToTable("MasterProducts");
            e.HasIndex(x => x.SkuCode).IsUnique();
            e.HasIndex(x => x.CategoryCode);
            e.Property(x => x.WeightKg).HasPrecision(10, 3);
            e.Property(x => x.BaseCostVnd).HasPrecision(18, 2);
            e.Property(x => x.WholesaleCostVnd).HasPrecision(18, 2);
            e.Property(x => x.RetailPriceVnd).HasPrecision(18, 2);
            e.Property(x => x.MinMarginPct).HasPrecision(6, 2);
        });

        modelBuilder.Entity<MediaAsset>(e =>
        {
            e.ToTable("MediaAssets");
            e.HasIndex(x => new { x.OwnerType, x.OwnerId });
        });

        modelBuilder.Entity<MasterCategory>(e =>
        {
            e.ToTable("MasterCategories");
            e.HasIndex(x => x.CategoryCode).IsUnique();
            e.Property(x => x.TikTokFeePct).HasPrecision(6, 2);
            e.Property(x => x.ShopeeFeePct).HasPrecision(6, 2);
            e.Property(x => x.LazadaFeePct).HasPrecision(6, 2);
            e.Property(x => x.VatRatePct).HasPrecision(6, 2);
            e.Property(x => x.DefaultCodReturnPct).HasPrecision(6, 2);
            e.Property(x => x.MinSafeMarginPct).HasPrecision(6, 2);
        });

        modelBuilder.Entity<MasterSupplier>(e =>
        {
            e.ToTable("MasterSuppliers");
            e.HasIndex(x => x.SupplierCode).IsUnique();
            e.HasIndex(x => x.Platform);
            e.Property(x => x.Rating).HasPrecision(4, 2);
            e.Property(x => x.RepeatBuyerPct).HasPrecision(6, 2);
            e.Property(x => x.DefectRatePct).HasPrecision(6, 2);
        });

        modelBuilder.Entity<MasterWarehouse>(e =>
        {
            e.ToTable("MasterWarehouses");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Type);
            e.Property(x => x.FreightRatePerKgVnd).HasPrecision(18, 2);
            e.Property(x => x.BaseDomesticFeeVnd).HasPrecision(18, 2);
            e.Property(x => x.ReturnFeeVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<MasterSalesChannel>(e =>
        {
            e.ToTable("MasterSalesChannels");
            e.HasIndex(x => x.ChannelCode).IsUnique();
            e.Property(x => x.CommissionPct).HasPrecision(6, 2);
            e.Property(x => x.PaymentFeePct).HasPrecision(6, 2);
            e.Property(x => x.FreeshipXtraPct).HasPrecision(6, 2);
            e.Property(x => x.VoucherSubsidyPct).HasPrecision(6, 2);
        });

        modelBuilder.Entity<MasterCustomer>(e =>
        {
            e.ToTable("MasterCustomers");
            e.HasIndex(x => x.CustomerCode).IsUnique();
            e.HasIndex(x => x.IsBlacklisted);
            e.Property(x => x.TotalSpentVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<MasterKocCreator>(e =>
        {
            e.ToTable("MasterKocCreators");
            e.HasIndex(x => x.CreatorCode).IsUnique();
            e.Property(x => x.CommissionPct).HasPrecision(6, 2);
            e.Property(x => x.PitTaxPct).HasPrecision(6, 2);
            e.Property(x => x.BookingFeeVnd).HasPrecision(18, 2);
            e.Property(x => x.AvgRoas).HasPrecision(8, 2);
        });

        modelBuilder.Entity<MasterPriceCombo>(e =>
        {
            e.ToTable("MasterPriceCombos");
            e.HasIndex(x => x.PriceCode).IsUnique();
            e.Property(x => x.BaseCostVnd).HasPrecision(18, 2);
            e.Property(x => x.SalePriceVnd).HasPrecision(18, 2);
            e.Property(x => x.GrossMarginPct).HasPrecision(6, 2);
        });

        modelBuilder.Entity<MasterTaxFxRule>(e =>
        {
            e.ToTable("MasterTaxFxRules");
            e.HasIndex(x => x.RuleCode).IsUnique();
            e.Property(x => x.CnyVndRate).HasPrecision(18, 2);
            e.Property(x => x.VatPct).HasPrecision(6, 2);
            e.Property(x => x.PitOrCitPct).HasPrecision(6, 2);
            e.Property(x => x.DefaultAdsPct).HasPrecision(6, 2);
            e.Property(x => x.PackagingCostVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<MasterReturnSlaTemplate>(e =>
        {
            e.ToTable("MasterReturnSlaTemplates");
            e.HasIndex(x => x.TemplateCode).IsUnique();
            e.HasIndex(x => x.Category);
        });

        // Wave 3
        modelBuilder.Entity<OrderLine>(e =>
        {
            e.ToTable("OrderLines");
            e.HasIndex(x => x.OrderCode);
            e.HasIndex(x => x.SkuCode);
            e.Property(x => x.UnitSalePriceVnd).HasPrecision(18, 2);
            e.Property(x => x.UnitLandedCostVnd).HasPrecision(18, 2);
            e.Property(x => x.LineTotalVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<OrderStateHistory>(e =>
        {
            e.ToTable("OrderStateHistories");
            e.HasIndex(x => x.OrderCode);
            e.HasIndex(x => x.ChangedAtUtc);
        });

        modelBuilder.Entity<CodRescueTask>(e =>
        {
            e.ToTable("CodRescueTasks");
            e.HasIndex(x => x.OrderCode).IsUnique();
            e.HasIndex(x => x.OrderState);
            e.HasIndex(x => x.RescueStatus);
            e.Property(x => x.TotalValueVnd).HasPrecision(18, 2);
            e.Property(x => x.VietQrDepositAmountVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("PurchaseOrders");
            e.HasIndex(x => x.PoCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.Property(x => x.UnitPriceCny).HasPrecision(18, 2);
            e.Property(x => x.SpotRateVnd).HasPrecision(18, 2);
            e.Property(x => x.LockedRateVnd).HasPrecision(18, 2);
            e.Property(x => x.TotalCny).HasPrecision(18, 2);
            e.Property(x => x.ForecastLandedCostVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<RmbPaymentLedger>(e =>
        {
            e.ToTable("RmbPaymentLedgers");
            e.HasIndex(x => x.PoCode);
            e.Property(x => x.AmountCny).HasPrecision(18, 2);
            e.Property(x => x.SpotRateVnd).HasPrecision(18, 2);
            e.Property(x => x.LockedRateVnd).HasPrecision(18, 2);
            e.Property(x => x.ServiceFeeVnd).HasPrecision(18, 2);
            e.Property(x => x.FxVarianceVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ConsolidationParcel>(e =>
        {
            e.ToTable("ConsolidationParcels");
            e.HasIndex(x => x.ParcelCode).IsUnique();
            e.HasIndex(x => x.PoCode);
            e.Property(x => x.ActualWeightKg).HasPrecision(10, 3);
            e.Property(x => x.LengthCm).HasPrecision(10, 2);
            e.Property(x => x.WidthCm).HasPrecision(10, 2);
            e.Property(x => x.HeightCm).HasPrecision(10, 2);
            e.Property(x => x.VolumetricWeightKg).HasPrecision(10, 3);
            e.Property(x => x.ChargeableWeightKg).HasPrecision(10, 3);
            e.Property(x => x.TotalIntlFreightVnd).HasPrecision(18, 2);
            e.Property(x => x.AllocatedUnitLandedCostVnd).HasPrecision(18, 2);
            e.Property(x => x.ForecastUnitLandedCostVnd).HasPrecision(18, 2);
            e.Property(x => x.VariancePct).HasPrecision(8, 2);
        });

        modelBuilder.Entity<PickingWave>(e =>
        {
            e.ToTable("PickingWaves");
            e.HasIndex(x => x.WaveCode).IsUnique();
            e.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<ReturnQcInspection>(e =>
        {
            e.ToTable("ReturnQcInspections");
            e.HasIndex(x => x.ReturnCode).IsUnique();
            e.HasIndex(x => x.QcGrade);
            e.Property(x => x.UnitCostVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<RmaCase>(e =>
        {
            e.ToTable("RmaCases");
            e.HasIndex(x => x.RmaCode).IsUnique();
            e.HasIndex(x => x.State);
            e.Property(x => x.RefundAmountVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SupplierDebitNote>(e =>
        {
            e.ToTable("SupplierDebitNotes");
            e.HasIndex(x => x.DebitNoteCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.Property(x => x.ClaimAmountCny).HasPrecision(18, 2);
            e.Property(x => x.ClaimAmountVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<WarrantyQrRecord>(e =>
        {
            e.ToTable("WarrantyQrRecords");
            e.HasIndex(x => x.QrCode).IsUnique();
            e.HasIndex(x => x.BatchCode);
            e.HasIndex(x => x.SkuCode);
        });

        // Wave 4
        modelBuilder.Entity<ChannelListing>(e =>
        {
            e.ToTable("ChannelListings");
            e.HasIndex(x => x.ListingCode).IsUnique();
            e.HasIndex(x => x.SkuCode);
            e.HasIndex(x => x.GuardZone);
            e.Property(x => x.SalePriceVnd).HasPrecision(18, 2);
            e.Property(x => x.LandedCostVnd).HasPrecision(18, 2);
            e.Property(x => x.PlatformFeePct).HasPrecision(6, 2);
            e.Property(x => x.AdsCpaVnd).HasPrecision(18, 2);
            e.Property(x => x.ProjectedNetProfitVnd).HasPrecision(18, 2);
            e.Property(x => x.ProjectedNetMarginPct).HasPrecision(8, 2);
        });

        modelBuilder.Entity<MarginGuardAlert>(e =>
        {
            e.ToTable("MarginGuardAlerts");
            e.HasIndex(x => x.ListingCode);
            e.HasIndex(x => x.Severity);
            e.Property(x => x.CurrentMarginPct).HasPrecision(8, 2);
            e.Property(x => x.CurrentProfitVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SettlementBatch>(e =>
        {
            e.ToTable("SettlementBatches");
            e.HasIndex(x => x.BatchCode).IsUnique();
            e.HasIndex(x => x.ReconcileStatus);
            e.Property(x => x.ExpectedNetPayoutVnd).HasPrecision(18, 2);
            e.Property(x => x.PlatformSettledVnd).HasPrecision(18, 2);
            e.Property(x => x.BankCreditedVnd).HasPrecision(18, 2);
            e.Property(x => x.DiscrepancyVnd).HasPrecision(18, 2);
            e.Property(x => x.ExpectedWeightKg).HasPrecision(10, 3);
            e.Property(x => x.BilledWeightKg).HasPrecision(10, 3);
            e.Property(x => x.WeightPenaltyVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<CarrierDisputeTicket>(e =>
        {
            e.ToTable("CarrierDisputeTickets");
            e.HasIndex(x => x.DisputeCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.Property(x => x.ClaimAmountVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<EInvoiceDocument>(e =>
        {
            e.ToTable("EInvoiceDocuments");
            e.HasIndex(x => x.InvoiceNo).IsUnique();
            e.HasIndex(x => x.OrderCode);
            e.HasIndex(x => x.Status);
            e.Property(x => x.TotalPreTaxVnd).HasPrecision(18, 2);
            e.Property(x => x.VatRatePct).HasPrecision(6, 2);
            e.Property(x => x.VatAmountVnd).HasPrecision(18, 2);
            e.Property(x => x.TotalAmountVnd).HasPrecision(18, 2);
        });

        // Wave 5
        modelBuilder.Entity<WorkspaceOnboarding>(e =>
        {
            e.ToTable("WorkspaceOnboardings");
            e.HasIndex(x => x.WorkspaceCode).IsUnique();
        });

        modelBuilder.Entity<ShopRoleMember>(e =>
        {
            e.ToTable("ShopRoleMembers");
            e.HasIndex(x => x.MemberCode).IsUnique();
            e.HasIndex(x => x.RoleCode);
            e.Property(x => x.ApprovalLimitVnd).HasPrecision(18, 2);
        });

        modelBuilder.Entity<WorkspaceAuditLog>(e =>
        {
            e.ToTable("WorkspaceAuditLogs");
            e.HasIndex(x => x.CreatedAtUtc);
            e.HasIndex(x => x.ActionType);
        });

        modelBuilder.Entity<AutomationRule>(e =>
        {
            e.ToTable("AutomationRules");
            e.HasIndex(x => x.RuleCode).IsUnique();
            e.HasIndex(x => x.IsEnabled);
        });

        modelBuilder.Entity<ExceptionInboxItem>(e =>
        {
            e.ToTable("ExceptionInboxItems");
            e.HasIndex(x => x.AlertCode).IsUnique();
            e.HasIndex(x => x.Severity);
            e.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<OrgPaymentSetting>(e =>
        {
            e.ToTable("OrgPaymentSettings");
            e.HasIndex(x => x.IsActive);
        });

        modelBuilder.Entity<RenderedVideoAsset>(e =>
        {
            e.ToTable("RenderedVideoAssets");
            e.HasIndex(x => x.VideoCode).IsUnique();
            e.HasIndex(x => x.SkuCode);
            e.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<ReportPulseSubscription>(e =>
        {
            e.ToTable("ReportPulseSubscriptions");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.IsEnabled);
            e.HasIndex(x => x.NextRunAtUtc);
        });

        modelBuilder.Entity<ThresholdAlertRule>(e =>
        {
            e.ToTable("ThresholdAlertRules");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.MetricType);
            e.HasIndex(x => x.IsEnabled);
            e.Property(x => x.ThresholdValue).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ThresholdAlertEvent>(e =>
        {
            e.ToTable("ThresholdAlertEvents");
            e.HasIndex(x => x.EventCode).IsUnique();
            e.HasIndex(x => x.RuleId);
            e.HasIndex(x => x.MetricType);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.TriggeredAtUtc);
            e.Property(x => x.ActualValue).HasPrecision(18, 2);
            e.Property(x => x.ThresholdValue).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SavedBiView>(e =>
        {
            e.ToTable("SavedBiViews");
            e.HasIndex(x => x.ViewCode).IsUnique();
            e.HasIndex(x => x.ScreenKey);
            e.HasIndex(x => x.IsPinned);
        });

        modelBuilder.Entity<SharedSnapshot>(e =>
        {
            e.ToTable("SharedSnapshots");
            e.HasIndex(x => x.SnapshotCode).IsUnique();
            e.HasIndex(x => x.ExpiresAtUtc);
        });
    }
}

internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            v => v.Kind == DateTimeKind.Utc ? v : DateTime.SpecifyKind(v, DateTimeKind.Utc),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}

internal sealed class NullableUtcDateTimeConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeConverter()
        : base(
            v => v.HasValue
                ? (v.Value.Kind == DateTimeKind.Utc ? v.Value : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc))
                : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
    {
    }
}
