using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DropshipOpsVN.Tests;

public class BiPulseAndDrilldownTests
{
    [Fact]
    public async Task BiEndpoints_AuthGateAndPublicReads_WorkCorrectly()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_bi_auth_{Guid.NewGuid():N}.db");
        try
        {
            await using var anonFactory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: false);
            using var anonClient = anonFactory.CreateClient();

            Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/bi/pulses")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/bi/alert-rules")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/bi/alert-rules/events")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/views")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/bi/drilldown?metric=revenue&dimension=channel&value=TikTok%20Shop")).StatusCode);

            var unauthWrites = new Func<Task<HttpResponseMessage>>[]
            {
                () => anonClient.PostAsJsonAsync("/api/v1/bi/pulses", new { name = "Pulse Test", recipientTarget = "test@local" }),
                () => anonClient.PostAsJsonAsync("/api/v1/bi/alert-rules", new { ruleName = "Rule Test", metricType = "COD_RETURN_RATE", thresholdValue = 5m }),
                () => anonClient.PostAsJsonAsync("/api/v1/views", new { name = "View Test", screenKey = "reports" }),
                () => anonClient.PostAsJsonAsync("/api/v1/bi/snapshots", new { title = "Snap Test", reportKey = "revenue-pnl" })
            };

            foreach (var call in unauthWrites)
            {
                var resp = await call();
                Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            }
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task PulseSubscriptionsAndThresholdAlerts_FullCrudSendTestAndEvaluation_Work()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_bi_pulse_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Copilot-Role", "Owner");

            // 1. Create Pulse Subscription
            var createPulseResp = await client.PostAsJsonAsync("/api/v1/bi/pulses", new
            {
                name = "Bản tin P&L Sáng Thứ Hai",
                reportKey = "revenue-pnl",
                channelFilter = "TikTok Shop",
                cadence = "DAILY",
                scheduleTimeUtc = "01:00",
                deliveryChannel = "ZALO_ZNS",
                recipientTarget = "0903112881",
                isEnabled = true
            });
            Assert.Equal(HttpStatusCode.Created, createPulseResp.StatusCode);
            using var pulseDoc = JsonDocument.Parse(await createPulseResp.Content.ReadAsStringAsync());
            var pulseId = pulseDoc.RootElement.GetProperty("id").GetInt32();
            Assert.Equal("DAILY", pulseDoc.RootElement.GetProperty("schedule").GetProperty("cadence").GetString());

            // 2. Update Pulse Subscription
            var updatePulseResp = await client.PutAsJsonAsync($"/api/v1/bi/pulses/{pulseId}", new
            {
                name = "Bản tin P&L Hàng Tuần",
                reportKey = "cod-fulfillment",
                channelFilter = "Tất cả",
                cadence = "WEEKLY",
                scheduleTimeUtc = "02:00",
                dayOfWeek = "MON",
                deliveryChannel = "EMAIL",
                recipientTarget = "owner@dropshipopsvn.test",
                isEnabled = true
            });
            Assert.Equal(HttpStatusCode.OK, updatePulseResp.StatusCode);

            // 3. Send Test Pulse Digest
            var testSendResp = await client.PostAsync($"/api/v1/bi/pulses/{pulseId}/send-test", null);
            Assert.Equal(HttpStatusCode.OK, testSendResp.StatusCode);
            using var digestDoc = JsonDocument.Parse(await testSendResp.Content.ReadAsStringAsync());
            Assert.False(digestDoc.RootElement.GetProperty("sent").GetBoolean()); // chưa có kênh gửi thật thì không báo đã gửi
            var digest = digestDoc.RootElement.GetProperty("digest");
            Assert.True(digest.GetProperty("kpis").GetArrayLength() >= 1);
            Assert.Contains("EMAIL", digest.GetProperty("summary").GetString() ?? string.Empty);

            // 4. Create Threshold Alert Rules for COD return rate, Margin drop, Stockout (guaranteed to trigger on seeded data)
            var codRuleResp = await client.PostAsJsonAsync("/api/v1/bi/alert-rules", new
            {
                ruleName = "Test COD Return > 1%",
                metricType = "COD_RETURN_RATE",
                comparisonOp = "GT",
                thresholdValue = 1.0m,
                channelFilter = "Tất cả",
                severity = "CRITICAL",
                cooldownMinutes = 60,
                isEnabled = true
            });
            Assert.Equal(HttpStatusCode.Created, codRuleResp.StatusCode);
            using var codRuleDoc = JsonDocument.Parse(await codRuleResp.Content.ReadAsStringAsync());
            var codRuleId = codRuleDoc.RootElement.GetProperty("id").GetInt32();

            var updateRuleResp = await client.PutAsJsonAsync($"/api/v1/bi/alert-rules/{codRuleId}", new
            {
                ruleName = "Test COD Return > 1% Updated",
                metricType = "COD_RETURN_RATE",
                comparisonOp = "GT",
                thresholdValue = 1.0m,
                channelFilter = "Tất cả",
                severity = "CRITICAL",
                cooldownMinutes = 15,
                isEnabled = true
            });
            Assert.Equal(HttpStatusCode.OK, updateRuleResp.StatusCode);

            var stockRuleResp = await client.PostAsJsonAsync("/api/v1/bi/alert-rules", new
            {
                ruleName = "Test Stockout <= 5000",
                metricType = "SKU_STOCKOUT",
                comparisonOp = "LTE",
                thresholdValue = 5000m,
                severity = "HIGH",
                isEnabled = true
            });
            Assert.Equal(HttpStatusCode.Created, stockRuleResp.StatusCode);

            // 5. Evaluate Threshold Rules & check events
            var evalResp = await client.PostAsync("/api/v1/bi/alert-rules/evaluate", null);
            Assert.Equal(HttpStatusCode.OK, evalResp.StatusCode);
            using var evalDoc = JsonDocument.Parse(await evalResp.Content.ReadAsStringAsync());
            Assert.True(evalDoc.RootElement.GetProperty("triggeredCount").GetInt32() >= 2);

            var eventsResp = await client.GetAsync("/api/v1/bi/alert-rules/events?metricType=COD_RETURN_RATE");
            Assert.Equal(HttpStatusCode.OK, eventsResp.StatusCode);
            using var eventsDoc = JsonDocument.Parse(await eventsResp.Content.ReadAsStringAsync());
            var items = eventsDoc.RootElement.GetProperty("items");
            Assert.True(items.GetArrayLength() >= 1);
            var firstEventId = items[0].GetProperty("id").GetInt32();

            // 6. Acknowledge / Resolve Event
            var ackResp = await client.PostAsJsonAsync($"/api/v1/bi/alert-rules/events/{firstEventId}/ack", new { status = "RESOLVED" });
            Assert.Equal(HttpStatusCode.OK, ackResp.StatusCode);
            using var ackDoc = JsonDocument.Parse(await ackResp.Content.ReadAsStringAsync());
            Assert.Equal("RESOLVED", ackDoc.RootElement.GetProperty("status").GetString());

            // 7. Also verify BackgroundService AlertEvaluationWorker executes cleanly on due pulses
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var sub = await db.ReportPulseSubscriptions.FindAsync(pulseId);
                Assert.NotNull(sub);
                sub!.NextRunAtUtc = DateTime.UtcNow.AddMinutes(-5);
                await db.SaveChangesAsync();
            }

            var worker = factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>()
                .OfType<AlertEvaluationWorker>()
                .First();
            var (_, dispatched) = await worker.RunEvaluationCycleAsync();
            Assert.True(dispatched >= 1);

            // 8. Delete Pulse Subscription
            var delResp = await client.DeleteAsync($"/api/v1/bi/pulses/{pulseId}");
            Assert.Equal(HttpStatusCode.OK, delResp.StatusCode);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task SavedViewsAndCrossDrilldown_ReturnRealDbRows()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_bi_views_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Copilot-Role", "Owner");

            // 1. Saved BI Views CRUD
            var createViewResp = await client.PostAsJsonAsync("/api/v1/views", new
            {
                name = "Góc nhìn TikTok Margin > 15%",
                screenKey = "reports",
                reportKey = "revenue-pnl",
                filtersJson = "{\"channel\":\"TikTok Shop\",\"category\":\"Tất cả\"}",
                crossFiltersJson = "[{\"dimension\":\"channel\",\"value\":\"TikTok Shop\"}]",
                isPinned = true
            });
            Assert.Equal(HttpStatusCode.Created, createViewResp.StatusCode);
            using var viewDoc = JsonDocument.Parse(await createViewResp.Content.ReadAsStringAsync());
            var viewId = viewDoc.RootElement.GetProperty("id").GetInt32();

            var listViewsResp = await client.GetAsync("/api/v1/views?screenKey=reports");
            Assert.Equal(HttpStatusCode.OK, listViewsResp.StatusCode);
            using var listDoc = JsonDocument.Parse(await listViewsResp.Content.ReadAsStringAsync());
            Assert.True(listDoc.RootElement.GetProperty("total").GetInt32() >= 1);

            var delViewResp = await client.DeleteAsync($"/api/v1/views/{viewId}");
            Assert.Equal(HttpStatusCode.OK, delViewResp.StatusCode);

            // 2. Cross-Drilldown across Orders, SKU Margins & Warehouse Stock
            var ordDrillResp = await client.GetAsync("/api/v1/bi/drilldown?metric=revenue&dimension=channel&value=TikTok%20Shop");
            Assert.Equal(HttpStatusCode.OK, ordDrillResp.StatusCode);
            using var ordDrillDoc = JsonDocument.Parse(await ordDrillResp.Content.ReadAsStringAsync());
            Assert.True(ordDrillDoc.RootElement.GetProperty("totalItems").GetInt32() >= 1);
            Assert.True(ordDrillDoc.RootElement.GetProperty("rows").GetArrayLength() >= 1);

            var skuDrillResp = await client.GetAsync("/api/v1/bi/drilldown?metric=margin&dimension=sku&value=OFF-LIGHTBAR-PRO");
            Assert.Equal(HttpStatusCode.OK, skuDrillResp.StatusCode);
            using var skuDrillDoc = JsonDocument.Parse(await skuDrillResp.Content.ReadAsStringAsync());
            Assert.True(skuDrillDoc.RootElement.GetProperty("totalItems").GetInt32() >= 1);

            var stockDrillResp = await client.GetAsync("/api/v1/bi/drilldown?metric=stock&dimension=warehouse&value=Th%E1%BB%A7%20%C4%90%E1%BB%A9c");
            Assert.Equal(HttpStatusCode.OK, stockDrillResp.StatusCode);
            using var stockDrillDoc = JsonDocument.Parse(await stockDrillResp.Content.ReadAsStringAsync());
            Assert.True(stockDrillDoc.RootElement.GetProperty("totalItems").GetInt32() >= 1);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task SignedSnapshots_HmacVerificationAndExpiry_AreEnforced()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_bi_snap_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var authClient = factory.CreateClient();
            authClient.DefaultRequestHeaders.Add("X-Copilot-Role", "Owner");

            // 1. Create active signed snapshot
            var snapResp = await authClient.PostAsJsonAsync("/api/v1/bi/snapshots", new
            {
                title = "Snapshot Đối soát Tuần 50",
                reportKey = "revenue-pnl",
                channel = "TikTok Shop",
                expiresInHours = 48
            });
            Assert.Equal(HttpStatusCode.Created, snapResp.StatusCode);
            using var snapDoc = JsonDocument.Parse(await snapResp.Content.ReadAsStringAsync());
            var token = snapDoc.RootElement.GetProperty("token").GetString();
            Assert.False(string.IsNullOrWhiteSpace(token));

            // 2. Anonymous read-only access succeeds with valid HMAC token
            using var anonReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/bi/snapshots/{Uri.EscapeDataString(token!)}");
            anonReq.Headers.Add("X-Test-Anonymous", "1");
            var readResp = await authClient.SendAsync(anonReq);
            Assert.Equal(HttpStatusCode.OK, readResp.StatusCode);
            using var readDoc = JsonDocument.Parse(await readResp.Content.ReadAsStringAsync());
            Assert.True(readDoc.RootElement.GetProperty("readOnly").GetBoolean());
            Assert.Equal("Snapshot Đối soát Tuần 50", readDoc.RootElement.GetProperty("title").GetString());
            Assert.Equal(1, readDoc.RootElement.GetProperty("viewCount").GetInt32());

            // 3. Tampered HMAC signature is rejected with 403 Forbidden
            var tampered = token! + "tamper";
            var tamperedResp = await authClient.GetAsync($"/api/v1/bi/snapshots/{Uri.EscapeDataString(tampered)}");
            Assert.Equal(HttpStatusCode.Forbidden, tamperedResp.StatusCode);

            // 4. Expired HMAC token returns 410 Gone
            var expiredResp = await authClient.PostAsJsonAsync("/api/v1/bi/snapshots", new
            {
                title = "Snapshot Hết Hạn",
                reportKey = "revenue-pnl",
                expiresAtUtc = DateTime.UtcNow.AddMinutes(-10)
            });
            Assert.Equal(HttpStatusCode.Created, expiredResp.StatusCode);
            using var expDoc = JsonDocument.Parse(await expiredResp.Content.ReadAsStringAsync());
            var expToken = expDoc.RootElement.GetProperty("token").GetString()!;

            var getExpResp = await authClient.GetAsync($"/api/v1/bi/snapshots/{Uri.EscapeDataString(expToken)}");
            Assert.Equal(HttpStatusCode.Gone, getExpResp.StatusCode);
            using var errDoc = JsonDocument.Parse(await getExpResp.Content.ReadAsStringAsync());
            Assert.Equal("SNAPSHOT_EXPIRED", errDoc.RootElement.GetProperty("error").GetString());
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    private static void TryDeleteDb(string dbPath)
    {
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { dbPath, $"{dbPath}-wal", $"{dbPath}-shm" })
        {
            if (File.Exists(path))
            {
                try { File.Delete(path); }
                catch (IOException ex) { Console.Error.WriteLine($"[TestCleanup] {ex.Message}"); }
            }
        }
    }
}
