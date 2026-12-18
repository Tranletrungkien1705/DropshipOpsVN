using System.Text;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Data;

/// <summary>
/// Tiện ích cấu hình kết nối, tìm kiếm không phân biệt hoa thường và tạo lược đồ idempotent
/// cho cả Neon PostgreSQL (schema dropshipops) và SQLite (dropshipops.db).
/// </summary>
public static class DbUtil
{
    public static bool IsPostgres(string? rawConnection)
    {
        if (string.IsNullOrWhiteSpace(rawConnection)) return false;
        var raw = rawConnection.Trim();
        return raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
               || raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
               || (raw.Contains("Host=", StringComparison.OrdinalIgnoreCase)
                   && raw.Contains("Database=", StringComparison.OrdinalIgnoreCase));
    }

    public static (bool UsePostgres, string ConnectionString) ResolveConnection(IConfiguration configuration)
    {
        static string? FirstNonBlank(params string?[] candidates) =>
            candidates.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();

        var raw = FirstNonBlank(
            Environment.GetEnvironmentVariable("DATABASE_URL"),
            Environment.GetEnvironmentVariable("CONNECTION_STRING"),
            configuration.GetConnectionString("DefaultConnection"))
            ?? "Data Source=data/dropshipops.db";

        if (raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return (true, ConvertPostgresUriToNpgsql(raw));
        }

        if (IsPostgres(raw))
        {
            return (true, raw);
        }

        return (false, raw);
    }

    public static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
    {
        var (usePostgres, connStr) = ResolveConnection(configuration);

        services.AddDbContext<AppDbContext>(options =>
        {
            if (usePostgres)
            {
                options.UseNpgsql(connStr, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "dropshipops");
                    npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
                    npgsql.CommandTimeout(30);
                });
            }
            else
            {
                var builderSqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connStr);
                if (!string.IsNullOrWhiteSpace(builderSqlite.DataSource) && builderSqlite.DataSource != ":memory:")
                {
                    var dir = Path.GetDirectoryName(Path.GetFullPath(builderSqlite.DataSource));
                    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                }
                options.UseSqlite(connStr);
            }
        });
    }

    /// <summary>
    /// Bảo đảm toàn bộ bảng và chỉ mục tồn tại an toàn (idempotent) trên cả PostgreSQL (schema dropshipops) và SQLite.
    /// </summary>
    public static async Task EnsureDatabaseReadyAsync(AppDbContext db, ILogger logger)
    {
        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS \"dropshipops\";");
        }

        await db.Database.EnsureCreatedAsync();

        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        if (db.Database.IsSqlite())
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
            await db.Database.ExecuteSqlRawAsync("PRAGMA synchronous=NORMAL;");

            await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS ""SupplierOffers"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SupplierOffers"" PRIMARY KEY AUTOINCREMENT,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL,
    ""SubNiche"" TEXT NOT NULL DEFAULT '',
    ""SourcePlatform"" TEXT NOT NULL,
    ""SupplierName"" TEXT NOT NULL,
    ""SupplierRegion"" TEXT NOT NULL DEFAULT '',
    ""BadgeTier"" TEXT NOT NULL DEFAULT '',
    ""TrustScore"" NUMERIC NOT NULL DEFAULT 4.8,
    ""YearsInBusiness"" INTEGER NOT NULL DEFAULT 4,
    ""RepeatBuyerRatePct"" NUMERIC NOT NULL DEFAULT 30,
    ""Moq"" INTEGER NOT NULL DEFAULT 2,
    ""FactoryPriceCny"" NUMERIC NOT NULL DEFAULT 0,
    ""DomesticCnShipCny"" NUMERIC NOT NULL DEFAULT 0,
    ""LocalWholesaleVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""WeightKg"" NUMERIC NOT NULL DEFAULT 0.35,
    ""MarketPriceTikTokVn"" NUMERIC NOT NULL DEFAULT 0,
    ""TargetSalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""SearchKeywordCn"" TEXT NOT NULL DEFAULT '',
    ""SourceUrl"" TEXT NOT NULL DEFAULT '',
    ""TikTokBenchmarkUrl"" TEXT NOT NULL DEFAULT '',
    ""CostDownStrategy"" TEXT NOT NULL DEFAULT '',
    ""ComboIdea"" TEXT NOT NULL DEFAULT '',
    ""IsRedOceanTrap"" INTEGER NOT NULL DEFAULT 0,
    ""Notes"" TEXT NOT NULL DEFAULT '',
    ""UpdatedAt"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SupplierOffers_SkuCode"" ON ""SupplierOffers"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_SupplierOffers_Category"" ON ""SupplierOffers"" (""Category"");
CREATE INDEX IF NOT EXISTS ""IX_SupplierOffers_SourcePlatform"" ON ""SupplierOffers"" (""SourcePlatform"");

CREATE TABLE IF NOT EXISTS ""MarketScanLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MarketScanLogs"" PRIMARY KEY AUTOINCREMENT,
    ""TriggerSource"" TEXT NOT NULL,
    ""CnyRateUsed"" NUMERIC NOT NULL DEFAULT 3550,
    ""UsdRateUsed"" NUMERIC NOT NULL DEFAULT 25450,
    ""TotalSkusScanned"" INTEGER NOT NULL DEFAULT 0,
    ""WinnerCount"" INTEGER NOT NULL DEFAULT 0,
    ""TrapCount"" INTEGER NOT NULL DEFAULT 0,
    ""TrendSignalsFound"" INTEGER NOT NULL DEFAULT 0,
    ""AvgWinnerMarginPct"" NUMERIC NOT NULL DEFAULT 0,
    ""TopOpportunitySku"" TEXT NOT NULL DEFAULT '',
    ""TopOpportunitySummary"" TEXT NOT NULL DEFAULT '',
    ""HighlightsJson"" TEXT NOT NULL DEFAULT '[]',
    ""Status"" TEXT NOT NULL DEFAULT 'Success',
    ""DurationMs"" INTEGER NOT NULL DEFAULT 0,
    ""ScannedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_MarketScanLogs_ScannedAtUtc"" ON ""MarketScanLogs"" (""ScannedAtUtc"");

CREATE TABLE IF NOT EXISTS ""MarketTrendAlerts"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MarketTrendAlerts"" PRIMARY KEY AUTOINCREMENT,
    ""Title"" TEXT NOT NULL,
    ""SourceName"" TEXT NOT NULL,
    ""ArticleUrl"" TEXT NOT NULL,
    ""SignalCategory"" TEXT NOT NULL DEFAULT 'Thị trường TMĐT',
    ""ImpactLevel"" TEXT NOT NULL DEFAULT 'Trung bình',
    ""ActionHint"" TEXT NOT NULL DEFAULT '',
    ""IsLiveFeed"" INTEGER NOT NULL DEFAULT 0,
    ""PublishedAtUtc"" TEXT NOT NULL,
    ""FetchedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_MarketTrendAlerts_PublishedAtUtc"" ON ""MarketTrendAlerts"" (""PublishedAtUtc"");
CREATE INDEX IF NOT EXISTS ""IX_MarketTrendAlerts_SignalCategory"" ON ""MarketTrendAlerts"" (""SignalCategory"");

CREATE TABLE IF NOT EXISTS ""DropshipWorkflows"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DropshipWorkflows"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL,
    ""Name"" TEXT NOT NULL,
    ""TriggerEvent"" TEXT NOT NULL,
    ""Channel"" TEXT NOT NULL,
    ""TargetSkuCode"" TEXT NOT NULL DEFAULT '',
    ""DefaultMonthlyOrders"" INTEGER NOT NULL DEFAULT 200,
    ""ThresholdRule"" TEXT NOT NULL DEFAULT '',
    ""Description"" TEXT NOT NULL DEFAULT '',
    ""StepsJson"" TEXT NOT NULL DEFAULT '[]',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""TotalRuns"" INTEGER NOT NULL DEFAULT 0,
    ""LastRunAtUtc"" TEXT NULL,
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_DropshipWorkflows_Code"" ON ""DropshipWorkflows"" (""Code"");
CREATE INDEX IF NOT EXISTS ""IX_DropshipWorkflows_IsActive"" ON ""DropshipWorkflows"" (""IsActive"");

CREATE TABLE IF NOT EXISTS ""DropshipWorkflowRunLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DropshipWorkflowRunLogs"" PRIMARY KEY AUTOINCREMENT,
    ""WorkflowId"" INTEGER NOT NULL,
    ""WorkflowCode"" TEXT NOT NULL,
    ""WorkflowName"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL DEFAULT '',
    ""MonthlyOrders"" INTEGER NOT NULL DEFAULT 0,
    ""EstimatedRevenueVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""EstimatedNetProfitVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""EstimatedTaxOrSavingsVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PoBudgetVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""Status"" TEXT NOT NULL DEFAULT 'Success',
    ""Summary"" TEXT NOT NULL DEFAULT '',
    ""StepTraceJson"" TEXT NOT NULL DEFAULT '[]',
    ""DurationMs"" INTEGER NOT NULL DEFAULT 0,
    ""ExecutedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_DropshipWorkflowRunLogs_WorkflowId"" ON ""DropshipWorkflowRunLogs"" (""WorkflowId"");
CREATE INDEX IF NOT EXISTS ""IX_DropshipWorkflowRunLogs_ExecutedAtUtc"" ON ""DropshipWorkflowRunLogs"" (""ExecutedAtUtc"");

CREATE TABLE IF NOT EXISTS ""DropshipOrders"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DropshipOrders"" PRIMARY KEY AUTOINCREMENT,
    ""OrderCode"" TEXT NOT NULL,
    ""Channel"" TEXT NOT NULL,
    ""CustomerName"" TEXT NOT NULL,
    ""MaskedPhone"" TEXT NOT NULL,
    ""Province"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL,
    ""Quantity"" INTEGER NOT NULL DEFAULT 1,
    ""UnitSalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""TotalValueVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""LandedCostTotalVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PlatformAndShipCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""NetProfitVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PaymentMethod"" TEXT NOT NULL DEFAULT 'COD',
    ""PriorReturnCount"" INTEGER NOT NULL DEFAULT 0,
    ""RiskScore"" INTEGER NOT NULL DEFAULT 0,
    ""RiskLevel"" TEXT NOT NULL DEFAULT 'Thấp',
    ""RecommendedAction"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'Mới tạo',
    ""ZnsConfirmed"" INTEGER NOT NULL DEFAULT 0,
    ""CarrierName"" TEXT NOT NULL DEFAULT 'SPX Express',
    ""Notes"" TEXT NOT NULL DEFAULT '',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_DropshipOrders_OrderCode"" ON ""DropshipOrders"" (""OrderCode"");
CREATE INDEX IF NOT EXISTS ""IX_DropshipOrders_Status"" ON ""DropshipOrders"" (""Status"");
CREATE INDEX IF NOT EXISTS ""IX_DropshipOrders_Channel"" ON ""DropshipOrders"" (""Channel"");
CREATE INDEX IF NOT EXISTS ""IX_DropshipOrders_RiskLevel"" ON ""DropshipOrders"" (""RiskLevel"");

CREATE TABLE IF NOT EXISTS ""KocCampaigns"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_KocCampaigns"" PRIMARY KEY AUTOINCREMENT,
    ""CampaignCode"" TEXT NOT NULL,
    ""KocName"" TEXT NOT NULL,
    ""KocHandle"" TEXT NOT NULL,
    ""Platform"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""BookingFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""SampleCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""CommissionPct"" NUMERIC NOT NULL DEFAULT 15,
    ""GmvVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""OrdersGenerated"" INTEGER NOT NULL DEFAULT 0,
    ""CommissionVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""RoiPct"" NUMERIC NOT NULL DEFAULT 0,
    ""AffiliateTax7PctVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""BookingPit10PctVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""NetPayoutToKocVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""Status"" TEXT NOT NULL DEFAULT 'Đã gửi mẫu',
    ""Notes"" TEXT NOT NULL DEFAULT '',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_KocCampaigns_CampaignCode"" ON ""KocCampaigns"" (""CampaignCode"");
CREATE INDEX IF NOT EXISTS ""IX_KocCampaigns_Status"" ON ""KocCampaigns"" (""Status"");

CREATE TABLE IF NOT EXISTS ""AfterSalesTickets"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_AfterSalesTickets"" PRIMARY KEY AUTOINCREMENT,
    ""TicketCode"" TEXT NOT NULL,
    ""OrderCode"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""CustomerName"" TEXT NOT NULL,
    ""IssueType"" TEXT NOT NULL,
    ""MiniStampCode"" TEXT NOT NULL DEFAULT '',
    ""Priority"" TEXT NOT NULL DEFAULT 'Trung bình',
    ""Status"" TEXT NOT NULL DEFAULT 'Mới tiếp nhận',
    ""RefundOrClaimVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""SlaTargetHours"" INTEGER NOT NULL DEFAULT 24,
    ""ResolutionHours"" INTEGER NOT NULL DEFAULT 0,
    ""Description"" TEXT NOT NULL DEFAULT '',
    ""ResolutionNote"" TEXT NOT NULL DEFAULT '',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_AfterSalesTickets_TicketCode"" ON ""AfterSalesTickets"" (""TicketCode"");
CREATE INDEX IF NOT EXISTS ""IX_AfterSalesTickets_Status"" ON ""AfterSalesTickets"" (""Status"");
CREATE INDEX IF NOT EXISTS ""IX_AfterSalesTickets_SkuCode"" ON ""AfterSalesTickets"" (""SkuCode"");

