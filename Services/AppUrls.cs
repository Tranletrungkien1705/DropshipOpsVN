namespace DropshipOpsVN.Services;

/// <summary>
/// URL hệ sinh thái đọc từ IConfiguration (khởi tạo một lần ở Program.cs): đổi host chỉ cần đổi cấu hình/biến môi trường.
/// Khóa: App:PublicBaseUrl, MiniStamp:BaseUrl, Ecosystem:Urls:{appKey}. Giá trị mặc định = host hiện hành.
/// </summary>
public static class AppUrls
{
    private const string DefaultPublicBaseUrl = "https://dropshipopsvn.onrender.com";
    private const string DefaultMiniStampBaseUrl = "https://ministamp-adcz.onrender.com";

    private static IConfiguration? _config;

    public static void Init(IConfiguration config) => _config = config;

    private static string Read(string key, string fallback)
    {
        var v = _config?[key];
        return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim().TrimEnd('/');
    }

    public static string PublicBaseUrl => Read("App:PublicBaseUrl", DefaultPublicBaseUrl);

    public static string MiniStampBaseUrl => Read("MiniStamp:BaseUrl", DefaultMiniStampBaseUrl);

    public static string MiniStampVerify(string batchCode) =>
        $"{MiniStampBaseUrl}/Verify?batch={Uri.EscapeDataString(batchCode)}";

    /// <summary>
    /// Allowlist host cho CORS: host của App:PublicBaseUrl, MiniStamp:BaseUrl, SSO_AUTHORITY, Ecosystem:Urls:* và
    /// danh sách bổ sung Cors:AllowedHosts / CORS_ALLOWED_HOSTS (phân cách dấu phẩy; ".domain.vn" = mọi subdomain).
    /// </summary>
    public static bool IsAllowedHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        var candidates = new List<string> { PublicBaseUrl, MiniStampBaseUrl };
        var sso = Environment.GetEnvironmentVariable("SSO_AUTHORITY");
        if (!string.IsNullOrWhiteSpace(sso)) candidates.Add(sso);
        if (_config != null)
            foreach (var c in _config.GetSection("Ecosystem:Urls").GetChildren())
                if (!string.IsNullOrWhiteSpace(c.Value)) candidates.Add(c.Value!);
        foreach (var u in candidates)
            if (Uri.TryCreate(u.Trim(), UriKind.Absolute, out var uri) && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase))
                return true;

        var extra = (_config?["Cors:AllowedHosts"] ?? "") + "," + (Environment.GetEnvironmentVariable("CORS_ALLOWED_HOSTS") ?? "");
        foreach (var raw in extra.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.StartsWith('.') ? host.EndsWith(raw, StringComparison.OrdinalIgnoreCase)
                                    : host.Equals(raw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>URL ứng dụng hệ sinh thái theo khóa app; ưu tiên Ecosystem:Urls:{key}.</summary>
    public static string EcosystemUrl(string appKey, string defaultUrl) =>
        Read($"Ecosystem:Urls:{appKey}", defaultUrl);
}
