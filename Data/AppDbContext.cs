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
    public DbSet<MasterCategory> MasterCategories => Set<MasterCategory>();
    public DbSet<MasterSupplier> MasterSuppliers => Set<MasterSupplier>();
    public DbSet<MasterWarehouse> MasterWarehouses => Set<MasterWarehouse>();
    public DbSet<MasterSalesChannel> MasterSalesChannels => Set<MasterSalesChannel>();
    public DbSet<MasterCustomer> MasterCustomers => Set<MasterCustomer>();
    public DbSet<MasterKocCreator> MasterKocCreators => Set<MasterKocCreator>();
    public DbSet<MasterPriceCombo> MasterPriceCombos => Set<MasterPriceCombo>();
    public DbSet<MasterTaxFxRule> MasterTaxFxRules => Set<MasterTaxFxRule>();
    public DbSet<MasterReturnSlaTemplate> MasterReturnSlaTemplates => Set<MasterReturnSlaTemplate>();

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
