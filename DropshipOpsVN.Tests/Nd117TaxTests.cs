using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace DropshipOpsVN.Tests;

public class Nd117TaxTests
{
    [Fact]
    public async Task Nd117Tax_Sec05AuthPolicy_AllowsPublicGet_AndRequiresAuthOnPost()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_nd117_sec_{Guid.NewGuid():N}.db");
        try
        {
            await using var anonFactory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: false);
            using var anonClient = anonFactory.CreateClient();

            var summaryResp = await anonClient.GetAsync("/api/v1/nd117-tax/summary");
            Assert.Equal(HttpStatusCode.OK, summaryResp.StatusCode);

            var ledgersResp = await anonClient.GetAsync("/api/v1/nd117-tax/ledgers");
            Assert.Equal(HttpStatusCode.OK, ledgersResp.StatusCode);

            var simResp = await anonClient.PostAsJsonAsync("/api/v1/nd117-tax/simulate", new { grossRevenueVnd = 100_000_000m });
            Assert.Equal(HttpStatusCode.Unauthorized, simResp.StatusCode);

            var recResp = await anonClient.PostAsJsonAsync("/api/v1/nd117-tax/ledgers/1/reconcile", new { });
            Assert.Equal(HttpStatusCode.Unauthorized, recResp.StatusCode);

            var batchResp = await anonClient.PostAsJsonAsync("/api/v1/nd117-tax/ledgers/batch-reconcile", new { ids = new[] { 1 } });
            Assert.Equal(HttpStatusCode.Unauthorized, batchResp.StatusCode);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task Nd117Tax_SummaryAndLedgers_SeededAcrossPlatformsWithFilters()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_nd117_seed_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            var summaryResp = await client.GetAsync("/api/v1/nd117-tax/summary");
            Assert.Equal(HttpStatusCode.OK, summaryResp.StatusCode);
            using var sumDoc = JsonDocument.Parse(await summaryResp.Content.ReadAsStringAsync());
            var s = sumDoc.RootElement;
            Assert.Equal("Nghị định 117/2025/NĐ-CP", s.GetProperty("decree").GetString());
            Assert.Equal("2025-07-01", s.GetProperty("effectiveDate").GetString());
            Assert.True(s.GetProperty("totalBatches").GetInt32() >= 12);
            Assert.True(s.GetProperty("totalTaxableGmvVnd").GetDecimal() > 0m);
            Assert.True(s.GetProperty("totalVatWithheldVnd").GetDecimal() > 0m);
            Assert.True(s.GetProperty("totalPitWithheldVnd").GetDecimal() > 0m);
            Assert.Equal(6, s.GetProperty("rates").GetArrayLength());

            var platforms = s.GetProperty("byPlatform").EnumerateArray().Select(x => x.GetProperty("platform").GetString()).ToList();
            Assert.Contains("Shopee", platforms);
            Assert.Contains("TikTok Shop", platforms);
            Assert.Contains("Lazada", platforms);

            // Filter by platform & status
            var shopeeVarResp = await client.GetAsync("/api/v1/nd117-tax/ledgers?platform=Shopee&status=VARIANCE");
            Assert.Equal(HttpStatusCode.OK, shopeeVarResp.StatusCode);
            using var svDoc = JsonDocument.Parse(await shopeeVarResp.Content.ReadAsStringAsync());
            var svItems = svDoc.RootElement.GetProperty("items");
            Assert.True(svItems.GetArrayLength() >= 1);
            foreach (var item in svItems.EnumerateArray())
            {
                Assert.Equal("Shopee", item.GetProperty("platform").GetString());
                Assert.Equal("VARIANCE", item.GetProperty("reconcileStatus").GetString());
            }

