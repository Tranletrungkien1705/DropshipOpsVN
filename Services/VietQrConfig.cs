using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>Đọc tài khoản nhận cọc từ bảng OrgPaymentSettings. Chưa cấu hình =&gt; không sinh payload (tránh chuyển nhầm).</summary>
public static class VietQrConfig
{
    public const string NotConfiguredNote = "Chưa cấu hình tài khoản nhận cọc của tổ chức (OrgPaymentSettings).";

    public static Task<OrgPaymentSetting?> GetActiveAsync(AppDbContext db, CancellationToken ct = default) =>
        db.OrgPaymentSettings.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(ct);

    public static string BuildPayload(OrgPaymentSetting? cfg, decimal amount, string orderCode) =>
        cfg == null
            ? string.Empty
            : $"VIETQR|{cfg.BankCode}|{cfg.AccountNumber}|{amount:0}|COC {orderCode}";
}
