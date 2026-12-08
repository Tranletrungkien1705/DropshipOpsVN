using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaCore.Core.Pdf;
using Xunit;

namespace DropshipOpsVN.Tests;

public class CopilotAndConsentTests
{
    private static WebApplicationFactory<Program> CreateTestFactory(string testDbPath)
        => new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={testDbPath}");
            });

    [Fact]
    public async Task DropshipCopilot_All5Tools_ConfirmCard_Rbac_PdfCooperation_AndPublicIsolation()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_copilot_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateTestFactory(testDbPath);
            using var client = factory.CreateClient();

            // 1. Meta exposes DropshipCopilot with 5 tools and ZERO minisso/portal references
            var metaResp = await client.GetAsync("/api/v1/copilot/meta");
            Assert.Equal(HttpStatusCode.OK, metaResp.StatusCode);
            var metaText = await metaResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain("minisso", metaText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/portal", metaText, StringComparison.OrdinalIgnoreCase);

            using var metaDoc = JsonDocument.Parse(metaText);
            Assert.Equal("DropshipCopilot", metaDoc.RootElement.GetProperty("persona").GetProperty("botName").GetString());
            Assert.Equal(5, metaDoc.RootElement.GetProperty("allowedTools").GetArrayLength());

            // 2. Execute all 4 ReadOnly tools against real DB
            var readPrompts = new[]
            {
                ("search_high_margin_1688_skus", "Tìm top SKU 1688 biên ròng cao nhất không bẫy giá"),
                ("calculate_order_profit_and_tax_2026", "Tính lãi ròng và thuế 2026 giá bán 299k giá vốn 110k kênh TikTok Shop"),
                ("list_high_risk_cod_orders", "Danh sách đơn hàng rủi ro bom COD cao cần xử lý"),
                ("get_six_jar_cashflow_summary", "Tổng hợp dòng tiền 6 hũ và runway 30 ngày")
            };

            foreach (var (expectedTool, prompt) in readPrompts)
            {
                var chatResp = await client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = prompt });
                Assert.Equal(HttpStatusCode.OK, chatResp.StatusCode);
                var body = await chatResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("minisso", body, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/portal", body, StringComparison.OrdinalIgnoreCase);

                using var chatDoc = JsonDocument.Parse(body);
                Assert.Equal(expectedTool, chatDoc.RootElement.GetProperty("toolExecuted").GetString());
                Assert.True(chatDoc.RootElement.GetProperty("table").GetProperty("rows").GetArrayLength() >= 1);
            }

            // 3. Mutating tool create_crossborder_po_draft -> Confirm Card -> Persist PO to DB
            var poPromptResp = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Tạo nháp PO nhập 100 cái SKU OFF-LIGHTBAR-PRO"
            });
            Assert.Equal(HttpStatusCode.OK, poPromptResp.StatusCode);
            using var poDraftDoc = JsonDocument.Parse(await poPromptResp.Content.ReadAsStringAsync());
            var pending = poDraftDoc.RootElement.GetProperty("pendingAction");
            var actionId = pending.GetProperty("actionId").GetString()!;
            Assert.Equal("create_crossborder_po_draft", pending.GetProperty("toolName").GetString());
            Assert.Equal("Pending", pending.GetProperty("status").GetString());

            var confirmResp = await client.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
            Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
            using var confirmDoc = JsonDocument.Parse(await confirmResp.Content.ReadAsStringAsync());
            var poCode = confirmDoc.RootElement.GetProperty("entityCode").GetString();
            Assert.False(string.IsNullOrWhiteSpace(poCode));
            Assert.StartsWith("PO-", poCode);

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var savedPo = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.PoCode == poCode);
                Assert.NotNull(savedPo);
                Assert.Equal("OFF-LIGHTBAR-PRO", savedPo!.SkuCode);
                Assert.Equal(100, savedPo.QuantityOrdered);
            }

            // 4. RBAC Enforcement for Guest role
            using var guestReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/copilot/chat")
            {
                Content = JsonContent.Create(new { message = "Tạo nháp PO nhập 100 cái SKU OFF-LIGHTBAR-PRO" })
            };
            guestReq.Headers.Add("X-Copilot-Role", "Guest");
            var guestResp = await client.SendAsync(guestReq);
            Assert.Equal(HttpStatusCode.Forbidden, guestResp.StatusCode);
            using var guestDoc = JsonDocument.Parse(await guestResp.Content.ReadAsStringAsync());
            Assert.True(guestDoc.RootElement.GetProperty("blockedByRbac").GetBoolean());

            // 5. FontResolver cooperation between existing PdfLayoutWriter and VinaPdfWriter
            var vPdf = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "Kiểm định Font Unicode DropshipOpsVN",
                SystemName = "DropshipOpsVN",
                Columns = [new VinaPdfColumn("Chỉ tiêu"), new VinaPdfColumn("Giá trị", AlignRight: true)],
                Rows = [["Biên ròng 1688", "28.5%"]]
            });
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(vPdf, 0, 5));

            var exportPdf = await client.GetAsync("/api/v1/export/sku/1/report.pdf");
            Assert.Equal(HttpStatusCode.OK, exportPdf.StatusCode);
            var exportBytes = await exportPdf.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(exportBytes, 0, 5));

            // 6. Strict Public Isolation in built JS bundle
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var assetFiles = Directory.GetFiles(Path.Combine(root, "wwwroot", "assets"), "index-*.js");
            Assert.NotEmpty(assetFiles);
            foreach (var jsFile in assetFiles)
            {
                var js = File.ReadAllText(jsFile);
                Assert.DoesNotContain("https://minisso.onrender.com", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("http://minisso.onrender.com", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("minisso.onrender.com/portal", js, StringComparison.OrdinalIgnoreCase);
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
}