CREATE TABLE IF NOT EXISTS ""ShipmentBatches"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ShipmentBatches"" PRIMARY KEY AUTOINCREMENT,
    ""BatchCode"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL DEFAULT '',
    ""SupplierName"" TEXT NOT NULL DEFAULT '',
    ""HsCode"" TEXT NOT NULL DEFAULT '',
    ""ImportMode"" TEXT NOT NULL DEFAULT 'Chính ngạch C/O Form E',
    ""TaxEntityType"" TEXT NOT NULL DEFAULT 'CORP_SMALL_17',
    ""HasCoFormE"" INTEGER NOT NULL DEFAULT 1,
    ""QuantityOrdered"" INTEGER NOT NULL DEFAULT 0,
    ""QuantityReceived"" INTEGER NOT NULL DEFAULT 0,
    ""QuantitySold"" INTEGER NOT NULL DEFAULT 0,
    ""QuantityDamaged"" INTEGER NOT NULL DEFAULT 0,
    ""FactoryUnitPriceCny"" NUMERIC NOT NULL DEFAULT 0,
    ""CnyRate"" NUMERIC NOT NULL DEFAULT 3550,
    ""DomesticCnFreightVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""InternationalFreightVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""CustomsBrokerFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ImportDutyRatePct"" NUMERIC NOT NULL DEFAULT 10,
    ""ImportVatRatePct"" NUMERIC NOT NULL DEFAULT 8,
    ""ExpectedUnitSalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PlatformFeePct"" NUMERIC NOT NULL DEFAULT 10,
    ""AdsBudgetVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ReturnRatePct"" NUMERIC NOT NULL DEFAULT 8,
    ""CurrentStage"" INTEGER NOT NULL DEFAULT 1,
    ""OriginHubName"" TEXT NOT NULL DEFAULT '',
    ""OriginLat"" REAL NOT NULL DEFAULT 0,
    ""OriginLng"" REAL NOT NULL DEFAULT 0,
    ""BorderGateName"" TEXT NOT NULL DEFAULT '',
    ""BorderLat"" REAL NOT NULL DEFAULT 0,
    ""BorderLng"" REAL NOT NULL DEFAULT 0,
    ""CurrentLocationName"" TEXT NOT NULL DEFAULT '',
    ""CurrentLat"" REAL NOT NULL DEFAULT 0,
    ""CurrentLng"" REAL NOT NULL DEFAULT 0,
    ""DestinationWarehouse"" TEXT NOT NULL DEFAULT '',
    ""DestLat"" REAL NOT NULL DEFAULT 0,
    ""DestLng"" REAL NOT NULL DEFAULT 0,
    ""CarrierName"" TEXT NOT NULL DEFAULT '',
    ""TrackingCode"" TEXT NOT NULL DEFAULT '',
    ""CustomsDeclarationNo"" TEXT NOT NULL DEFAULT '',
    ""MiniStampBatchCode"" TEXT NOT NULL DEFAULT '',
    ""MiniStampQuantity"" INTEGER NOT NULL DEFAULT 0,
    ""MiniStampVerifyUrl"" TEXT NOT NULL DEFAULT '',
    ""InvoiceNumber"" TEXT NOT NULL DEFAULT '',
    ""InvoiceStatus"" TEXT NOT NULL DEFAULT 'Chưa phát hành',
    ""OrderDateUtc"" TEXT NOT NULL,
    ""CustomsDeadlineUtc"" TEXT NOT NULL,
    ""WarehouseDeadlineUtc"" TEXT NOT NULL,
    ""TargetSelloutDeadlineUtc"" TEXT NOT NULL,
    ""Notes"" TEXT NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ShipmentBatches_BatchCode"" ON ""ShipmentBatches"" (""BatchCode"");
CREATE INDEX IF NOT EXISTS ""IX_ShipmentBatches_SkuCode"" ON ""ShipmentBatches"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_ShipmentBatches_CurrentStage"" ON ""ShipmentBatches"" (""CurrentStage"");

CREATE TABLE IF NOT EXISTS ""ShipmentExpenseItems"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ShipmentExpenseItems"" PRIMARY KEY AUTOINCREMENT,
    ""BatchId"" INTEGER NOT NULL,
    ""ExpenseType"" TEXT NOT NULL,
    ""Description"" TEXT NOT NULL DEFAULT '',
    ""AmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""HasVatInvoice"" INTEGER NOT NULL DEFAULT 1,
    ""IncurredAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_ShipmentExpenseItems_BatchId"" ON ""ShipmentExpenseItems"" (""BatchId"");

CREATE TABLE IF NOT EXISTS ""WarehouseMovementLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WarehouseMovementLogs"" PRIMARY KEY AUTOINCREMENT,
    ""BatchId"" INTEGER NOT NULL,
    ""MovementType"" TEXT NOT NULL,
    ""WarehouseName"" TEXT NOT NULL,
    ""Quantity"" INTEGER NOT NULL DEFAULT 0,
    ""ReferenceCode"" TEXT NOT NULL DEFAULT '',
    ""Note"" TEXT NOT NULL DEFAULT '',
    ""MovedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_WarehouseMovementLogs_BatchId"" ON ""WarehouseMovementLogs"" (""BatchId"");
CREATE INDEX IF NOT EXISTS ""IX_WarehouseMovementLogs_MovedAtUtc"" ON ""WarehouseMovementLogs"" (""MovedAtUtc"");

CREATE TABLE IF NOT EXISTS ""MasterProducts"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterProducts"" PRIMARY KEY AUTOINCREMENT,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL,
    ""VariantName"" TEXT NOT NULL DEFAULT '',
    ""CategoryCode"" TEXT NOT NULL,
    ""SupplierCode"" TEXT NOT NULL DEFAULT '',
    ""Barcode"" TEXT NOT NULL DEFAULT '',
    ""WeightKg"" NUMERIC NOT NULL DEFAULT 0.35,
    ""DimensionsCm"" TEXT NOT NULL DEFAULT '20x15x8',
    ""HsCode"" TEXT NOT NULL DEFAULT '',
    ""BaseCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""WholesaleCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""RetailPriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""MinMarginPct"" NUMERIC NOT NULL DEFAULT 15,
    ""SubLabelStatus"" TEXT NOT NULL DEFAULT 'Đạt chuẩn NĐ 43',
    ""ImageUrl"" TEXT NOT NULL DEFAULT '',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterProducts_SkuCode"" ON ""MasterProducts"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_MasterProducts_CategoryCode"" ON ""MasterProducts"" (""CategoryCode"");

CREATE TABLE IF NOT EXISTS ""MasterCategories"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterCategories"" PRIMARY KEY AUTOINCREMENT,
    ""CategoryCode"" TEXT NOT NULL,
    ""CategoryName"" TEXT NOT NULL,
    ""TikTokFeePct"" NUMERIC NOT NULL DEFAULT 0,
    ""ShopeeFeePct"" NUMERIC NOT NULL DEFAULT 0,
    ""LazadaFeePct"" NUMERIC NOT NULL DEFAULT 0,
    ""VatRatePct"" NUMERIC NOT NULL DEFAULT 8,
    ""DefaultCodReturnPct"" NUMERIC NOT NULL DEFAULT 12,
    ""MinSafeMarginPct"" NUMERIC NOT NULL DEFAULT 15,
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterCategories_CategoryCode"" ON ""MasterCategories"" (""CategoryCode"");

CREATE TABLE IF NOT EXISTS ""MasterSuppliers"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterSuppliers"" PRIMARY KEY AUTOINCREMENT,
    ""SupplierCode"" TEXT NOT NULL,
    ""SupplierName"" TEXT NOT NULL,
    ""Platform"" TEXT NOT NULL DEFAULT '1688',
    ""ClusterRegion"" TEXT NOT NULL DEFAULT '',
    ""Badge"" TEXT NOT NULL DEFAULT '',
    ""Rating"" NUMERIC NOT NULL DEFAULT 4.8,
    ""YearsActive"" INTEGER NOT NULL DEFAULT 5,
    ""RepeatBuyerPct"" NUMERIC NOT NULL DEFAULT 32,
    ""MoqUnits"" INTEGER NOT NULL DEFAULT 5,
    ""LeadTimeDays"" INTEGER NOT NULL DEFAULT 7,
    ""DefectRatePct"" NUMERIC NOT NULL DEFAULT 1.2,
    ""ContactChannel"" TEXT NOT NULL DEFAULT '',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterSuppliers_SupplierCode"" ON ""MasterSuppliers"" (""SupplierCode"");
CREATE INDEX IF NOT EXISTS ""IX_MasterSuppliers_Platform"" ON ""MasterSuppliers"" (""Platform"");

CREATE TABLE IF NOT EXISTS ""MasterWarehouses"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterWarehouses"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL,
    ""Name"" TEXT NOT NULL,
    ""Type"" TEXT NOT NULL DEFAULT 'Kho VN',
    ""Location"" TEXT NOT NULL DEFAULT '',
    ""FreightRatePerKgVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""BaseDomesticFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ReturnFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""AvgTransitDays"" INTEGER NOT NULL DEFAULT 3,
    ""CapacityUnits"" INTEGER NOT NULL DEFAULT 10000,
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterWarehouses_Code"" ON ""MasterWarehouses"" (""Code"");
CREATE INDEX IF NOT EXISTS ""IX_MasterWarehouses_Type"" ON ""MasterWarehouses"" (""Type"");

CREATE TABLE IF NOT EXISTS ""MasterSalesChannels"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterSalesChannels"" PRIMARY KEY AUTOINCREMENT,
    ""ChannelCode"" TEXT NOT NULL,
    ""ChannelName"" TEXT NOT NULL,
    ""Platform"" TEXT NOT NULL DEFAULT 'TikTok Shop',
    ""StoreHandle"" TEXT NOT NULL DEFAULT '',
    ""CommissionPct"" NUMERIC NOT NULL DEFAULT 0,
    ""PaymentFeePct"" NUMERIC NOT NULL DEFAULT 0,
    ""FreeshipXtraPct"" NUMERIC NOT NULL DEFAULT 0,
    ""VoucherSubsidyPct"" NUMERIC NOT NULL DEFAULT 0,
    ""SettlementDays"" INTEGER NOT NULL DEFAULT 7,
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterSalesChannels_ChannelCode"" ON ""MasterSalesChannels"" (""ChannelCode"");

CREATE TABLE IF NOT EXISTS ""MasterCustomers"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterCustomers"" PRIMARY KEY AUTOINCREMENT,
    ""CustomerCode"" TEXT NOT NULL,
    ""FullName"" TEXT NOT NULL,
    ""Phone"" TEXT NOT NULL,
    ""Province"" TEXT NOT NULL DEFAULT 'TP. Hồ Chí Minh',
    ""CustomerType"" TEXT NOT NULL DEFAULT 'B2C',
    ""TotalOrders"" INTEGER NOT NULL DEFAULT 0,
    ""DeliveredOrders"" INTEGER NOT NULL DEFAULT 0,
    ""ReturnedOrders"" INTEGER NOT NULL DEFAULT 0,
    ""TotalSpentVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""CodRiskScore"" INTEGER NOT NULL DEFAULT 0,
    ""IsBlacklisted"" INTEGER NOT NULL DEFAULT 0,
    ""Notes"" TEXT NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterCustomers_CustomerCode"" ON ""MasterCustomers"" (""CustomerCode"");
CREATE INDEX IF NOT EXISTS ""IX_MasterCustomers_IsBlacklisted"" ON ""MasterCustomers"" (""IsBlacklisted"");

CREATE TABLE IF NOT EXISTS ""MasterKocCreators"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterKocCreators"" PRIMARY KEY AUTOINCREMENT,
    ""CreatorCode"" TEXT NOT NULL,
    ""CreatorName"" TEXT NOT NULL,
    ""ChannelPlatform"" TEXT NOT NULL DEFAULT 'TikTok Shop',
    ""Handle"" TEXT NOT NULL,
    ""FollowersCount"" INTEGER NOT NULL DEFAULT 0,
    ""CommissionPct"" NUMERIC NOT NULL DEFAULT 15,
    ""PitTaxPct"" NUMERIC NOT NULL DEFAULT 7,
    ""BookingFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""AvgRoas"" NUMERIC NOT NULL DEFAULT 4.2,
    ""Status"" TEXT NOT NULL DEFAULT 'Đang hợp tác',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterKocCreators_CreatorCode"" ON ""MasterKocCreators"" (""CreatorCode"");

CREATE TABLE IF NOT EXISTS ""MasterPriceCombos"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterPriceCombos"" PRIMARY KEY AUTOINCREMENT,
    ""PriceCode"" TEXT NOT NULL,
    ""ComboName"" TEXT NOT NULL,
    ""TargetChannel"" TEXT NOT NULL DEFAULT 'TikTok Shop',
    ""SkuComposition"" TEXT NOT NULL DEFAULT '',
    ""BaseCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""SalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""GrossMarginPct"" NUMERIC NOT NULL DEFAULT 0,
    ""PromoType"" TEXT NOT NULL DEFAULT 'Combo tăng AOV',
    ""ValidFrom"" TEXT NOT NULL DEFAULT '2026-01-01',
    ""ValidTo"" TEXT NOT NULL DEFAULT '2026-12-31',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterPriceCombos_PriceCode"" ON ""MasterPriceCombos"" (""PriceCode"");

CREATE TABLE IF NOT EXISTS ""MasterTaxFxRules"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterTaxFxRules"" PRIMARY KEY AUTOINCREMENT,
    ""RuleCode"" TEXT NOT NULL,
    ""RuleName"" TEXT NOT NULL,
    ""RegimeType"" TEXT NOT NULL DEFAULT 'CORP_SMALL_17',
    ""CnyVndRate"" NUMERIC NOT NULL DEFAULT 3550,
    ""VatPct"" NUMERIC NOT NULL DEFAULT 8,
    ""PitOrCitPct"" NUMERIC NOT NULL DEFAULT 17,
    ""DefaultAdsPct"" NUMERIC NOT NULL DEFAULT 14,
    ""PackagingCostVnd"" NUMERIC NOT NULL DEFAULT 3500,
    ""EffectiveYear"" INTEGER NOT NULL DEFAULT 2026,
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterTaxFxRules_RuleCode"" ON ""MasterTaxFxRules"" (""RuleCode"");

CREATE TABLE IF NOT EXISTS ""MasterReturnSlaTemplates"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MasterReturnSlaTemplates"" PRIMARY KEY AUTOINCREMENT,
    ""TemplateCode"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL DEFAULT 'Mẫu ZNS',
    ""Title"" TEXT NOT NULL,
    ""SlaHours"" INTEGER NOT NULL DEFAULT 24,
    ""TriggerEvent"" TEXT NOT NULL DEFAULT '',
    ""ContentPreview"" TEXT NOT NULL DEFAULT '',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MasterReturnSlaTemplates_TemplateCode"" ON ""MasterReturnSlaTemplates"" (""TemplateCode"");
CREATE INDEX IF NOT EXISTS ""IX_MasterReturnSlaTemplates_Category"" ON ""MasterReturnSlaTemplates"" (""Category"");

CREATE TABLE IF NOT EXISTS ""OrderLines"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_OrderLines"" PRIMARY KEY AUTOINCREMENT,
    ""OrderCode"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""IsCombo"" INTEGER NOT NULL DEFAULT 0,
    ""Quantity"" INTEGER NOT NULL DEFAULT 1,
    ""UnitSalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""UnitLandedCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""LineTotalVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ComboBomJson"" TEXT NOT NULL DEFAULT '[]',
    ""SplitGroup"" TEXT NOT NULL DEFAULT 'MAIN',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_OrderLines_OrderCode"" ON ""OrderLines"" (""OrderCode"");
CREATE INDEX IF NOT EXISTS ""IX_OrderLines_SkuCode"" ON ""OrderLines"" (""SkuCode"");

CREATE TABLE IF NOT EXISTS ""OrderStateHistories"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_OrderStateHistories"" PRIMARY KEY AUTOINCREMENT,
    ""OrderCode"" TEXT NOT NULL,
    ""FromState"" TEXT NOT NULL DEFAULT '',
    ""ToState"" TEXT NOT NULL,
    ""ActorRole"" TEXT NOT NULL DEFAULT 'Hệ thống',
    ""Note"" TEXT NOT NULL DEFAULT '',
    ""ChangedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_OrderStateHistories_OrderCode"" ON ""OrderStateHistories"" (""OrderCode"");
