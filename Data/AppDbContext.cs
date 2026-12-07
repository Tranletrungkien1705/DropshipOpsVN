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
