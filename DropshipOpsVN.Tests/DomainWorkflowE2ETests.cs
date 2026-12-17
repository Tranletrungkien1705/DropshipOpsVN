using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DropshipOpsVN.Tests;

public class DomainWorkflowE2ETests
{
    [Fact]
    public async Task AuthGate_GuestReceives401OnMutatingEndpoints_WhilePublicReadAndStaffWritesSucceed()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_e2e_auth_{Guid.NewGuid():N}.db");
        try
        {
            // 1. Anonymous / Guest without token: public GETs succeed, mutating endpoints return 401
            await using (var anonFactory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: false))
            {
                using var anonClient = anonFactory.CreateClient();

                Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/healthz")).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/overview")).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/sourcing/suppliers")).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/ledger/batches")).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/api/v1/public/verify/QR-LB-2611-001")).StatusCode);

                var unauthCalls = new Func<Task<HttpResponseMessage>>[]
                {
                    () => anonClient.PostAsJsonAsync("/api/v1/sourcing/suppliers", new { skuCode = "UNAUTH-1", productName = "Test", supplierName = "Test", targetSalePriceVnd = 100000m }),
                    () => anonClient.PostAsJsonAsync("/api/v1/ops-deep/procurement/po", new { skuCode = "OFF-LIGHTBAR-PRO", quantityOrdered = 10 }),
                    () => anonClient.PostAsJsonAsync("/api/v1/ledger/batches", new { batchCode = "LO-UNAUTH", skuCode = "OFF-LIGHTBAR-PRO", productName = "Test", expectedUnitSalePriceVnd = 300000m }),
                    () => anonClient.PostAsJsonAsync("/api/v1/orders", new { customerName = "Test", phone = "0909123456", skuCode = "OFF-LIGHTBAR-PRO", quantity = 1 }),
                    () => anonClient.PostAsJsonAsync("/api/v1/media/upload", new { dataUrl = "data:image/png;base64,iVBORw0KGgo=" }),
                    () => anonClient.PostAsJsonAsync("/api/v1/export/table.xlsx", new { title = "Test", columns = new[] { "Col1" }, rows = new[] { new[] { "Val1" } } }),
                    () => anonClient.PostAsJsonAsync("/api/v1/finance-ops/margin-guard/recalculate", new { cnyRateShockPct = 1.0m })
                };

                foreach (var call in unauthCalls)
                {
                    var resp = await call();
                    Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
                }
            }

            // 2. Authenticated Staff / Owner access succeeds on mutating endpoints
            await using var authFactory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var staffClient = authFactory.CreateClient();
            staffClient.DefaultRequestHeaders.Add("X-Copilot-Role", "Staff");

            var recalcResp = await staffClient.PostAsJsonAsync("/api/v1/finance-ops/margin-guard/recalculate", new
            {
                cnyRateShockPct = 1.5m,
                extraPlatformFeePct = 0.5m
            });
            Assert.Equal(HttpStatusCode.OK, recalcResp.StatusCode);

            // X-Test-Anonymous header simulates Guest fallback even inside authenticated factory
            using var guestReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/finance-ops/reconciliation/run");
            guestReq.Headers.Add("X-Test-Anonymous", "1");
            var guestResp = await staffClient.SendAsync(guestReq);
            Assert.Equal(HttpStatusCode.Unauthorized, guestResp.StatusCode);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task MultiStep_SourcingToProcurementToShipmentLedger_RecalcAndBinaryExports_WorkEndToEnd()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_e2e_flow_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Copilot-Role", "Owner");

            // Step 1: Sourcing SKU Create -> Update
            var skuCode = $"E2E-SKU-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
            var createSkuResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers", new
            {
                skuCode,
                productName = "Đèn LED E2E Pro",
                category = "Công nghệ & Desk Setup",
                sourcePlatform = "1688",
                supplierName = "Shenzhen Lighting Factory",
                moq = 20,
                factoryPriceCny = 28m,
                domesticCnShipCny = 2m,
                weightKg = 0.45m,
                marketPriceTikTokVn = 429000m,
                targetSalePriceVnd = 399000m,
                sourceUrl = "https://detail.1688.com/offer/123456.html"
            });
            Assert.Equal(HttpStatusCode.Created, createSkuResp.StatusCode);
            using var skuDoc = JsonDocument.Parse(await createSkuResp.Content.ReadAsStringAsync());
            var skuId = skuDoc.RootElement.GetProperty("id").GetInt32();
            Assert.Equal(skuCode, skuDoc.RootElement.GetProperty("skuCode").GetString());
            Assert.True(skuDoc.RootElement.GetProperty("activeLandedCostVnd").GetDecimal() > 0m);

            var updateSkuResp = await client.PutAsJsonAsync($"/api/v1/sourcing/suppliers/{skuId}", new
            {
                skuCode,
                productName = "Đèn LED E2E Pro V2",
                category = "Công nghệ & Desk Setup",
                sourcePlatform = "1688",
                supplierName = "Shenzhen Lighting Factory",
                moq = 20,
                factoryPriceCny = 25m,
                domesticCnShipCny = 2m,
                weightKg = 0.45m,
                marketPriceTikTokVn = 429000m,
                targetSalePriceVnd = 419000m
            });
            Assert.Equal(HttpStatusCode.OK, updateSkuResp.StatusCode);
            using var updSkuDoc = JsonDocument.Parse(await updateSkuResp.Content.ReadAsStringAsync());
            Assert.Equal("Đèn LED E2E Pro V2", updSkuDoc.RootElement.GetProperty("productName").GetString());

            // Step 2: Procurement PO Create -> Advance -> Record RMB FX Lock Payment
            var poResp = await client.PostAsJsonAsync("/api/v1/ops-deep/procurement/po", new
            {
                skuCode,
                quantityOrdered = 100,
                unitPriceCny = 25m,
                spotRateVnd = 3550m,
                lockedRateVnd = 3600m
            });
            Assert.Equal(HttpStatusCode.Created, poResp.StatusCode);
            using var poDoc = JsonDocument.Parse(await poResp.Content.ReadAsStringAsync());
            var poId = poDoc.RootElement.GetProperty("id").GetInt32();

            var advPoResp = await client.PostAsJsonAsync($"/api/v1/ops-deep/procurement/po/{poId}/advance", new
            {
                order1688Ref = "1688-E2E-8899"
            });
            Assert.Equal(HttpStatusCode.OK, advPoResp.StatusCode);

            var rmbResp = await client.PostAsJsonAsync($"/api/v1/ops-deep/procurement/po/{poId}/rmb-payment", new
            {
                amountCny = 2500m,
                spotRateVnd = 3550m,
                lockedRateVnd = 3600m,
                serviceFeeVnd = 120000m
            });
            Assert.Equal(HttpStatusCode.Created, rmbResp.StatusCode);

            // Step 3: Shipment Ledger Batch Create -> Expense -> Movement -> Stage Advance -> Recalc check
            var batchCode = $"LO-E2E-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
            var createBatchResp = await client.PostAsJsonAsync("/api/v1/ledger/batches", new
            {
                batchCode,
                skuCode,
                productName = "Đèn LED E2E Pro V2",
                category = "Công nghệ & Desk Setup",
                supplierName = "Shenzhen Lighting Factory",
                taxEntityType = "CORP_SMALL_17",
                hasCoFormE = true,
                quantityOrdered = 100,
                factoryUnitPriceCny = 25m,
                cnyRate = 3600m,
                domesticCnFreightVnd = 400000m,
                internationalFreightVnd = 1800000m,
                customsBrokerFeeVnd = 800000m,
                expectedUnitSalePriceVnd = 419000m,
                platformFeePct = 10m,
                adsBudgetVnd = 3000000m
            });
            Assert.Equal(HttpStatusCode.Created, createBatchResp.StatusCode);
            using var batchDoc = JsonDocument.Parse(await createBatchResp.Content.ReadAsStringAsync());
            var batchId = batchDoc.RootElement.GetProperty("id").GetInt32();
            var initialLandedCost = batchDoc.RootElement.GetProperty("breakdown").GetProperty("totalLandedBatchCostVnd").GetDecimal();

            var addExpenseResp = await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batchId}/expenses", new
            {
                expenseType = "Phí kiểm hóa & Nâng hạ",
                description = "Phí bốc xếp cửa khẩu",
                amountVnd = 650000m,
                hasVatInvoice = true
            });
            Assert.Equal(HttpStatusCode.OK, addExpenseResp.StatusCode);
            using var expDoc = JsonDocument.Parse(await addExpenseResp.Content.ReadAsStringAsync());
            var newLandedCost = expDoc.RootElement.GetProperty("breakdown").GetProperty("totalLandedBatchCostVnd").GetDecimal();
            Assert.True(newLandedCost > initialLandedCost);

            var moveResp = await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batchId}/movements", new
            {
                movementType = "NHẬP KHO",
                warehouseName = "Kho Thủ Đức - TP.HCM",
                quantity = 100,
                referenceCode = batchCode,
                note = "Nhập kho đủ 100 chiếc"
            });
            Assert.Equal(HttpStatusCode.OK, moveResp.StatusCode);

            var advStageResp = await client.PostAsJsonAsync($"/api/v1/ledger/batches/{batchId}/advance-stage", new
            {
                targetStage = 5,
                customsDeclarationNo = "TK-E2E-1029",
                note = "Đã thông quan & nhập kho VN"
            });
            Assert.Equal(HttpStatusCode.OK, advStageResp.StatusCode);
            using var stageDoc = JsonDocument.Parse(await advStageResp.Content.ReadAsStringAsync());
            Assert.Equal(5, stageDoc.RootElement.GetProperty("currentStage").GetInt32());

            // Step 4: Tax & P&L Regime comparison + Margin Guard Recalc
            var simRegimeResp = await client.PostAsJsonAsync("/api/v1/ledger/compare-regimes", new
            {
                skuCode,
                quantityOrdered = 100,
                factoryUnitPriceCny = 25m,
                cnyRate = 3600m,
                expectedUnitSalePriceVnd = 419000m
            });
            Assert.Equal(HttpStatusCode.OK, simRegimeResp.StatusCode);

            var recalcResp = await client.PostAsJsonAsync("/api/v1/finance-ops/margin-guard/recalculate", new
            {
                cnyRateShockPct = 2.0m,
                extraPlatformFeePct = 1.0m
            });
            Assert.Equal(HttpStatusCode.OK, recalcResp.StatusCode);

            // Step 5: Binary Exports (.xlsx PK & .pdf %PDF-)
            var xlsxGet = await client.GetAsync("/api/v1/export/sourcing.xlsx");
            Assert.Equal(HttpStatusCode.OK, xlsxGet.StatusCode);
            var xlsxBytes = await xlsxGet.Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);
            using (var ms = new MemoryStream(xlsxBytes))
            using (var wb = new XLWorkbook(ms))
            {
                Assert.True(wb.Worksheets.Count >= 1);
            }

            var tableXlsxResp = await client.PostAsJsonAsync("/api/v1/export/table.xlsx", new
            {
                title = "Báo cáo E2E DropshipOpsVN",
                fileName = "e2e-report",
                columns = new[] { "Mã SKU", "Lô hàng", "Trạng thái" },
                rows = new[] { new[] { skuCode, batchCode, "Stage 5" } }
            });
            Assert.Equal(HttpStatusCode.OK, tableXlsxResp.StatusCode);
            var tableXlsxBytes = await tableXlsxResp.Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', tableXlsxBytes[0]);
            Assert.Equal((byte)'K', tableXlsxBytes[1]);

            var pdfGet = await client.GetAsync("/api/v1/export/ops-deep/procurement.pdf");
            Assert.Equal(HttpStatusCode.OK, pdfGet.StatusCode);
            var pdfBytes = await pdfGet.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            var tablePdfResp = await client.PostAsJsonAsync("/api/v1/export/table.pdf", new
            {
                title = "Phiếu kiểm định E2E",
                fileName = "e2e-pdf",
                columns = new[] { "Mã SKU", "Lô hàng", "Trạng thái" },
                rows = new[] { new[] { skuCode, batchCode, "Stage 5" } }
            });
            Assert.Equal(HttpStatusCode.OK, tablePdfResp.StatusCode);
            var tablePdfBytes = await tablePdfResp.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(tablePdfBytes, 0, 5));

            // Cleanup SKU + verify 404 on subsequent delete
            var delSkuResp = await client.DeleteAsync($"/api/v1/sourcing/suppliers/{skuId}");
            Assert.Equal(HttpStatusCode.NoContent, delSkuResp.StatusCode);
            var delAgainResp = await client.DeleteAsync($"/api/v1/sourcing/suppliers/{skuId}");
            Assert.Equal(HttpStatusCode.NotFound, delAgainResp.StatusCode);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    [Fact]
    public async Task InvalidPayloadsAndMissingEntities_ReturnExpected400And404()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_e2e_err_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: true);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Copilot-Role", "Admin");

            // Invalid Supplier URL (javascript:) -> 400
            var badUrlResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers", new
            {
                skuCode = "BAD-URL-SKU",
                productName = "Bad URL SKU",
                category = "Công nghệ & Desk Setup",
                sourcePlatform = "1688",
                supplierName = "Test",
                targetSalePriceVnd = 250000m,
                sourceUrl = "javascript:alert(1)"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badUrlResp.StatusCode);

            // Missing required model fields -> 400
            var badModelResp = await client.PostAsJsonAsync("/api/v1/sourcing/suppliers", new { skuCode = "" });
            Assert.Equal(HttpStatusCode.BadRequest, badModelResp.StatusCode);

            // Invalid advance PO on missing ID -> 400
            var badPoAdvanceResp = await client.PostAsJsonAsync("/api/v1/ops-deep/procurement/po/999999/advance", new
            {
                order1688Ref = "1688-NONE"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badPoAdvanceResp.StatusCode);

            // Empty multi-line order -> 400
            var badOpsOrderResp = await client.PostAsJsonAsync("/api/v1/ops-deep/orders", new
            {
                customerName = "Test",
                phone = "0909123456",
                channel = "Shopee",
                province = "Hà Nội",
                paymentMethod = "COD",
                lines = Array.Empty<object>()
            });
            Assert.Equal(HttpStatusCode.BadRequest, badOpsOrderResp.StatusCode);

            // Invalid Media dataUrl -> 400
            var badMediaResp = await client.PostAsJsonAsync("/api/v1/media/upload", new
            {
                ownerType = "sku",
                dataUrl = "not-a-valid-data-url"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badMediaResp.StatusCode);

            // Nonexistent resources -> 404
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/ledger/batches/999999")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/sourcing/suppliers/999999")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/ledger/expenses/999999")).StatusCode);
        }
        finally
        {
            TryDeleteDb(testDbPath);
        }
    }

    private static void TryDeleteDb(string testDbPath)
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(testDbPath))
        {
            try { File.Delete(testDbPath); } catch { /* best-effort temp db cleanup */ }
        }
    }
}