            // Filter by query q and period
            var qResp = await client.GetAsync("/api/v1/nd117-tax/ledgers?period=2025-07&q=CTKT");
            Assert.Equal(HttpStatusCode.OK, qResp.StatusCode);
            using var qDoc = JsonDocument.Parse(await qResp.Content.ReadAsStringAsync());
            Assert.True(qDoc.RootElement.GetProperty("total").GetInt32() >= 1);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task Nd117Tax_Simulate_ComputesExactStatutoryRatesAndBreakEven()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_nd117_sim_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Hàng hóa (Resident): 1.0% GTGT + 0.5% TNCN = 1.5%
            var goodsResp = await client.PostAsJsonAsync("/api/v1/nd117-tax/simulate", new
            {
                platform = "Shopee",
                businessType = "GOODS",
                isNonResident = false,
                grossRevenueVnd = 200_000_000m,
                cogsVnd = 100_000_000m,
                platformFeePct = 10.0m,
                adsCostVnd = 10_000_000m,
                packagingAndShipVnd = 5_000_000m,
                returnRatePct = 0m
            });
            Assert.Equal(HttpStatusCode.OK, goodsResp.StatusCode);
            using var gDoc = JsonDocument.Parse(await goodsResp.Content.ReadAsStringAsync());
            var g = gDoc.RootElement;
            Assert.Equal(1.0m, g.GetProperty("vatRatePct").GetDecimal());
            Assert.Equal(0.5m, g.GetProperty("pitRatePct").GetDecimal());
            Assert.Equal(1.5m, g.GetProperty("totalTaxRatePct").GetDecimal());
            Assert.Equal(2_000_000m, g.GetProperty("vatWithheldVnd").GetDecimal());
            Assert.Equal(1_000_000m, g.GetProperty("pitWithheldVnd").GetDecimal());
            Assert.Equal(3_000_000m, g.GetProperty("totalPlatformWithheldTaxVnd").GetDecimal());
            Assert.Equal(20_000_000m, g.GetProperty("platformFeeVnd").GetDecimal());
            // Net = 200M - 100M - 20M - 3M - 10M - 5M = 62M
            Assert.Equal(62_000_000m, g.GetProperty("netProfitAfterTaxVnd").GetDecimal());
            Assert.True(g.GetProperty("breakEvenRevenueVnd").GetDecimal() > 115_000_000m);
            Assert.Equal(6, g.GetProperty("comparisonAllRates").GetArrayLength());

            // 2. Dịch vụ (Resident): 5.0% GTGT + 2.0% TNCN = 7.0%
            var svcResp = await client.PostAsJsonAsync("/api/v1/nd117-tax/simulate", new
            {
                businessType = "SERVICES",
                isNonResident = false,
                grossRevenueVnd = 100_000_000m,
                cogsVnd = 20_000_000m,
                platformFeePct = 10.0m
            });
            Assert.Equal(HttpStatusCode.OK, svcResp.StatusCode);
            using var sDoc = JsonDocument.Parse(await svcResp.Content.ReadAsStringAsync());
            Assert.Equal(5.0m, sDoc.RootElement.GetProperty("vatRatePct").GetDecimal());
            Assert.Equal(2.0m, sDoc.RootElement.GetProperty("pitRatePct").GetDecimal());
            Assert.Equal(7_000_000m, sDoc.RootElement.GetProperty("totalPlatformWithheldTaxVnd").GetDecimal());

            // 3. Sản xuất / Vận tải (Resident): 3.0% GTGT + 1.5% TNCN = 4.5%
            var mfgResp = await client.PostAsJsonAsync("/api/v1/nd117-tax/simulate", new
            {
                businessType = "MANUFACTURING_TRANSPORT",
                isNonResident = false,
                grossRevenueVnd = 100_000_000m,
                cogsVnd = 40_000_000m,
                platformFeePct = 10.0m
            });
            Assert.Equal(HttpStatusCode.OK, mfgResp.StatusCode);
            using var mDoc = JsonDocument.Parse(await mfgResp.Content.ReadAsStringAsync());
            Assert.Equal(3.0m, mDoc.RootElement.GetProperty("vatRatePct").GetDecimal());
            Assert.Equal(1.5m, mDoc.RootElement.GetProperty("pitRatePct").GetDecimal());
            Assert.Equal(4_500_000m, mDoc.RootElement.GetProperty("totalPlatformWithheldTaxVnd").GetDecimal());

