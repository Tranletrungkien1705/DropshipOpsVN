using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Ảnh lưu bền vững trong DB (Base64) — dùng cho ảnh SKU/sản phẩm, public không cần đăng nhập.</summary>
public class MediaAsset
{
    [Key, MaxLength(40)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [Required, MaxLength(40)]
    public string OwnerType { get; set; } = "sku";

    [MaxLength(80)]
    public string OwnerId { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ContentType { get; set; } = "image/png";

    [Required]
    public string Base64Data { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
