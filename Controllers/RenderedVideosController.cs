using System.Text.RegularExpressions;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

public sealed class UploadRenderedVideoJsonRequest
{
    public string? SkuCode { get; set; }
    public string? ProductName { get; set; }
    public string? Title { get; set; }
    public string? Format { get; set; }
    public double DurationSec { get; set; }
    public string? MimeType { get; set; }
    public string? ScriptSummary { get; set; }
    public string? CreatedBy { get; set; }
    public string? Base64Data { get; set; }
    public string? DataUrl { get; set; }
}

/// <summary>
/// API Thư viện Video .webm đã render cho phân hệ Video &amp; KOC / Kịch bản &amp; Render Video .webm.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/videos/rendered")]
public class RenderedVideosController : ControllerBase
{
    private const long MaxVideoBytes = 32L * 1024 * 1024; // 32MB
    // shortcut: đếm chung mọi khách theo ngày; cần hạn mức riêng từng khách khi web có nhiều người dùng Video Studio.
    private const int MaxGuestVideosPerDay = 20;
    private const string ProtectedSeedVideoFile = "christmas-gloves-2026-9x16.webm";

    private static readonly Regex SafeSlugRx = new(@"[^a-zA-Z0-9_-]+", RegexOptions.Compiled);

    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly DatabaseReadyState _readyState;
    private readonly IDataProtector _protector;

    // Khách không đăng nhập vẫn xóa được video của chính mình: danh sách video đã tải lên nằm trong cookie có chữ ký.
    private const string OwnerCookie = "dropship_my_videos";

    private List<string> OwnedVideoIds()
    {
        try { return _protector.Unprotect(Request.Cookies[OwnerCookie] ?? string.Empty).Split(',').ToList(); }
        catch (System.Security.Cryptography.CryptographicException) { return new List<string>(); }
    }

