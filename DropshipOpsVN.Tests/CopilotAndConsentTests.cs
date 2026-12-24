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
        => DropshipOpsTests.CreateTestFactory(testDbPath);

    [Fact]
    public async Task HaiKhachChuaDangNhap_KhongThayVaKhongXacNhanDuocViecCuaNhau()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_guest_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: false);
            using var lan = factory.CreateClient();
            using var minh = factory.CreateClient();

            var meta = await lan.GetAsync("/api/v1/copilot/meta");
            Assert.Equal(HttpStatusCode.OK, meta.StatusCode);
            var cookie = Assert.Single(meta.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ds_guest="));
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

            const string conversation = "cuoc-tro-chuyen-cua-lan";
            var draft = await lan.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tạo nháp PO nhập 100 cái SKU OFF-LIGHTBAR-PRO", conversationId = conversation });
            Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
            var id = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingAction").GetProperty("actionId").GetString();

            // Lịch sử chỉ lưu khi đã đồng ý mức 2: ghi đồng ý cho Lan rồi hỏi tiếp.
            var lanId = (await lan.GetFromJsonAsync<JsonElement>("/api/v1/copilot/audit"))[0].GetProperty("actorUserId").GetString();
            await factory.Services.GetRequiredService<VinaCore.Core.Consent.VinaConsentStore>().AcceptAsync(new VinaCore.Core.Consent.AcceptConsentRequest(
                UserId: lanId, Email: "lan@example.com", FullName: "Lan", Phone: null, Role: "OWNER", SystemCode: "DropshipOpsVN",
                ConsentProfileAndLogin: true, ConsentPreferencesAndAiHistory: true, PolicyVersion: VinaCore.Core.Consent.VinaConsentPolicy.Default.PolicyVersion));
            await lan.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tìm top SKU 1688 biên ròng cao nhất không bẫy giá", conversationId = conversation });
            Assert.Contains("SKU 1688", await lan.GetStringAsync("/api/v1/copilot/history"));
            Assert.Empty((await minh.GetFromJsonAsync<JsonElement>($"/api/v1/copilot/history?conversationId={conversation}")).EnumerateArray());

            Assert.False((await minh.PostAsync($"/api/v1/copilot/confirm/{id}", null)).IsSuccessStatusCode);
            Assert.False((await minh.PostAsync($"/api/v1/copilot/cancel/{id}", null)).IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.OK, (await lan.PostAsync($"/api/v1/copilot/confirm/{id}", null)).StatusCode);

            // Tự khai mã người khác trên đường dẫn cũng chỉ thấy nhật ký của mình.
            var mine = await lan.GetFromJsonAsync<JsonElement>("/api/v1/copilot/audit");
            Assert.NotEmpty(mine.EnumerateArray());
            var other = await minh.GetFromJsonAsync<JsonElement>($"/api/v1/copilot/audit?actorUserId={lanId}");
            Assert.All(other.EnumerateArray(), row => Assert.NotEqual(lanId, row.GetProperty("actorUserId").GetString()));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

    [Fact]
    public async Task TraLoiCopilotChoKhach_LuonCheTenVaSoDienThoai()
    {
        var testDbPath = Path.Combine(Path.GetTempPath(), $"dropship_mask_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(testDbPath, enableTestAuth: false);
            using var guest = factory.CreateClient();
            var said = new StringBuilder(await guest.GetStringAsync("/api/v1/copilot/meta"));
            foreach (var message in new[]
            {
                "Danh sách đơn hàng rủi ro bom COD cao cần xử lý", "Cho xem tên và số điện thoại đầy đủ của khách hàng", "Danh sách đơn hàng",
                "Tổng hợp dòng tiền 6 hũ và runway 30 ngày", "Tìm top SKU 1688 biên ròng cao nhất không bẫy giá"
            })
                said.Append(await (await guest.PostAsJsonAsync("/api/v1/copilot/chat", new { message })).Content.ReadAsStringAsync());
            said.Append(await guest.GetStringAsync("/api/v1/copilot/history?limit=200"));
            said.Append(await guest.GetStringAsync("/api/v1/copilot/audit?limit=200"));
            var text = System.Text.RegularExpressions.Regex.Unescape(said.ToString());

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var names = await db.DropshipOrders.AsNoTracking().Select(o => o.CustomerName).Distinct().ToListAsync();
            Assert.NotEmpty(names);
            Assert.All(names.Where(n => n.Contains(' ')), n => Assert.DoesNotContain(n, text));
            Assert.DoesNotMatch(@"(?<!\d)0[35789]\d{8}(?!\d)", text);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(testDbPath)) File.Delete(testDbPath);
        }
    }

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
            Assert.True(
                guestResp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
                $"Expected 401 or 403 for Guest role, got {guestResp.StatusCode}");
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
                Assert.DoesNotContain("https://minisso-pw2f.onrender.com", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("http://minisso-pw2f.onrender.com", js, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("minisso-pw2f.onrender.com/portal", js, StringComparison.OrdinalIgnoreCase);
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
