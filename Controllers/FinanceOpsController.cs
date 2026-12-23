using System.Text;
using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Wave 4 APIs: Niêm yết đa sàn &amp; Margin Guard, Đối soát 3 chiều, Dòng tiền 6 Hũ &amp; Runway 30 ngày, Tự động TT78 &amp; 04/SS-HĐĐT.
/// </summary>
[ApiController]
[Route("api/v1/finance-ops")]
public class FinanceOpsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly FinanceOpsService _svc;
    private readonly DatabaseReadyState _readyState;

    public FinanceOpsController(AppDbContext db, FinanceOpsService svc, DatabaseReadyState readyState)
    {
        _db = db;
        _svc = svc;
        _readyState = readyState;
    }

    [HttpGet("listings")]
    public async Task<IActionResult> GetListings([FromQuery] string? zone, [FromQuery] string? channel, [FromQuery] string? q, CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetListingsAndMarginGuardAsync(_db, zone, channel, q, ct));
    }

    [Authorize]
    [HttpPost("listings")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpsertListing([FromBody] UpsertChannelListingRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return Ok(await _svc.UpsertChannelListingAsync(_db, req, ct));
    }

    [Authorize]
    [HttpPost("margin-guard/recalculate")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RecalculateMarginGuard([FromBody] RecalcMarginGuardRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return Ok(await _svc.RecalculateMarginGuardAsync(_db, req, ct));
    }

    [Authorize]
    [HttpPost("margin-guard/{id:int}/action")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> ApplyMarginAction(int id, [FromBody] ApplyMarginActionRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.ApplyMarginGuardActionAsync(_db, id, req.ActionType, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [HttpGet("reconciliation")]
    public async Task<IActionResult> GetReconciliation([FromQuery] string? status, CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetReconciliationWorkspaceAsync(_db, status, ct));
    }

    [Authorize]
    [HttpPost("reconciliation/run")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RunReconciliation(CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return Ok(await _svc.Run3WayReconciliationAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("reconciliation/{id:int}/dispute")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> OpenDispute(int id, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.CreateDisputeFromBatchAsync(_db, id, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("disputes/{id:int}/status")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateDisputeStatus(int id, [FromBody] UpdateDisputeStatusRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.UpdateDisputeStatusAsync(_db, id, req.Status, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [HttpGet("cashflow-6jars")]
    public async Task<IActionResult> GetCashflow6Jars(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetCashflow6JarsAsync(_db, ct));
    }

    [HttpGet("tt78-queue")]
    public async Task<IActionResult> GetTt78Queue(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetTt78QueueAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("tt78-auto-queue")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RunTt78AutoQueue(CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return Ok(await _svc.RunTt78AutoQueueAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("tt78/{id:int}/issue")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> IssueTt78(int id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] IssueEInvoiceRequest? req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.IssueEInvoiceAsync(_db, id, req?.BuyerTaxCode, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [HttpGet("tt78/{id:int}/04ss.xml")]
    public async Task<IActionResult> Download04SsXml(int id, [FromQuery] string? reason, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var preview = await _svc.Build04SsXmlAsync(_db, id, reason, ct);
        if (preview == null) return NotFound(new { message = $"Không tìm thấy HĐĐT #{id}." });
        return File(Encoding.UTF8.GetBytes(preview.Xml), "application/xml", $"DropshipOpsVN-04SS-{preview.InvoiceNumber}.xml");
    }

    [HttpGet("tt78/{id:int}/04ss-preview")]
    public async Task<IActionResult> Preview04SsXml(int id, [FromQuery] string? reason, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var preview = await _svc.Build04SsXmlAsync(_db, id, reason, ct);
        if (preview == null) return NotFound(new { message = $"Không tìm thấy HĐĐT #{id}." });
        return Ok(preview);
    }

    [Authorize]
    [HttpPost("tt78/{id:int}/04ss-adjust")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Adjust04Ss(int id, [FromBody] Adjust04SsRequest? req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.Adjust04SsAsync(_db, id, req?.Reason, ct);
        return ok ? Ok(res) : NotFound(new { message = err });
    }
}