CREATE INDEX IF NOT EXISTS ""IX_OrderStateHistories_ChangedAtUtc"" ON ""OrderStateHistories"" (""ChangedAtUtc"");

CREATE TABLE IF NOT EXISTS ""CodRescueTasks"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CodRescueTasks"" PRIMARY KEY AUTOINCREMENT,
    ""OrderCode"" TEXT NOT NULL,
    ""CustomerName"" TEXT NOT NULL DEFAULT '',
    ""MaskedPhone"" TEXT NOT NULL DEFAULT '',
    ""Channel"" TEXT NOT NULL DEFAULT '',
    ""Province"" TEXT NOT NULL DEFAULT '',
    ""TotalValueVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""RiskScore"" INTEGER NOT NULL DEFAULT 0,
    ""OrderState"" TEXT NOT NULL DEFAULT 'Draft',
    ""AttemptCount"" INTEGER NOT NULL DEFAULT 0,
    ""FailureReason"" TEXT NOT NULL DEFAULT '',
    ""VietQrDepositRequired"" INTEGER NOT NULL DEFAULT 0,
    ""VietQrDepositAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""VietQrPayload"" TEXT NOT NULL DEFAULT '',
    ""VietQrPaid"" INTEGER NOT NULL DEFAULT 0,
    ""RescueAction"" TEXT NOT NULL DEFAULT '',
    ""RescueStatus"" TEXT NOT NULL DEFAULT 'OPEN',
    ""SlaDeadlineUtc"" TEXT NOT NULL,
    ""MergedIntoOrderCode"" TEXT NOT NULL DEFAULT '',
    ""ParentSplitOrderCode"" TEXT NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CodRescueTasks_OrderCode"" ON ""CodRescueTasks"" (""OrderCode"");
CREATE INDEX IF NOT EXISTS ""IX_CodRescueTasks_OrderState"" ON ""CodRescueTasks"" (""OrderState"");
CREATE INDEX IF NOT EXISTS ""IX_CodRescueTasks_RescueStatus"" ON ""CodRescueTasks"" (""RescueStatus"");

CREATE TABLE IF NOT EXISTS ""PurchaseOrders"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PurchaseOrders"" PRIMARY KEY AUTOINCREMENT,
    ""PoCode"" TEXT NOT NULL,
    ""SupplierCode"" TEXT NOT NULL DEFAULT '',
    ""SupplierName"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""QuantityOrdered"" INTEGER NOT NULL DEFAULT 0,
    ""UnitPriceCny"" NUMERIC NOT NULL DEFAULT 0,
    ""SpotRateVnd"" NUMERIC NOT NULL DEFAULT 3550,
    ""LockedRateVnd"" NUMERIC NOT NULL DEFAULT 3585,
    ""TotalCny"" NUMERIC NOT NULL DEFAULT 0,
    ""ForecastLandedCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""Status"" TEXT NOT NULL DEFAULT 'Draft',
    ""Order1688Ref"" TEXT NOT NULL DEFAULT '',
    ""ApproverRole"" TEXT NOT NULL DEFAULT 'SOURCING',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PurchaseOrders_PoCode"" ON ""PurchaseOrders"" (""PoCode"");
CREATE INDEX IF NOT EXISTS ""IX_PurchaseOrders_Status"" ON ""PurchaseOrders"" (""Status"");

CREATE TABLE IF NOT EXISTS ""RmbPaymentLedgers"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RmbPaymentLedgers"" PRIMARY KEY AUTOINCREMENT,
    ""PoCode"" TEXT NOT NULL,
    ""TrancheLabel"" TEXT NOT NULL DEFAULT 'Cọc 30%',
    ""PaymentChannel"" TEXT NOT NULL DEFAULT 'Alipay Đại lý',
    ""AmountCny"" NUMERIC NOT NULL DEFAULT 0,
    ""SpotRateVnd"" NUMERIC NOT NULL DEFAULT 3550,
    ""LockedRateVnd"" NUMERIC NOT NULL DEFAULT 3585,
    ""ServiceFeeVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""FxVarianceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PaidAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_RmbPaymentLedgers_PoCode"" ON ""RmbPaymentLedgers"" (""PoCode"");

CREATE TABLE IF NOT EXISTS ""ConsolidationParcels"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ConsolidationParcels"" PRIMARY KEY AUTOINCREMENT,
    ""ParcelCode"" TEXT NOT NULL,
    ""PoCode"" TEXT NOT NULL,
    ""CnWaybillCodes"" TEXT NOT NULL DEFAULT '',
    ""WarehouseHub"" TEXT NOT NULL DEFAULT 'Đông Hưng',
    ""ActualWeightKg"" NUMERIC NOT NULL DEFAULT 0,
    ""LengthCm"" NUMERIC NOT NULL DEFAULT 0,
    ""WidthCm"" NUMERIC NOT NULL DEFAULT 0,
    ""HeightCm"" NUMERIC NOT NULL DEFAULT 0,
    ""VolumetricWeightKg"" NUMERIC NOT NULL DEFAULT 0,
    ""ChargeableWeightKg"" NUMERIC NOT NULL DEFAULT 0,
    ""HasCoFormE"" INTEGER NOT NULL DEFAULT 1,
    ""AllocationMethod"" TEXT NOT NULL DEFAULT 'BY_CHARGEABLE_WEIGHT',
    ""TotalIntlFreightVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""AllocatedUnitLandedCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ForecastUnitLandedCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""VariancePct"" NUMERIC NOT NULL DEFAULT 0,
    ""HasVarianceAlert"" INTEGER NOT NULL DEFAULT 0,
    ""Status"" TEXT NOT NULL DEFAULT 'Đang gom TQ',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ConsolidationParcels_ParcelCode"" ON ""ConsolidationParcels"" (""ParcelCode"");
CREATE INDEX IF NOT EXISTS ""IX_ConsolidationParcels_PoCode"" ON ""ConsolidationParcels"" (""PoCode"");

CREATE TABLE IF NOT EXISTS ""PickingWaves"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PickingWaves"" PRIMARY KEY AUTOINCREMENT,
    ""WaveCode"" TEXT NOT NULL,
    ""CarrierName"" TEXT NOT NULL DEFAULT 'SPX Express',
    ""CutOffSlot"" TEXT NOT NULL DEFAULT '16:00',
    ""OrderCodesCsv"" TEXT NOT NULL DEFAULT '',
    ""TotalOrders"" INTEGER NOT NULL DEFAULT 0,
    ""TotalUnits"" INTEGER NOT NULL DEFAULT 0,
    ""ScannedUnits"" INTEGER NOT NULL DEFAULT 0,
    ""ScanToPackStatus"" TEXT NOT NULL DEFAULT 'PENDING',
    ""LastScannedSku"" TEXT NOT NULL DEFAULT '',
    ""QrSealBatch"" TEXT NOT NULL DEFAULT '',
    ""Nd43SubLabelCount"" INTEGER NOT NULL DEFAULT 0,
    ""Status"" TEXT NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PickingWaves_WaveCode"" ON ""PickingWaves"" (""WaveCode"");
CREATE INDEX IF NOT EXISTS ""IX_PickingWaves_Status"" ON ""PickingWaves"" (""Status"");

CREATE TABLE IF NOT EXISTS ""ReturnQcInspections"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ReturnQcInspections"" PRIMARY KEY AUTOINCREMENT,
    ""ReturnCode"" TEXT NOT NULL,
    ""OrderCode"" TEXT NOT NULL DEFAULT '',
    ""TrackingCode"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""QcGrade"" TEXT NOT NULL DEFAULT 'Grade A',
    ""QcAction"" TEXT NOT NULL DEFAULT 'Nhập lại bán',
    ""SealQrCode"" TEXT NOT NULL DEFAULT '',
    ""UnboxingVideoNote"" TEXT NOT NULL DEFAULT '',
    ""Nd43SubLabelReprint"" INTEGER NOT NULL DEFAULT 0,
    ""Quantity"" INTEGER NOT NULL DEFAULT 1,
    ""UnitCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""DebitNoteCode"" TEXT NOT NULL DEFAULT '',
    ""InspectedBy"" TEXT NOT NULL DEFAULT 'Kho & Đóng gói',
    ""InspectedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ReturnQcInspections_ReturnCode"" ON ""ReturnQcInspections"" (""ReturnCode"");
CREATE INDEX IF NOT EXISTS ""IX_ReturnQcInspections_QcGrade"" ON ""ReturnQcInspections"" (""QcGrade"");

CREATE TABLE IF NOT EXISTS ""RmaCases"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RmaCases"" PRIMARY KEY AUTOINCREMENT,
    ""RmaCode"" TEXT NOT NULL,
    ""OrderCode"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""CustomerName"" TEXT NOT NULL DEFAULT '',
    ""MaskedPhone"" TEXT NOT NULL DEFAULT '',
    ""State"" TEXT NOT NULL DEFAULT 'ReturnRequested',
    ""Reason"" TEXT NOT NULL DEFAULT '',
    ""QcGrade"" TEXT NOT NULL DEFAULT 'Grade B',
    ""ReplacementOrderCode"" TEXT NOT NULL DEFAULT '',
    ""RefundAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""EvidenceUrl"" TEXT NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RmaCases_RmaCode"" ON ""RmaCases"" (""RmaCode"");
CREATE INDEX IF NOT EXISTS ""IX_RmaCases_State"" ON ""RmaCases"" (""State"");

CREATE TABLE IF NOT EXISTS ""SupplierDebitNotes"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SupplierDebitNotes"" PRIMARY KEY AUTOINCREMENT,
    ""DebitNoteCode"" TEXT NOT NULL,
    ""SupplierCode"" TEXT NOT NULL DEFAULT '',
    ""SupplierName"" TEXT NOT NULL DEFAULT '',
    ""RmaCode"" TEXT NOT NULL DEFAULT '',
    ""PoCode"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""DefectQty"" INTEGER NOT NULL DEFAULT 1,
    ""ClaimAmountCny"" NUMERIC NOT NULL DEFAULT 0,
    ""ClaimAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""CnMessageTemplate"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'DRAFT',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SupplierDebitNotes_DebitNoteCode"" ON ""SupplierDebitNotes"" (""DebitNoteCode"");
CREATE INDEX IF NOT EXISTS ""IX_SupplierDebitNotes_Status"" ON ""SupplierDebitNotes"" (""Status"");

CREATE TABLE IF NOT EXISTS ""WarrantyQrRecords"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WarrantyQrRecords"" PRIMARY KEY AUTOINCREMENT,
    ""QrCode"" TEXT NOT NULL,
    ""BatchCode"" TEXT NOT NULL DEFAULT '',
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""HsCode"" TEXT NOT NULL DEFAULT '',
    ""CoFormENo"" TEXT NOT NULL DEFAULT '',
    ""ImporterName"" TEXT NOT NULL DEFAULT '',
    ""WarehouseName"" TEXT NOT NULL DEFAULT '',
    ""ManufacturedDate"" TEXT NOT NULL DEFAULT '2026-09',
    ""WarrantyMonths"" INTEGER NOT NULL DEFAULT 12,
    ""GuideSummary"" TEXT NOT NULL DEFAULT '',
    ""CustomerPhoneMasked"" TEXT NOT NULL DEFAULT '',
    ""ActivatedAtUtc"" TEXT NULL,
    ""ActivationStatus"" TEXT NOT NULL DEFAULT 'ACTIVE_UNCLAIMED'
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WarrantyQrRecords_QrCode"" ON ""WarrantyQrRecords"" (""QrCode"");
CREATE INDEX IF NOT EXISTS ""IX_WarrantyQrRecords_BatchCode"" ON ""WarrantyQrRecords"" (""BatchCode"");
CREATE INDEX IF NOT EXISTS ""IX_WarrantyQrRecords_SkuCode"" ON ""WarrantyQrRecords"" (""SkuCode"");

CREATE TABLE IF NOT EXISTS ""ChannelListings"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChannelListings"" PRIMARY KEY AUTOINCREMENT,
    ""ListingCode"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""ChannelName"" TEXT NOT NULL DEFAULT 'TikTok Shop',
    ""StoreName"" TEXT NOT NULL DEFAULT '',
    ""ChannelTitle"" TEXT NOT NULL DEFAULT '',
    ""AvailableStock"" INTEGER NOT NULL DEFAULT 0,
    ""StockBufferQty"" INTEGER NOT NULL DEFAULT 5,
    ""PushableStock"" INTEGER NOT NULL DEFAULT 0,
    ""SalePriceVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""LandedCostVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PlatformFeePct"" NUMERIC NOT NULL DEFAULT 10,
    ""AdsCpaVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ProjectedNetProfitVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ProjectedNetMarginPct"" NUMERIC NOT NULL DEFAULT 0,
    ""GuardZone"" TEXT NOT NULL DEFAULT 'GREEN',
    ""AdsPaused"" INTEGER NOT NULL DEFAULT 0,
    ""ComboApplied"" INTEGER NOT NULL DEFAULT 0,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChannelListings_ListingCode"" ON ""ChannelListings"" (""ListingCode"");
CREATE INDEX IF NOT EXISTS ""IX_ChannelListings_SkuCode"" ON ""ChannelListings"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_ChannelListings_GuardZone"" ON ""ChannelListings"" (""GuardZone"");

CREATE TABLE IF NOT EXISTS ""MarginGuardAlerts"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MarginGuardAlerts"" PRIMARY KEY AUTOINCREMENT,
    ""ListingCode"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL,
    ""ChannelName"" TEXT NOT NULL DEFAULT '',
    ""Severity"" TEXT NOT NULL DEFAULT 'YELLOW',
    ""TriggerReason"" TEXT NOT NULL DEFAULT '',
    ""CurrentMarginPct"" NUMERIC NOT NULL DEFAULT 0,
    ""CurrentProfitVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""SuggestedAction"" TEXT NOT NULL DEFAULT '',
    ""ResolutionAction"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_MarginGuardAlerts_ListingCode"" ON ""MarginGuardAlerts"" (""ListingCode"");
CREATE INDEX IF NOT EXISTS ""IX_MarginGuardAlerts_Severity"" ON ""MarginGuardAlerts"" (""Severity"");

