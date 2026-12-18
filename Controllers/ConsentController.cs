using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaCore.Core.Consent;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Quản lý Đồng thuận Dữ liệu Cá nhân 2 mức tuân thủ Nghị định 13/2023/NĐ-CP cho DropshipOpsVN (100% Public).
/// </summary>
[ApiController]
[Route("api/v1/consent")]
public sealed class ConsentController : ControllerBase
{
    private static readonly VinaConsentPolicy AppPolicy = new(
        Title: "Chính sách Bảo vệ & Lưu trữ Dữ liệu Cá nhân DropshipOpsVN",
        Tier1Description: "Tôi đồng ý cho hệ thống DropshipOpsVN lưu trữ và sử dụng thông tin cá nhân (Họ tên, Email, Số điện thoại, Vai trò Shop và thông tin phiên) để khởi tạo Workspace Public và phục vụ vận hành nghiệp vụ theo Nghị định 13/2023/NĐ-CP.",
        Tier2Description: "Cho phép ghi nhớ tùy chỉnh giao diện (ngôn ngữ, bộ lọc SKU, chế độ xem) và lịch sử thiết lập trợ lý vận hành theo tài khoản Shop của tôi.",
        DataCollected:
        [
            "Họ và tên, Email, Số điện thoại liên hệ vận hành Shop",
            "Vai trò công việc (Chủ Shop, Mua hàng, Kho, CSKH, Kế toán, Marketing/KOC)",
            "Nhật ký đồng thuận & xác thực phiên (Thời điểm UTC, Địa chỉ IP, User-Agent)",
            "Tùy chọn giao diện & bộ lọc phân tích (chỉ lưu khi bật Mức 2)"
        ],
        RetentionPeriod: "Trong suốt thời gian Workspace hoạt động và tối đa 12 tháng sau khi yêu cầu xóa/hủy theo quy định kế toán - thuế Việt Nam.",
        UserRights:
        [
            "Quyền được biết và xem lại lịch sử đồng thuận",
            "Quyền tải xuống bản sao dữ liệu cá nhân (JSON)",
            "Quyền rút lại đồng thuận Mức 2 (tùy chọn) hoặc toàn bộ bất cứ lúc nào",
            "Quyền khiếu nại và yêu cầu chỉnh sửa/xóa dữ liệu theo NĐ 13/2023/NĐ-CP"
        ]);

    private readonly VinaConsentStore _store;

    public ConsentController(VinaConsentStore store)
    {
        _store = store;
    }

    [HttpGet("policy")]
    public IActionResult GetPolicy() => Ok(AppPolicy);

    [HttpGet("me")]
    public async Task<IActionResult> GetMyConsent(
        [FromQuery] string? userId,
        [FromQuery] string? email,
        CancellationToken ct)
    {
        var (resolvedUid, resolvedEmail) = ResolveIdentity(HttpContext, userId, email);
        var status = await _store.GetStatusAsync(resolvedUid, resolvedEmail, ct);
        return Ok(status);
    }

    [HttpPost("accept")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> AcceptConsent([FromBody] AcceptConsentRequest request, CancellationToken ct)
    {
        var check = VinaConsentValidator.ValidateRequest(request);
        if (!check.IsValid)
        {
            return BadRequest(new
            {
                error = check.ErrorCode,
                message = check.Message
            });
        }

        var (claimUid, claimEmail) = ResolveIdentity(HttpContext, request.UserId, request.Email);
        var normalizedReq = request with
        {
            UserId = claimUid ?? request.UserId,
            Email = string.IsNullOrWhiteSpace(request.Email) ? (claimEmail ?? string.Empty) : request.Email
        };

        var ip = ExtractClientIp(HttpContext);
        var ua = HttpContext.Request.Headers.UserAgent.ToString();
        var saved = await _store.AcceptAsync(normalizedReq, ip, ua, ct);
        return Ok(saved);
    }

    [HttpPost("revoke")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RevokeConsent([FromBody] RevokeConsentRequest request, CancellationToken ct)
    {
        var (resolvedUid, resolvedEmail) = ResolveIdentity(HttpContext, request.UserId, request.Email);
        if (string.IsNullOrWhiteSpace(resolvedUid) && string.IsNullOrWhiteSpace(resolvedEmail))
        {
            return BadRequest(new { error = "IDENTITY_REQUIRED", message = "Cần userId hoặc email để thu hồi đồng thuận." });
        }

        var effectiveReq = request with { UserId = resolvedUid, Email = resolvedEmail };
        var ip = ExtractClientIp(HttpContext);
        var ua = HttpContext.Request.Headers.UserAgent.ToString();
        var updated = await _store.RevokeAsync(effectiveReq, ip, ua, ct);
        if (updated is null)
        {
            return NotFound(new { error = "NOT_FOUND", message = "Không tìm thấy bản ghi đồng thuận để thu hồi." });
        }
        return Ok(updated);
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportConsent(
        [FromQuery] string? userId,
        [FromQuery] string? email,
        [FromQuery] int? download,
        CancellationToken ct)
    {
        var (resolvedUid, resolvedEmail) = ResolveIdentity(HttpContext, userId, email);
        var package = await _store.ExportAsync(resolvedUid, resolvedEmail, ct);
        if (download == 1)
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(package, new JsonSerializerOptions { WriteIndented = true });
            return File(json, "application/json", "dropshipopsvn-personal-data-consent.json");
        }
        return Ok(package);
    }

    private static (string? userId, string? email) ResolveIdentity(HttpContext http, string? explicitUserId, string? explicitEmail)
    {
        var claimUid = http.User.FindFirstValue("sub") ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var claimEmail = http.User.FindFirstValue("email") ?? http.User.FindFirstValue(ClaimTypes.Email);

        return (
            string.IsNullOrWhiteSpace(explicitUserId) ? claimUid : explicitUserId.Trim(),
            string.IsNullOrWhiteSpace(explicitEmail) ? claimEmail : explicitEmail.Trim()
        );
    }

    private static string? ExtractClientIp(HttpContext http)
    {
        var forwarded = http.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var first = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
            if (!string.IsNullOrWhiteSpace(first)) return first;
        }
        return http.Connection.RemoteIpAddress?.ToString();
    }
}
