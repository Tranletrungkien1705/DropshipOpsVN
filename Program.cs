using System.Net;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.RateLimiting;
using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Services;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;
using VinaCore.Core;
using VinaCore.Core.Copilot;
using VinaCore.Core.Media;
using VinaCore.Core.Security;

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
builder.Services.AddSingleton<BiGovernanceService>();
builder.Services.AddSingleton<DropshipExportService>();
builder.Services.AddSingleton<Tt78HiloXmlService>();
builder.Services.AddSingleton<OperationsDeepService>();
builder.Services.AddSingleton<FinanceOpsService>();
builder.Services.AddSingleton<Nd117TaxService>();
builder.Services.AddHostedService<MediaGarbageCollectorService>();
builder.Services.AddHostedService<AlertEvaluationWorker>();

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

AppUrls.Init(builder.Configuration);
builder.Services.AddHttpClient("ExternalOps", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("User-Agent", $"DropshipOpsVN/1.0 (+{AppUrls.PublicBaseUrl})");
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
    // Mã tem nhìn thấy được trên web, nên chặn việc kích hoạt hàng loạt từ một địa chỉ.
    options.AddPolicy("warranty-activate", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTestingEnv ? 500 : 10,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// ===== P0 bảo mật: Authentication (MiniSSO JWT RS256 qua JWKS; Bearer header hoặc cookie vc_access_token) + Authorization =====
const string MiniSsoScheme = "MiniSso";
builder.Services.AddAuthentication(MiniSsoScheme)
    .AddScheme<AuthenticationSchemeOptions, MiniSsoJwtHandler>(MiniSsoScheme, _ => { });

var globalAuthPolicy = new AuthorizationPolicyBuilder(MiniSsoScheme)
    .RequireAssertion(ctx =>
        ctx.User.Identity?.IsAuthenticated == true ||
        AnonymousPaths.IsAllowed(AnonymousPaths.ResolveHttpContext(ctx.Resource)?.Request.Path.Value))
    .Build();

var fallbackAuthPolicy = new AuthorizationPolicyBuilder(MiniSsoScheme)
    .RequireAssertion(ctx =>
    {
        if (ctx.User.Identity?.IsAuthenticated == true) return true;
        var http = AnonymousPaths.ResolveHttpContext(ctx.Resource);
        if (http is null) return false;
        if (AnonymousPaths.IsAllowed(http.Request.Path.Value)) return true;
        // Cổng Public DropshipOpsVN: giữ công khai các route đọc (GET/HEAD/OPTIONS),
        // bắt buộc xác thực MiniSSO (HTTP 401) cho mọi thao tác ghi/sửa/xóa (POST/PUT/PATCH/DELETE).
        return HttpMethods.IsGet(http.Request.Method)
            || HttpMethods.IsHead(http.Request.Method)
            || HttpMethods.IsOptions(http.Request.Method);
    })
    .Build();

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = fallbackAuthPolicy;
    options.AddPolicy("RequireAuth", globalAuthPolicy);
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver { Modifiers = { PublicPrivacy.MaskJson } });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(policy => policy
        .SetIsOriginAllowed(AnonymousPaths.IsAllowedOrigin)
        .AllowAnyMethod()
        .AllowAnyHeader());
});

var app = builder.Build();

app.UseForwardedHeaders();

static async Task InitializeDatabaseAsync(IServiceProvider services, ILogger logger, DatabaseReadyState readyState, string conn)
{
    await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(conn, "dropshipops");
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
                    await InitializeDatabaseAsync(app.Services, app.Logger, readyState, resolvedConn);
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
    await InitializeDatabaseAsync(app.Services, app.Logger, readyState, resolvedConn);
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
var staticContentTypes = new FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".webm"] = "video/webm";
staticContentTypes.Mappings[".mp4"] = "video/mp4";
staticContentTypes.Mappings[".srt"] = "text/plain; charset=utf-8";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = staticContentTypes
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapVinaCopilotEndpoints("/api/v1/copilot", DropshipCopilotHelper.ResolveActor);
app.MapVinaScreenRbacEndpoints();
app.MapVinaMediaVault("/api/v1/vina-media");

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "DropshipOpsVN" })).AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "DropshipOpsVN" })).AllowAnonymous();

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (File.Exists(Path.Combine(webRoot, "index.html")))
{
    app.MapFallbackToFile("index.html").AllowAnonymous();
}

