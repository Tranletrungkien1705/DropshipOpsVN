using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaCore.Core.Auth;

namespace DropshipOpsVN.Controllers;

/// <summary>SSO-first Login Gate: me / login / register / logout, proxy tới MiniSSO (cookie vc_access_token).</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private static readonly VinaSsoAuthOptions Sso = new();
    private readonly IHttpClientFactory _http;

    public AuthController(IHttpClientFactory http) => _http = http;

    public sealed record LoginDto(string? Email, string? Password);

    [HttpGet("me")]
    public IActionResult Me()
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized(new { message = "Chưa đăng nhập." });
        var roles = User.FindAll(ClaimTypes.Role)
            .Concat(User.FindAll("role"))
            .Concat(User.FindAll("roles"))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return Ok(new
        {
            authenticated = true,
            email = User.FindFirstValue("email") ?? User.FindFirstValue(ClaimTypes.Email),
            name = User.FindFirstValue("name") ?? User.Identity?.Name,
            roles
        });
    }

    /// <summary>Endpoint kiểm tra phiên chuẩn hệ sinh thái (/api/auth/session) — trả 200 OK { authenticated: false } ở chế độ Public.</summary>
    [HttpGet("/api/auth/session")]
    public IActionResult Session()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Ok(new
            {
                authenticated = false,
                mode = "public",
                roles = Array.Empty<string>()
            });
        }

        var roles = User.FindAll(ClaimTypes.Role)
            .Concat(User.FindAll("role"))
            .Concat(User.FindAll("roles"))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Ok(new
        {
            authenticated = true,
            email = User.FindFirstValue("email") ?? User.FindFirstValue(ClaimTypes.Email),
            name = User.FindFirstValue("name") ?? User.Identity?.Name,
            roles,
            ssoOrigin = Sso.Authority.TrimEnd('/')
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto?.Email) || string.IsNullOrWhiteSpace(dto.Password))
            return BadRequest(new { message = "Vui lòng nhập đầy đủ email và mật khẩu." });

        HttpResponseMessage resp;
        string body;
        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = dto.Email.Trim(),
                ["password"] = dto.Password,
                ["client_id"] = Sso.LegacyPasswordClientId,
                ["client_secret"] = Sso.LegacyPasswordClientSecret,
                ["scope"] = "openid profile email roles api"
            });
            resp = await _http.CreateClient().PostAsync($"{Sso.Authority.TrimEnd('/')}/oauth/token", form, ct);
            body = await resp.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(502, new { message = "Không kết nối được máy chủ MiniSSO. Vui lòng thử lại sau." });
        }

        if ((int)resp.StatusCode == 429 || (int)resp.StatusCode >= 500)
            return StatusCode(503, new { message = "MiniSSO đang quá tải/khởi động. Vui lòng thử lại sau vài giây." });
        if (!resp.IsSuccessStatusCode) return Unauthorized(new { message = "Sai email hoặc mật khẩu." });

        string? token = null;
        try { token = JsonDocument.Parse(body).RootElement.GetProperty("access_token").GetString(); }
        catch (Exception ex) { Console.Error.WriteLine($"[DropshipOpsVN] AuthController.Login token JSON parse failed: {ex.GetType().Name}"); }
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(502, new { message = "MiniSSO không trả về phiên đăng nhập hợp lệ." });

        Response.Cookies.Append(Sso.AccessTokenCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Expires = DateTimeOffset.UtcNow.AddHours(8),
            Path = "/"
        });
        return Ok(new { authenticated = true, email = dto.Email.Trim() });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] JsonElement req, CancellationToken ct)
    {
        // Chuyển nguyên body (kèm 2 cờ đồng thuận ND 13/2023) sang MiniSSO; MiniSSO tự kiểm tra consent mức 1.
        try
        {
            using var content = new StringContent(req.GetRawText(), Encoding.UTF8, "application/json");
            var resp = await _http.CreateClient().PostAsync($"{Sso.Authority.TrimEnd('/')}/api/auth/register", content, ct);
            var text = await resp.Content.ReadAsStringAsync(ct);
            return new ContentResult { StatusCode = (int)resp.StatusCode, Content = text, ContentType = "application/json" };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return StatusCode(502, new { message = "Không kết nối được máy chủ MiniSSO. Vui lòng thử lại sau." });
        }
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(Sso.AccessTokenCookieName, new CookieOptions { Path = "/" });
        return Ok(new { ok = true });
    }
}