CREATE TABLE IF NOT EXISTS ""SettlementBatches"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SettlementBatches"" PRIMARY KEY AUTOINCREMENT,
    ""BatchCode"" TEXT NOT NULL,
    ""SourceType"" TEXT NOT NULL DEFAULT 'PLATFORM',
    ""ChannelOrCarrier"" TEXT NOT NULL DEFAULT 'TikTok Shop',
    ""OrderCode"" TEXT NOT NULL,
    ""TrackingCode"" TEXT NOT NULL DEFAULT '',
    ""ExpectedNetPayoutVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""PlatformSettledVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""BankCreditedVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""DiscrepancyVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ExpectedWeightKg"" NUMERIC NOT NULL DEFAULT 0,
    ""BilledWeightKg"" NUMERIC NOT NULL DEFAULT 0,
    ""WeightPenaltyVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""ReconcileStatus"" TEXT NOT NULL DEFAULT 'MATCHED',
    ""SettledAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SettlementBatches_BatchCode"" ON ""SettlementBatches"" (""BatchCode"");
CREATE INDEX IF NOT EXISTS ""IX_SettlementBatches_ReconcileStatus"" ON ""SettlementBatches"" (""ReconcileStatus"");

CREATE TABLE IF NOT EXISTS ""CarrierDisputeTickets"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CarrierDisputeTickets"" PRIMARY KEY AUTOINCREMENT,
    ""DisputeCode"" TEXT NOT NULL,
    ""SettlementBatchCode"" TEXT NOT NULL DEFAULT '',
    ""ChannelOrCarrier"" TEXT NOT NULL DEFAULT '',
    ""OrderCode"" TEXT NOT NULL DEFAULT '',
    ""DisputeType"" TEXT NOT NULL DEFAULT 'WEIGHT_OVERCHARGE',
    ""ClaimAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""EvidenceSummary"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CarrierDisputeTickets_DisputeCode"" ON ""CarrierDisputeTickets"" (""DisputeCode"");
CREATE INDEX IF NOT EXISTS ""IX_CarrierDisputeTickets_Status"" ON ""CarrierDisputeTickets"" (""Status"");

CREATE TABLE IF NOT EXISTS ""EInvoiceDocuments"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_EInvoiceDocuments"" PRIMARY KEY AUTOINCREMENT,
    ""InvoiceNo"" TEXT NOT NULL,
    ""SeriesCode"" TEXT NOT NULL DEFAULT '1C26TYY',
    ""OrderCode"" TEXT NOT NULL,
    ""CustomerName"" TEXT NOT NULL DEFAULT '',
    ""BuyerTaxCode"" TEXT NOT NULL DEFAULT '0000000000',
    ""TotalPreTaxVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""VatRatePct"" NUMERIC NOT NULL DEFAULT 8,
    ""VatAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""TotalAmountVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""DeliveredAtUtc"" TEXT NOT NULL,
    ""EligibleIssueAtUtc"" TEXT NOT NULL,
    ""Status"" TEXT NOT NULL DEFAULT 'DRAFT_READY',
    ""AdjustmentReason"" TEXT NOT NULL DEFAULT '',
    ""OriginalInvoiceNo"" TEXT NOT NULL DEFAULT '',
    ""XmlType"" TEXT NOT NULL DEFAULT 'TT78_ORIGINAL',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_EInvoiceDocuments_InvoiceNo"" ON ""EInvoiceDocuments"" (""InvoiceNo"");
CREATE INDEX IF NOT EXISTS ""IX_EInvoiceDocuments_OrderCode"" ON ""EInvoiceDocuments"" (""OrderCode"");
CREATE INDEX IF NOT EXISTS ""IX_EInvoiceDocuments_Status"" ON ""EInvoiceDocuments"" (""Status"");

CREATE TABLE IF NOT EXISTS ""WorkspaceOnboardings"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WorkspaceOnboardings"" PRIMARY KEY AUTOINCREMENT,
    ""WorkspaceCode"" TEXT NOT NULL,
    ""ShopName"" TEXT NOT NULL,
    ""EntityType"" TEXT NOT NULL DEFAULT 'Công ty TNHH',
    ""TaxRegime2026"" TEXT NOT NULL DEFAULT 'CORP_SMALL_17',
    ""TaxCode"" TEXT NOT NULL DEFAULT '',
    ""InvoiceSeries"" TEXT NOT NULL DEFAULT '1C26TYY',
    ""DefaultWarehouse"" TEXT NOT NULL DEFAULT 'Kho Thủ Đức HCM',
    ""ActiveChannelsCsv"" TEXT NOT NULL DEFAULT '',
    ""DefaultCarrier"" TEXT NOT NULL DEFAULT 'SPX Express',
    ""StarterPack"" TEXT NOT NULL DEFAULT '',
    ""OnboardingCompleted"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WorkspaceOnboardings_WorkspaceCode"" ON ""WorkspaceOnboardings"" (""WorkspaceCode"");

CREATE TABLE IF NOT EXISTS ""ShopRoleMembers"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ShopRoleMembers"" PRIMARY KEY AUTOINCREMENT,
    ""MemberCode"" TEXT NOT NULL,
    ""FullName"" TEXT NOT NULL,
    ""RoleCode"" TEXT NOT NULL,
    ""RoleName"" TEXT NOT NULL,
    ""ApprovalLimitVnd"" NUMERIC NOT NULL DEFAULT 0,
    ""HideFactoryCost"" INTEGER NOT NULL DEFAULT 0,
    ""AllowedModulesCsv"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'Active',
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ShopRoleMembers_MemberCode"" ON ""ShopRoleMembers"" (""MemberCode"");
CREATE INDEX IF NOT EXISTS ""IX_ShopRoleMembers_RoleCode"" ON ""ShopRoleMembers"" (""RoleCode"");

CREATE TABLE IF NOT EXISTS ""WorkspaceAuditLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WorkspaceAuditLogs"" PRIMARY KEY AUTOINCREMENT,
    ""ActorName"" TEXT NOT NULL DEFAULT '',
    ""RoleName"" TEXT NOT NULL DEFAULT '',
    ""ActionType"" TEXT NOT NULL,
    ""EntityRef"" TEXT NOT NULL DEFAULT '',
    ""DetailSummary"" TEXT NOT NULL DEFAULT '',
    ""Severity"" TEXT NOT NULL DEFAULT 'INFO',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_WorkspaceAuditLogs_CreatedAtUtc"" ON ""WorkspaceAuditLogs"" (""CreatedAtUtc"");
CREATE INDEX IF NOT EXISTS ""IX_WorkspaceAuditLogs_ActionType"" ON ""WorkspaceAuditLogs"" (""ActionType"");

CREATE TABLE IF NOT EXISTS ""AutomationRules"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_AutomationRules"" PRIMARY KEY AUTOINCREMENT,
    ""RuleCode"" TEXT NOT NULL,
    ""RuleName"" TEXT NOT NULL,
    ""TriggerEvent"" TEXT NOT NULL DEFAULT '',
    ""ConditionText"" TEXT NOT NULL DEFAULT '',
    ""ActionText"" TEXT NOT NULL DEFAULT '',
    ""IsEnabled"" INTEGER NOT NULL DEFAULT 1,
    ""RunCount"" INTEGER NOT NULL DEFAULT 0,
    ""LastRunSummary"" TEXT NOT NULL DEFAULT '',
    ""LastRunAtUtc"" TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_AutomationRules_RuleCode"" ON ""AutomationRules"" (""RuleCode"");
CREATE INDEX IF NOT EXISTS ""IX_AutomationRules_IsEnabled"" ON ""AutomationRules"" (""IsEnabled"");

CREATE TABLE IF NOT EXISTS ""ExceptionInboxItems"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ExceptionInboxItems"" PRIMARY KEY AUTOINCREMENT,
    ""AlertCode"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL DEFAULT 'OMS',
    ""Severity"" TEXT NOT NULL DEFAULT 'HIGH',
    ""Title"" TEXT NOT NULL,
    ""Detail"" TEXT NOT NULL DEFAULT '',
    ""RelatedCode"" TEXT NOT NULL DEFAULT '',
    ""SuggestedAction"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ExceptionInboxItems_AlertCode"" ON ""ExceptionInboxItems"" (""AlertCode"");
CREATE INDEX IF NOT EXISTS ""IX_ExceptionInboxItems_Severity"" ON ""ExceptionInboxItems"" (""Severity"");
CREATE INDEX IF NOT EXISTS ""IX_ExceptionInboxItems_Status"" ON ""ExceptionInboxItems"" (""Status"");

CREATE TABLE IF NOT EXISTS ""OrgPaymentSettings"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_OrgPaymentSettings"" PRIMARY KEY AUTOINCREMENT,
    ""BankCode"" TEXT NOT NULL,
    ""AccountNumber"" TEXT NOT NULL,
    ""AccountName"" TEXT NOT NULL DEFAULT '',
    ""IsActive"" INTEGER NOT NULL DEFAULT 1,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_OrgPaymentSettings_IsActive"" ON ""OrgPaymentSettings"" (""IsActive"");

CREATE TABLE IF NOT EXISTS ""ReportPulseSubscriptions"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ReportPulseSubscriptions"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL,
    ""Name"" TEXT NOT NULL,
    ""ReportKey"" TEXT NOT NULL DEFAULT 'revenue-pnl',
    ""ChannelFilter"" TEXT NOT NULL DEFAULT 'Tất cả',
    ""CategoryFilter"" TEXT NOT NULL DEFAULT 'Tất cả',
    ""Cadence"" TEXT NOT NULL DEFAULT 'DAILY',
    ""ScheduleTimeUtc"" TEXT NOT NULL DEFAULT '01:00',
    ""DayOfWeek"" TEXT NOT NULL DEFAULT 'MON',
    ""DeliveryChannel"" TEXT NOT NULL DEFAULT 'ZALO_ZNS',
    ""RecipientTarget"" TEXT NOT NULL DEFAULT '',
    ""IsEnabled"" INTEGER NOT NULL DEFAULT 1,
    ""SendCount"" INTEGER NOT NULL DEFAULT 0,
    ""LastDigestSummary"" TEXT NOT NULL DEFAULT '',
    ""LastSentAtUtc"" TEXT NULL,
    ""NextRunAtUtc"" TEXT NOT NULL,
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ReportPulseSubscriptions_Code"" ON ""ReportPulseSubscriptions"" (""Code"");
CREATE INDEX IF NOT EXISTS ""IX_ReportPulseSubscriptions_IsEnabled"" ON ""ReportPulseSubscriptions"" (""IsEnabled"");
CREATE INDEX IF NOT EXISTS ""IX_ReportPulseSubscriptions_NextRunAtUtc"" ON ""ReportPulseSubscriptions"" (""NextRunAtUtc"");

