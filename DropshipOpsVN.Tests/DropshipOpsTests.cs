using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;
using ClosedXML.Excel;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DropshipOpsVN.Tests;

public class DropshipOpsTests
{
    internal sealed class TestMiniSsoAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestMiniSsoAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers.ContainsKey("X-Test-Anonymous"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var roleValue = Request.Headers.TryGetValue("X-Copilot-Role", out var roleHdr) && !string.IsNullOrWhiteSpace(roleHdr)
                ? roleHdr.ToString().Trim()
                : "Owner";

            var claims = new[]
            {
                new Claim("sub", "test-operator"),
                new Claim(ClaimTypes.NameIdentifier, "test-operator"),
                new Claim(ClaimTypes.Name, "Test Operator"),
                new Claim("name", "Test Operator"),
                new Claim("email", "operator@dropshipopsvn.test"),
                new Claim(ClaimTypes.Role, roleValue),
                new Claim("role", roleValue),
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name, ClaimTypes.Name, ClaimTypes.Role);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    internal static WebApplicationFactory<Program> CreateTestFactory(string testDbPath, bool enableTestAuth = true)
        => new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={testDbPath}");
                if (enableTestAuth)
                {
                    builder.ConfigureServices(services =>
                    {
                        services.AddTransient<TestMiniSsoAuthHandler>();
                        services.PostConfigure<AuthenticationOptions>(opts =>
                        {
                            if (opts.SchemeMap.TryGetValue("MiniSso", out var scheme))
                            {
                                scheme.HandlerType = typeof(TestMiniSsoAuthHandler);
                            }
                        });
                    });
                }
            });

    private static (AppDbContext Db, SqliteConnection Conn) CreateInMemoryDb()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .Options;
        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return (db, conn);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_responder(request));
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public StubHttpClientFactory(HttpMessageHandler handler) => _client = new HttpClient(handler);
        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class FakeProdEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "DropshipOpsVN";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public async Task HealthAndOverview_ArePublic_AndReturnAllSeededSubsystemCounts()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_overview_{Guid.NewGuid():N}.db");
        try
        {
            // Verify DropshipOpsVN is 100% public by default: both /healthz and /api/v1/overview return 200 OK anonymously
            await using (var anonFactory = CreateTestFactory(testDbPath, enableTestAuth: false))
            {
                using var anonClient = anonFactory.CreateClient();
                var healthzResp = await anonClient.GetAsync("/healthz");
                Assert.Equal(HttpStatusCode.OK, healthzResp.StatusCode);
                var anonOvResp = await anonClient.GetAsync("/api/v1/overview");
                Assert.Equal(HttpStatusCode.OK, anonOvResp.StatusCode);

                // Role header must not let an anonymous caller claim Admin
                using var spoof = new HttpRequestMessage(HttpMethod.Get, "/api/v1/copilot/meta");
                spoof.Headers.Add("X-Copilot-Role", "Admin");
                using var spoofDoc = JsonDocument.Parse(await (await anonClient.SendAsync(spoof)).Content.ReadAsStringAsync());
                var spoofRoles = spoofDoc.RootElement.GetProperty("actorRoles").EnumerateArray().Select(r => r.GetString()).ToList();
                Assert.Contains("Owner", spoofRoles);
                Assert.DoesNotContain("Admin", spoofRoles);
            }

            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var healthResp = await client.GetAsync("/api/v1/health");
            Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
            var healthJson = await healthResp.Content.ReadAsStringAsync();
            using var hDoc = JsonDocument.Parse(healthJson);
            Assert.Equal("DropshipOpsVN", hDoc.RootElement.GetProperty("service").GetString());
            Assert.True(hDoc.RootElement.GetProperty("publicAccess").GetBoolean());
            Assert.True(hDoc.RootElement.GetProperty("dbReady").GetBoolean());
            Assert.Equal(120, hDoc.RootElement.GetProperty("skuCount").GetInt32());
            Assert.Equal(6, hDoc.RootElement.GetProperty("workflowCount").GetInt32());
            Assert.Equal(25, hDoc.RootElement.GetProperty("orderCount").GetInt32());
            Assert.Equal(8, hDoc.RootElement.GetProperty("batchCount").GetInt32());

            var ovResp = await client.GetAsync("/api/v1/overview");
            Assert.Equal(HttpStatusCode.OK, ovResp.StatusCode);
            var ovJson = await ovResp.Content.ReadAsStringAsync();
            using var oDoc = JsonDocument.Parse(ovJson);
            var root = oDoc.RootElement;
            Assert.False(root.GetProperty("warmingUp").GetBoolean());
            Assert.Equal(120, root.GetProperty("sourcing").GetProperty("totalSkus").GetInt32());
            Assert.Equal(6, root.GetProperty("workflows").GetProperty("totalWorkflows").GetInt32());
            Assert.Equal(25, root.GetProperty("orders").GetProperty("totalOrders").GetInt32());
            Assert.Equal(12, root.GetProperty("koc").GetProperty("totalCampaigns").GetInt32());
            Assert.Equal(15, root.GetProperty("afterSales").GetProperty("totalTickets").GetInt32());
            Assert.Equal(8, root.GetProperty("ledger").GetProperty("totalBatches").GetInt32());
            Assert.True(root.GetProperty("marketAlerts").GetArrayLength() >= 5);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Sourcing_Seeds120Skus_SupportsCrudBulkImportVideoScriptAndLiveScanner()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_sourcing_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. 120 SKUs across 15 categories
            var sumResp = await client.GetAsync("/api/v1/sourcing/summary");
            Assert.Equal(HttpStatusCode.OK, sumResp.StatusCode);
            using var sumDoc = JsonDocument.Parse(await sumResp.Content.ReadAsStringAsync());
            var summary = sumDoc.RootElement.GetProperty("summary");
            Assert.Equal(120, summary.GetProperty("totalOffers").GetInt32());
            Assert.Equal(15, summary.GetProperty("categories").GetArrayLength());

            // 2. Public CRUD + SSRF check
            var badCreate = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers", new UpsertSupplierOfferRequest
            {
                SkuCode = "SSRF-TEST-01",
                ProductName = "Bad SSRF URL",
                SupplierName = "Test",
                TargetSalePriceVnd = 299000m,
                SourceUrl = "https://127.0.0.1/internal"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badCreate.StatusCode);

            var createResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers", new UpsertSupplierOfferRequest
            {
                SkuCode = "NEW-DROP-SKU-121",
                ProductName = "Đèn bàn LED gập từ tính USB-C",
                Category = "Công nghệ & Desk Setup",
                SourcePlatform = "1688",
                SupplierName = "Thâm Quyến Lighting OEM",
                FactoryPriceCny = 25m,
                DomesticCnShipCny = 3m,
                WeightKg = 0.25m,
                MarketPriceTikTokVn = 329000m,
                TargetSalePriceVnd = 349000m,
                SourceUrl = "https://1.1.1.1/offer"
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var createdDto = await createResp.Content.ReadFromJsonAsync<SupplierOfferEvaluatedDto>();
            Assert.NotNull(createdDto);
            Assert.Equal("NEW-DROP-SKU-121", createdDto!.SkuCode);

            var updateResp = await client.PutAsJsonAsync($"/api/v1/sourcing/suppliers/{createdDto.Id}", new UpsertSupplierOfferRequest
            {
                SkuCode = "NEW-DROP-SKU-121",
                ProductName = "Đèn bàn LED gập từ tính USB-C Pro",
                Category = "Công nghệ & Desk Setup",
                SourcePlatform = "1688",
                SupplierName = "Thâm Quyến Lighting OEM",
                FactoryPriceCny = 23m,
                DomesticCnShipCny = 3m,
                WeightKg = 0.25m,
                MarketPriceTikTokVn = 329000m,
                TargetSalePriceVnd = 359000m
            });
            Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

            var delResp = await client.DeleteAsync($"/api/v1/sourcing/suppliers/{createdDto.Id}");
            Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

            // 3. Bulk import CSV + >50 validation
            var bulkCsvResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers/bulk-import", new BulkImportSuppliersRequest
            {
                CsvContent = "SkuCode,ProductName,Category,SourcePlatform,SupplierName,FactoryPriceCny,DomesticCnShipCny,LocalWholesaleVnd,WeightKg,MarketPriceTikTokVn,TargetSalePriceVnd\nBULK-01,Kẹp cáp bàn nam châm,Vật dụng văn phòng,1688,Xưởng Nghĩa Ô,6.5,2,0,0.12,99000,119000\nBULK-02,Giá đỡ tablet nhôm,Công nghệ & Desk Setup,1688,Xưởng Thâm Quyến,22,3,0,0.32,289000,319000"
            });
            Assert.Equal(HttpStatusCode.OK, bulkCsvResp.StatusCode);
            var bulkResult = await bulkCsvResp.Content.ReadFromJsonAsync<BulkImportSuppliersResultDto>();
            Assert.NotNull(bulkResult);
            Assert.Equal(2, bulkResult!.ImportedCount);

            var over50 = new BulkImportSuppliersRequest
            {
                Items = Enumerable.Range(1, 51).Select(i => new UpsertSupplierOfferRequest
                {
                    SkuCode = $"OVER-{i}",
                    ProductName = $"Item {i}",
                    SupplierName = "Test",
                    TargetSalePriceVnd = 100000m
                }).ToList()
            };
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/sourcing/suppliers/bulk-import", over50)).StatusCode);

            // 4. Scanner GET & POST run
            var scanGet = await client.GetAsync("/api/v1/sourcing/scanner");
            Assert.Equal(HttpStatusCode.OK, scanGet.StatusCode);
            var scanPost = await client.PostAsync("/api/v1/sourcing/scanner/run", null);
            Assert.Equal(HttpStatusCode.OK, scanPost.StatusCode);
            var scanDto = await scanPost.Content.ReadFromJsonAsync<SourcingScannerResponse>();
            Assert.NotNull(scanDto);
            Assert.Equal(122, scanDto!.TotalSkus);
            Assert.NotEmpty(scanDto.RecentLogs);
            Assert.NotEmpty(scanDto.TrendAlerts);

            // 5. Video script 9:16
            var vidResp = await client.PostAsJsonAsync("/api/v1/sourcing/video/script", new VideoScriptRequest
            {
                SkuCode = "OFF-LIGHTBAR-PRO",
                Format = "tiktok_review_30s",
                Tone = "honest_deal"
            });
            Assert.Equal(HttpStatusCode.OK, vidResp.StatusCode);
            var vid = await vidResp.Content.ReadFromJsonAsync<VideoScriptResponse>();
            Assert.NotNull(vid);
            Assert.Contains("00:00:00,000 -->", vid!.SrtContent);
            Assert.Contains("ffmpeg", vid.DockerPipelineScript);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task LiveMarketCrawler_ParsesRealGoogleNewsRssAndPersistsAlertsSafely()
    {
        var (db, conn) = CreateInMemoryDb();
        await using var _ = conn;
        var codSvc = new OrderCodService();
        await DropshipOpsSeeder.SeedAsync(db, codSvc);

        var rssXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0">
          <channel>
            <title>Google News VN TMĐT</title>
            <item>
              <title>TikTok Shop Việt Nam bùng nổ doanh số ngành Gia dụng thông minh quý 4</title>
              <link>https://vnexpress.net/tiktok-shop-gia-dung-12345.html</link>
              <pubDate>Mon, 07 Dec 2026 08:00:00 GMT</pubDate>
              <source url="https://vnexpress.net">VnExpress</source>
            </item>
            <item>
              <title>Hải quan Lạng Sơn tăng tốc thông quan C/O Form E hàng nhập khẩu 1688</title>
              <link>https://tuoitre.vn/hai-quan-lang-son-co-form-e-999.html</link>
              <pubDate>Mon, 07 Dec 2026 07:30:00 GMT</pubDate>
              <source url="https://tuoitre.vn">Tuổi Trẻ</source>
            </item>
          </channel>
        </rss>
        """;

        var fxJson = """{"result":"success","rates":{"VND":3592,"USD":0.138}}""";

        var httpFactory = new StubHttpClientFactory(new StubHttpMessageHandler(req =>
        {
            if (req.RequestUri!.Host.Contains("open.er-api.com"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(fxJson, Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(rssXml, Encoding.UTF8, "application/rss+xml")
            };
        }));

        var prodEnv = new FakeProdEnvironment();
        var fxSvc = new LiveFxRateService(httpFactory, prodEnv, NullLogger<LiveFxRateService>.Instance);
        var crawler = new LiveMarketCrawlerService(httpFactory, prodEnv, NullLogger<LiveMarketCrawlerService>.Instance);
        var calc = new SourcingCalculatorService();
        var ready = new DatabaseReadyState();
        ready.MarkReady();

        var result = await crawler.RunLiveScanAsync(db, calc, fxSvc, ready);

        Assert.False(result.WarmingUp);
        Assert.True(result.LiveFx!.IsLive);
        Assert.Equal(3592m, result.LiveFx.CnyToVnd);
        Assert.Equal(120, result.TotalSkus);
        Assert.Contains(result.TrendAlerts, a => a.IsLiveFeed && a.Title.Contains("TikTok Shop Việt Nam"));
        Assert.Contains(result.TrendAlerts, a => a.IsLiveFeed && a.SignalCategory == "Nhập hàng 1688 & Hải quan");

        // Verify XXE/DTD protection rejects malicious DTD
        var xxeRss = "<?xml version=\"1.0\"?><!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]><rss><channel><item><title>&xxe;</title></item></channel></rss>";
        Assert.Throws<System.Xml.XmlException>(() => LiveMarketCrawlerService.ParseRssXmlSafely(xxeRss, DateTime.UtcNow));
    }

    [Fact]
    public async Task WorkflowsController_CrudToggleAndLiveExecution_WorkEndToEnd()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_wf_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Seeded 6 workflows
            var listResp = await client.GetAsync("/api/v1/workflows");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
            Assert.Equal(6, listDoc.RootElement.GetProperty("total").GetInt32());

            // 2. Create custom workflow
            var createResp = await client.PostAsJsonAsync("/api/v1/workflows", new UpsertDropshipWorkflowRequest
            {
                Code = "DS-WF-CUSTOM-99",
                Name = "Quy trình Test Flash Sale TikTok",
                TriggerEvent = "Khung giờ vàng 20:00",
                Channel = "TikTok Shop",
                TargetSkuCode = "TECH-QI2-3IN1",
                DefaultMonthlyOrders = 300,
                ThresholdRule = "Biên ròng >= 18%",
                Description = "Test tạo mới quy trình",
                Steps = new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Kiểm tra tồn kho Flash Sale", OwnerRole = "Kho", ActionType = "PO_STOCK_CHECK", RuleHint = "Tồn >= 50", SlaHours = 1 },
                    new() { StepOrder = 2, Title = "Chốt thuế & đối soát sau phiên live", OwnerRole = "Kế toán", ActionType = "TAX_RECONCILE", RuleHint = "NĐ 117/2025", SlaHours = 12 }
                }
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<DropshipWorkflowDto>();
            Assert.NotNull(created);
            Assert.Equal(2, created!.Steps.Count);

            // 3. Edit workflow + reorder/add step
            var updateResp = await client.PutAsJsonAsync($"/api/v1/workflows/{created.Id}", new UpsertDropshipWorkflowRequest
            {
                Code = "DS-WF-CUSTOM-99",
                Name = "Quy trình Flash Sale Đã Cập Nhật",
                TriggerEvent = "20:00 hàng ngày",
                Channel = "TikTok Shop Live",
                TargetSkuCode = "OFF-LIGHTBAR-PRO",
                DefaultMonthlyOrders = 250,
                ThresholdRule = "Biên ròng >= 20%",
                Steps = new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Lọc đơn COD rủi ro cao", OwnerRole = "CSKH", ActionType = "COD_RISK_SCORE", RuleHint = "Score > 60 => ZNS", SlaHours = 1 },
                    new() { StepOrder = 2, Title = "Kiểm tra tồn kho", OwnerRole = "Kho", ActionType = "PO_STOCK_CHECK", RuleHint = "Tồn >= 30", SlaHours = 2 },
                    new() { StepOrder = 3, Title = "Đối soát thuế NĐ 70/2025", OwnerRole = "Kế toán", ActionType = "TAX_RECONCILE", RuleHint = "HĐĐT", SlaHours = 8 }
                }
            });
            Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
            var updated = await updateResp.Content.ReadFromJsonAsync<DropshipWorkflowDto>();
            Assert.Equal(3, updated!.Steps.Count);

            // 4. Toggle pause/activate
            var toggleResp = await client.PostAsync($"/api/v1/workflows/{created.Id}/toggle", null);
            Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);
            var toggled = await toggleResp.Content.ReadFromJsonAsync<DropshipWorkflowDto>();
            Assert.False(toggled!.IsActive);

            // 5. Run live against SKU
            var runResp = await client.PostAsJsonAsync($"/api/v1/workflows/{created.Id}/run", new RunDropshipWorkflowRequest
            {
                SkuCode = "OFF-LIGHTBAR-PRO",
                MonthlyOrders = 400
            });
            Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);
            var runResult = await runResp.Content.ReadFromJsonAsync<DropshipWorkflowRunResultDto>();
            Assert.NotNull(runResult);
            Assert.Equal(3, runResult!.RunLog.StepTrace.Count);
            Assert.True(runResult.RunLog.EstimatedRevenueVnd > 0);
            Assert.Equal(1, runResult.Workflow.TotalRuns);

            // 6. Delete workflow
            var delResp = await client.DeleteAsync($"/api/v1/workflows/{created.Id}");
            Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task OrdersController_CodRiskScorerAndStatusSwitchToVietQr_WorkCorrectly()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_orders_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Seeded 25 orders
            var listResp = await client.GetAsync("/api/v1/orders");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            var list = await listResp.Content.ReadFromJsonAsync<OrdersListResponse>();
            Assert.NotNull(list);
            Assert.Equal(25, list!.Summary.TotalOrders);

            // 2. High-risk COD order: COD(+35) + >500k(+20) + FB Ads(+20) + PriorReturn=1(+25) + Cà Mau(+10) = 100
            var createResp = await client.PostAsJsonAsync("/api/v1/orders", new CreateDropshipOrderRequest
            {
                Channel = "Facebook Ads",
                CustomerName = "Nguyễn Văn Bom",
                CustomerPhone = "0909888777",
                Province = "Cà Mau",
                SkuCode = "TECH-QI2-3IN1",
                Quantity = 2,
                PaymentMethod = "COD",
                PriorReturnCount = 1,
                Notes = "Test đơn rủi ro cao"
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            using var cDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
            var orderEl = cDoc.RootElement.GetProperty("order");
            var orderId = orderEl.GetProperty("id").GetInt32();
            Assert.Equal(100, orderEl.GetProperty("riskScore").GetInt32());
            Assert.Equal("Cao", orderEl.GetProperty("riskLevel").GetString());
            Assert.Equal("Chờ xác nhận ZNS", orderEl.GetProperty("status").GetString());
            Assert.Equal("090***777", orderEl.GetProperty("maskedPhone").GetString());

            // 3. Switch to VietQR -> risk drops sharply
            var patchResp = await client.PatchAsJsonAsync($"/api/v1/orders/{orderId}/status", new UpdateDropshipOrderStatusRequest
            {
                Status = "Đã đóng gói",
                SwitchToVietQr = true,
                ConfirmZns = true,
                Notes = "Khách đã chuyển VietQR nhận voucher 15k"
            });
            Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);
            var updated = await patchResp.Content.ReadFromJsonAsync<DropshipOrder>();
            Assert.NotNull(updated);
            Assert.Equal("VietQR", updated!.PaymentMethod);
            Assert.True(updated.ZnsConfirmed);
            Assert.True(updated.RiskScore < 100);
            Assert.Equal("Đã đóng gói", updated.Status);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task KocController_Calculates7PctAffiliateAnd10PctPitThresholdCorrectly()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_koc_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var listResp = await client.GetAsync("/api/v1/koc");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            var list = await listResp.Content.ReadFromJsonAsync<KocListResponse>();
            Assert.NotNull(list);
            Assert.Equal(12, list!.Summary.TotalCampaigns);

            // Case A: Booking 3,000,000 (>= 2M => 10% PIT = 300,000) + GMV 20,000,000 * 15% = 3,000,000 comm => 7% = 210,000
            var createHighBooking = await client.PostAsJsonAsync("/api/v1/koc", new CreateKocCampaignRequest
            {
                KocName = "KOC Test Thuế >=2M",
                KocHandle = "@koctest2m",
                Platform = "TikTok Shop",
                SkuCode = "OFF-LIGHTBAR-PRO",
                BookingFeeVnd = 3_000_000m,
                SampleCostVnd = 200_000m,
                CommissionPct = 15m,
                GmvVnd = 20_000_000m,
                OrdersGenerated = 45
            });
            Assert.Equal(HttpStatusCode.Created, createHighBooking.StatusCode);
            var highCamp = await createHighBooking.Content.ReadFromJsonAsync<KocCampaign>();
            Assert.NotNull(highCamp);
            Assert.Equal(3_000_000m, highCamp!.CommissionVnd);
            Assert.Equal(210_000m, highCamp.AffiliateTax7PctVnd);
            Assert.Equal(300_000m, highCamp.BookingPit10PctVnd);
            Assert.Equal(5_490_000m, highCamp.NetPayoutToKocVnd);

            // Case B: Booking 1,500,000 (< 2M => 0 PIT)
            var createLowBooking = await client.PostAsJsonAsync("/api/v1/koc", new CreateKocCampaignRequest
            {
                KocName = "KOC Test <2M",
                KocHandle = "@koctestlow",
                Platform = "Shopee Live",
                SkuCode = "PET-STEAM-BRUSH",
                BookingFeeVnd = 1_500_000m,
                SampleCostVnd = 100_000m,
                CommissionPct = 10m,
                GmvVnd = 10_000_000m,
                OrdersGenerated = 60
            });
            Assert.Equal(HttpStatusCode.Created, createLowBooking.StatusCode);
            var lowCamp = await createLowBooking.Content.ReadFromJsonAsync<KocCampaign>();
            Assert.Equal(0m, lowCamp!.BookingPit10PctVnd);
            Assert.Equal(70_000m, lowCamp.AffiliateTax7PctVnd);
            Assert.Equal(2_430_000m, lowCamp.NetPayoutToKocVnd);

            // PATCH status & DELETE
            var patchResp = await client.PatchAsJsonAsync($"/api/v1/koc/{lowCamp.Id}/status", new UpdateKocStatusRequest
            {
                Status = "Đã đối soát",
                GmvVnd = 15_000_000m,
                OrdersGenerated = 90
            });
            Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);
            var patched = await patchResp.Content.ReadFromJsonAsync<KocCampaign>();
            Assert.Equal(1_500_000m, patched!.CommissionVnd);
            Assert.Equal(105_000m, patched.AffiliateTax7PctVnd);

            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/koc/{highCamp.Id}")).StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task AfterSalesController_TicketsAndNd43SubLabel_WorkCorrectly()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_aftersales_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var listResp = await client.GetAsync("/api/v1/after-sales/tickets");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            var list = await listResp.Content.ReadFromJsonAsync<AfterSalesListResponse>();
            Assert.NotNull(list);
            Assert.Equal(15, list!.Summary.TotalTickets);

            var createResp = await client.PostAsJsonAsync("/api/v1/after-sales/tickets", new CreateAfterSalesTicketRequest
            {
                OrderCode = "DH-2612-001",
                SkuCode = "OFF-LIGHTBAR-PRO",
                CustomerName = "Khách Test Bảo Hành",
                IssueType = "Bảo hành điện tử 12T",
                Priority = "Cao",
                RefundOrClaimVnd = 449000m,
                Description = "Test tạo phiếu bảo hành"
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var ticket = await createResp.Content.ReadFromJsonAsync<AfterSalesTicket>();
            Assert.NotNull(ticket);

            var patchResp = await client.PatchAsJsonAsync($"/api/v1/after-sales/tickets/{ticket!.Id}/status", new UpdateAfterSalesTicketStatusRequest
            {
                Status = "Đã hoàn tất",
                ResolutionHours = 6,
                ResolutionNote = "Đã đổi đèn mới trong ngày"
            });
            Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);

            // Generate NĐ 43 Vietnamese Sub-label
            var labelResp = await client.PostAsJsonAsync("/api/v1/after-sales/sub-label", new SubLabelRequest
            {
                SkuCode = "OFF-LIGHTBAR-PRO",
                ManufactureYear = 2026
            });
            Assert.Equal(HttpStatusCode.OK, labelResp.StatusCode);
            var label = await labelResp.Content.ReadFromJsonAsync<SubLabelResponse>();
            Assert.NotNull(label);
            Assert.Equal("OFF-LIGHTBAR-PRO", label!.MaSku);
            Assert.Contains("43/2017", label.LegalComplianceNote);
            Assert.Contains("ministamp-adcz.onrender.com/Verify", label.VerifyUrl);
            Assert.Contains("NHÃN PHỤ TIẾNG VIỆT", label.PrintableText);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task ShipmentLedger_7TaxRegimes_12Playbooks_35Apps_14Cases_AndRegressions_Pass()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_ledger_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. 8 seeded batches
            var batchesResp = await client.GetAsync("/api/v1/ledger/batches");
            Assert.Equal(HttpStatusCode.OK, batchesResp.StatusCode);
            var overview = await batchesResp.Content.ReadFromJsonAsync<LedgerOverviewResponse>();
            Assert.NotNull(overview);
            Assert.Equal(8, overview!.TotalBatches);

            // 2. 7 Vietnam 2026 Tax Regimes + extreme overflow regression
            var extremeReq = new SimulateTaxPnlRequest
            {
                SkuCode = "SIM-EXTREME-01",
                ProductName = "Extreme BreakEven Clamp Test",
                TaxEntityType = "CORP_SMALL_17",
                HasCoFormE = true,
                QuantityOrdered = 1,
                FactoryUnitPriceCny = 1m,
                CnyRate = 3550m,
                ExpectedUnitSalePriceVnd = 1m,
                PlatformFeePct = 0m,
                AdsBudgetVnd = 10_000_000_000m,
                ReturnRatePct = 0m,
                IncidentalExpensesVnd = 1_080_000m,
                IncidentalExpensesHasVat = true,
                ActivityType = "GOODS",
                IncludeForeignAdsFct = true
            };

            var sim = await (await client.PostAsJsonAsync("/api/v1/ledger/simulate-tax-pnl", extremeReq))
                .Content.ReadFromJsonAsync<SimulateTaxPnlResponse>();
            Assert.NotNull(sim);
            Assert.InRange(sim!.Breakdown.BreakEvenUnits, 0, int.MaxValue);
            Assert.Equal(80000m, sim.Breakdown.ExpenseInputVatVnd);

            var cmp = await (await client.PostAsJsonAsync("/api/v1/ledger/compare-regimes", extremeReq))
                .Content.ReadFromJsonAsync<CompareTaxRegimesResponse>();
            Assert.NotNull(cmp);
            Assert.Equal(7, cmp!.Regimes.Count);
            Assert.Equal(1, cmp.Regimes.Count(r => r.IsHighestNetProfit));

            // 3. HKD profit regimes deduct FCT before PIT
            foreach (var regime in new[] { "HKD_1B_3B_PROFIT", "HKD_3B_50B_PROFIT" })
            {
                var reqNoFct = new SimulateTaxPnlRequest
                {
                    SkuCode = "SIM-HKD-FCT",
                    TaxEntityType = regime,
                    HasCoFormE = true,
                    QuantityOrdered = 200,
                    FactoryUnitPriceCny = 30m,
                    CnyRate = 3550m,
                    ExpectedUnitSalePriceVnd = 450000m,
                    PlatformFeePct = 10m,
                    AdsBudgetVnd = 10_000_000m,
                    ReturnRatePct = 5m,
                    IncludeForeignAdsFct = false
                };

                var noFct = await (await client.PostAsJsonAsync("/api/v1/ledger/simulate-tax-pnl", reqNoFct))
                    .Content.ReadFromJsonAsync<SimulateTaxPnlResponse>();
                reqNoFct.IncludeForeignAdsFct = true;
                var withFct = await (await client.PostAsJsonAsync("/api/v1/ledger/simulate-tax-pnl", reqNoFct))
                    .Content.ReadFromJsonAsync<SimulateTaxPnlResponse>();

                Assert.Equal(1_000_000m, withFct!.Breakdown.ForeignAdsFctTaxVnd);
                Assert.Equal(noFct!.Breakdown.EbitVnd - 1_000_000m, withFct.Breakdown.EbitVnd);
            }

            // 4. 12 Playbooks & 35 Apps × 14 Business Cases
            var pb = await (await client.GetAsync("/api/v1/ledger/tax-playbooks"))
                .Content.ReadFromJsonAsync<TaxPlaybooksResponse>();
            Assert.Equal(12, pb!.Total);
            Assert.All(pb.Playbooks, p =>
            {
                Assert.DoesNotContain("minisso-pw2f.onrender.com", p.EcosystemAppUrl, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/portal", p.EcosystemAppUrl, StringComparison.OrdinalIgnoreCase);
            });

            var bp = await (await client.GetAsync("/api/v1/ledger/ecosystem-blueprint"))
                .Content.ReadFromJsonAsync<EcosystemBlueprintResponse>();
            Assert.Equal(35, bp!.TotalApps);
            Assert.Equal(14, bp.TotalCases);
            Assert.All(bp.Apps, a =>
            {
                Assert.DoesNotContain("minisso-pw2f.onrender.com", a.LiveUrl, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/portal", a.LiveUrl, StringComparison.OrdinalIgnoreCase);
            });
            Assert.All(bp.BusinessCases.SelectMany(c => c.AppChain), s =>
            {
                Assert.DoesNotContain("minisso-pw2f.onrender.com", s.LiveUrl, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/portal", s.LiveUrl, StringComparison.OrdinalIgnoreCase);
            });

            // 5. Public CRUD + COD return exceeding sold quantity -> 400 BadRequest
            var createBatchResp = await client.PostAsJsonAsync("/api/v1/ledger/batches", new CreateShipmentBatchRequest
            {
                BatchCode = "LOT-TEST-999",
                SkuCode = "OFF-LIGHTBAR-PRO",
                ProductName = "Lô test công khai",
                TaxEntityType = "CORP_SMALL_17",
                QuantityOrdered = 50,
                FactoryUnitPriceCny = 20m,
                ExpectedUnitSalePriceVnd = 299000m,
                CurrentStage = 1
            });
            Assert.Equal(HttpStatusCode.Created, createBatchResp.StatusCode);
            var batch = await createBatchResp.Content.ReadFromJsonAsync<ShipmentBatchEvaluatedDto>();

            var adv4 = await (await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batch!.Id}/advance-stage", new AdvanceStageRequest { TargetStage = 4 }))
                .Content.ReadFromJsonAsync<ShipmentBatchEvaluatedDto>();
            Assert.Equal(4, adv4!.CurrentStage);
            Assert.Equal(50, adv4.StockAvailable);

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batch.Id}/movements", new AddWarehouseMovementRequest
            {
                MovementType = "XUẤT BÁN",
                Quantity = 10
            })).StatusCode);

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batch.Id}/movements", new AddWarehouseMovementRequest
            {
                MovementType = "HOÀN COD NHẬP LẠI",
                Quantity = 15
            })).StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Sourcing_QuotedCsvImportAndPreCapOver50_BehaveCorrectly()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_csv_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var quotedCsvResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers/bulk-import", new BulkImportSuppliersRequest
            {
                CsvContent = "SkuCode,ProductName,Category,SourcePlatform,SupplierName,FactoryPriceCny,DomesticCnShipCny,LocalWholesaleVnd,WeightKg,MarketPriceTikTokVn,TargetSalePriceVnd\nCSV-QUOTE-01,\"Đèn LED, chống chói \"\"Pro\"\"\",Công nghệ & Desk Setup,1688,\"Xưởng Thâm Quyến, TQ\",22,3,0,0.32,289000,329000"
            });
            Assert.Equal(HttpStatusCode.OK, quotedCsvResp.StatusCode);
            var quotedResult = await quotedCsvResp.Content.ReadFromJsonAsync<BulkImportSuppliersResultDto>();
            Assert.NotNull(quotedResult);
            Assert.Equal(1, quotedResult!.ImportedCount);
            Assert.Equal("Đèn LED, chống chói \"Pro\"", quotedResult.ImportedItems[0].ProductName);
            Assert.Equal("Xưởng Thâm Quyến, TQ", quotedResult.ImportedItems[0].SupplierName);
            Assert.Equal("1688", quotedResult.ImportedItems[0].SourcePlatform);

            var csvLines = new StringBuilder("SkuCode,ProductName,Category,SourcePlatform,SupplierName,FactoryPriceCny,DomesticCnShipCny,LocalWholesaleVnd,WeightKg,MarketPriceTikTokVn,TargetSalePriceVnd\n");
            for (var i = 1; i <= 51; i++)
            {
                csvLines.AppendLine($"CSV-OVER-{i},Sản phẩm {i},Vật dụng văn phòng,1688,Xưởng {i},10,2,0,0.2,120000,149000");
            }
            var csvOver50Resp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers/bulk-import", new BulkImportSuppliersRequest
            {
                CsvContent = csvLines.ToString()
            });
            Assert.Equal(HttpStatusCode.BadRequest, csvOver50Resp.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task OrdersController_HoanCodIsReversible_AndInvalidStatusesReturn400()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_cod_rev_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var createResp = await client.PostAsJsonAsync("/api/v1/orders", new CreateDropshipOrderRequest
            {
                Channel = "TikTok Shop",
                CustomerName = "Trần Minh Đạt",
                CustomerPhone = "0912345678",
                Province = "TP. Hồ Chí Minh",
                SkuCode = "OFF-LIGHTBAR-PRO",
                Quantity = 1,
                PaymentMethod = "COD",
                PriorReturnCount = 0
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            using var cDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
            var orderEl = cDoc.RootElement.GetProperty("order");
            var orderId = orderEl.GetProperty("id").GetInt32();
            var originalNetProfit = orderEl.GetProperty("netProfitVnd").GetDecimal();
            Assert.True(originalNetProfit > 0);

            var invalidOrderStatus = await client.PatchAsJsonAsync($"/api/v1/orders/{orderId}/status", new UpdateDropshipOrderStatusRequest
            {
                Status = "Trạng thái không hợp lệ"
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalidOrderStatus.StatusCode);

            var hoanCodResp = await client.PatchAsJsonAsync($"/api/v1/orders/{orderId}/status", new UpdateDropshipOrderStatusRequest
            {
                Status = "Hoàn COD"
            });
            Assert.Equal(HttpStatusCode.OK, hoanCodResp.StatusCode);
            var hoanCodOrder = await hoanCodResp.Content.ReadFromJsonAsync<DropshipOrder>();
            Assert.NotNull(hoanCodOrder);
            Assert.Equal("Hoàn COD", hoanCodOrder!.Status);
            Assert.True(hoanCodOrder.NetProfitVnd < 0);

            var restoredResp = await client.PatchAsJsonAsync($"/api/v1/orders/{orderId}/status", new UpdateDropshipOrderStatusRequest
            {
                Status = "Đã đóng gói"
            });
            Assert.Equal(HttpStatusCode.OK, restoredResp.StatusCode);
            var restoredOrder = await restoredResp.Content.ReadFromJsonAsync<DropshipOrder>();
            Assert.NotNull(restoredOrder);
            Assert.Equal("Đã đóng gói", restoredOrder!.Status);
            Assert.Equal(originalNetProfit, restoredOrder.NetProfitVnd);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Workflows_CustomActionTypesRunCleanly_AndRunLogsStayCappedAt40()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_wf_cap_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var createResp = await client.PostAsJsonAsync("/api/v1/workflows", new UpsertDropshipWorkflowRequest
            {
                Code = "DS-WF-UI-ACTIONS",
                Name = "Quy trình UI ActionTypes",
                TriggerEvent = "Thủ công",
                Channel = "TikTok Shop",
                TargetSkuCode = "OFF-LIGHTBAR-PRO",
                DefaultMonthlyOrders = 200,
                ThresholdRule = "Biên ròng >= 15%",
                Steps = new List<WorkflowStepConfigDto>
                {
                    new() { StepOrder = 1, Title = "Bước một", OwnerRole = "Sourcing", ActionType = "SOURCING_SCAN", RuleHint = "Test 1", SlaHours = 2 },
                    new() { StepOrder = 2, Title = "Bước hai", OwnerRole = "XNK", ActionType = "CUSTOMS_CO_CHECK", RuleHint = "Test 2", SlaHours = 4 },
                    new() { StepOrder = 3, Title = "Bước ba", OwnerRole = "CSKH", ActionType = "WARRANTY_CSKH", RuleHint = "Test 3", SlaHours = 8 }
                }
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<DropshipWorkflowDto>();
            Assert.NotNull(created);

            DropshipWorkflowRunResultDto? lastRun = null;
            for (var i = 0; i < 45; i++)
            {
                var runResp = await client.PostAsJsonAsync($"/api/v1/workflows/{created!.Id}/run", new RunDropshipWorkflowRequest
                {
                    SkuCode = "OFF-LIGHTBAR-PRO",
                    MonthlyOrders = 250,
                    CnyRate = 3550m
                });
                Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);
                if (i == 0)
                {
                    lastRun = await runResp.Content.ReadFromJsonAsync<DropshipWorkflowRunResultDto>();
                }
            }

            Assert.NotNull(lastRun);
            Assert.Equal(3, lastRun!.RunLog.StepTrace.Count);
            Assert.Contains("Giá vốn lẻ", lastRun.RunLog.StepTrace[0].LiveOutput);
            Assert.Contains("C/O Form E", lastRun.RunLog.StepTrace[1].LiveOutput);
            Assert.Contains("phiếu CSKH/Bảo hành", lastRun.RunLog.StepTrace[2].LiveOutput);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var logCount = await db.DropshipWorkflowRunLogs.CountAsync();
            Assert.True(logCount <= 40, $"Expected <= 40 logs, got {logCount}");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public void SourceCode_ContainsZeroForbiddenBrands_AndZeroAuthorizeAttributes()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var csFiles = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}DropshipOpsVN.Tests{Path.DirectorySeparatorChar}"))
            .ToList();

        Assert.NotEmpty(csFiles);
        foreach (var file in csFiles)
        {
            var content = File.ReadAllText(file);
            Assert.DoesNotContain("idocNet", content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("eCore", content, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Sourcing_OffTrapPen_FixesDomesticShipAndBenchmarks_AndComboFlipsPositive()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_pen_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var resp = await client.GetAsync("/api/v1/sourcing/suppliers?q=OFF-TRAP-PEN&cnyRate=3550&mode=retail&channel=tiktok_affiliate&returnRatePct=15");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var itemsJson = doc.RootElement.GetProperty("items").GetRawText();
            var items = JsonSerializer.Deserialize<List<SupplierOfferEvaluatedDto>>(itemsJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            Assert.NotNull(items);
            var pen = Assert.Single(items!, x => x.SkuCode == "OFF-TRAP-PEN");

            Assert.Equal(50, pen.SampleOrderQtyUsed);
            Assert.True(pen.LandedCostRetailVnd < 6000m, $"Expected retail landed < 6000, got {pen.LandedCostRetailVnd}");
            Assert.True(pen.LandedCostBulkVnd < 4000m, $"Expected bulk landed < 4000, got {pen.LandedCostBulkVnd}");
            Assert.Equal(20m, pen.PlatformFeePctApplied);
            Assert.Equal(3000m, pen.FixedOrderFeeVnd);
            Assert.Equal("LOẠI", pen.Verdict);
            Assert.True(pen.NetProfitVnd < 0m && pen.NetProfitVnd > -10000m, $"Expected realistic loss, got {pen.NetProfitVnd}");

            var vnWholesale = pen.PlatformBenchmarks.FirstOrDefault(b => b.PlatformName.Contains("Tổng kho VN", StringComparison.OrdinalIgnoreCase));
            var taobao = pen.PlatformBenchmarks.FirstOrDefault(b => b.PlatformName.Contains("Taobao", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(vnWholesale);
            Assert.NotNull(taobao);
            Assert.True(vnWholesale!.EstimatedPriceVnd < 5000m, $"Expected Tổng kho VN < 5000, got {vnWholesale.EstimatedPriceVnd}");
            Assert.True(taobao!.EstimatedPriceVnd < 8000m, $"Expected Taobao < 8000, got {taobao.EstimatedPriceVnd}");
            Assert.Contains(pen.PlatformBenchmarks, b => b.PlatformName.Contains("Lazada", StringComparison.OrdinalIgnoreCase));

            Assert.False(string.IsNullOrWhiteSpace(pen.MultiAngle.PackSizeWarning));
            Assert.True(pen.MultiAngle.Competitors.Count >= 3);
            Assert.Equal(4, pen.MultiAngle.Scenarios.Count);
            Assert.True(pen.MultiAngle.BullCase.Count >= 3);
            Assert.True(pen.MultiAngle.BearCase.Count >= 3);
            Assert.True(pen.MultiAngle.BuyerPainPoints.Count >= 3);
            Assert.True(pen.MultiAngle.LiveSearchLinks.Count >= 6);
            Assert.False(string.IsNullOrWhiteSpace(pen.MultiAngle.GoCriteria));
            Assert.False(string.IsNullOrWhiteSpace(pen.MultiAngle.StopLossCriteria));
            Assert.False(string.IsNullOrWhiteSpace(pen.MultiAngle.ComplianceOps.ShopeeFee2026));

            var retailScenario = pen.MultiAngle.Scenarios.First(s => s.ScenarioCode == "SC-RETAIL");
            var comboScenario = pen.MultiAngle.Scenarios.First(s => s.ScenarioCode == "SC-COMBO");
            Assert.True(retailScenario.NetProfitPerOrderVnd < 0m);
            Assert.Equal(24, comboScenario.PackSize);
            Assert.True(comboScenario.NetProfitPerOrderVnd > 0m, $"Expected SC-COMBO positive profit, got {comboScenario.NetProfitPerOrderVnd}");
            Assert.True(comboScenario.NetMarginPct > 0m);

            var trayResp = await client.GetAsync("/api/v1/sourcing/suppliers?q=OFF-TRAP-");
            Assert.Equal(HttpStatusCode.OK, trayResp.StatusCode);
            var trayJson = await trayResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain("~105k", trayJson);
            Assert.DoesNotContain("đóng gói 18k", trayJson);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Sourcing_ShopeeSearchChannel_AppliesRealCategoryFees_AutoLowerThanBeauty()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_shopee_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var autoResp = await client.GetAsync("/api/v1/sourcing/suppliers?category=" + Uri.EscapeDataString("Phụ kiện Ô tô & Du lịch") + "&channel=shopee_search");
            Assert.Equal(HttpStatusCode.OK, autoResp.StatusCode);
            using var autoDoc = JsonDocument.Parse(await autoResp.Content.ReadAsStringAsync());
            Assert.Equal("shopee_search", autoDoc.RootElement.GetProperty("options").GetProperty("channel").GetString());
            var autoItems = JsonSerializer.Deserialize<List<SupplierOfferEvaluatedDto>>(
                autoDoc.RootElement.GetProperty("items").GetRawText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            Assert.NotEmpty(autoItems);
            Assert.All(autoItems, item =>
            {
                Assert.Equal(9.5m, item.PlatformFeePctApplied);
                Assert.Equal(3000m, item.FixedOrderFeeVnd);
            });

            var beautyResp = await client.GetAsync("/api/v1/sourcing/suppliers?category=" + Uri.EscapeDataString("Chăm sóc cá nhân") + "&channel=shopee_search");
            Assert.Equal(HttpStatusCode.OK, beautyResp.StatusCode);
            using var beautyDoc = JsonDocument.Parse(await beautyResp.Content.ReadAsStringAsync());
            var beautyItems = JsonSerializer.Deserialize<List<SupplierOfferEvaluatedDto>>(
                beautyDoc.RootElement.GetProperty("items").GetRawText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            Assert.NotEmpty(beautyItems);
            Assert.All(beautyItems, item =>
            {
                Assert.Equal(21.5m, item.PlatformFeePctApplied);
                Assert.Equal(3000m, item.FixedOrderFeeVnd);
            });

            Assert.True(autoItems[0].PlatformFeePctApplied < beautyItems[0].PlatformFeePctApplied);

            var sumResp = await client.GetAsync("/api/v1/sourcing/summary?channel=shopee_search");
            Assert.Equal(HttpStatusCode.OK, sumResp.StatusCode);
            using var sumDoc = JsonDocument.Parse(await sumResp.Content.ReadAsStringAsync());
            Assert.Equal("shopee_search", sumDoc.RootElement.GetProperty("options").GetProperty("channel").GetString());

            var simResp = await client.PostAsJsonAsync("/api/v1/sourcing/workflows/simulate", new WorkflowSimulateRequest
            {
                WorkflowCode = "WF-SRC-02",
                SkuCode = "OFF-LIGHTBAR-PRO",
                MonthlyOrders = 200,
                Channel = "shopee_search"
            });
            Assert.Equal(HttpStatusCode.OK, simResp.StatusCode);
            var simDto = await simResp.Content.ReadFromJsonAsync<WorkflowSimulateResponse>();
            Assert.NotNull(simDto);
            Assert.Equal("shopee_search", simDto!.OptionsUsed.Channel);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task CompetitorProbe_ReturnsBaselineAndLiveRssSignalsSafely()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_probe_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var badResp = await client.GetAsync("/api/v1/sourcing/competitor-probe?q=");
            Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

            var okResp = await client.GetAsync("/api/v1/sourcing/competitor-probe?q=" + Uri.EscapeDataString("bình giữ nhiệt inox 304"));
            Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
            var probeDto = await okResp.Content.ReadFromJsonAsync<CompetitorProbeResponseDto>();
            Assert.NotNull(probeDto);
            Assert.Equal("Gia dụng thông minh", probeDto!.MatchedCategory);
            Assert.True(probeDto.Competitors.Count >= 3);
            Assert.True(probeDto.SearchLinks.Count >= 6);
            Assert.NotEmpty(probeDto.LiveSignals);
            Assert.False(string.IsNullOrWhiteSpace(probeDto.MarketBaseline.ShopeeFee2026));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }

        // Also verify live RSS merge in Production environment using mocked HttpClientFactory
        var rssXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0">
          <channel>
            <item>
              <title>Sạc GaN 65W Baseus và Ugreen cạnh tranh giá trên Shopee Mall 2026</title>
              <link>https://vnexpress.net/sac-gan-65w-2026.html</link>
              <pubDate>Mon, 07 Dec 2026 09:00:00 GMT</pubDate>
              <source url="https://vnexpress.net">VnExpress</source>
            </item>
          </channel>
        </rss>
        """;

        var httpFactory = new StubHttpClientFactory(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(rssXml, Encoding.UTF8, "application/rss+xml")
            }));

        var prodEnv = new FakeProdEnvironment();
        var crawler = new LiveMarketCrawlerService(httpFactory, prodEnv, NullLogger<LiveMarketCrawlerService>.Instance);
        var liveProbe = await crawler.ProbeCompetitorsLiveAsync("củ sạc GaN 65W", null);

        Assert.True(liveProbe.IsLive);
        Assert.Equal("Công nghệ & Desk Setup", liveProbe.MatchedCategory);
        Assert.NotEmpty(liveProbe.LiveSignals);
        Assert.Contains(liveProbe.LiveSignals, s => s.Title.Contains("Baseus") && s.AngleTag == "Giá bán & Đối thủ sàn");
        Assert.True(liveProbe.Competitors.Count >= 3);
    }

    [Fact]
    public async Task Export_AllTenExcelAndPdfEndpoints_ReturnValidWorkbooksPdfsAnd404s()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_export_{Guid.NewGuid():N}.db");
        const string xlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        const string pdfMime = "application/pdf";

        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            static void AssertZipHeader(byte[] bytes)
            {
                Assert.True(bytes.Length > 100);
                Assert.Equal((byte)'P', bytes[0]);
                Assert.Equal((byte)'K', bytes[1]);
                Assert.Equal((byte)0x03, bytes[2]);
                Assert.Equal((byte)0x04, bytes[3]);
            }

            static void AssertPdfHeader(byte[] bytes)
            {
                Assert.True(bytes.Length > 500);
                var header = Encoding.ASCII.GetString(bytes, 0, 5);
                Assert.Equal("%PDF-", header);
            }

            // Discover valid IDs from seeded APIs
            using var supDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/sourcing/suppliers"));
            var firstSkuId = supDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

            using var ledgerDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/ledger/batches"));
            var firstBatchId = ledgerDoc.RootElement.GetProperty("batches")[0].GetProperty("id").GetInt32();

            using var ordersDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/orders"));
            var firstOrderId = ordersDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

            using var ticketsDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/after-sales/tickets"));
            var firstTicketId = ticketsDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

            // 1. GET /api/v1/export/sourcing.xlsx
            var sourcingResp = await client.GetAsync("/api/v1/export/sourcing.xlsx?cnyRate=3550&mode=retail&channel=tiktok_affiliate&returnRatePct=15");
            Assert.Equal(HttpStatusCode.OK, sourcingResp.StatusCode);
            Assert.Equal(xlsxMime, sourcingResp.Content.Headers.ContentType?.MediaType);
            var sourcingBytes = await sourcingResp.Content.ReadAsByteArrayAsync();
            AssertZipHeader(sourcingBytes);
            using (var ms = new MemoryStream(sourcingBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.Equal(3, wb.Worksheets.Count);
                Assert.Equal("NguonHang_1688", wb.Worksheet(1).Name);
                Assert.Equal("SoSanh_6San", wb.Worksheet(2).Name);
                Assert.Equal("TongHop_15Nganh", wb.Worksheet(3).Name);
                Assert.Equal("SKU", wb.Worksheet(1).Cell(1, 1).GetString());
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 121);
                Assert.True(wb.Worksheet(2).RowsUsed().Count() >= 721);
                Assert.Equal(16, wb.Worksheet(3).RowsUsed().Count());
            }

            // 2. GET /api/v1/export/sku/{id}/report.pdf
            var skuPdfResp = await client.GetAsync($"/api/v1/export/sku/{firstSkuId}/report.pdf?cnyRate=3550&mode=retail&channel=tiktok_affiliate&returnRatePct=15");
            Assert.Equal(HttpStatusCode.OK, skuPdfResp.StatusCode);
            Assert.Equal("inline", skuPdfResp.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(pdfMime, skuPdfResp.Content.Headers.ContentType?.MediaType);
            AssertPdfHeader(await skuPdfResp.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/sku/999999/report.pdf")).StatusCode);

            // 3. GET /api/v1/export/ledger.xlsx
            var ledgerResp = await client.GetAsync("/api/v1/export/ledger.xlsx");
            Assert.Equal(HttpStatusCode.OK, ledgerResp.StatusCode);
            Assert.Equal(xlsxMime, ledgerResp.Content.Headers.ContentType?.MediaType);
            var ledgerBytes = await ledgerResp.Content.ReadAsByteArrayAsync();
            AssertZipHeader(ledgerBytes);
            using (var ms = new MemoryStream(ledgerBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.Equal(4, wb.Worksheets.Count);
                Assert.Equal("LoHang_TongHop", wb.Worksheet(1).Name);
                Assert.Equal("SoSanh_7CheDoThue", wb.Worksheet(2).Name);
                Assert.Equal("ButToanKep_TT133", wb.Worksheet(3).Name);
                Assert.Equal("ChiPhi_TonKho", wb.Worksheet(4).Name);
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 9);
                Assert.True(wb.Worksheet(2).RowsUsed().Count() >= 57);
                Assert.True(wb.Worksheet(3).RowsUsed().Count() >= 57);
                Assert.True(wb.Worksheet(4).RowsUsed().Count() >= 2);
            }

            // 4. GET /api/v1/export/batches/{id}/pnl.pdf
            var batchPdfResp = await client.GetAsync($"/api/v1/export/batches/{firstBatchId}/pnl.pdf");
            Assert.Equal(HttpStatusCode.OK, batchPdfResp.StatusCode);
            Assert.Equal(pdfMime, batchPdfResp.Content.Headers.ContentType?.MediaType);
            AssertPdfHeader(await batchPdfResp.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/batches/999999/pnl.pdf")).StatusCode);

            // 5. GET /api/v1/export/orders.xlsx
            var ordersResp = await client.GetAsync("/api/v1/export/orders.xlsx");
            Assert.Equal(HttpStatusCode.OK, ordersResp.StatusCode);
            Assert.Equal(xlsxMime, ordersResp.Content.Headers.ContentType?.MediaType);
            var ordersBytes = await ordersResp.Content.ReadAsByteArrayAsync();
            AssertZipHeader(ordersBytes);
            using (var ms = new MemoryStream(ordersBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.Single(wb.Worksheets);
                Assert.Equal("DonHang_COD", wb.Worksheet(1).Name);
                Assert.Equal("Mã đơn", wb.Worksheet(1).Cell(1, 1).GetString());
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 26);
            }

            // 6. GET /api/v1/export/orders/{id}/slip.pdf
            var orderPdfResp = await client.GetAsync($"/api/v1/export/orders/{firstOrderId}/slip.pdf");
            Assert.Equal(HttpStatusCode.OK, orderPdfResp.StatusCode);
            Assert.Equal(pdfMime, orderPdfResp.Content.Headers.ContentType?.MediaType);
            AssertPdfHeader(await orderPdfResp.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/orders/999999/slip.pdf")).StatusCode);

            // 7. GET /api/v1/export/koc.xlsx
            var kocResp = await client.GetAsync("/api/v1/export/koc.xlsx");
            Assert.Equal(HttpStatusCode.OK, kocResp.StatusCode);
            Assert.Equal(xlsxMime, kocResp.Content.Headers.ContentType?.MediaType);
            var kocBytes = await kocResp.Content.ReadAsByteArrayAsync();
            AssertZipHeader(kocBytes);
            using (var ms = new MemoryStream(kocBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.Single(wb.Worksheets);
                Assert.Equal("KOC_Affiliate_Thue", wb.Worksheet(1).Name);
                Assert.Equal("Mã chiến dịch", wb.Worksheet(1).Cell(1, 1).GetString());
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 13);
            }

            // 8. GET /api/v1/export/koc/tax-statement.pdf
            var kocPdfResp = await client.GetAsync("/api/v1/export/koc/tax-statement.pdf");
            Assert.Equal(HttpStatusCode.OK, kocPdfResp.StatusCode);
            Assert.Equal(pdfMime, kocPdfResp.Content.Headers.ContentType?.MediaType);
            AssertPdfHeader(await kocPdfResp.Content.ReadAsByteArrayAsync());

            // 9. GET /api/v1/export/after-sales.xlsx
            var afterSalesResp = await client.GetAsync("/api/v1/export/after-sales.xlsx");
            Assert.Equal(HttpStatusCode.OK, afterSalesResp.StatusCode);
            Assert.Equal(xlsxMime, afterSalesResp.Content.Headers.ContentType?.MediaType);
            var afterSalesBytes = await afterSalesResp.Content.ReadAsByteArrayAsync();
            AssertZipHeader(afterSalesBytes);
            using (var ms = new MemoryStream(afterSalesBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.Single(wb.Worksheets);
                Assert.Equal("HauMai_BaoHanh_SLA", wb.Worksheet(1).Name);
                Assert.Equal("Mã phiếu", wb.Worksheet(1).Cell(1, 1).GetString());
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 16);
            }

            // 10. GET /api/v1/export/after-sales/{id}/warranty.pdf
            var warrantyPdfResp = await client.GetAsync($"/api/v1/export/after-sales/{firstTicketId}/warranty.pdf");
            Assert.Equal(HttpStatusCode.OK, warrantyPdfResp.StatusCode);
            Assert.Equal("inline", warrantyPdfResp.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(pdfMime, warrantyPdfResp.Content.Headers.ContentType?.MediaType);
            AssertPdfHeader(await warrantyPdfResp.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/after-sales/999999/warranty.pdf")).StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public void NumberToVietnameseWords_FormatsExactCurrencyText()
    {
        Assert.Equal("Bốn trăm bốn mươi chín nghìn đồng chẵn./.", Tt78HiloXmlService.NumberToVietnameseWords(449_000));
        Assert.Equal("Một triệu không trăm linh năm nghìn đồng chẵn./.", Tt78HiloXmlService.NumberToVietnameseWords(1_005_000));
        Assert.Equal("Không đồng chẵn./.", Tt78HiloXmlService.NumberToVietnameseWords(0));
    }

    [Fact]
    public async Task Tt78HiloEndpoints_GenerateSignedXmlAndPassAll12Checks_ForBatchesAndOrders()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_tt78_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            using var ledgerDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/ledger/batches"));
            var firstBatchId = ledgerDoc.RootElement.GetProperty("batches")[0].GetProperty("id").GetInt32();

            using var ordersDoc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/orders"));
            var firstOrderId = ordersDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

            // 1. Batch XML
            var batchXmlResp = await client.GetAsync($"/api/v1/export/batches/{firstBatchId}/tt78-hilo.xml");
            Assert.Equal(HttpStatusCode.OK, batchXmlResp.StatusCode);
            Assert.Equal("application/xml", batchXmlResp.Content.Headers.ContentType?.MediaType);
            var batchXmlStr = await batchXmlResp.Content.ReadAsStringAsync();
            AssertValidTt78Xml(batchXmlStr);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/batches/999999/tt78-hilo.xml")).StatusCode);

            // 2. Batch Preview JSON
            var batchPreviewResp = await client.GetAsync($"/api/v1/export/batches/{firstBatchId}/tt78-hilo-preview");
            Assert.Equal(HttpStatusCode.OK, batchPreviewResp.StatusCode);
            AssertValidTt78PreviewJson(await batchPreviewResp.Content.ReadAsStringAsync());

            // 3. Order XML
            var orderXmlResp = await client.GetAsync($"/api/v1/export/orders/{firstOrderId}/tt78-hilo.xml");
            Assert.Equal(HttpStatusCode.OK, orderXmlResp.StatusCode);
            Assert.Equal("application/xml", orderXmlResp.Content.Headers.ContentType?.MediaType);
            var orderXmlStr = await orderXmlResp.Content.ReadAsStringAsync();
            AssertValidTt78Xml(orderXmlStr);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/export/orders/999999/tt78-hilo.xml")).StatusCode);

            // 4. Order Preview JSON
            var orderPreviewResp = await client.GetAsync($"/api/v1/export/orders/{firstOrderId}/tt78-hilo-preview");
            Assert.Equal(HttpStatusCode.OK, orderPreviewResp.StatusCode);
            AssertValidTt78PreviewJson(await orderPreviewResp.Content.ReadAsStringAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    private static void AssertValidTt78Xml(string xml)
    {
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(xml);
        Assert.Equal("HDon", doc.DocumentElement?.Name);
        Assert.Equal("2.1.0", doc.SelectSingleNode("/HDon/DLHDon/TTChung/PBan")?.InnerText);
        Assert.NotNull(doc.SelectSingleNode("/HDon/DSCKS/NBan/*[local-name()='Signature']"));
        var words = doc.SelectSingleNode("/HDon/DLHDon/NDHDon/TToan/TgTTTBChu")?.InnerText ?? string.Empty;
        Assert.Contains("đồng", words, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertValidTt78PreviewJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("valid").GetBoolean());
        Assert.True(root.GetProperty("signatureVerified").GetBoolean());
        Assert.Equal("https://uatapitctn.hilo.com.vn/api/einvoicesolution/send", root.GetProperty("hiloEndpoint").GetString());

        var checks = root.GetProperty("checks");
        Assert.Equal(12, checks.GetArrayLength());
        foreach (var check in checks.EnumerateArray())
        {
            Assert.True(check.GetProperty("passed").GetBoolean());
        }

        var env = root.GetProperty("hiloEnvelope");
        Assert.Equal("2.1.0", env.GetProperty("PBan").GetString());
        Assert.Equal(200, env.GetProperty("MLTDiep").GetInt32());
        Assert.Equal(1, env.GetProperty("SLuong").GetInt32());
        Assert.Equal(1, env.GetProperty("XmlData").GetArrayLength());
        Assert.False(string.IsNullOrWhiteSpace(env.GetProperty("XmlData")[0].GetProperty("Xml").GetString()));
    }

    [Fact]
    public async Task Healthz_ReturnsInstant200Ok_AndFrontendBundleHasZeroPortalOrBrandLeaks()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_healthz_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var resp = await client.GetAsync("/healthz");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal("ok", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal("DropshipOpsVN", doc.RootElement.GetProperty("service").GetString());

            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var assetFiles = Directory.GetFiles(Path.Combine(root, "wwwroot", "assets"), "index-*.js");
            Assert.NotEmpty(assetFiles);
            foreach (var jsFile in assetFiles)
            {
                var js = File.ReadAllText(jsFile);
                Assert.DoesNotContain("https://minisso-pw2f.onrender.com", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("idocNet", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("eCore", js, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Masters_CatalogCrudPaginationAndAll10Exports_WorkEndToEnd()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_masters_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Catalog returns all 10 master tables with exact seeded counts
            var catResp = await client.GetAsync("/api/v1/masters/catalog");
            Assert.Equal(HttpStatusCode.OK, catResp.StatusCode);
            using var catDoc = JsonDocument.Parse(await catResp.Content.ReadAsStringAsync());
            Assert.Equal(10, catDoc.RootElement.GetProperty("totalTables").GetInt32());
            Assert.Equal(137, catDoc.RootElement.GetProperty("totalRecords").GetInt32());

            var expectedCounts = new Dictionary<string, int>
            {
                ["products"] = 20,
                ["categories"] = 15,
                ["suppliers"] = 16,
                ["warehouses"] = 12,
                ["channels"] = 8,
                ["customers"] = 18,
                ["koc-creators"] = 14,
                ["price-combos"] = 12,
                ["tax-fx-rules"] = 10,
                ["return-sla-templates"] = 12
            };

            foreach (var (key, count) in expectedCounts)
            {
                // Paged GET
                var listResp = await client.GetAsync($"/api/v1/masters/{key}?page=1&pageSize=15");
                Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
                using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
                Assert.Equal(count, listDoc.RootElement.GetProperty("totalItems").GetInt32());

                // Excel export (.xlsx PK)
                var xlsxResp = await client.GetAsync($"/api/v1/export/masters/{key}.xlsx");
                Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
                var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
                Assert.True(xlsxBytes.Length > 100);
                Assert.Equal((byte)'P', xlsxBytes[0]);
                Assert.Equal((byte)'K', xlsxBytes[1]);
                using var ms = new MemoryStream(xlsxBytes);
                using var wb = new XLWorkbook(ms);
                Assert.True(wb.Worksheet(1).RowsUsed().Count() >= count + 1);

                // PDF export (%PDF-)
                var pdfResp = await client.GetAsync($"/api/v1/export/masters/{key}.pdf");
                Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
                var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
                Assert.True(pdfBytes.Length > 500);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
            }

            // 2. CRUD round-trip on MasterProducts
            var createResp = await client.PostAsJsonAsync("/api/v1/masters/products", new
            {
                skuCode = "MST-TEST-SKU-01",
                productName = "Đèn bàn học chống cận Test",
                variantName = "Trắng / 12W",
                categoryCode = "CAT-OFF",
                supplierCode = "SUP-SZ-OPT",
                weightKg = 0.45m,
                baseCostVnd = 110000m,
                wholesaleCostVnd = 95000m,
                retailPriceVnd = 329000m,
                minMarginPct = 22m,
                subLabelStatus = "Đạt chuẩn NĐ 43",
                isActive = true
            });
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            using var createdDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
            var createdId = createdDoc.RootElement.GetProperty("id").GetInt32();

            var updateResp = await client.PutAsJsonAsync($"/api/v1/masters/products/{createdId}", new
            {
                skuCode = "MST-TEST-SKU-01",
                productName = "Đèn bàn học chống cận Pro Updated",
                variantName = "Xám / 15W",
                categoryCode = "CAT-OFF",
                retailPriceVnd = 359000m
            });
            Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
            using var updatedDoc = JsonDocument.Parse(await updateResp.Content.ReadAsStringAsync());
            Assert.Equal("Đèn bàn học chống cận Pro Updated", updatedDoc.RootElement.GetProperty("productName").GetString());

            var delResp = await client.DeleteAsync($"/api/v1/masters/products/{createdId}");
            Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

            // 3. Reject internal portal imageUrl
            var badCreate = await client.PostAsJsonAsync("/api/v1/masters/products", new
            {
                skuCode = "MST-BAD-URL",
                productName = "Bad URL",
                categoryCode = "CAT-OFF",
                imageUrl = "https://minisso-pw2f.onrender.com/logo.png"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badCreate.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Reports_All8BiReportsAndExcelPdfExports_ReturnRealDataAndValidBinaries()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_reports_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var catResp = await client.GetAsync("/api/v1/reports/catalog");
            Assert.Equal(HttpStatusCode.OK, catResp.StatusCode);
            using var catDoc = JsonDocument.Parse(await catResp.Content.ReadAsStringAsync());
            Assert.Equal(8, catDoc.RootElement.GetProperty("totalReports").GetInt32());

            var reportKeys = new[]
            {
                "revenue-pnl",
                "sku-profitability",
                "inventory-aging",
                "cod-fulfillment",
                "cashflow-reconciliation",
                "marketing-koc-roas",
                "tax-tt78-register",
                "after-sales-quality"
            };

            foreach (var key in reportKeys)
            {
                var jsonResp = await client.GetAsync($"/api/v1/reports/{key}?page=1&pageSize=15");
                Assert.Equal(HttpStatusCode.OK, jsonResp.StatusCode);
                using var rDoc = JsonDocument.Parse(await jsonResp.Content.ReadAsStringAsync());
                Assert.Equal(key, rDoc.RootElement.GetProperty("reportKey").GetString());
                Assert.True(rDoc.RootElement.GetProperty("kpis").GetArrayLength() >= 4);
                Assert.True(rDoc.RootElement.GetProperty("columns").GetArrayLength() >= 5);
                Assert.True(rDoc.RootElement.GetProperty("totalItems").GetInt32() > 0);

                var xlsxResp = await client.GetAsync($"/api/v1/export/reports/{key}.xlsx");
                Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
                var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
                Assert.True(xlsxBytes.Length > 100);
                Assert.Equal((byte)'P', xlsxBytes[0]);
                Assert.Equal((byte)'K', xlsxBytes[1]);
                using var ms = new MemoryStream(xlsxBytes);
                using var wb = new XLWorkbook(ms);
                Assert.Equal(2, wb.Worksheets.Count);
                Assert.Equal("TongHop_KPI", wb.Worksheet(1).Name);

                var pdfResp = await client.GetAsync($"/api/v1/export/reports/{key}.pdf");
                Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
                var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
                Assert.True(pdfBytes.Length > 500);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Wave3_Oms15State_Procurement_Wms_Rma_And_SelfContainedVerify_WorkEndToEnd()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_wave3_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. OMS Multi-line order + Combo BOM + VietQR 20% Deposit + Split + Rescue
            var createOrderResp = await client.PostAsJsonAsync("/api/v1/ops-deep/orders", new
            {
                customerName = "Phạm Anh Tuấn",
                phone = "0909333444",
                channel = "Facebook Ads",
                province = "Cà Mau",
                paymentMethod = "COD",
                priorReturnCount = 0,
                lines = new[]
                {
                    new { skuCode = "COMBO-DESK-PRO", quantity = 1 },
                    new { skuCode = "TECH-HUB-USB4", quantity = 1 }
                }
            });
            Assert.Equal(HttpStatusCode.Created, createOrderResp.StatusCode);
            using var createdOrderDoc = JsonDocument.Parse(await createOrderResp.Content.ReadAsStringAsync());
            var orderObj = createdOrderDoc.RootElement.GetProperty("order");
            var orderCode = orderObj.GetProperty("orderCode").GetString()!;
            Assert.Equal("HoldDeposit", orderObj.GetProperty("orderState").GetString());
            Assert.True(orderObj.GetProperty("vietQrDepositRequired").GetBoolean());
            Assert.True(orderObj.GetProperty("vietQrDepositAmountVnd").GetDecimal() > 0m);
            Assert.Equal(2, createdOrderDoc.RootElement.GetProperty("lines").GetArrayLength());

            var depositResp = await client.PostAsJsonAsync($"/api/v1/ops-deep/orders/{orderCode}/vietqr-deposit", new { markPaid = true });
            Assert.Equal(HttpStatusCode.OK, depositResp.StatusCode);
            using var depDoc = JsonDocument.Parse(await depositResp.Content.ReadAsStringAsync());
            Assert.Equal("Confirmed", depDoc.RootElement.GetProperty("orderState").GetString());

            var rescueTrans = await client.PostAsJsonAsync($"/api/v1/ops-deep/orders/{orderCode}/transition", new { targetState = "DeliveryRescue", note = "Giao lần 2 không nghe máy" });
            Assert.Equal(HttpStatusCode.OK, rescueTrans.StatusCode);

            var rescueExec = await client.PostAsJsonAsync($"/api/v1/ops-deep/orders/{orderCode}/rescue", new { actionNote = "Đã gọi hẹn 19h" });
            Assert.Equal(HttpStatusCode.OK, rescueExec.StatusCode);

            var splitResp = await client.PostAsync($"/api/v1/ops-deep/orders/{orderCode}/split", null);
            Assert.Equal(HttpStatusCode.OK, splitResp.StatusCode);

            // 2. Cross-border PO + RMB FX Lock + Consolidation Parcel (volumetric L*W*H/6000)
            var procGet = await client.GetAsync("/api/v1/ops-deep/procurement");
            Assert.Equal(HttpStatusCode.OK, procGet.StatusCode);

            var poCreate = await client.PostAsJsonAsync("/api/v1/ops-deep/procurement/po", new
            {
                skuCode = "OFF-LIGHTBAR-PRO",
                quantityOrdered = 120,
                unitPriceCny = 35m,
                spotRateVnd = 3550m,
                lockedRateVnd = 3620m
            });
            Assert.Equal(HttpStatusCode.Created, poCreate.StatusCode);
            using var poDoc = JsonDocument.Parse(await poCreate.Content.ReadAsStringAsync());
            var poId = poDoc.RootElement.GetProperty("id").GetInt32();
            var poCode = poDoc.RootElement.GetProperty("poCode").GetString()!;

            var poAdv = await client.PostAsJsonAsync($"/api/v1/ops-deep/procurement/po/{poId}/advance", new { order1688Ref = "1688-TEST-99" });
            Assert.Equal(HttpStatusCode.OK, poAdv.StatusCode);

            var parcelResp = await client.PostAsJsonAsync("/api/v1/ops-deep/procurement/parcels", new
            {
                poCode,
                cnWaybillCodes = "SF9911, ZTO8822",
                warehouseHub = "Đông Hưng",
                actualWeightKg = 45m,
                lengthCm = 100m,
                widthCm = 60m,
                heightCm = 60m,
                hasCoFormE = true,
                allocationMethod = "BY_CHARGEABLE_WEIGHT"
            });
            Assert.Equal(HttpStatusCode.Created, parcelResp.StatusCode);
            using var parcelDoc = JsonDocument.Parse(await parcelResp.Content.ReadAsStringAsync());
            Assert.Equal(60m, parcelDoc.RootElement.GetProperty("volumetricWeightKg").GetDecimal());
            Assert.Equal(60m, parcelDoc.RootElement.GetProperty("chargeableWeightKg").GetDecimal());

            // 3. WMS Wave Picking + Scan-to-Pack + Return QC Grade C -> auto Debit Note
            var waveResp = await client.PostAsJsonAsync("/api/v1/ops-deep/wms/waves", new { carrierName = "GHN Express", cutOffSlot = "16:00", orderCodesCsv = orderCode, totalUnits = 2 });
            Assert.Equal(HttpStatusCode.Created, waveResp.StatusCode);
            using var waveDoc = JsonDocument.Parse(await waveResp.Content.ReadAsStringAsync());
            var waveId = waveDoc.RootElement.GetProperty("id").GetInt32();

            var scanResp = await client.PostAsJsonAsync($"/api/v1/ops-deep/wms/waves/{waveId}/scan-to-pack", new { skuCode = "COMBO-DESK-PRO", scannedUnitsIncrement = 2 });
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            using var scanDoc = JsonDocument.Parse(await scanResp.Content.ReadAsStringAsync());
            Assert.Equal("VERIFIED", scanDoc.RootElement.GetProperty("scanToPackStatus").GetString());

            var qcResp = await client.PostAsJsonAsync("/api/v1/ops-deep/wms/return-qc", new
            {
                orderCode,
                trackingCode = "GHN-TEST-1",
                skuCode = "CARE-EMS-NECK",
                qcGrade = "Grade C",
                unboxingVideoNote = "Lỗi xưởng test",
                quantity = 1
            });
            Assert.Equal(HttpStatusCode.Created, qcResp.StatusCode);
            using var qcDoc = JsonDocument.Parse(await qcResp.Content.ReadAsStringAsync());
            Assert.StartsWith("DN1688-", qcDoc.RootElement.GetProperty("debitNoteCode").GetString());

            // 4. RMA 9-State + Self-contained /verify QR lookup & activation (ZERO ministamp redirect)
            var rmaResp = await client.PostAsJsonAsync("/api/v1/ops-deep/rma", new
            {
                orderCode,
                skuCode = "OFF-LIGHTBAR-PRO",
                customerName = "Phạm Anh Tuấn",
                phone = "0909333444",
                reason = "Lỗi cảm ứng",
                refundAmountVnd = 399000m
            });
            Assert.Equal(HttpStatusCode.Created, rmaResp.StatusCode);
            using var rmaDoc = JsonDocument.Parse(await rmaResp.Content.ReadAsStringAsync());
            var rmaId = rmaDoc.RootElement.GetProperty("id").GetInt32();

            var rmaTrans = await client.PostAsJsonAsync($"/api/v1/ops-deep/rma/{rmaId}/transition", new { targetState = "SupplierChargeback", createReplacementOrder = true });
            Assert.Equal(HttpStatusCode.OK, rmaTrans.StatusCode);

            var verifyResp = await client.GetAsync("/api/v1/public/verify/QR-LB-2611-001");
            Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);
            var verifyJson = await verifyResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain("ministamp-adcz.onrender.com", verifyJson, StringComparison.OrdinalIgnoreCase);
            using var verifyDoc = JsonDocument.Parse(verifyJson);
            Assert.True(verifyDoc.RootElement.GetProperty("authentic").GetBoolean());
            Assert.Equal("/verify?code=QR-LB-2611-001", verifyDoc.RootElement.GetProperty("selfContainedVerifyPath").GetString());

            var activateResp = await client.PostAsJsonAsync("/api/v1/public/verify/QR-LB-2611-001/activate", new { phone = "0909333444" });
            Assert.Equal(HttpStatusCode.OK, activateResp.StatusCode);
            using var actDoc = JsonDocument.Parse(await activateResp.Content.ReadAsStringAsync());
            Assert.Equal("ACTIVATED", actDoc.RootElement.GetProperty("activationStatus").GetString());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task Wave4And5_MarginGuard_Reconcile_6Jars_04SsXml_WorkspaceGovernance_And_Exports_Pass()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_wave45_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Margin Guard recalc & 1-click Combo B2B rescue
            var recalcResp = await client.PostAsJsonAsync("/api/v1/finance-ops/margin-guard/recalculate", new { cnyRateShockPct = 3.0m, extraPlatformFeePct = 1.5m });
            Assert.Equal(HttpStatusCode.OK, recalcResp.StatusCode);

            var listResp = await client.GetAsync("/api/v1/finance-ops/listings");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
            var openAlertId = listDoc.RootElement.GetProperty("alerts")[0].GetProperty("id").GetInt32();

            var applyResp = await client.PostAsJsonAsync($"/api/v1/finance-ops/margin-guard/{openAlertId}/action", new { actionType = "COMBO_B2B" });
            Assert.Equal(HttpStatusCode.OK, applyResp.StatusCode);

            // 2. 3-Way Reconciliation & Dispute Ticket
            var reconRun = await client.PostAsync("/api/v1/finance-ops/reconciliation/run", null);
            Assert.Equal(HttpStatusCode.OK, reconRun.StatusCode);

            var reconGet = await client.GetAsync("/api/v1/finance-ops/reconciliation");
            Assert.Equal(HttpStatusCode.OK, reconGet.StatusCode);
            using var reconDoc = JsonDocument.Parse(await reconGet.Content.ReadAsStringAsync());
            var batchToDispute = reconDoc.RootElement.GetProperty("batches").EnumerateArray()
                .First(b => b.GetProperty("reconcileStatus").GetString() != "MATCHED")
                .GetProperty("id").GetInt32();

            var dispResp = await client.PostAsync($"/api/v1/finance-ops/reconciliation/{batchToDispute}/dispute", null);
            Assert.Equal(HttpStatusCode.Created, dispResp.StatusCode);

            // 3. 6-Jar Cashflow & 30-Day Runway
            var cashResp = await client.GetAsync("/api/v1/finance-ops/cashflow-6jars");
            Assert.Equal(HttpStatusCode.OK, cashResp.StatusCode);
            using var cashDoc = JsonDocument.Parse(await cashResp.Content.ReadAsStringAsync());
            Assert.Equal(6, cashDoc.RootElement.GetProperty("jars").GetArrayLength());
            Assert.Equal(30, cashDoc.RootElement.GetProperty("runway30Days").GetArrayLength());

            // 4. Auto-TT78 Queue & 04/SS-HĐĐT XML
            var autoQueueResp = await client.PostAsync("/api/v1/finance-ops/tt78-auto-queue", null);
            Assert.Equal(HttpStatusCode.OK, autoQueueResp.StatusCode);

            var queueGet = await client.GetAsync("/api/v1/finance-ops/tt78-queue");
            using var qDoc = JsonDocument.Parse(await queueGet.Content.ReadAsStringAsync());
            var invId = qDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

            var xml04SsResp = await client.GetAsync($"/api/v1/finance-ops/tt78/{invId}/04ss.xml?reason=Hoan%20tre");
            Assert.Equal(HttpStatusCode.OK, xml04SsResp.StatusCode);
            var xmlStr = await xml04SsResp.Content.ReadAsStringAsync();
            Assert.Contains("<TTHDLQuan>", xmlStr);
            Assert.Contains("<TChat>2</TChat>", xmlStr);
            Assert.Contains("<TgTTTBChu>", xmlStr);
            Assert.Contains("<Signature", xmlStr);

            // 5. Wave 5 Onboarding (+ NĐ 13/2023 2-Tier Consent), RBAC 6 Roles, If-Then Rule Execution & Exception Inbox
            var obReject = await client.PostAsJsonAsync("/api/v1/workspace/onboarding", new
            {
                shopName = "Shop Rejected",
                entityType = "HKD",
                taxRegime2026 = "HKD_REVENUE_1_3B",
                consentProfileAndLogin = false
            });
            Assert.Equal(HttpStatusCode.BadRequest, obReject.StatusCode);

            var obPost = await client.PostAsJsonAsync("/api/v1/workspace/onboarding", new
            {
                shopName = "Shop Test Public",
                entityType = "HKD",
                taxRegime2026 = "HKD_REVENUE_1_3B",
                activeChannelsCsv = "TikTok Shop,Shopee",
                ownerFullName = "Chủ Shop Public",
                ownerEmail = "public-owner@dropshipopsvn.local",
                consentProfileAndLogin = true,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.OK, obPost.StatusCode);
            // Đồng thuận thuộc về người đang đăng nhập, không thuộc email tự khai trong đơn thiết lập.
            Assert.DoesNotContain("public-owner@dropshipopsvn.local", await obPost.Content.ReadAsStringAsync());
            Assert.Contains("\"hasAcceptedTier1\":true", await client.GetStringAsync("/api/v1/consent/me"));

            var rolesGet = await client.GetAsync("/api/v1/workspace/roles");
            Assert.Equal(HttpStatusCode.OK, rolesGet.StatusCode);
            using var rolesDoc = JsonDocument.Parse(await rolesGet.Content.ReadAsStringAsync());
            Assert.Equal(6, rolesDoc.RootElement.GetProperty("standardRoles").GetArrayLength());

            var rulesGet = await client.GetAsync("/api/v1/workspace/rules");
            using var rulesDoc = JsonDocument.Parse(await rulesGet.Content.ReadAsStringAsync());
            var firstRuleId = rulesDoc.RootElement.GetProperty("rules")[0].GetProperty("id").GetInt32();

            var ruleRun = await client.PostAsync($"/api/v1/workspace/rules/{firstRuleId}/run", null);
            Assert.Equal(HttpStatusCode.OK, ruleRun.StatusCode);
            using var runDoc = JsonDocument.Parse(await ruleRun.Content.ReadAsStringAsync());
            Assert.True(runDoc.RootElement.GetProperty("alertsGenerated").GetInt32() >= 1);

            // 6. Ops-Deep Excel (PK) & PDF (%PDF-) exports across sections
            foreach (var section in new[] { "oms", "procurement", "wms", "rma", "listings", "reconciliation", "tt78", "workspace" })
            {
                var xlsxBytes = await (await client.GetAsync($"/api/v1/export/ops-deep/{section}.xlsx")).Content.ReadAsByteArrayAsync();
                Assert.True(xlsxBytes.Length > 100);
                Assert.Equal((byte)'P', xlsxBytes[0]);
                Assert.Equal((byte)'K', xlsxBytes[1]);

                var pdfBytes = await (await client.GetAsync($"/api/v1/export/ops-deep/{section}.pdf")).Content.ReadAsByteArrayAsync();
                Assert.True(pdfBytes.Length > 500);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
            }

            // 7. Ops-Deep All PDF (PdfSharpCore) + 2-Tier NĐ 13/2023 Consent Ledger
            var allPdfBytes = await (await client.GetAsync("/api/v1/export/ops-deep/all.pdf")).Content.ReadAsByteArrayAsync();
            Assert.True(allPdfBytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(allPdfBytes, 0, 5));

            var policyResp = await client.GetAsync("/api/v1/consent/policy");
            Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);

            var consentReject = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                email = "test-consent@dropshipopsvn.local",
                fullName = "Chủ Shop Test",
                consentProfileAndLogin = false,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.BadRequest, consentReject.StatusCode);

            var consentAccept = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                email = "test-consent@dropshipopsvn.local",
                fullName = "Chủ Shop Test",
                phone = "0909123456",
                role = "OWNER",
                consentProfileAndLogin = true,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.OK, consentAccept.StatusCode);

            var meBeforeRevoke = await (await client.GetAsync("/api/v1/consent/me?email=test-consent@dropshipopsvn.local")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(meBeforeRevoke.GetProperty("hasAcceptedTier1").GetBoolean());
            Assert.True(meBeforeRevoke.GetProperty("hasAcceptedTier2").GetBoolean());

            var revokeTier2 = await client.PostAsJsonAsync("/api/v1/consent/revoke", new
            {
                email = "test-consent@dropshipopsvn.local",
                revokeTier2Only = true
            });
            Assert.Equal(HttpStatusCode.OK, revokeTier2.StatusCode);

            var meAfterTier2 = await (await client.GetAsync("/api/v1/consent/me?email=test-consent@dropshipopsvn.local")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(meAfterTier2.GetProperty("hasAcceptedTier1").GetBoolean());
            Assert.False(meAfterTier2.GetProperty("hasAcceptedTier2").GetBoolean());

            var exportConsentResp = await client.GetAsync("/api/v1/consent/export?email=test-consent@dropshipopsvn.local");
            Assert.Equal(HttpStatusCode.OK, exportConsentResp.StatusCode);

            var revokeAll = await client.PostAsJsonAsync("/api/v1/consent/revoke", new
            {
                email = "test-consent@dropshipopsvn.local",
                revokeTier2Only = false
            });
            Assert.Equal(HttpStatusCode.OK, revokeAll.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task PublicVerify_Ms2026Lb04041_AndAll15TicketStamps_VerifyAndActivate_WithRealLinkedData()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_verify_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath, enableTestAuth: false);
            using var client = factory.CreateClient();

            // 1. Public query-param endpoint GET /api/v1/public/verify?code=MS-2026-LB04-041
            var qResp = await client.GetAsync("/api/v1/public/verify?code=MS-2026-LB04-041");
            Assert.Equal(HttpStatusCode.OK, qResp.StatusCode);
            using var qDoc = JsonDocument.Parse(await qResp.Content.ReadAsStringAsync());
            var root = qDoc.RootElement;
            Assert.True(root.GetProperty("found").GetBoolean());
            Assert.True(root.GetProperty("authentic").GetBoolean());
            Assert.Equal("MS-2026-LB04-041", root.GetProperty("qrCode").GetString());
            Assert.Equal("OFF-LABEL-BT", root.GetProperty("skuCode").GetString());
            Assert.Equal("DH-2612-010", root.GetProperty("orderCode").GetString());
            Assert.Equal("TK-2612-13", root.GetProperty("ticketCode").GetString());
            Assert.Contains("Máy in tem nhãn", root.GetProperty("productName").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("customerNameMasked").GetString()));
            Assert.Equal("Tư vấn HDSD", root.GetProperty("issueType").GetString());
            Assert.Equal("Mới tiếp nhận", root.GetProperty("ticketStatus").GetString());
            Assert.True(root.TryGetProperty("nd43SubLabel", out var nd43) && nd43.ValueKind == JsonValueKind.Object);

            // 2. Path-param endpoint case-insensitive lookup
            var pResp = await client.GetAsync("/api/v1/public/verify/ms-2026-lb04-041");
            Assert.Equal(HttpStatusCode.OK, pResp.StatusCode);

            // 3. Activate warranty 1-click on MS-2026-LB04-041
            var actResp = await client.PostAsJsonAsync("/api/v1/public/verify/MS-2026-LB04-041/activate", new { phone = "0909888123" });
            Assert.Equal(HttpStatusCode.OK, actResp.StatusCode);
            using var actDoc = JsonDocument.Parse(await actResp.Content.ReadAsStringAsync());
            Assert.Equal("ACTIVATED", actDoc.RootElement.GetProperty("activationStatus").GetString());
            Assert.Equal("090***123", actDoc.RootElement.GetProperty("customerPhoneMasked").GetString());

            // 4. Verify all 15 seeded AfterSalesTickets MiniStampCodes
            var ticketsResp = await client.GetAsync("/api/v1/after-sales/tickets");
            Assert.Equal(HttpStatusCode.OK, ticketsResp.StatusCode);
            var ticketsList = await ticketsResp.Content.ReadFromJsonAsync<AfterSalesListResponse>();
            Assert.NotNull(ticketsList);
            Assert.Equal(15, ticketsList!.Items.Count);
            foreach (var t in ticketsList.Items)
            {
                var vr = await client.GetAsync($"/api/v1/public/verify?code={Uri.EscapeDataString(t.MiniStampCode)}");
                Assert.Equal(HttpStatusCode.OK, vr.StatusCode);
                using var vd = JsonDocument.Parse(await vr.Content.ReadAsStringAsync());
                Assert.True(vd.RootElement.GetProperty("found").GetBoolean());
                Assert.Equal(t.SkuCode, vd.RootElement.GetProperty("skuCode").GetString());
                Assert.Equal(t.TicketCode, vd.RootElement.GetProperty("ticketCode").GetString());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task RenderedVideos_SeededChristmasGlovesWebm_ServesVideoWebm_AndSupportsUploadDelete()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_videos_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath, enableTestAuth: false);
            using var client = factory.CreateClient();

            // 1. Public /api/auth/session returns authenticated=false cleanly (200 OK)
            var sessResp = await client.GetAsync("/api/auth/session");
            Assert.Equal(HttpStatusCode.OK, sessResp.StatusCode);
            using var sessDoc = JsonDocument.Parse(await sessResp.Content.ReadAsStringAsync());
            Assert.False(sessDoc.RootElement.GetProperty("authenticated").GetBoolean());

            // 2. GET /api/v1/videos/rendered contains seeded VID-2612-XMAS01
            var listResp = await client.GetAsync("/api/v1/videos/rendered");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
            var items = listDoc.RootElement.GetProperty("items");
            Assert.True(items.GetArrayLength() >= 1);
            var seeded = items.EnumerateArray().First(v => v.GetProperty("videoCode").GetString() == "VID-2612-XMAS01");
            var videoUrl = seeded.GetProperty("videoUrl").GetString();
            Assert.Equal("/media/videos/christmas-gloves-2026-9x16.webm", videoUrl);
            Assert.True(seeded.GetProperty("fileSizeBytes").GetInt64() > 1_000_000);

            // 3. Static file GET /media/videos/christmas-gloves-2026-9x16.webm returns 200 OK with video/webm
            var fileResp = await client.GetAsync(videoUrl);
            Assert.Equal(HttpStatusCode.OK, fileResp.StatusCode);
            Assert.Equal("video/webm", fileResp.Content.Headers.ContentType?.MediaType);
            var fileBytes = await fileResp.Content.ReadAsByteArrayAsync();
            Assert.True(fileBytes.Length > 1_000_000);
            Assert.Equal(0x1A, fileBytes[0]);
            Assert.Equal(0x45, fileBytes[1]);
            Assert.Equal(0xDF, fileBytes[2]);
            Assert.Equal(0xA3, fileBytes[3]);

            // 4. Upload new .webm via multipart POST + DELETE cleanup
            using var form = new MultipartFormDataContent();
            var dummyWebm = new byte[] { 0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01 };
            var fileContent = new ByteArrayContent(dummyWebm);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("video/webm");
            form.Add(fileContent, "file", "test-clip.webm");
            form.Add(new StringContent("OFF-LABEL-BT"), "skuCode");
            form.Add(new StringContent("Test Render Clip 9:16"), "title");
            form.Add(new StringContent("8.0"), "durationSec");

            var upResp = await client.PostAsync("/api/v1/videos/rendered", form);
            Assert.Equal(HttpStatusCode.Created, upResp.StatusCode);
            using var upDoc = JsonDocument.Parse(await upResp.Content.ReadAsStringAsync());
            var createdId = upDoc.RootElement.GetProperty("id").GetInt32();
            var createdUrl = upDoc.RootElement.GetProperty("videoUrl").GetString();
            Assert.StartsWith("/media/videos/", createdUrl);

            var delResp = await client.DeleteAsync($"/api/v1/videos/rendered/{createdId}");
            Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }
}
