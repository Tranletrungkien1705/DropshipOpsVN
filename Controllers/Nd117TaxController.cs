using System.Security.Claims;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// API Thuế TMĐT Sàn Khấu trừ Thay theo Nghị định 117/2025/NĐ-CP (hiệu lực 01/07/2025).
/// Tuân thủ SEC-05: các route GET công khai theo chính sách đọc của DropshipOpsVN,
/// các route POST yêu cầu xác thực qua FallbackPolicy của hệ thống.
/// </summary>
[ApiController]
[Route("api/v1/nd117-tax")]
public sealed class Nd117TaxController : ControllerBase
{
    private readonly Nd117TaxService _service;

    public Nd117TaxController(Nd117TaxService service)
    {
        _service = service;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var summary = await _service.GetSummaryAsync(ct);
        return Ok(summary);
    }

    [HttpGet("ledgers")]
    public async Task<IActionResult> GetLedgers(
        [FromQuery] string? q,
        [FromQuery] string? platform,
        [FromQuery] string? status,
        [FromQuery] string? period,
        CancellationToken ct)
    {
        var result = await _service.GetLedgersAsync(q, platform, status, period, ct);
        return Ok(result);
    }

    [Authorize]
    [HttpPost("simulate")]
    [EnableRateLimiting("public-write")]
    public IActionResult Simulate([FromBody] Nd117SimulateRequest? req)
    {
        var payload = req ?? new Nd117SimulateRequest();
        if (payload.GrossRevenueVnd < 0m)
        {
            return BadRequest(new { message = "Doanh thu chịu thuế không được âm." });
        }
        if (payload.CogsVnd < 0m)
        {
            return BadRequest(new { message = "Giá vốn hàng bán không được âm." });
        }

        var res = _service.Simulate(payload);
        return Ok(res);
    }

    [Authorize]
    [HttpPost("ledgers/{id:int}/reconcile")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> ReconcileLedger(
        int id,
        [FromBody] Nd117ReconcileRequest? req,
        CancellationToken ct)
    {
        var actorName = User.Identity?.Name
            ?? User.FindFirstValue("name")
            ?? User.FindFirstValue("email")
            ?? "Kế toán Thuế TMĐT";
        var actorRole = User.FindFirstValue(ClaimTypes.Role)
            ?? User.FindFirstValue("role")
            ?? "Accountant";

        var result = await _service.ReconcileAsync(id, req, actorName, actorRole, ct);
        if (result is null)
        {
            return NotFound(new { message = $"Không tìm thấy kỳ đối soát NĐ 117 #{id}." });
        }

        return Ok(result);
    }

    [Authorize]
    [HttpPost("ledgers/batch-reconcile")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> BatchReconcileLedgers(
        [FromBody] Nd117BatchReconcileRequest? req,
        CancellationToken ct)
    {
        if (req?.Ids is null || req.Ids.Count == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn ít nhất một kỳ đối soát để xử lý hàng loạt." });
        }

        var actorName = User.Identity?.Name
            ?? User.FindFirstValue("name")
            ?? User.FindFirstValue("email")
            ?? "Kế toán Thuế TMĐT";
        var actorRole = User.FindFirstValue(ClaimTypes.Role)
            ?? User.FindFirstValue("role")
            ?? "Accountant";

        var result = await _service.BatchReconcileAsync(req, actorName, actorRole, ct);
        return Ok(result);
    }
}