    public RenderedVideosController(AppDbContext db, IWebHostEnvironment env, DatabaseReadyState readyState, IDataProtectionProvider protection)
    {
        _protector = protection.CreateProtector(OwnerCookie);
        _db = db;
        _env = env;
        _readyState = readyState;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new { warmingUp = true, total = 0, items = Array.Empty<RenderedVideoAsset>() });
        }

        var items = await _db.RenderedVideoAssets
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        return Ok(new
        {
            warmingUp = false,
            total = items.Count,
            items
        });
    }

    [HttpPost]
    [EnableRateLimiting("public-write")]
    [RequestSizeLimit(36_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 36_000_000)]
    public async Task<IActionResult> Upload(CancellationToken ct)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var isGuest = User.Identity?.IsAuthenticated != true;
        var dayAgo = DateTime.UtcNow.AddDays(-1);
        if (isGuest && await _db.RenderedVideoAssets.CountAsync(x => x.CreatedBy == RenderedVideoAsset.GuestCreator && x.CreatedAtUtc > dayAgo, ct) >= MaxGuestVideosPerDay)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Hôm nay thư viện chung đã nhận đủ video của khách. Bạn vẫn tải được video về máy, hoặc đăng nhập để lưu." });
        }

        byte[] videoBytes;
        string skuCode;
        string productName;
        string title;
        string format;
        double durationSec;
        string mimeType;
        string scriptSummary;
        string createdBy;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { message = "Vui lòng gửi tệp video .webm hợp lệ (field 'file')." });
            }
            if (file.Length > MaxVideoBytes)
            {
                return BadRequest(new { message = "Tệp video vượt quá giới hạn 32 MB." });
            }

            await using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, ct);
            videoBytes = ms.ToArray();

            skuCode = Clip(form["skuCode"].ToString(), 60, "STUDIO-SKU");
            productName = Clip(form["productName"].ToString(), 200, skuCode);
            title = Clip(form["title"].ToString(), 240, $"Video 9:16 — {productName}");
            format = Clip(form["format"].ToString(), 60, "9:16 (540x960)");
            double.TryParse(form["durationSec"].ToString(), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out durationSec);
            mimeType = NormalizeVideoMime(form["mimeType"].ToString(), file.ContentType);
            scriptSummary = Clip(form["scriptSummary"].ToString(), 1000, string.Empty);
            var authActor = User.Identity?.IsAuthenticated == true
                ? (User.Identity.Name ?? User.FindFirst("email")?.Value ?? "Video Studio 9:16")
                : "Video Studio 9:16";
            createdBy = Clip(form["createdBy"].ToString(), 100, authActor);
        }
        else
        {
            UploadRenderedVideoJsonRequest? req;
            try
            {
                req = await Request.ReadFromJsonAsync<UploadRenderedVideoJsonRequest>(cancellationToken: ct);
            }
            catch
            {
                return BadRequest(new { message = "Nội dung JSON không hợp lệ." });
            }

            var rawB64 = req?.Base64Data;
            var detectedMime = req?.MimeType;
            if (string.IsNullOrWhiteSpace(rawB64) && !string.IsNullOrWhiteSpace(req?.DataUrl))
            {
                var idx = req.DataUrl.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    var header = req.DataUrl[..idx];
                    if (header.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    {
                        detectedMime = header[5..].TrimEnd(';');
                    }
                    rawB64 = req.DataUrl[(idx + 7)..];
                }
            }

            if (string.IsNullOrWhiteSpace(rawB64))
            {
                return BadRequest(new { message = "Thiếu dữ liệu video .webm (base64Data hoặc multipart file)." });
            }

            try
            {
                videoBytes = Convert.FromBase64String(rawB64.Trim());
            }
            catch (FormatException)
            {
                return BadRequest(new { message = "Dữ liệu base64 video không hợp lệ." });
            }

            if (videoBytes.Length == 0 || videoBytes.Length > MaxVideoBytes)
            {
                return BadRequest(new { message = "Kích thước video không hợp lệ (tối đa 32 MB)." });
            }

            skuCode = Clip(req?.SkuCode, 60, "STUDIO-SKU");
            productName = Clip(req?.ProductName, 200, skuCode);
            title = Clip(req?.Title, 240, $"Video 9:16 — {productName}");
            format = Clip(req?.Format, 60, "9:16 (540x960)");
            durationSec = req?.DurationSec ?? 0;
            mimeType = NormalizeVideoMime(detectedMime, "video/webm");
            scriptSummary = Clip(req?.ScriptSummary, 1000, string.Empty);
            var authActor = User.Identity?.IsAuthenticated == true
                ? (User.Identity.Name ?? User.FindFirst("email")?.Value ?? "Video Studio 9:16")
                : "Video Studio 9:16";
            createdBy = Clip(req?.CreatedBy, 100, authActor);
        }

        // Xác thực phần đầu tệp EBML/WebM (0x1A 0x45 0xDF 0xA3); kiểu MIME do trình duyệt gửi không đáng tin
        var hasWebmMagic = videoBytes.Length >= 4 &&
                           videoBytes[0] == 0x1A && videoBytes[1] == 0x45 &&
                           videoBytes[2] == 0xDF && videoBytes[3] == 0xA3;
        if (!hasWebmMagic)
        {
            return BadRequest(new { message = "Chỉ chấp nhận tệp video định dạng .webm hợp lệ." });
        }

        var now = DateTime.UtcNow;
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var videoCode = $"VID-{now:yyMMdd}-{suffix}";
        var safeSku = SafeSlugRx.Replace(skuCode.ToLowerInvariant(), "-").Trim('-');
        if (string.IsNullOrWhiteSpace(safeSku)) safeSku = "video";
        if (safeSku.Length > 32) safeSku = safeSku[..32];

        var fileName = $"{safeSku}-{now:yyyyMMddHHmmss}-{suffix.ToLowerInvariant()}.webm";
        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var videoDir = Path.Combine(webRoot, "media", "videos");
        Directory.CreateDirectory(videoDir);
        var diskPath = Path.Combine(videoDir, fileName);

        await System.IO.File.WriteAllBytesAsync(diskPath, videoBytes, ct);

        var entity = new RenderedVideoAsset
        {
            VideoCode = videoCode,
            SkuCode = skuCode.ToUpperInvariant(),
            ProductName = productName,
            Title = title,
            Format = format,
            DurationSec = Math.Round(Math.Max(0, durationSec), 1),
            FileSizeBytes = videoBytes.LongLength,
            VideoUrl = $"/media/videos/{fileName}",
            MimeType = mimeType,
            ScriptSummary = scriptSummary,
            CreatedBy = isGuest ? RenderedVideoAsset.GuestCreator : createdBy,
            CreatedAtUtc = now
        };

        _db.RenderedVideoAssets.Add(entity);
        await _db.SaveChangesAsync(ct);

        var owned = OwnedVideoIds();
        owned.Add(entity.Id.ToString());
        Response.Cookies.Append(OwnerCookie, _protector.Protect(string.Join(',', owned.TakeLast(100))), new CookieOptions
        {
            HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromDays(90)
        });
        return StatusCode(StatusCodes.Status201Created, entity);
    }

    [HttpDelete("{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var asset = await _db.RenderedVideoAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (asset == null)
        {
            return NotFound(new { message = $"Không tìm thấy video #{id}." });
        }
        if (User.Identity?.IsAuthenticated != true && !OwnedVideoIds().Contains(id.ToString()))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bạn chỉ xóa được video do chính mình tải lên từ trình duyệt này." });
        }

        var fileName = Path.GetFileName(asset.VideoUrl);
        if (!string.IsNullOrWhiteSpace(fileName) &&
            !string.Equals(fileName, ProtectedSeedVideoFile, StringComparison.OrdinalIgnoreCase))
        {
            var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
            var diskPath = Path.Combine(webRoot, "media", "videos", fileName);
            if (System.IO.File.Exists(diskPath))
            {
                try { System.IO.File.Delete(diskPath); }
                catch (Exception ex) { Console.Error.WriteLine($"[DropshipOpsVN] RenderedVideosController.Delete file cleanup skipped: {ex.Message}"); }
            }
        }

        _db.RenderedVideoAssets.Remove(asset);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string NormalizeVideoMime(string? preferred, string? fallback)
    {
        var candidate = !string.IsNullOrWhiteSpace(preferred) ? preferred.Trim() : (fallback ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(candidate) || !candidate.StartsWith("video/webm", StringComparison.OrdinalIgnoreCase))
        {
            return "video/webm";
        }
        return candidate.Length > 80 ? candidate[..80] : candidate;
    }

    private static string Clip(string? s, int max, string fallback)
    {
        var t = (s ?? string.Empty).Trim();
        if (t.Length == 0) return fallback;
        return t.Length > max ? t[..max] : t;
    }
}