app.Run();

/// <summary>Điểm khởi chạy ứng dụng DropshipOpsVN.</summary>
public partial class Program { }

/// <summary>Đường dẫn cho phép ẩn danh và danh sách origin CORS được phép.</summary>
internal static class AnonymousPaths
{
    public static bool IsAllowed(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var p = path.TrimEnd('/');
        if (p.Length == 0) return true; // SPA root
        if (p.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            p.Equals("/healthz", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 9 || p[9] == '/')) return true;
        if (p.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 12 || p[12] == '/')) return true;
        if (p.StartsWith("/api/v1/consent", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 15 || p[15] == '/')) return true;
        if (p.StartsWith("/api/v1/copilot", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 15 || p[15] == '/')) return true;
        if (p.StartsWith("/api/v1/public/verify", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 21 || p[21] == '/')) return true;
        if (p.StartsWith("/api/v1/videos/rendered", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 23 || p[23] == '/')) return true;
        if (p.StartsWith("/api/v1/bi/snapshots/", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.Equals("/verify", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.Equals("/auth/callback", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static HttpContext? ResolveHttpContext(object? resource) => resource switch
    {
        HttpContext http => http,
        Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext mvc => mvc.HttpContext,
        _ => null
    };

    public static bool IsAllowedOrigin(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host == "127.0.0.1") return true;
        return uri.Scheme == Uri.UriSchemeHttps && AppUrls.IsAllowedHost(host);
    }
}

/// <summary>Xác thực JWT RS256 do MiniSSO phát hành (JWKS), đọc từ Authorization Bearer hoặc cookie vc_access_token.</summary>
internal sealed class MiniSsoJwtHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private static readonly SemaphoreSlim JwksLock = new(1, 1);
    private static Dictionary<string, RSAParameters> _keys = new();
    private static DateTimeOffset _keysFetchedAt = DateTimeOffset.MinValue;

    private static readonly Lazy<string> AuthorityLazy = new(() => new VinaCore.Core.Auth.VinaSsoAuthOptions().Authority.TrimEnd('/'));
    private static string Authority => AuthorityLazy.Value;
    private static readonly Lazy<string> IssuerLazy = new(() =>
        (Environment.GetEnvironmentVariable("SSO_ISSUER") ?? Authority).TrimEnd('/'));
    private static string Issuer => IssuerLazy.Value;

    private readonly IHttpClientFactory _http;

    public MiniSsoJwtHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, IHttpClientFactory http) : base(options, logger, encoder)
    {
        _http = http;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = null;
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) token = header[7..].Trim();
        token ??= Request.Cookies["vc_access_token"];
        if (string.IsNullOrWhiteSpace(token)) return AuthenticateResult.NoResult();

        try
        {
            var parts = token.Split('.');
            if (parts.Length != 3) return AuthenticateResult.Fail("Token không hợp lệ.");

            using var headerDoc = JsonDocument.Parse(B64(parts[0]));
            var alg = headerDoc.RootElement.TryGetProperty("alg", out var a) ? a.GetString() : null;
            if (!string.Equals(alg, "RS256", StringComparison.Ordinal)) return AuthenticateResult.Fail("Thuật toán không được hỗ trợ.");
            var kid = headerDoc.RootElement.TryGetProperty("kid", out var k) ? k.GetString() : null;

            var rsaParams = await GetKeyAsync(kid, Context.RequestAborted);
            if (rsaParams is null) return AuthenticateResult.Fail("Không tìm thấy khóa ký.");

            using var rsa = RSA.Create();
            rsa.ImportParameters(rsaParams.Value);
            var signedData = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
            if (!rsa.VerifyData(signedData, B64(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                return AuthenticateResult.Fail("Chữ ký không hợp lệ.");

            using var payloadDoc = JsonDocument.Parse(B64(parts[1]));
            var root = payloadDoc.RootElement;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!root.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out var expV) || expV + 60 < now)
                return AuthenticateResult.Fail("Token hết hạn.");
            if (root.TryGetProperty("nbf", out var nbf) && nbf.TryGetInt64(out var nbfV) && nbfV - 60 > now)
                return AuthenticateResult.Fail("Token chưa có hiệu lực.");
            var hasIss = root.TryGetProperty("iss", out var iss);
            var issVal = hasIss ? (iss.GetString()?.TrimEnd('/') ?? "") : "";
            var validIss = hasIss && (
                string.Equals(issVal, Issuer, StringComparison.OrdinalIgnoreCase)
                || string.Equals(issVal, Authority, StringComparison.OrdinalIgnoreCase)
                || string.Equals(issVal, "https://vinacore-minisso.vercel.app", StringComparison.OrdinalIgnoreCase)
                || string.Equals(issVal, "https://minisso-pw2f.onrender.com", StringComparison.OrdinalIgnoreCase));
            if (!validIss)
                return AuthenticateResult.Fail("Issuer không hợp lệ.");

            var claims = new List<Claim>();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in prop.Value.EnumerateArray())
                        claims.Add(new Claim(prop.Name == "role" || prop.Name == "roles" ? ClaimTypes.Role : prop.Name, item.ToString()));
                }
                else if (prop.Value.ValueKind != JsonValueKind.Object && prop.Value.ValueKind != JsonValueKind.Null)
                {
                    claims.Add(new Claim(prop.Name == "role" || prop.Name == "roles" ? ClaimTypes.Role : prop.Name, prop.Value.ToString()));
                }
            }
            if (!claims.Any(c => c.Type == ClaimTypes.Name))
            {
                var name = claims.FirstOrDefault(c => c.Type is "name" or "preferred_username" or "email" or "sub")?.Value;
                if (name is not null) claims.Add(new Claim(ClaimTypes.Name, name));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name, ClaimTypes.Name, ClaimTypes.Role);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Xác thực MiniSSO JWT thất bại.");
            return AuthenticateResult.Fail("Token không hợp lệ.");
        }
    }

    private async Task<RSAParameters?> GetKeyAsync(string? kid, CancellationToken ct)
    {
        if (TryPick(kid, out var found)) return found;

        await JwksLock.WaitAsync(ct);
        try
        {
            if (TryPick(kid, out found)) return found;
            // Chống spam: tối đa 1 lần làm mới JWKS mỗi 60 giây khi kid lạ
            if (DateTimeOffset.UtcNow - _keysFetchedAt < TimeSpan.FromSeconds(60)) return null;

            var client = _http.CreateClient();
            string jwksUrl = $"{Authority}/.well-known/jwks.json";
            try
            {
                var disco = await client.GetStringAsync($"{Authority}/.well-known/openid-configuration", ct);
                using var d = JsonDocument.Parse(disco);
                if (d.RootElement.TryGetProperty("jwks_uri", out var ju) && !string.IsNullOrWhiteSpace(ju.GetString()))
                    jwksUrl = ju.GetString()!;
            }
            catch (Exception ex) { Console.Error.WriteLine($"[DropshipOpsVN] OIDC discovery fallback to default JWKS URL: {ex.Message}"); }

            using var doc = JsonDocument.Parse(await client.GetStringAsync(jwksUrl, ct));
            _keysFetchedAt = DateTimeOffset.UtcNow;
            var dict = new Dictionary<string, RSAParameters>();
            foreach (var key in doc.RootElement.GetProperty("keys").EnumerateArray())
            {
                if (key.TryGetProperty("kty", out var kty) && kty.GetString() == "RSA" &&
                    key.TryGetProperty("n", out var n) && key.TryGetProperty("e", out var e))
                {
                    var id = key.TryGetProperty("kid", out var kd) ? kd.GetString() ?? "" : "";
                    dict[id] = new RSAParameters { Modulus = B64(n.GetString()!), Exponent = B64(e.GetString()!) };
                }
            }
            _keys = dict;
            return TryPick(kid, out found) ? found : null;
        }
        finally
        {
            JwksLock.Release();
        }
    }

    private static bool TryPick(string? kid, out RSAParameters? result)
    {
        var keys = _keys;
        if (kid is not null && keys.TryGetValue(kid, out var p)) { result = p; return true; }
        if (kid is null && keys.Count == 1) { result = keys.Values.First(); return true; }
        result = null;
        return false;
    }

    private static byte[] B64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Convert.FromBase64String(s);
    }
}
