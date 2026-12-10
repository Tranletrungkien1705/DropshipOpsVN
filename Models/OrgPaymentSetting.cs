using System.ComponentModel.DataAnnotations;

namespace DropshipOpsVN.Models;

/// <summary>Tài khoản ngân hàng nhận tiền cọc VietQR của tổ chức (cấu hình trong DB, không ghi cứng trong code).</summary>
public class OrgPaymentSetting
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string BankCode { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string AccountNumber { get; set; } = string.Empty;

    [MaxLength(120)]
    public string AccountName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