            // 4. Dịch vụ Không cư trú: 5.0% GTGT + 5.0% TNCN = 10.0%
            var nrResp = await client.PostAsJsonAsync("/api/v1/nd117-tax/simulate", new
            {
                businessType = "SERVICES",
                isNonResident = true,
                grossRevenueVnd = 100_000_000m,
                cogsVnd = 10_000_000m,
                platformFeePct = 10.0m
            });
            Assert.Equal(HttpStatusCode.OK, nrResp.StatusCode);
            using var nrDoc = JsonDocument.Parse(await nrResp.Content.ReadAsStringAsync());
            Assert.Equal(5.0m, nrDoc.RootElement.GetProperty("vatRatePct").GetDecimal());
            Assert.Equal(5.0m, nrDoc.RootElement.GetProperty("pitRatePct").GetDecimal());
            Assert.Equal(10_000_000m, nrDoc.RootElement.GetProperty("totalPlatformWithheldTaxVnd").GetDecimal());
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task Nd117Tax_SingleAndBatchReconcile_PersistAuditDiffAndMatchStatus()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_nd117_rec_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // Fetch non-matched ledgers
            var listResp = await client.GetAsync("/api/v1/nd117-tax/ledgers");
            using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
            var nonMatched = listDoc.RootElement.GetProperty("items").EnumerateArray()
                .Where(x => x.GetProperty("reconcileStatus").GetString() != "MATCHED")
                .Select(x => x.GetProperty("id").GetInt32())
                .ToList();
            Assert.True(nonMatched.Count >= 3);

            // 1. Single reconcile on first non-matched item
            var firstId = nonMatched[0];
            var singleResp = await client.PostAsJsonAsync($"/api/v1/nd117-tax/ledgers/{firstId}/reconcile", new
            {
                certificateNo = "CTKT-TEST-202512-99999",
                resolveVariance = true,
                note = "Khớp chứng từ đối soát kiểm thử tự động"
            });
            Assert.Equal(HttpStatusCode.OK, singleResp.StatusCode);
            using var sDoc = JsonDocument.Parse(await singleResp.Content.ReadAsStringAsync());
            var ledger = sDoc.RootElement.GetProperty("ledger");
            Assert.Equal("MATCHED", ledger.GetProperty("reconcileStatus").GetString());
            Assert.Equal("CTKT-TEST-202512-99999", ledger.GetProperty("certificateNo").GetString());
            Assert.Equal(0m, ledger.GetProperty("taxVarianceVnd").GetDecimal());
            Assert.True(ledger.GetProperty("auditTrail").GetArrayLength() >= 2);
            Assert.Equal("Test Operator", sDoc.RootElement.GetProperty("auditEntry").GetProperty("actor").GetString());

            // 2. Batch reconcile on next 2 non-matched items
            var batchIds = nonMatched.Skip(1).Take(2).ToList();
            var batchResp = await client.PostAsJsonAsync("/api/v1/nd117-tax/ledgers/batch-reconcile", new
            {
                ids = batchIds,
                resolveVariance = true,
                note = "Đối soát hàng loạt theo lô kiểm thử"
            });
            Assert.Equal(HttpStatusCode.OK, batchResp.StatusCode);
            using var bDoc = JsonDocument.Parse(await batchResp.Content.ReadAsStringAsync());
            Assert.Equal(batchIds.Count, bDoc.RootElement.GetProperty("reconciledCount").GetInt32());
            foreach (var item in bDoc.RootElement.GetProperty("items").EnumerateArray())
            {
                Assert.Equal("MATCHED", item.GetProperty("reconcileStatus").GetString());
                Assert.StartsWith("CTKT-", item.GetProperty("certificateNo").GetString() ?? "");
                Assert.Equal(0m, item.GetProperty("taxVarianceVnd").GetDecimal());
            }
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    private static void TryDeleteDb(string path)
    {
        foreach (var candidate in new[] { path, $"{path}-wal", $"{path}-shm" })
        {
            try
            {
                if (File.Exists(candidate)) File.Delete(candidate);
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
