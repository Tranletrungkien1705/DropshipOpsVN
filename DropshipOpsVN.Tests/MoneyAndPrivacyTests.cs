using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DropshipOpsVN.Tests;

/// <summary>Khóa các lỗi tiền, trạng thái đơn và lộ tên khách đã sửa ngày 23/12/2026.</summary>
public class MoneyAndPrivacyTests
{
    private static async Task RunAsync(bool auth, Func<HttpClient, Task> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"dropship_money_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DropshipOpsTests.CreateTestFactory(path, auth);
            using var client = factory.CreateClient();
            await body(client);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static async Task<JsonElement> GetAsync(HttpClient c, string url) => await c.GetFromJsonAsync<JsonElement>(url);

    private static async Task<(HttpStatusCode Code, JsonElement Body)> PostAsync(HttpClient c, string url, object? body = null)
    {
        var r = await c.PostAsJsonAsync(url, body ?? new { });
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task<JsonElement> CreateOrderAsync(HttpClient c, string payment, decimal price)
    {
        var (code, body) = await PostAsync(c, "/api/v1/ops-deep/orders", new
        {
            customerName = "Nguyễn Văn Thử",
            phone = "0909333444",
            channel = "Zalo OA",
            province = "TP.HCM",
            paymentMethod = payment,
            lines = new[] { new { skuCode = "TEST-A", quantity = 1, unitSalePriceVnd = price }, new { skuCode = "TEST-B", quantity = 1, unitSalePriceVnd = price } }
        });
        Assert.Equal(HttpStatusCode.Created, code);
        return body.GetProperty("order");
    }

    private static string Code(JsonElement order) => order.GetProperty("orderCode").GetString()!;

    [Fact]
    public Task Orders_MergeSplitAndClosedStates_KeepMoneyRight() => RunAsync(true, async c =>
    {
        var a = await CreateOrderAsync(c, "COD", 400_000m);
        var b = await CreateOrderAsync(c, "COD", 300_000m);
        var merge = new { primaryOrderCode = Code(a), secondaryOrderCode = Code(b) };

        var (first, merged) = await PostAsync(c, "/api/v1/ops-deep/orders/merge", merge);
        Assert.Equal(HttpStatusCode.OK, first);
        Assert.Equal(1_400_000m, merged.GetProperty("mergedOrder").GetProperty("totalValueVnd").GetDecimal());
        Assert.Equal(280_000m, merged.GetProperty("mergedOrder").GetProperty("vietQrDepositAmountVnd").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, "/api/v1/ops-deep/orders/merge", merge)).Code);

        // Đơn đã hủy (do gộp) không sống lại được
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, $"/api/v1/ops-deep/orders/{Code(b)}/transition", new { targetState = "InTransit" })).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, $"/api/v1/ops-deep/orders/{Code(b)}/rescue", new { actionNote = "x" })).Code);

        // Hàng đợi giải cứu không mời thu cọc của đơn đã đóng
        Assert.DoesNotContain((await GetAsync(c, "/api/v1/ops-deep/orders")).GetProperty("rescueQueue").EnumerateArray(),
            x => x.GetProperty("orderState").GetString() is "Delivered" or "PartialReturn" or "FullReturn" or "Settled" or "Cancelled");

        // Khách trả trước: nhánh tách ra không bị đòi cọc
        var paid = await CreateOrderAsync(c, "VietQR", 900_000m);
        var (_, split) = await PostAsync(c, $"/api/v1/ops-deep/orders/{Code(paid)}/split");
        Assert.Equal("Confirmed", split.GetProperty("splitOrder").GetProperty("orderState").GetString());
        Assert.True(split.GetProperty("splitOrder").GetProperty("vietQrPaid").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, $"/api/v1/ops-deep/orders/{Code(paid)}/vietqr-deposit", new { markPaid = false })).Code);
    });

    [Fact]
    public Task Deposit_NeedsPaymentAccount_AndUsesTheSavedOne() => RunAsync(true, async c =>
    {
        var url = $"/api/v1/ops-deep/orders/{Code(await CreateOrderAsync(c, "COD", 400_000m))}/vietqr-deposit";
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { markPaid = false })).Code);

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/v1/workspace/payment-account", new { bankCode = "VCB", accountNumber = "12", accountName = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/api/v1/workspace/payment-account", new { bankCode = "vcb", accountNumber = "0000 1111 22", accountName = "Shop thử" })).StatusCode);

        var (code, order) = await PostAsync(c, url, new { markPaid = false });
        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Contains("VCB|0000111122|160000", order.GetProperty("vietQrPayload").GetString());
    });

    [Fact]
    public Task Procurement_CannotPayMoreThanPoTotal() => RunAsync(true, async c =>
    {
        var (_, po) = await PostAsync(c, "/api/v1/ops-deep/procurement/po", new { skuCode = "OFF-LIGHTBAR-PRO", quantityOrdered = 10, unitPriceCny = 10m });
        var url = $"/api/v1/ops-deep/procurement/po/{po.GetProperty("id").GetInt32()}/rmb-payment";
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { amountCny = 100.01m })).Code);
        Assert.True((int)(await PostAsync(c, url, new { })).Code < 300);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { amountCny = 70m })).Code);
    });

    [Fact]
    public Task ScanToPack_RejectsForeignSkuAndOverScan() => RunAsync(true, async c =>
    {
        var order = await CreateOrderAsync(c, "VietQR", 100_000m);
        var (_, wave) = await PostAsync(c, "/api/v1/ops-deep/wms/waves", new { orderCodesCsv = Code(order), totalUnits = 2 });
        var url = $"/api/v1/ops-deep/wms/waves/{wave.GetProperty("id").GetInt32()}/scan-to-pack";
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { skuCode = "", scannedUnitsIncrement = 1 })).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { skuCode = "KHONG-CO", scannedUnitsIncrement = 1 })).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { skuCode = "TEST-A", scannedUnitsIncrement = 3 })).Code);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url, new { skuCode = "TEST-A", scannedUnitsIncrement = 2 })).Code);
    });

    [Fact]
    public Task MarginGuard_RecalculateTwice_KeepsBaseCost_AndAlertAppliesOnce() => RunAsync(true, async c =>
    {
        async Task<decimal[]> Costs() => (await GetAsync(c, "/api/v1/finance-ops/listings")).GetProperty("listings").EnumerateArray()
            .OrderBy(l => l.GetProperty("id").GetInt32()).Select(l => l.GetProperty("landedCostVnd").GetDecimal()).ToArray();
        var before = await Costs();
        for (var i = 0; i < 2; i++) await PostAsync(c, "/api/v1/finance-ops/margin-guard/recalculate", new { cnyRateShockPct = 2m, extraPlatformFeePct = 1m });
        Assert.Equal(before, await Costs());

        var alert = (await GetAsync(c, "/api/v1/finance-ops/listings")).GetProperty("alerts").EnumerateArray().First(a => a.GetProperty("status").GetString() == "OPEN").GetProperty("id").GetInt32();
        var url = $"/api/v1/finance-ops/margin-guard/{alert}/action";
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url, new { actionType = "PRICE_UP" })).Code);
        Assert.False((int)(await PostAsync(c, url, new { actionType = "PRICE_UP" })).Code < 300);
    });

    [Fact]
    public Task AutomationRule_RunTwice_DoesNotCrash() => RunAsync(true, async c =>
    {
        foreach (var rule in (await GetAsync(c, "/api/v1/workspace/rules")).GetProperty("rules").EnumerateArray())
        {
            var url = $"/api/v1/workspace/rules/{rule.GetProperty("id").GetInt32()}/run";
            Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url)).Code);
            Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url)).Code);
        }
    });

    [Fact]
    public Task Guest_SeesMaskedCustomerNames_AndCannotDeleteOthersVideo() => RunAsync(false, async c =>
    {
        foreach (var url in new[] { "/api/v1/orders", "/api/v1/ops-deep/orders", "/api/v1/ops-deep/rma", "/api/v1/finance-ops/tt78-queue" })
        {
            Assert.DoesNotContain("Nguyễn Minh Anh", await c.GetStringAsync(url));
            Assert.DoesNotContain("Đỗ Phương Thảo", await c.GetStringAsync(url));
        }

        var video = (await GetAsync(c, "/api/v1/videos/rendered")).GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Forbidden, (await c.DeleteAsync($"/api/v1/videos/rendered/{video}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/workspace/payment-account")).StatusCode);

        using var form = new MultipartFormDataContent();
        var fake = new ByteArrayContent("not a video"u8.ToArray());
        fake.Headers.ContentType = new("video/webm");
        form.Add(fake, "file", "fake.webm");
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/api/v1/videos/rendered", form)).StatusCode);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PersonalData_IsMaskedForGuests_InJsonAndExcel(bool signedIn) => RunAsync(signedIn, async c =>
    {
        foreach (var (url, secret) in new[]
        {
            ("/api/v1/workspace/roles", "Trần Thị Thu Hương"),
            ("/api/v1/workspace/roles", "Vũ Thị Thanh Mai"),
            ("/api/v1/bi/pulses", "ops-lead@dropshipopsvn.vn"),
            ("/api/v1/masters/customers?pageSize=100", "Trần Thị Thảo Vy"),
            ("/api/v1/masters/suppliers?pageSize=100", "sz_optics_oem"),
            ("/api/v1/nd117-tax/ledgers", "Trần Quốc Bảo"),
            ("/api/v1/export/batches/1/tt78-hilo.xml", "Nguyễn Minh Quân"),
            ("/api/v1/export/masters/customers.xlsx", "Trần Thị Thảo Vy"),
            ("/api/v1/export/masters/suppliers.xlsx", "sz_optics_oem"),
        })
        {
            var bytes = await c.GetByteArrayAsync(url);
            var text = url.EndsWith(".xlsx") ? ExcelText(bytes) : url.EndsWith(".xml") ? System.Text.Encoding.UTF8.GetString(bytes) : JsonDocument.Parse(bytes).RootElement.GetRawText();
            text = System.Text.RegularExpressions.Regex.Unescape(text.Replace("\\\"", "'"));
            Assert.True(text.Contains(secret) == signedIn, $"{url}: {secret}");
        }

        // Khách tìm theo tên đầy đủ không được dùng làm cách dò tên.
        var found = await GetAsync(c, "/api/v1/masters/customers?q=" + Uri.EscapeDataString("Trần Thị Thảo Vy"));
        Assert.Equal(signedIn ? 1 : 0, found.GetProperty("totalItems").GetInt32());
    });

    private static string ExcelText(byte[] bytes)
    {
        using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
        return string.Join('\n', wb.Worksheets.SelectMany(ws => ws.CellsUsed()).Select(x => x.GetFormattedString().Replace('\\', '/')));
    }

    [Fact]
    public Task WarrantyStamp_FirstActivationCannotBeOverwritten_AndNeedsExactCode() => RunAsync(false, async c =>
    {
        const string url = "/api/v1/public/verify/QR-LB-2611-001/activate";
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url, new { phone = "0909333444" })).Code);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(c, url, new { phone = "0909333444" })).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, url, new { phone = "0911222333" })).Code);

        var after = await GetAsync(c, "/api/v1/public/verify/QR-LB-2611-001");
        Assert.Equal("090***444", after.GetProperty("customerPhoneMasked").GetString());
        var sku = after.GetProperty("skuCode").GetString();
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(c, $"/api/v1/public/verify/{sku}/activate", new { phone = "0911222333" })).Code);
    });

    [Fact]
    public Task GuestVideo_IsLabelled_NotShownAsOfficial_AndCapped() => RunAsync(false, async c =>
    {
        async Task<HttpResponseMessage> Upload()
        {
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent([0x1A, 0x45, 0xDF, 0xA3, 1, 2, 3]), "file", "a.webm");
            form.Add(new StringContent("OFF-LABEL-BT"), "skuCode");
            form.Add(new StringContent("Chủ Shop"), "createdBy");
            return await c.PostAsync("/api/v1/videos/rendered", form);
        }

        var made = new List<int>();
        try
        {
            var first = await Upload();
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            var video = await first.Content.ReadFromJsonAsync<JsonElement>();
            made.Add(video.GetProperty("id").GetInt32());
            Assert.Equal("Khách xem web", video.GetProperty("createdBy").GetString());
            var page = await GetAsync(c, "/api/v1/public/verify/MS-2026-LB04-041");
            Assert.NotEqual(video.GetProperty("videoUrl").GetString(), page.GetProperty("videoUrl").GetString());

            for (var i = 1; i < 20; i++) made.Add((await (await Upload()).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
            Assert.Equal(HttpStatusCode.TooManyRequests, (await Upload()).StatusCode);
        }
        finally
        {
            foreach (var id in made) await c.DeleteAsync($"/api/v1/videos/rendered/{id}");
        }
    });
}
