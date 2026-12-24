using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>
/// Thư viện Video .webm 9:16 đã render trong Studio Video &amp; KOC (lưu metadata trong DB + tệp thực trên đĩa wwwroot/media/videos).
/// </summary>
public class RenderedVideoAsset
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string VideoCode { get; set; } = string.Empty;

    [MaxLength(60)]
    public string SkuCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Required, MaxLength(240)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(60)]
    public string Format { get; set; } = "9:16 (540x960)";

    public double DurationSec { get; set; }

    public long FileSizeBytes { get; set; }

    [Required, MaxLength(400)]
    public string VideoUrl { get; set; } = string.Empty;

    [MaxLength(80)]
    public string MimeType { get; set; } = "video/webm";

    [MaxLength(1000)]
    public string ScriptSummary { get; set; } = string.Empty;

    [MaxLength(100)]
    public string CreatedBy { get; set; } = "Video Studio 9:16";

    /// <summary>Nguồn ghi cho video do người chưa đăng nhập tải lên.</summary>
    public const string GuestCreator = "Khách xem web";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
