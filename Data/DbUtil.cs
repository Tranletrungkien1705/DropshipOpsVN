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
CREATE INDEX IF NOT EXISTS ""IX_MasterReturnSlaTemplates_Category"" ON ""MasterReturnSlaTemplates"" (""Category"");");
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
                "CREATE INDEX IF NOT EXISTS \"IX_MasterReturnSlaTemplates_Category\" ON \"dropshipops\".\"MasterReturnSlaTemplates\" (\"Category\");"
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

        logger.LogInformation("Lược đồ cơ sở dữ liệu DropshipOpsVN đã sẵn sàng ({Provider}).",
            db.Database.IsNpgsql() ? "PostgreSQL schema dropshipops" : "SQLite");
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
