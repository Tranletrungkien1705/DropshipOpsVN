using System.Text.RegularExpressions;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

public sealed class MediaUploadRequest
{
    public string? OwnerType { get; set; }
    public string? OwnerId { get; set; }
    public string? FileName { get; set; }
    public string? DataUrl { get; set; }
}

/// <summary>Kho ảnh lưu bền vững trong DB. Cổng Public: GET/POST đều không yêu cầu đăng nhập.</summary>
[ApiController]
[Route("api/v1/media")]
public class MediaController : ControllerBase
{
    private const int MaxBase64Chars = 3_000_000; // ~2.2MB nhị phân sau khi client đã nén
    private static readonly Regex DataUrlRx = new(
        @"^data:(?<ct>image/(?:png|jpeg|webp|svg\+xml));base64,(?<b64>[A-Za-z0-9+/=\r\n]+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly AppDbContext _db;
    public MediaController(AppDbContext db) => _db = db;

    [AllowAnonymous]
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var asset = await _db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (asset == null) return NotFound();

        byte[] bytes;
        try { bytes = Convert.FromBase64String(asset.Base64Data); }
        catch (FormatException) { return NotFound(); }

        // SVG do người dùng tải lên: cấm script khi mở trực tiếp.
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(bytes, asset.ContentType);
    }

    [Authorize]
    [HttpPost("upload")]
    public async Task<IActionResult> Upload([FromBody] MediaUploadRequest req, CancellationToken ct)
    {
        var m = DataUrlRx.Match(req?.DataUrl ?? string.Empty);
        if (!m.Success) return BadRequest(new { error = "Chỉ nhận ảnh PNG, JPEG, WebP hoặc SVG dạng data URL base64." });

        var b64 = m.Groups["b64"].Value.Replace("\r", "").Replace("\n", "");
        if (b64.Length > MaxBase64Chars) return BadRequest(new { error = "Ảnh quá lớn (tối đa ~2MB sau nén)." });
        try { _ = Convert.FromBase64String(b64); }
        catch (FormatException) { return BadRequest(new { error = "Dữ liệu base64 không hợp lệ." }); }

        var ownerType = Clip(req!.OwnerType, 40, "sku");
        var asset = new MediaAsset
        {
            OwnerType = ownerType,
            OwnerId = Clip(req.OwnerId, 80, string.Empty),
            ContentType = m.Groups["ct"].Value,
            Base64Data = b64,
            UpdatedAtUtc = DateTime.UtcNow
        };
        _db.MediaAssets.Add(asset);
        await _db.SaveChangesAsync(ct);
        return Ok(new { id = asset.Id, url = "/api/v1/media/" + asset.Id });
    }

    /// <summary>Xóa thật ảnh trong DB và đặt ImageUrl='' cho SKU đang trỏ tới ảnh này (idempotent).</summary>
    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var url = "/api/v1/media/" + id;
        var products = await _db.MasterProducts.Where(p => p.ImageUrl == url).ToListAsync(ct);
        foreach (var p in products) p.ImageUrl = string.Empty;

        var asset = await _db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (asset != null) _db.MediaAssets.Remove(asset);

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string Clip(string? s, int max, string fallback)
    {
        var t = (s ?? string.Empty).Trim();
        if (t.Length == 0) return fallback;
        return t.Length > max ? t[..max] : t;
    }
}
