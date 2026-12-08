using System.Net;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.RateLimiting;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using VinaCore.Core;
using VinaCore.Core.Copilot;

PdfLayoutWriter.EnsureFontResolver();

var builder = WebApplication.CreateBuilder(args);

var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(portEnv) && int.TryParse(portEnv, out int port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

DbUtil.ConfigureDatabase(builder.Services, builder.Configuration);
var (usePostgres, resolvedConn) = DbUtil.ResolveConnection(builder.Configuration);
var platformConn = usePostgres
    ? new Npgsql.NpgsqlConnectionStringBuilder(resolvedConn) { SearchPath = "dropshipops,public" }.ConnectionString
    : resolvedConn;

// Đăng ký toàn bộ dịch vụ công khai DropshipOpsVN
builder.Services.AddSingleton<DatabaseReadyState>();
builder.Services.AddSingleton<IUrlSafetyValidator, UrlSafetyValidator>();
builder.Services.AddSingleton<SourcingIntelligenceService>();
builder.Services.AddSingleton<ISourcingCalculatorService, SourcingCalculatorService>();
builder.Services.AddSingleton<IShipmentLedgerService, ShipmentLedgerService>();
builder.Services.AddSingleton<EcosystemBlueprintService>();
builder.Services.AddSingleton<LiveFxRateService>();
builder.Services.AddSingleton<LiveMarketCrawlerService>();
builder.Services.AddSingleton<VideoScriptService>();
builder.Services.AddSingleton<DropshipWorkflowService>();
builder.Services.AddSingleton<OrderCodService>();
builder.Services.AddSingleton<MasterDataService>();
builder.Services.AddSingleton<BiReportsService>();
builder.Services.AddSingleton<DropshipExportService>();
builder.Services.AddSingleton<Tt78HiloXmlService>();
builder.Services.AddSingleton<OperationsDeepService>();
builder.Services.AddSingleton<FinanceOpsService>();
builder.Services.AddSingleton<ConsentStoreService>();

builder.Services.AddSingleton<IVinaCopilotTool, SearchHighMargin1688SkusTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CalculateOrderProfitAndTax2026Tool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListHighRiskCodOrdersTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateCrossborderPoDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, GetSixJarCashflowSummaryTool>();
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = platformConn;
    opts.SystemCode = "DropshipOpsVN";
    opts.ResolveActor = DropshipCopilotHelper.ResolveActor;
    opts.Persona = new VinaCopilotPersona(
        BotName: "DropshipCopilot",
        SystemCode: "DropshipOpsVN",
        RoleTitle: "Chủ shop Public · Sourcing · Vận hành đơn · KOC",
        WelcomeMessage: "Xin chào! Tôi là DropshipCopilot — trợ lý AI vận hành Dropshipping VN. Tôi có thể tìm SKU 1688 biên ròng cao, tính lãi ròng & thuế 2026 (Shopee/TikTok), lọc đơn bom hàng COD, xem dòng tiền 6 hũ hoặc lập PO nhập hàng nháp (qua Thẻ Xác Nhận).",
        SuggestedPrompts:
        [
            "Tìm top SKU 1688 biên ròng cao nhất không bẫy giá",
            "Tính lãi ròng và thuế 2026 giá bán 299k giá vốn 110k kênh TikTok Shop",
            "Danh sách đơn hàng rủi ro bom COD cao cần xử lý",
            "Tổng hợp dòng tiền 6 hũ và runway 30 ngày",
            "Tạo nháp PO nhập 100 cái SKU OFF-LIGHTBAR-PRO"
        ],
        SystemInstruction: "Bạn là DropshipCopilot của cổng 100% Public DropshipOpsVN. Luôn tra cứu số liệu thực từ DB, giải thích rõ ràng bằng tiếng Việt và không tạo liên kết nội bộ bên ngoài.");
});

static SocketsHttpHandler CreateSsrfSafeHttpHandler() => new()
{
    AllowAutoRedirect = false,
    ConnectTimeout = TimeSpan.FromSeconds(5),
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    ConnectCallback = async (context, ct) =>
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        if (addresses.Length == 0 || addresses.Any(UrlSafetyValidator.IsPrivateOrReservedIp))
        {
            throw new HttpRequestException($"Từ chối kết nối SSRF tới địa chỉ nội bộ cho host {context.DnsEndPoint.Host}.");
        }

        var targetIp = addresses[0];
        var socket = new Socket(targetIp.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(targetIp, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
};

builder.Services.AddHttpClient("ExternalOps", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("User-Agent", "DropshipOpsVN/1.0 (+https://dropshipopsvn.onrender.com)");
}).ConfigurePrimaryHttpMessageHandler(CreateSsrfSafeHttpHandler);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RENDER")) ||
        string.Equals(Environment.GetEnvironmentVariable("TRUST_PROXY_HEADERS"), "true", StringComparison.OrdinalIgnoreCase))
    {
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    }
});

var isTestingEnv = builder.Environment.IsEnvironment("Testing");

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        var payload = JsonSerializer.Serialize(
            new { message = "Bạn gửi yêu cầu quá nhanh. Vui lòng chờ 1 phút rồi thử lại." },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        await context.HttpContext.Response.WriteAsync(payload, token);
    };

    options.AddPolicy("public-scan", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 6,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("public-bulk", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTestingEnv ? 500 : 4,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("public-write", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTestingEnv ? 500 : 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyMethod()
        .AllowAnyHeader());
});

var app = builder.Build();

app.UseForwardedHeaders();

static async Task InitializeDatabaseAsync(IServiceProvider services, ILogger logger, DatabaseReadyState readyState)
{
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var codService = scope.ServiceProvider.GetRequiredService<OrderCodService>();
    await DbUtil.EnsureDatabaseReadyAsync(db, logger);
    await DropshipOpsSeeder.SeedAsync(db, codService);
    readyState.MarkReady();
    logger.LogInformation("Khởi tạo cơ sở dữ liệu DropshipOpsVN hoàn tất.");
}

var readyState = app.Services.GetRequiredService<DatabaseReadyState>();

if (usePostgres)
{
    // Trên Render Free + Neon PostgreSQL: seed bất đồng bộ sau khi mở cổng HTTP để tránh timeout port-scan
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            var retryDelaysSeconds = new[] { 3, 5, 8, 12 };
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                try
                {
                    await InitializeDatabaseAsync(app.Services, app.Logger, readyState);
                    return;
                }
                catch (Exception ex)
                {
                    readyState.MarkError(ex.Message);
                    app.Logger.LogError(ex, "Lỗi khi seed dữ liệu PostgreSQL trên nền (lần {Attempt}/5).", attempt);
                    if (attempt <= retryDelaysSeconds.Length)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(retryDelaysSeconds[attempt - 1]));
                    }
                }
            }
        });
    });
}
else
{
    await InitializeDatabaseAsync(app.Services, app.Logger, readyState);
}

if (app.Environment.IsDevelopment() ||
    !string.Equals(Environment.GetEnvironmentVariable("ENABLE_SWAGGER"), "false", StringComparison.OrdinalIgnoreCase))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseCors();
app.UseRateLimiter();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();
app.MapVinaCopilotEndpoints("/api/v1/copilot", DropshipCopilotHelper.ResolveActor);

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "DropshipOpsVN" }));

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (File.Exists(Path.Combine(webRoot, "index.html")))
{
    app.MapFallbackToFile("index.html");
}

app.Run();

/// <summary>Điểm khởi chạy ứng dụng DropshipOpsVN.</summary>
public partial class Program { }