CREATE TABLE IF NOT EXISTS ""ThresholdAlertRules"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ThresholdAlertRules"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL,
    ""RuleName"" TEXT NOT NULL,
    ""MetricType"" TEXT NOT NULL DEFAULT 'COD_RETURN_RATE',
    ""ComparisonOp"" TEXT NOT NULL DEFAULT 'GT',
    ""ThresholdValue"" NUMERIC NOT NULL DEFAULT 0,
    ""ChannelFilter"" TEXT NOT NULL DEFAULT 'Tất cả',
    ""Severity"" TEXT NOT NULL DEFAULT 'HIGH',
    ""CooldownMinutes"" INTEGER NOT NULL DEFAULT 60,
    ""IsEnabled"" INTEGER NOT NULL DEFAULT 1,
    ""TriggerCount"" INTEGER NOT NULL DEFAULT 0,
    ""LastEvaluatedAtUtc"" TEXT NULL,
    ""LastTriggeredAtUtc"" TEXT NULL,
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ThresholdAlertRules_Code"" ON ""ThresholdAlertRules"" (""Code"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertRules_MetricType"" ON ""ThresholdAlertRules"" (""MetricType"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertRules_IsEnabled"" ON ""ThresholdAlertRules"" (""IsEnabled"");

CREATE TABLE IF NOT EXISTS ""ThresholdAlertEvents"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ThresholdAlertEvents"" PRIMARY KEY AUTOINCREMENT,
    ""EventCode"" TEXT NOT NULL,
    ""RuleId"" INTEGER NOT NULL DEFAULT 0,
    ""RuleCode"" TEXT NOT NULL,
    ""RuleName"" TEXT NOT NULL,
    ""MetricType"" TEXT NOT NULL,
    ""ActualValue"" NUMERIC NOT NULL DEFAULT 0,
    ""ThresholdValue"" NUMERIC NOT NULL DEFAULT 0,
    ""Severity"" TEXT NOT NULL DEFAULT 'HIGH',
    ""EntityRef"" TEXT NOT NULL DEFAULT '',
    ""Summary"" TEXT NOT NULL,
    ""Recommendation"" TEXT NOT NULL DEFAULT '',
    ""Status"" TEXT NOT NULL DEFAULT 'OPEN',
    ""TriggeredAtUtc"" TEXT NOT NULL,
    ""ResolvedAtUtc"" TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ThresholdAlertEvents_EventCode"" ON ""ThresholdAlertEvents"" (""EventCode"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertEvents_RuleId"" ON ""ThresholdAlertEvents"" (""RuleId"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertEvents_MetricType"" ON ""ThresholdAlertEvents"" (""MetricType"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertEvents_Status"" ON ""ThresholdAlertEvents"" (""Status"");
CREATE INDEX IF NOT EXISTS ""IX_ThresholdAlertEvents_TriggeredAtUtc"" ON ""ThresholdAlertEvents"" (""TriggeredAtUtc"");

CREATE TABLE IF NOT EXISTS ""SavedBiViews"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SavedBiViews"" PRIMARY KEY AUTOINCREMENT,
    ""ViewCode"" TEXT NOT NULL,
    ""Name"" TEXT NOT NULL,
    ""ScreenKey"" TEXT NOT NULL DEFAULT 'reports',
    ""ReportKey"" TEXT NOT NULL DEFAULT 'revenue-pnl',
    ""FiltersJson"" TEXT NOT NULL DEFAULT '{{}}',
    ""CrossFiltersJson"" TEXT NOT NULL DEFAULT '[]',
    ""IsPinned"" INTEGER NOT NULL DEFAULT 0,
    ""OwnerKey"" TEXT NOT NULL DEFAULT 'public-workspace',
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SavedBiViews_ViewCode"" ON ""SavedBiViews"" (""ViewCode"");
CREATE INDEX IF NOT EXISTS ""IX_SavedBiViews_ScreenKey"" ON ""SavedBiViews"" (""ScreenKey"");
CREATE INDEX IF NOT EXISTS ""IX_SavedBiViews_IsPinned"" ON ""SavedBiViews"" (""IsPinned"");

CREATE TABLE IF NOT EXISTS ""SharedSnapshots"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_SharedSnapshots"" PRIMARY KEY AUTOINCREMENT,
    ""SnapshotCode"" TEXT NOT NULL,
    ""Title"" TEXT NOT NULL,
    ""ReportKey"" TEXT NOT NULL DEFAULT 'revenue-pnl',
    ""FiltersJson"" TEXT NOT NULL DEFAULT '{{}}',
    ""SummaryJson"" TEXT NOT NULL DEFAULT '{{}}',
    ""PayloadJson"" TEXT NOT NULL DEFAULT '{{}}',
    ""CreatedBy"" TEXT NOT NULL DEFAULT 'Chủ Shop Public',
    ""ExpiresAtUtc"" TEXT NOT NULL,
    ""CreatedAtUtc"" TEXT NOT NULL,
    ""ViewCount"" INTEGER NOT NULL DEFAULT 0,
    ""IsRevoked"" INTEGER NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SharedSnapshots_SnapshotCode"" ON ""SharedSnapshots"" (""SnapshotCode"");
CREATE INDEX IF NOT EXISTS ""IX_SharedSnapshots_ExpiresAtUtc"" ON ""SharedSnapshots"" (""ExpiresAtUtc"");");
        }
        else if (db.Database.IsNpgsql())
        {
            var ddlStatements = new[]
            {
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""SupplierOffers"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL,
    ""Category"" character varying(80) NOT NULL,
    ""SubNiche"" character varying(100) NOT NULL DEFAULT '',
    ""SourcePlatform"" character varying(50) NOT NULL,
    ""SupplierName"" character varying(180) NOT NULL,
    ""SupplierRegion"" character varying(100) NOT NULL DEFAULT '',
    ""BadgeTier"" character varying(60) NOT NULL DEFAULT '',
    ""TrustScore"" numeric(4,2) NOT NULL DEFAULT 4.8,
    ""YearsInBusiness"" integer NOT NULL DEFAULT 4,
    ""RepeatBuyerRatePct"" numeric(6,2) NOT NULL DEFAULT 30,
    ""Moq"" integer NOT NULL DEFAULT 2,
    ""FactoryPriceCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""DomesticCnShipCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""LocalWholesaleVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""WeightKg"" numeric(10,3) NOT NULL DEFAULT 0.35,
    ""MarketPriceTikTokVn"" numeric(18,2) NOT NULL DEFAULT 0,
    ""TargetSalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SearchKeywordCn"" character varying(160) NOT NULL DEFAULT '',
    ""SourceUrl"" character varying(500) NOT NULL DEFAULT '',
    ""TikTokBenchmarkUrl"" character varying(500) NOT NULL DEFAULT '',
    ""CostDownStrategy"" character varying(500) NOT NULL DEFAULT '',
    ""ComboIdea"" character varying(400) NOT NULL DEFAULT '',
    ""IsRedOceanTrap"" boolean NOT NULL DEFAULT false,
    ""Notes"" character varying(600) NOT NULL DEFAULT '',
    ""UpdatedAt"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SupplierOffers_SkuCode\" ON \"dropshipops\".\"SupplierOffers\" (\"SkuCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SupplierOffers_Category\" ON \"dropshipops\".\"SupplierOffers\" (\"Category\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SupplierOffers_SourcePlatform\" ON \"dropshipops\".\"SupplierOffers\" (\"SourcePlatform\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MarketScanLogs"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""TriggerSource"" character varying(80) NOT NULL,
    ""CnyRateUsed"" numeric(18,2) NOT NULL DEFAULT 3550,
    ""UsdRateUsed"" numeric(18,2) NOT NULL DEFAULT 25450,
    ""TotalSkusScanned"" integer NOT NULL DEFAULT 0,
    ""WinnerCount"" integer NOT NULL DEFAULT 0,
    ""TrapCount"" integer NOT NULL DEFAULT 0,
    ""TrendSignalsFound"" integer NOT NULL DEFAULT 0,
    ""AvgWinnerMarginPct"" numeric(8,2) NOT NULL DEFAULT 0,
    ""TopOpportunitySku"" character varying(60) NOT NULL DEFAULT '',
    ""TopOpportunitySummary"" character varying(500) NOT NULL DEFAULT '',
    ""HighlightsJson"" text NOT NULL DEFAULT '[]',
    ""Status"" character varying(40) NOT NULL DEFAULT 'Success',
    ""DurationMs"" integer NOT NULL DEFAULT 0,
    ""ScannedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_MarketScanLogs_ScannedAtUtc\" ON \"dropshipops\".\"MarketScanLogs\" (\"ScannedAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MarketTrendAlerts"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""Title"" character varying(300) NOT NULL,
    ""SourceName"" character varying(120) NOT NULL,
    ""ArticleUrl"" character varying(600) NOT NULL,
    ""SignalCategory"" character varying(60) NOT NULL DEFAULT 'Thị trường TMĐT',
    ""ImpactLevel"" character varying(30) NOT NULL DEFAULT 'Trung bình',
    ""ActionHint"" character varying(400) NOT NULL DEFAULT '',
    ""IsLiveFeed"" boolean NOT NULL DEFAULT false,
    ""PublishedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""FetchedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_MarketTrendAlerts_PublishedAtUtc\" ON \"dropshipops\".\"MarketTrendAlerts\" (\"PublishedAtUtc\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MarketTrendAlerts_SignalCategory\" ON \"dropshipops\".\"MarketTrendAlerts\" (\"SignalCategory\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""DropshipWorkflows"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""Code"" character varying(40) NOT NULL,
    ""Name"" character varying(200) NOT NULL,
    ""TriggerEvent"" character varying(120) NOT NULL,
    ""Channel"" character varying(80) NOT NULL,
    ""TargetSkuCode"" character varying(60) NOT NULL DEFAULT '',
    ""DefaultMonthlyOrders"" integer NOT NULL DEFAULT 200,
    ""ThresholdRule"" character varying(400) NOT NULL DEFAULT '',
    ""Description"" character varying(600) NOT NULL DEFAULT '',
    ""StepsJson"" text NOT NULL DEFAULT '[]',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""TotalRuns"" integer NOT NULL DEFAULT 0,
    ""LastRunAtUtc"" timestamp with time zone NULL,
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DropshipWorkflows_Code\" ON \"dropshipops\".\"DropshipWorkflows\" (\"Code\");",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipWorkflows_IsActive\" ON \"dropshipops\".\"DropshipWorkflows\" (\"IsActive\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""DropshipWorkflowRunLogs"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""WorkflowId"" integer NOT NULL,
    ""WorkflowCode"" character varying(40) NOT NULL,
    ""WorkflowName"" character varying(200) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL DEFAULT '',
    ""MonthlyOrders"" integer NOT NULL DEFAULT 0,
    ""EstimatedRevenueVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""EstimatedNetProfitVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""EstimatedTaxOrSavingsVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PoBudgetVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""Status"" character varying(40) NOT NULL DEFAULT 'Success',
    ""Summary"" character varying(600) NOT NULL DEFAULT '',
    ""StepTraceJson"" text NOT NULL DEFAULT '[]',
    ""DurationMs"" integer NOT NULL DEFAULT 0,
    ""ExecutedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipWorkflowRunLogs_WorkflowId\" ON \"dropshipops\".\"DropshipWorkflowRunLogs\" (\"WorkflowId\");",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipWorkflowRunLogs_ExecutedAtUtc\" ON \"dropshipops\".\"DropshipWorkflowRunLogs\" (\"ExecutedAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""DropshipOrders"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""OrderCode"" character varying(40) NOT NULL,
    ""Channel"" character varying(50) NOT NULL,
    ""CustomerName"" character varying(120) NOT NULL,
    ""MaskedPhone"" character varying(30) NOT NULL,
    ""Province"" character varying(80) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL,
    ""Quantity"" integer NOT NULL DEFAULT 1,
    ""UnitSalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""TotalValueVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""LandedCostTotalVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PlatformAndShipCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""NetProfitVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PaymentMethod"" character varying(20) NOT NULL DEFAULT 'COD',
    ""PriorReturnCount"" integer NOT NULL DEFAULT 0,
    ""RiskScore"" integer NOT NULL DEFAULT 0,
    ""RiskLevel"" character varying(30) NOT NULL DEFAULT 'Thấp',
    ""RecommendedAction"" character varying(300) NOT NULL DEFAULT '',
    ""Status"" character varying(40) NOT NULL DEFAULT 'Mới tạo',
    ""ZnsConfirmed"" boolean NOT NULL DEFAULT false,
    ""CarrierName"" character varying(60) NOT NULL DEFAULT 'SPX Express',
    ""Notes"" character varying(400) NOT NULL DEFAULT '',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DropshipOrders_OrderCode\" ON \"dropshipops\".\"DropshipOrders\" (\"OrderCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipOrders_Status\" ON \"dropshipops\".\"DropshipOrders\" (\"Status\");",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipOrders_Channel\" ON \"dropshipops\".\"DropshipOrders\" (\"Channel\");",
                "CREATE INDEX IF NOT EXISTS \"IX_DropshipOrders_RiskLevel\" ON \"dropshipops\".\"DropshipOrders\" (\"RiskLevel\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""KocCampaigns"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""CampaignCode"" character varying(40) NOT NULL,
    ""KocName"" character varying(120) NOT NULL,
    ""KocHandle"" character varying(80) NOT NULL,
    ""Platform"" character varying(50) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""BookingFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SampleCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""CommissionPct"" numeric(6,2) NOT NULL DEFAULT 15,
    ""GmvVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""OrdersGenerated"" integer NOT NULL DEFAULT 0,
    ""CommissionVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""RoiPct"" numeric(10,2) NOT NULL DEFAULT 0,
    ""AffiliateTax7PctVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""BookingPit10PctVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""NetPayoutToKocVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""Status"" character varying(40) NOT NULL DEFAULT 'Đã gửi mẫu',
    ""Notes"" character varying(400) NOT NULL DEFAULT '',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_KocCampaigns_CampaignCode\" ON \"dropshipops\".\"KocCampaigns\" (\"CampaignCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_KocCampaigns_Status\" ON \"dropshipops\".\"KocCampaigns\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""AfterSalesTickets"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""TicketCode"" character varying(40) NOT NULL,
    ""OrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""CustomerName"" character varying(120) NOT NULL,
    ""IssueType"" character varying(60) NOT NULL,
    ""MiniStampCode"" character varying(60) NOT NULL DEFAULT '',
    ""Priority"" character varying(30) NOT NULL DEFAULT 'Trung bình',
    ""Status"" character varying(40) NOT NULL DEFAULT 'Mới tiếp nhận',
    ""RefundOrClaimVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SlaTargetHours"" integer NOT NULL DEFAULT 24,
    ""ResolutionHours"" integer NOT NULL DEFAULT 0,
    ""Description"" character varying(600) NOT NULL DEFAULT '',
    ""ResolutionNote"" character varying(500) NOT NULL DEFAULT '',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_AfterSalesTickets_TicketCode\" ON \"dropshipops\".\"AfterSalesTickets\" (\"TicketCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_AfterSalesTickets_Status\" ON \"dropshipops\".\"AfterSalesTickets\" (\"Status\");",
                "CREATE INDEX IF NOT EXISTS \"IX_AfterSalesTickets_SkuCode\" ON \"dropshipops\".\"AfterSalesTickets\" (\"SkuCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ShipmentBatches"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""BatchCode"" character varying(60) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL,
    ""Category"" character varying(80) NOT NULL DEFAULT '',
    ""SupplierName"" character varying(180) NOT NULL DEFAULT '',
    ""HsCode"" character varying(32) NOT NULL DEFAULT '',
    ""ImportMode"" character varying(60) NOT NULL DEFAULT 'Chính ngạch C/O Form E',
    ""TaxEntityType"" character varying(32) NOT NULL DEFAULT 'CORP_SMALL_17',
    ""HasCoFormE"" boolean NOT NULL DEFAULT true,
    ""QuantityOrdered"" integer NOT NULL DEFAULT 0,
    ""QuantityReceived"" integer NOT NULL DEFAULT 0,
    ""QuantitySold"" integer NOT NULL DEFAULT 0,
    ""QuantityDamaged"" integer NOT NULL DEFAULT 0,
    ""FactoryUnitPriceCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""CnyRate"" numeric(18,2) NOT NULL DEFAULT 3550,
    ""DomesticCnFreightVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""InternationalFreightVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""CustomsBrokerFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ImportDutyRatePct"" numeric(8,2) NOT NULL DEFAULT 10,
    ""ImportVatRatePct"" numeric(8,2) NOT NULL DEFAULT 8,
    ""ExpectedUnitSalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PlatformFeePct"" numeric(8,2) NOT NULL DEFAULT 10,
    ""AdsBudgetVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ReturnRatePct"" numeric(8,2) NOT NULL DEFAULT 8,
    ""CurrentStage"" integer NOT NULL DEFAULT 1,
    ""OriginHubName"" character varying(160) NOT NULL DEFAULT '',
    ""OriginLat"" double precision NOT NULL DEFAULT 0,
    ""OriginLng"" double precision NOT NULL DEFAULT 0,
    ""BorderGateName"" character varying(160) NOT NULL DEFAULT '',
    ""BorderLat"" double precision NOT NULL DEFAULT 0,
    ""BorderLng"" double precision NOT NULL DEFAULT 0,
    ""CurrentLocationName"" character varying(160) NOT NULL DEFAULT '',
    ""CurrentLat"" double precision NOT NULL DEFAULT 0,
    ""CurrentLng"" double precision NOT NULL DEFAULT 0,
    ""DestinationWarehouse"" character varying(160) NOT NULL DEFAULT '',
    ""DestLat"" double precision NOT NULL DEFAULT 0,
    ""DestLng"" double precision NOT NULL DEFAULT 0,
    ""CarrierName"" character varying(120) NOT NULL DEFAULT '',
    ""TrackingCode"" character varying(80) NOT NULL DEFAULT '',
    ""CustomsDeclarationNo"" character varying(80) NOT NULL DEFAULT '',
    ""MiniStampBatchCode"" character varying(80) NOT NULL DEFAULT '',
    ""MiniStampQuantity"" integer NOT NULL DEFAULT 0,
    ""MiniStampVerifyUrl"" character varying(300) NOT NULL DEFAULT '',
    ""InvoiceNumber"" character varying(80) NOT NULL DEFAULT '',
    ""InvoiceStatus"" character varying(60) NOT NULL DEFAULT 'Chưa phát hành',
    ""OrderDateUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""CustomsDeadlineUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""WarehouseDeadlineUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""TargetSelloutDeadlineUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""Notes"" character varying(600) NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ShipmentBatches_BatchCode\" ON \"dropshipops\".\"ShipmentBatches\" (\"BatchCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ShipmentBatches_SkuCode\" ON \"dropshipops\".\"ShipmentBatches\" (\"SkuCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ShipmentBatches_CurrentStage\" ON \"dropshipops\".\"ShipmentBatches\" (\"CurrentStage\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ShipmentExpenseItems"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""BatchId"" integer NOT NULL,
    ""ExpenseType"" character varying(80) NOT NULL,
    ""Description"" character varying(240) NOT NULL DEFAULT '',
    ""AmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""HasVatInvoice"" boolean NOT NULL DEFAULT true,
    ""IncurredAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_ShipmentExpenseItems_BatchId\" ON \"dropshipops\".\"ShipmentExpenseItems\" (\"BatchId\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""WarehouseMovementLogs"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""BatchId"" integer NOT NULL,
    ""MovementType"" character varying(40) NOT NULL,
    ""WarehouseName"" character varying(160) NOT NULL,
    ""Quantity"" integer NOT NULL DEFAULT 0,
    ""ReferenceCode"" character varying(80) NOT NULL DEFAULT '',
    ""Note"" character varying(300) NOT NULL DEFAULT '',
    ""MovedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_WarehouseMovementLogs_BatchId\" ON \"dropshipops\".\"WarehouseMovementLogs\" (\"BatchId\");",
                "CREATE INDEX IF NOT EXISTS \"IX_WarehouseMovementLogs_MovedAtUtc\" ON \"dropshipops\".\"WarehouseMovementLogs\" (\"MovedAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterProducts"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL,
    ""VariantName"" character varying(120) NOT NULL DEFAULT '',
    ""CategoryCode"" character varying(60) NOT NULL,
    ""SupplierCode"" character varying(60) NOT NULL DEFAULT '',
    ""Barcode"" character varying(60) NOT NULL DEFAULT '',
    ""WeightKg"" numeric(10,3) NOT NULL DEFAULT 0.35,
    ""DimensionsCm"" character varying(60) NOT NULL DEFAULT '20x15x8',
    ""HsCode"" character varying(32) NOT NULL DEFAULT '',
    ""BaseCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""WholesaleCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""RetailPriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""MinMarginPct"" numeric(6,2) NOT NULL DEFAULT 15,
    ""SubLabelStatus"" character varying(60) NOT NULL DEFAULT 'Đạt chuẩn NĐ 43',
    ""ImageUrl"" character varying(400) NOT NULL DEFAULT '',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterProducts_SkuCode\" ON \"dropshipops\".\"MasterProducts\" (\"SkuCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MasterProducts_CategoryCode\" ON \"dropshipops\".\"MasterProducts\" (\"CategoryCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterCategories"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""CategoryCode"" character varying(60) NOT NULL,
    ""CategoryName"" character varying(120) NOT NULL,
    ""TikTokFeePct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""ShopeeFeePct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""LazadaFeePct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""VatRatePct"" numeric(6,2) NOT NULL DEFAULT 8,
    ""DefaultCodReturnPct"" numeric(6,2) NOT NULL DEFAULT 12,
    ""MinSafeMarginPct"" numeric(6,2) NOT NULL DEFAULT 15,
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterCategories_CategoryCode\" ON \"dropshipops\".\"MasterCategories\" (\"CategoryCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterSuppliers"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""SupplierCode"" character varying(60) NOT NULL,
    ""SupplierName"" character varying(180) NOT NULL,
    ""Platform"" character varying(60) NOT NULL DEFAULT '1688',
    ""ClusterRegion"" character varying(100) NOT NULL DEFAULT '',
    ""Badge"" character varying(80) NOT NULL DEFAULT '',
    ""Rating"" numeric(4,2) NOT NULL DEFAULT 4.8,
    ""YearsActive"" integer NOT NULL DEFAULT 5,
    ""RepeatBuyerPct"" numeric(6,2) NOT NULL DEFAULT 32,
    ""MoqUnits"" integer NOT NULL DEFAULT 5,
    ""LeadTimeDays"" integer NOT NULL DEFAULT 7,
    ""DefectRatePct"" numeric(6,2) NOT NULL DEFAULT 1.2,
    ""ContactChannel"" character varying(160) NOT NULL DEFAULT '',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterSuppliers_SupplierCode\" ON \"dropshipops\".\"MasterSuppliers\" (\"SupplierCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MasterSuppliers_Platform\" ON \"dropshipops\".\"MasterSuppliers\" (\"Platform\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterWarehouses"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""Code"" character varying(60) NOT NULL,
    ""Name"" character varying(180) NOT NULL,
    ""Type"" character varying(60) NOT NULL DEFAULT 'Kho VN',
    ""Location"" character varying(160) NOT NULL DEFAULT '',
    ""FreightRatePerKgVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""BaseDomesticFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ReturnFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""AvgTransitDays"" integer NOT NULL DEFAULT 3,
    ""CapacityUnits"" integer NOT NULL DEFAULT 10000,
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterWarehouses_Code\" ON \"dropshipops\".\"MasterWarehouses\" (\"Code\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MasterWarehouses_Type\" ON \"dropshipops\".\"MasterWarehouses\" (\"Type\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterSalesChannels"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ChannelCode"" character varying(60) NOT NULL,
    ""ChannelName"" character varying(120) NOT NULL,
    ""Platform"" character varying(60) NOT NULL DEFAULT 'TikTok Shop',
    ""StoreHandle"" character varying(120) NOT NULL DEFAULT '',
    ""CommissionPct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""PaymentFeePct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""FreeshipXtraPct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""VoucherSubsidyPct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""SettlementDays"" integer NOT NULL DEFAULT 7,
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterSalesChannels_ChannelCode\" ON \"dropshipops\".\"MasterSalesChannels\" (\"ChannelCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterCustomers"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""CustomerCode"" character varying(60) NOT NULL,
    ""FullName"" character varying(160) NOT NULL,
    ""Phone"" character varying(40) NOT NULL,
    ""Province"" character varying(80) NOT NULL DEFAULT 'TP. Hồ Chí Minh',
    ""CustomerType"" character varying(30) NOT NULL DEFAULT 'B2C',
    ""TotalOrders"" integer NOT NULL DEFAULT 0,
    ""DeliveredOrders"" integer NOT NULL DEFAULT 0,
    ""ReturnedOrders"" integer NOT NULL DEFAULT 0,
    ""TotalSpentVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""CodRiskScore"" integer NOT NULL DEFAULT 0,
    ""IsBlacklisted"" boolean NOT NULL DEFAULT false,
    ""Notes"" character varying(400) NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterCustomers_CustomerCode\" ON \"dropshipops\".\"MasterCustomers\" (\"CustomerCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MasterCustomers_IsBlacklisted\" ON \"dropshipops\".\"MasterCustomers\" (\"IsBlacklisted\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterKocCreators"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""CreatorCode"" character varying(60) NOT NULL,
    ""CreatorName"" character varying(140) NOT NULL,
    ""ChannelPlatform"" character varying(60) NOT NULL DEFAULT 'TikTok Shop',
    ""Handle"" character varying(100) NOT NULL,
    ""FollowersCount"" integer NOT NULL DEFAULT 0,
    ""CommissionPct"" numeric(6,2) NOT NULL DEFAULT 15,
    ""PitTaxPct"" numeric(6,2) NOT NULL DEFAULT 7,
    ""BookingFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""AvgRoas"" numeric(8,2) NOT NULL DEFAULT 4.2,
    ""Status"" character varying(40) NOT NULL DEFAULT 'Đang hợp tác',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterKocCreators_CreatorCode\" ON \"dropshipops\".\"MasterKocCreators\" (\"CreatorCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterPriceCombos"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""PriceCode"" character varying(60) NOT NULL,
    ""ComboName"" character varying(180) NOT NULL,
    ""TargetChannel"" character varying(80) NOT NULL DEFAULT 'TikTok Shop',
    ""SkuComposition"" character varying(240) NOT NULL DEFAULT '',
    ""BaseCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""GrossMarginPct"" numeric(6,2) NOT NULL DEFAULT 0,
    ""PromoType"" character varying(80) NOT NULL DEFAULT 'Combo tăng AOV',
    ""ValidFrom"" character varying(32) NOT NULL DEFAULT '2026-01-01',
    ""ValidTo"" character varying(32) NOT NULL DEFAULT '2026-12-31',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterPriceCombos_PriceCode\" ON \"dropshipops\".\"MasterPriceCombos\" (\"PriceCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterTaxFxRules"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""RuleCode"" character varying(60) NOT NULL,
    ""RuleName"" character varying(180) NOT NULL,
    ""RegimeType"" character varying(60) NOT NULL DEFAULT 'CORP_SMALL_17',
    ""CnyVndRate"" numeric(18,2) NOT NULL DEFAULT 3550,
    ""VatPct"" numeric(6,2) NOT NULL DEFAULT 8,
    ""PitOrCitPct"" numeric(6,2) NOT NULL DEFAULT 17,
    ""DefaultAdsPct"" numeric(6,2) NOT NULL DEFAULT 14,
    ""PackagingCostVnd"" numeric(18,2) NOT NULL DEFAULT 3500,
    ""EffectiveYear"" integer NOT NULL DEFAULT 2026,
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterTaxFxRules_RuleCode\" ON \"dropshipops\".\"MasterTaxFxRules\" (\"RuleCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MasterReturnSlaTemplates"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""TemplateCode"" character varying(60) NOT NULL,
    ""Category"" character varying(60) NOT NULL DEFAULT 'Mẫu ZNS',
    ""Title"" character varying(180) NOT NULL,
    ""SlaHours"" integer NOT NULL DEFAULT 24,
    ""TriggerEvent"" character varying(120) NOT NULL DEFAULT '',
    ""ContentPreview"" character varying(600) NOT NULL DEFAULT '',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_MasterReturnSlaTemplates_TemplateCode\" ON \"dropshipops\".\"MasterReturnSlaTemplates\" (\"TemplateCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MasterReturnSlaTemplates_Category\" ON \"dropshipops\".\"MasterReturnSlaTemplates\" (\"Category\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""OrderLines"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""OrderCode"" character varying(40) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""IsCombo"" boolean NOT NULL DEFAULT false,
    ""Quantity"" integer NOT NULL DEFAULT 1,
    ""UnitSalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""UnitLandedCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""LineTotalVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ComboBomJson"" character varying(1200) NOT NULL DEFAULT '[]',
    ""SplitGroup"" character varying(24) NOT NULL DEFAULT 'MAIN',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_OrderLines_OrderCode\" ON \"dropshipops\".\"OrderLines\" (\"OrderCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_OrderLines_SkuCode\" ON \"dropshipops\".\"OrderLines\" (\"SkuCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""OrderStateHistories"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""OrderCode"" character varying(40) NOT NULL,
    ""FromState"" character varying(40) NOT NULL DEFAULT '',
    ""ToState"" character varying(40) NOT NULL,
    ""ActorRole"" character varying(60) NOT NULL DEFAULT 'Hệ thống',
    ""Note"" character varying(400) NOT NULL DEFAULT '',
    ""ChangedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_OrderStateHistories_OrderCode\" ON \"dropshipops\".\"OrderStateHistories\" (\"OrderCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_OrderStateHistories_ChangedAtUtc\" ON \"dropshipops\".\"OrderStateHistories\" (\"ChangedAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""CodRescueTasks"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""OrderCode"" character varying(40) NOT NULL,
    ""CustomerName"" character varying(120) NOT NULL DEFAULT '',
    ""MaskedPhone"" character varying(32) NOT NULL DEFAULT '',
    ""Channel"" character varying(80) NOT NULL DEFAULT '',
    ""Province"" character varying(80) NOT NULL DEFAULT '',
    ""TotalValueVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""RiskScore"" integer NOT NULL DEFAULT 0,
    ""OrderState"" character varying(40) NOT NULL DEFAULT 'Draft',
    ""AttemptCount"" integer NOT NULL DEFAULT 0,
    ""FailureReason"" character varying(160) NOT NULL DEFAULT '',
    ""VietQrDepositRequired"" boolean NOT NULL DEFAULT false,
    ""VietQrDepositAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""VietQrPayload"" character varying(240) NOT NULL DEFAULT '',
    ""VietQrPaid"" boolean NOT NULL DEFAULT false,
    ""RescueAction"" character varying(120) NOT NULL DEFAULT '',
    ""RescueStatus"" character varying(32) NOT NULL DEFAULT 'OPEN',
    ""SlaDeadlineUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""MergedIntoOrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""ParentSplitOrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_CodRescueTasks_OrderCode\" ON \"dropshipops\".\"CodRescueTasks\" (\"OrderCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_CodRescueTasks_OrderState\" ON \"dropshipops\".\"CodRescueTasks\" (\"OrderState\");",
                "CREATE INDEX IF NOT EXISTS \"IX_CodRescueTasks_RescueStatus\" ON \"dropshipops\".\"CodRescueTasks\" (\"RescueStatus\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""PurchaseOrders"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""PoCode"" character varying(40) NOT NULL,
    ""SupplierCode"" character varying(60) NOT NULL DEFAULT '',
    ""SupplierName"" character varying(180) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""QuantityOrdered"" integer NOT NULL DEFAULT 0,
    ""UnitPriceCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SpotRateVnd"" numeric(18,2) NOT NULL DEFAULT 3550,
    ""LockedRateVnd"" numeric(18,2) NOT NULL DEFAULT 3585,
    ""TotalCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ForecastLandedCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""Status"" character varying(40) NOT NULL DEFAULT 'Draft',
    ""Order1688Ref"" character varying(80) NOT NULL DEFAULT '',
    ""ApproverRole"" character varying(60) NOT NULL DEFAULT 'SOURCING',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PurchaseOrders_PoCode\" ON \"dropshipops\".\"PurchaseOrders\" (\"PoCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_PurchaseOrders_Status\" ON \"dropshipops\".\"PurchaseOrders\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""RmbPaymentLedgers"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""PoCode"" character varying(40) NOT NULL,
    ""TrancheLabel"" character varying(80) NOT NULL DEFAULT 'Cọc 30%',
    ""PaymentChannel"" character varying(80) NOT NULL DEFAULT 'Alipay Đại lý',
    ""AmountCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SpotRateVnd"" numeric(18,2) NOT NULL DEFAULT 3550,
    ""LockedRateVnd"" numeric(18,2) NOT NULL DEFAULT 3585,
    ""ServiceFeeVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""FxVarianceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PaidAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_RmbPaymentLedgers_PoCode\" ON \"dropshipops\".\"RmbPaymentLedgers\" (\"PoCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ConsolidationParcels"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ParcelCode"" character varying(40) NOT NULL,
    ""PoCode"" character varying(40) NOT NULL,
    ""CnWaybillCodes"" character varying(300) NOT NULL DEFAULT '',
    ""WarehouseHub"" character varying(80) NOT NULL DEFAULT 'Đông Hưng',
    ""ActualWeightKg"" numeric(10,3) NOT NULL DEFAULT 0,
    ""LengthCm"" numeric(10,2) NOT NULL DEFAULT 0,
    ""WidthCm"" numeric(10,2) NOT NULL DEFAULT 0,
    ""HeightCm"" numeric(10,2) NOT NULL DEFAULT 0,
    ""VolumetricWeightKg"" numeric(10,3) NOT NULL DEFAULT 0,
    ""ChargeableWeightKg"" numeric(10,3) NOT NULL DEFAULT 0,
    ""HasCoFormE"" boolean NOT NULL DEFAULT true,
    ""AllocationMethod"" character varying(40) NOT NULL DEFAULT 'BY_CHARGEABLE_WEIGHT',
    ""TotalIntlFreightVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""AllocatedUnitLandedCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ForecastUnitLandedCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""VariancePct"" numeric(8,2) NOT NULL DEFAULT 0,
    ""HasVarianceAlert"" boolean NOT NULL DEFAULT false,
    ""Status"" character varying(40) NOT NULL DEFAULT 'Đang gom TQ',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ConsolidationParcels_ParcelCode\" ON \"dropshipops\".\"ConsolidationParcels\" (\"ParcelCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ConsolidationParcels_PoCode\" ON \"dropshipops\".\"ConsolidationParcels\" (\"PoCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""PickingWaves"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""WaveCode"" character varying(40) NOT NULL,
    ""CarrierName"" character varying(60) NOT NULL DEFAULT 'SPX Express',
    ""CutOffSlot"" character varying(24) NOT NULL DEFAULT '16:00',
    ""OrderCodesCsv"" character varying(500) NOT NULL DEFAULT '',
    ""TotalOrders"" integer NOT NULL DEFAULT 0,
    ""TotalUnits"" integer NOT NULL DEFAULT 0,
    ""ScannedUnits"" integer NOT NULL DEFAULT 0,
    ""ScanToPackStatus"" character varying(32) NOT NULL DEFAULT 'PENDING',
    ""LastScannedSku"" character varying(60) NOT NULL DEFAULT '',
    ""QrSealBatch"" character varying(60) NOT NULL DEFAULT '',
    ""Nd43SubLabelCount"" integer NOT NULL DEFAULT 0,
    ""Status"" character varying(32) NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PickingWaves_WaveCode\" ON \"dropshipops\".\"PickingWaves\" (\"WaveCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_PickingWaves_Status\" ON \"dropshipops\".\"PickingWaves\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ReturnQcInspections"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ReturnCode"" character varying(40) NOT NULL,
    ""OrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""TrackingCode"" character varying(60) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""QcGrade"" character varying(20) NOT NULL DEFAULT 'Grade A',
    ""QcAction"" character varying(120) NOT NULL DEFAULT 'Nhập lại bán',
    ""SealQrCode"" character varying(80) NOT NULL DEFAULT '',
    ""UnboxingVideoNote"" character varying(240) NOT NULL DEFAULT '',
    ""Nd43SubLabelReprint"" boolean NOT NULL DEFAULT false,
    ""Quantity"" integer NOT NULL DEFAULT 1,
    ""UnitCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""DebitNoteCode"" character varying(40) NOT NULL DEFAULT '',
    ""InspectedBy"" character varying(80) NOT NULL DEFAULT 'Kho & Đóng gói',
    ""InspectedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ReturnQcInspections_ReturnCode\" ON \"dropshipops\".\"ReturnQcInspections\" (\"ReturnCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ReturnQcInspections_QcGrade\" ON \"dropshipops\".\"ReturnQcInspections\" (\"QcGrade\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""RmaCases"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""RmaCode"" character varying(40) NOT NULL,
    ""OrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""CustomerName"" character varying(120) NOT NULL DEFAULT '',
    ""MaskedPhone"" character varying(32) NOT NULL DEFAULT '',
    ""State"" character varying(40) NOT NULL DEFAULT 'ReturnRequested',
    ""Reason"" character varying(240) NOT NULL DEFAULT '',
    ""QcGrade"" character varying(20) NOT NULL DEFAULT 'Grade B',
    ""ReplacementOrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""RefundAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""EvidenceUrl"" character varying(240) NOT NULL DEFAULT '',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_RmaCases_RmaCode\" ON \"dropshipops\".\"RmaCases\" (\"RmaCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_RmaCases_State\" ON \"dropshipops\".\"RmaCases\" (\"State\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""SupplierDebitNotes"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""DebitNoteCode"" character varying(40) NOT NULL,
    ""SupplierCode"" character varying(60) NOT NULL DEFAULT '',
    ""SupplierName"" character varying(180) NOT NULL DEFAULT '',
    ""RmaCode"" character varying(40) NOT NULL DEFAULT '',
    ""PoCode"" character varying(40) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""DefectQty"" integer NOT NULL DEFAULT 1,
    ""ClaimAmountCny"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ClaimAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""CnMessageTemplate"" character varying(400) NOT NULL DEFAULT '',
    ""Status"" character varying(32) NOT NULL DEFAULT 'DRAFT',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SupplierDebitNotes_DebitNoteCode\" ON \"dropshipops\".\"SupplierDebitNotes\" (\"DebitNoteCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SupplierDebitNotes_Status\" ON \"dropshipops\".\"SupplierDebitNotes\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""WarrantyQrRecords"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""QrCode"" character varying(80) NOT NULL,
    ""BatchCode"" character varying(60) NOT NULL DEFAULT '',
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""HsCode"" character varying(32) NOT NULL DEFAULT '',
    ""CoFormENo"" character varying(60) NOT NULL DEFAULT '',
    ""ImporterName"" character varying(180) NOT NULL DEFAULT '',
    ""WarehouseName"" character varying(120) NOT NULL DEFAULT '',
    ""ManufacturedDate"" character varying(32) NOT NULL DEFAULT '2026-09',
    ""WarrantyMonths"" integer NOT NULL DEFAULT 12,
    ""GuideSummary"" character varying(400) NOT NULL DEFAULT '',
    ""CustomerPhoneMasked"" character varying(32) NOT NULL DEFAULT '',
    ""ActivatedAtUtc"" timestamp with time zone NULL,
    ""ActivationStatus"" character varying(32) NOT NULL DEFAULT 'ACTIVE_UNCLAIMED'
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_WarrantyQrRecords_QrCode\" ON \"dropshipops\".\"WarrantyQrRecords\" (\"QrCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_WarrantyQrRecords_BatchCode\" ON \"dropshipops\".\"WarrantyQrRecords\" (\"BatchCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_WarrantyQrRecords_SkuCode\" ON \"dropshipops\".\"WarrantyQrRecords\" (\"SkuCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ChannelListings"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ListingCode"" character varying(40) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""ChannelName"" character varying(60) NOT NULL DEFAULT 'TikTok Shop',
    ""StoreName"" character varying(100) NOT NULL DEFAULT '',
    ""ChannelTitle"" character varying(220) NOT NULL DEFAULT '',
    ""AvailableStock"" integer NOT NULL DEFAULT 0,
    ""StockBufferQty"" integer NOT NULL DEFAULT 5,
    ""PushableStock"" integer NOT NULL DEFAULT 0,
    ""SalePriceVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""LandedCostVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PlatformFeePct"" numeric(6,2) NOT NULL DEFAULT 10,
    ""AdsCpaVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ProjectedNetProfitVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ProjectedNetMarginPct"" numeric(8,2) NOT NULL DEFAULT 0,
    ""GuardZone"" character varying(20) NOT NULL DEFAULT 'GREEN',
    ""AdsPaused"" boolean NOT NULL DEFAULT false,
    ""ComboApplied"" boolean NOT NULL DEFAULT false,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ChannelListings_ListingCode\" ON \"dropshipops\".\"ChannelListings\" (\"ListingCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ChannelListings_SkuCode\" ON \"dropshipops\".\"ChannelListings\" (\"SkuCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ChannelListings_GuardZone\" ON \"dropshipops\".\"ChannelListings\" (\"GuardZone\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MarginGuardAlerts"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ListingCode"" character varying(40) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL,
    ""ChannelName"" character varying(60) NOT NULL DEFAULT '',
    ""Severity"" character varying(20) NOT NULL DEFAULT 'YELLOW',
    ""TriggerReason"" character varying(240) NOT NULL DEFAULT '',
    ""CurrentMarginPct"" numeric(8,2) NOT NULL DEFAULT 0,
    ""CurrentProfitVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""SuggestedAction"" character varying(200) NOT NULL DEFAULT '',
    ""ResolutionAction"" character varying(120) NOT NULL DEFAULT '',
    ""Status"" character varying(32) NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_MarginGuardAlerts_ListingCode\" ON \"dropshipops\".\"MarginGuardAlerts\" (\"ListingCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_MarginGuardAlerts_Severity\" ON \"dropshipops\".\"MarginGuardAlerts\" (\"Severity\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""SettlementBatches"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""BatchCode"" character varying(40) NOT NULL,
    ""SourceType"" character varying(32) NOT NULL DEFAULT 'PLATFORM',
    ""ChannelOrCarrier"" character varying(80) NOT NULL DEFAULT 'TikTok Shop',
    ""OrderCode"" character varying(40) NOT NULL,
    ""TrackingCode"" character varying(60) NOT NULL DEFAULT '',
    ""ExpectedNetPayoutVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""PlatformSettledVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""BankCreditedVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""DiscrepancyVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ExpectedWeightKg"" numeric(10,3) NOT NULL DEFAULT 0,
    ""BilledWeightKg"" numeric(10,3) NOT NULL DEFAULT 0,
    ""WeightPenaltyVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ReconcileStatus"" character varying(40) NOT NULL DEFAULT 'MATCHED',
    ""SettledAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SettlementBatches_BatchCode\" ON \"dropshipops\".\"SettlementBatches\" (\"BatchCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SettlementBatches_ReconcileStatus\" ON \"dropshipops\".\"SettlementBatches\" (\"ReconcileStatus\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""CarrierDisputeTickets"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""DisputeCode"" character varying(40) NOT NULL,
    ""SettlementBatchCode"" character varying(40) NOT NULL DEFAULT '',
    ""ChannelOrCarrier"" character varying(80) NOT NULL DEFAULT '',
    ""OrderCode"" character varying(40) NOT NULL DEFAULT '',
    ""DisputeType"" character varying(80) NOT NULL DEFAULT 'WEIGHT_OVERCHARGE',
    ""ClaimAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""EvidenceSummary"" character varying(300) NOT NULL DEFAULT '',
    ""Status"" character varying(32) NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_CarrierDisputeTickets_DisputeCode\" ON \"dropshipops\".\"CarrierDisputeTickets\" (\"DisputeCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_CarrierDisputeTickets_Status\" ON \"dropshipops\".\"CarrierDisputeTickets\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""EInvoiceDocuments"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""InvoiceNo"" character varying(40) NOT NULL,
    ""SeriesCode"" character varying(20) NOT NULL DEFAULT '1C26TYY',
    ""OrderCode"" character varying(40) NOT NULL,
    ""CustomerName"" character varying(160) NOT NULL DEFAULT '',
    ""BuyerTaxCode"" character varying(32) NOT NULL DEFAULT '0000000000',
    ""TotalPreTaxVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""VatRatePct"" numeric(6,2) NOT NULL DEFAULT 8,
    ""VatAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""TotalAmountVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""DeliveredAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""EligibleIssueAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""Status"" character varying(32) NOT NULL DEFAULT 'DRAFT_READY',
    ""AdjustmentReason"" character varying(240) NOT NULL DEFAULT '',
    ""OriginalInvoiceNo"" character varying(40) NOT NULL DEFAULT '',
    ""XmlType"" character varying(32) NOT NULL DEFAULT 'TT78_ORIGINAL',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_EInvoiceDocuments_InvoiceNo\" ON \"dropshipops\".\"EInvoiceDocuments\" (\"InvoiceNo\");",
                "CREATE INDEX IF NOT EXISTS \"IX_EInvoiceDocuments_OrderCode\" ON \"dropshipops\".\"EInvoiceDocuments\" (\"OrderCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_EInvoiceDocuments_Status\" ON \"dropshipops\".\"EInvoiceDocuments\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""WorkspaceOnboardings"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""WorkspaceCode"" character varying(40) NOT NULL,
    ""ShopName"" character varying(160) NOT NULL,
    ""EntityType"" character varying(60) NOT NULL DEFAULT 'Công ty TNHH',
    ""TaxRegime2026"" character varying(60) NOT NULL DEFAULT 'CORP_SMALL_17',
    ""TaxCode"" character varying(32) NOT NULL DEFAULT '',
    ""InvoiceSeries"" character varying(24) NOT NULL DEFAULT '1C26TYY',
    ""DefaultWarehouse"" character varying(100) NOT NULL DEFAULT 'Kho Thủ Đức HCM',
    ""ActiveChannelsCsv"" character varying(240) NOT NULL DEFAULT '',
    ""DefaultCarrier"" character varying(60) NOT NULL DEFAULT 'SPX Express',
    ""StarterPack"" character varying(80) NOT NULL DEFAULT '',
    ""OnboardingCompleted"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_WorkspaceOnboardings_WorkspaceCode\" ON \"dropshipops\".\"WorkspaceOnboardings\" (\"WorkspaceCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ShopRoleMembers"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""MemberCode"" character varying(40) NOT NULL,
    ""FullName"" character varying(120) NOT NULL,
    ""RoleCode"" character varying(40) NOT NULL,
    ""RoleName"" character varying(60) NOT NULL,
    ""ApprovalLimitVnd"" numeric(18,2) NOT NULL DEFAULT 0,
    ""HideFactoryCost"" boolean NOT NULL DEFAULT false,
    ""AllowedModulesCsv"" character varying(300) NOT NULL DEFAULT '',
    ""Status"" character varying(32) NOT NULL DEFAULT 'Active',
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ShopRoleMembers_MemberCode\" ON \"dropshipops\".\"ShopRoleMembers\" (\"MemberCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ShopRoleMembers_RoleCode\" ON \"dropshipops\".\"ShopRoleMembers\" (\"RoleCode\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""WorkspaceAuditLogs"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ActorName"" character varying(120) NOT NULL DEFAULT '',
    ""RoleName"" character varying(60) NOT NULL DEFAULT '',
    ""ActionType"" character varying(80) NOT NULL,
    ""EntityRef"" character varying(80) NOT NULL DEFAULT '',
    ""DetailSummary"" character varying(500) NOT NULL DEFAULT '',
    ""Severity"" character varying(20) NOT NULL DEFAULT 'INFO',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_WorkspaceAuditLogs_CreatedAtUtc\" ON \"dropshipops\".\"WorkspaceAuditLogs\" (\"CreatedAtUtc\");",
                "CREATE INDEX IF NOT EXISTS \"IX_WorkspaceAuditLogs_ActionType\" ON \"dropshipops\".\"WorkspaceAuditLogs\" (\"ActionType\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""AutomationRules"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""RuleCode"" character varying(40) NOT NULL,
    ""RuleName"" character varying(180) NOT NULL,
    ""TriggerEvent"" character varying(80) NOT NULL DEFAULT '',
    ""ConditionText"" character varying(240) NOT NULL DEFAULT '',
    ""ActionText"" character varying(240) NOT NULL DEFAULT '',
    ""IsEnabled"" boolean NOT NULL DEFAULT true,
    ""RunCount"" integer NOT NULL DEFAULT 0,
    ""LastRunSummary"" character varying(400) NOT NULL DEFAULT '',
    ""LastRunAtUtc"" timestamp with time zone NULL
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_AutomationRules_RuleCode\" ON \"dropshipops\".\"AutomationRules\" (\"RuleCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_AutomationRules_IsEnabled\" ON \"dropshipops\".\"AutomationRules\" (\"IsEnabled\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ExceptionInboxItems"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""AlertCode"" character varying(40) NOT NULL,
    ""Category"" character varying(40) NOT NULL DEFAULT 'OMS',
    ""Severity"" character varying(20) NOT NULL DEFAULT 'HIGH',
    ""Title"" character varying(200) NOT NULL,
    ""Detail"" character varying(400) NOT NULL DEFAULT '',
    ""RelatedCode"" character varying(60) NOT NULL DEFAULT '',
    ""SuggestedAction"" character varying(160) NOT NULL DEFAULT '',
    ""Status"" character varying(24) NOT NULL DEFAULT 'OPEN',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ExceptionInboxItems_AlertCode\" ON \"dropshipops\".\"ExceptionInboxItems\" (\"AlertCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ExceptionInboxItems_Severity\" ON \"dropshipops\".\"ExceptionInboxItems\" (\"Severity\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ExceptionInboxItems_Status\" ON \"dropshipops\".\"ExceptionInboxItems\" (\"Status\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""OrgPaymentSettings"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""BankCode"" character varying(20) NOT NULL,
    ""AccountNumber"" character varying(40) NOT NULL,
    ""AccountName"" character varying(120) NOT NULL DEFAULT '',
    ""IsActive"" boolean NOT NULL DEFAULT true,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE INDEX IF NOT EXISTS \"IX_OrgPaymentSettings_IsActive\" ON \"dropshipops\".\"OrgPaymentSettings\" (\"IsActive\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ReportPulseSubscriptions"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""Code"" character varying(40) NOT NULL,
    ""Name"" character varying(180) NOT NULL,
    ""ReportKey"" character varying(60) NOT NULL DEFAULT 'revenue-pnl',
    ""ChannelFilter"" character varying(80) NOT NULL DEFAULT 'Tất cả',
    ""CategoryFilter"" character varying(100) NOT NULL DEFAULT 'Tất cả',
    ""Cadence"" character varying(24) NOT NULL DEFAULT 'DAILY',
    ""ScheduleTimeUtc"" character varying(16) NOT NULL DEFAULT '01:00',
    ""DayOfWeek"" character varying(16) NOT NULL DEFAULT 'MON',
    ""DeliveryChannel"" character varying(24) NOT NULL DEFAULT 'ZALO_ZNS',
    ""RecipientTarget"" character varying(200) NOT NULL DEFAULT '',
    ""IsEnabled"" boolean NOT NULL DEFAULT true,
    ""SendCount"" integer NOT NULL DEFAULT 0,
    ""LastDigestSummary"" character varying(600) NOT NULL DEFAULT '',
    ""LastSentAtUtc"" timestamp with time zone NULL,
    ""NextRunAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ReportPulseSubscriptions_Code\" ON \"dropshipops\".\"ReportPulseSubscriptions\" (\"Code\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ReportPulseSubscriptions_IsEnabled\" ON \"dropshipops\".\"ReportPulseSubscriptions\" (\"IsEnabled\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ReportPulseSubscriptions_NextRunAtUtc\" ON \"dropshipops\".\"ReportPulseSubscriptions\" (\"NextRunAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ThresholdAlertRules"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""Code"" character varying(40) NOT NULL,
    ""RuleName"" character varying(180) NOT NULL,
    ""MetricType"" character varying(40) NOT NULL DEFAULT 'COD_RETURN_RATE',
    ""ComparisonOp"" character varying(12) NOT NULL DEFAULT 'GT',
    ""ThresholdValue"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ChannelFilter"" character varying(80) NOT NULL DEFAULT 'Tất cả',
    ""Severity"" character varying(20) NOT NULL DEFAULT 'HIGH',
    ""CooldownMinutes"" integer NOT NULL DEFAULT 60,
    ""IsEnabled"" boolean NOT NULL DEFAULT true,
    ""TriggerCount"" integer NOT NULL DEFAULT 0,
    ""LastEvaluatedAtUtc"" timestamp with time zone NULL,
    ""LastTriggeredAtUtc"" timestamp with time zone NULL,
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ThresholdAlertRules_Code\" ON \"dropshipops\".\"ThresholdAlertRules\" (\"Code\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertRules_MetricType\" ON \"dropshipops\".\"ThresholdAlertRules\" (\"MetricType\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertRules_IsEnabled\" ON \"dropshipops\".\"ThresholdAlertRules\" (\"IsEnabled\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""ThresholdAlertEvents"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""EventCode"" character varying(48) NOT NULL,
    ""RuleId"" integer NOT NULL DEFAULT 0,
    ""RuleCode"" character varying(40) NOT NULL,
    ""RuleName"" character varying(180) NOT NULL,
    ""MetricType"" character varying(40) NOT NULL,
    ""ActualValue"" numeric(18,2) NOT NULL DEFAULT 0,
    ""ThresholdValue"" numeric(18,2) NOT NULL DEFAULT 0,
    ""Severity"" character varying(20) NOT NULL DEFAULT 'HIGH',
    ""EntityRef"" character varying(80) NOT NULL DEFAULT '',
    ""Summary"" character varying(500) NOT NULL,
    ""Recommendation"" character varying(300) NOT NULL DEFAULT '',
    ""Status"" character varying(24) NOT NULL DEFAULT 'OPEN',
    ""TriggeredAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""ResolvedAtUtc"" timestamp with time zone NULL
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ThresholdAlertEvents_EventCode\" ON \"dropshipops\".\"ThresholdAlertEvents\" (\"EventCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertEvents_RuleId\" ON \"dropshipops\".\"ThresholdAlertEvents\" (\"RuleId\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertEvents_MetricType\" ON \"dropshipops\".\"ThresholdAlertEvents\" (\"MetricType\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertEvents_Status\" ON \"dropshipops\".\"ThresholdAlertEvents\" (\"Status\");",
                "CREATE INDEX IF NOT EXISTS \"IX_ThresholdAlertEvents_TriggeredAtUtc\" ON \"dropshipops\".\"ThresholdAlertEvents\" (\"TriggeredAtUtc\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""SavedBiViews"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""ViewCode"" character varying(48) NOT NULL,
    ""Name"" character varying(140) NOT NULL,
    ""ScreenKey"" character varying(60) NOT NULL DEFAULT 'reports',
    ""ReportKey"" character varying(60) NOT NULL DEFAULT 'revenue-pnl',
    ""FiltersJson"" text NOT NULL DEFAULT '{{}}',
    ""CrossFiltersJson"" text NOT NULL DEFAULT '[]',
    ""IsPinned"" boolean NOT NULL DEFAULT false,
    ""OwnerKey"" character varying(120) NOT NULL DEFAULT 'public-workspace',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SavedBiViews_ViewCode\" ON \"dropshipops\".\"SavedBiViews\" (\"ViewCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SavedBiViews_ScreenKey\" ON \"dropshipops\".\"SavedBiViews\" (\"ScreenKey\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SavedBiViews_IsPinned\" ON \"dropshipops\".\"SavedBiViews\" (\"IsPinned\");",
                @"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""SharedSnapshots"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""SnapshotCode"" character varying(48) NOT NULL,
    ""Title"" character varying(200) NOT NULL,
    ""ReportKey"" character varying(60) NOT NULL DEFAULT 'revenue-pnl',
    ""FiltersJson"" text NOT NULL DEFAULT '{{}}',
    ""SummaryJson"" text NOT NULL DEFAULT '{{}}',
    ""PayloadJson"" text NOT NULL DEFAULT '{{}}',
    ""CreatedBy"" character varying(120) NOT NULL DEFAULT 'Chủ Shop Public',
    ""ExpiresAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ""ViewCount"" integer NOT NULL DEFAULT 0,
    ""IsRevoked"" boolean NOT NULL DEFAULT false
);",
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SharedSnapshots_SnapshotCode\" ON \"dropshipops\".\"SharedSnapshots\" (\"SnapshotCode\");",
                "CREATE INDEX IF NOT EXISTS \"IX_SharedSnapshots_ExpiresAtUtc\" ON \"dropshipops\".\"SharedSnapshots\" (\"ExpiresAtUtc\");"
            };

            try
            {
                await db.Database.ExecuteSqlRawAsync(string.Join("\n", ddlStatements));
            }
            catch
            {
                foreach (var sql in ddlStatements)
                {
                    await db.Database.ExecuteSqlRawAsync(sql);
                }
            }
        }

        await EnsureMediaSchemaAsync(db);

        logger.LogInformation("Lược đồ cơ sở dữ liệu DropshipOpsVN đã sẵn sàng ({Provider}).",
            db.Database.IsNpgsql() ? "PostgreSQL schema dropshipops" : "SQLite");
    }

    /// <summary>Safe ALTER/CREATE (idempotent) cho MediaAssets, RenderedVideoAssets + cột MasterProducts.ImageUrl trên DB đã tồn tại từ trước.</summary>
    private static async Task EnsureMediaSchemaAsync(AppDbContext db)
    {
        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS ""dropshipops"".""MediaAssets"" (
    ""Id"" character varying(40) PRIMARY KEY,
    ""OwnerType"" character varying(40) NOT NULL,
    ""OwnerId"" character varying(80) NOT NULL DEFAULT '',
    ""ContentType"" character varying(60) NOT NULL,
    ""Base64Data"" text NOT NULL,
    ""UpdatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS ""IX_MediaAssets_OwnerType_OwnerId"" ON ""dropshipops"".""MediaAssets"" (""OwnerType"", ""OwnerId"");
ALTER TABLE ""dropshipops"".""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ImageUrl"" character varying(400) NOT NULL DEFAULT '';
CREATE TABLE IF NOT EXISTS ""dropshipops"".""RenderedVideoAssets"" (
    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    ""VideoCode"" character varying(40) NOT NULL,
    ""SkuCode"" character varying(60) NOT NULL DEFAULT '',
    ""ProductName"" character varying(200) NOT NULL DEFAULT '',
    ""Title"" character varying(240) NOT NULL,
    ""Format"" character varying(60) NOT NULL DEFAULT '9:16 (540x960)',
    ""DurationSec"" double precision NOT NULL DEFAULT 0,
    ""FileSizeBytes"" bigint NOT NULL DEFAULT 0,
    ""VideoUrl"" character varying(400) NOT NULL,
    ""MimeType"" character varying(80) NOT NULL DEFAULT 'video/webm',
    ""ScriptSummary"" character varying(1000) NOT NULL DEFAULT '',
    ""CreatedBy"" character varying(100) NOT NULL DEFAULT 'Video Studio 9:16',
    ""CreatedAtUtc"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_VideoCode"" ON ""dropshipops"".""RenderedVideoAssets"" (""VideoCode"");
CREATE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_SkuCode"" ON ""dropshipops"".""RenderedVideoAssets"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_CreatedAtUtc"" ON ""dropshipops"".""RenderedVideoAssets"" (""CreatedAtUtc"");");
            return;
        }

        await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS ""MediaAssets"" (
    ""Id"" TEXT NOT NULL CONSTRAINT ""PK_MediaAssets"" PRIMARY KEY,
    ""OwnerType"" TEXT NOT NULL,
    ""OwnerId"" TEXT NOT NULL DEFAULT '',
    ""ContentType"" TEXT NOT NULL,
    ""Base64Data"" TEXT NOT NULL,
    ""UpdatedAtUtc"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_MediaAssets_OwnerType_OwnerId"" ON ""MediaAssets"" (""OwnerType"", ""OwnerId"");
CREATE TABLE IF NOT EXISTS ""RenderedVideoAssets"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RenderedVideoAssets"" PRIMARY KEY AUTOINCREMENT,
    ""VideoCode"" TEXT NOT NULL,
    ""SkuCode"" TEXT NOT NULL DEFAULT '',
    ""ProductName"" TEXT NOT NULL DEFAULT '',
    ""Title"" TEXT NOT NULL,
    ""Format"" TEXT NOT NULL DEFAULT '9:16 (540x960)',
    ""DurationSec"" REAL NOT NULL DEFAULT 0,
    ""FileSizeBytes"" INTEGER NOT NULL DEFAULT 0,
    ""VideoUrl"" TEXT NOT NULL,
    ""MimeType"" TEXT NOT NULL DEFAULT 'video/webm',
    ""ScriptSummary"" TEXT NOT NULL DEFAULT '',
    ""CreatedBy"" TEXT NOT NULL DEFAULT 'Video Studio 9:16',
    ""CreatedAtUtc"" TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_VideoCode"" ON ""RenderedVideoAssets"" (""VideoCode"");
CREATE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_SkuCode"" ON ""RenderedVideoAssets"" (""SkuCode"");
CREATE INDEX IF NOT EXISTS ""IX_RenderedVideoAssets_CreatedAtUtc"" ON ""RenderedVideoAssets"" (""CreatedAtUtc"");");

        var conn = db.Database.GetDbConnection();
        var wasClosed = conn.State != System.Data.ConnectionState.Open;
        if (wasClosed) await conn.OpenAsync();
        try
        {
            await VinaCore.Core.Data.VinaSafeMigrator.EnsureColumnAsync(
                conn, "MasterProducts", "ImageUrl", "TEXT NOT NULL DEFAULT ''", isPostgreSql: false);
        }
        finally
        {
            if (wasClosed) await conn.CloseAsync();
        }
    }

    public static async Task<T> ExecuteInTransactionAsync<T>(
        AppDbContext db,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async () =>
        {
            if (attempt > 0)
            {
                db.ChangeTracker.Clear();
            }
            attempt++;

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var result = await operation(ct);
            await tx.CommitAsync(ct);
            return result;
        });
    }

    public static bool CaseInsensitiveMatch(AppDbContext db, string? value, string pattern)
    {
        if (value == null) return false;
        return db.Database.IsNpgsql()
            ? EF.Functions.ILike(value, pattern)
            : EF.Functions.Like(value, pattern);
    }

    private static string ConvertPostgresUriToNpgsql(string uriText)
    {
        var uri = new Uri(uriText);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.TrimStart('/');
        var port = uri.Port > 0 ? uri.Port : 5432;

        var builder = new StringBuilder();
        builder.Append($"Host={uri.Host};Port={port};Database={database};Username={username};Password={password};");
        if (uriText.Contains("sslmode=require", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Contains("neon.tech", StringComparison.OrdinalIgnoreCase))
        {
            builder.Append("SSL Mode=Require;Trust Server Certificate=true;");
        }
        return builder.ToString();
    }
}
