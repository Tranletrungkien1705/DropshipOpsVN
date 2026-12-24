using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Wave 3 APIs: OMS 15 trạng thái, Thu mua PO &amp; Gom kiện TQ-VN, WMS Wave/Scan-to-Pack/QC Hoàn, RMA 9 bước &amp; QR /verify nội tại.
/// </summary>
[ApiController]
public class OperationsDeepController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly OperationsDeepService _svc;
    private readonly DatabaseReadyState _readyState;

    public OperationsDeepController(AppDbContext db, OperationsDeepService svc, DatabaseReadyState readyState)
    {
        _db = db;
        _svc = svc;
        _readyState = readyState;
    }

    [HttpGet("api/v1/ops-deep/orders")]
    public async Task<IActionResult> GetOmsDeep([FromQuery] string? state, [FromQuery] string? q, CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetOmsDeepWorkspaceAsync(_db, state, q, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateMultiLineOrder([FromBody] CreateMultiLineOrderRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.CreateMultiLineOrderAsync(_db, req, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPut("api/v1/ops-deep/orders/{orderCode}/lines")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateOrderLines(string orderCode, [FromBody] List<OrderLineInputDto> lines, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.UpdateOrderLinesAsync(_db, orderCode, lines, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders/{orderCode}/transition")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> TransitionOrder(string orderCode, [FromBody] TransitionOrderStateRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.TransitionOrderStateAsync(_db, orderCode, req.TargetState, req.Note, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders/{orderCode}/split")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SplitOrder(string orderCode, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.SplitOrderAsync(_db, orderCode, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders/merge")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> MergeOrders([FromBody] MergeOrdersRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.MergeOrdersAsync(_db, req.PrimaryOrderCode, req.SecondaryOrderCode, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders/{orderCode}/vietqr-deposit")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> VietQrDeposit(string orderCode, [FromBody] VietQrDepositRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.RequestOrConfirmVietQrDepositAsync(_db, orderCode, req.MarkPaid, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/orders/{orderCode}/rescue")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RescueDelivery(string orderCode, [FromBody] DeliveryRescueRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.ExecuteDeliveryRescueAsync(_db, orderCode, req.ActionNote, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [HttpGet("api/v1/ops-deep/procurement")]
    public async Task<IActionResult> GetProcurement(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetProcurementDeepAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/procurement/po")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreatePo([FromBody] CreatePurchaseOrderRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.CreatePurchaseOrderAsync(_db, req, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/procurement/po/{id:int}/advance")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> AdvancePo(int id, [FromBody] AdvancePoRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.AdvancePurchaseOrderAsync(_db, id, req, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/procurement/po/{id:int}/rmb-payment")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RecordRmbPayment(int id, [FromBody] CreateRmbPaymentRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.RecordRmbPaymentAsync(_db, id, req, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/procurement/parcels")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateParcel([FromBody] CreateConsolidationParcelRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.CreateConsolidationParcelAsync(_db, req, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [HttpGet("api/v1/ops-deep/wms")]
    public async Task<IActionResult> GetWms(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetWmsDeepAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/wms/waves")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateWave([FromBody] CreatePickingWaveRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return StatusCode(201, await _svc.CreatePickingWaveAsync(_db, req, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/wms/waves/{id:int}/scan-to-pack")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> VerifyScanToPack(int id, [FromBody] ScanToPackVerifyRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.VerifyScanToPackAsync(_db, id, req, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/wms/return-qc")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> RecordReturnQc([FromBody] CreateReturnQcRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.RecordReturnQcAsync(_db, req, ct);
        return ok ? StatusCode(201, res) : BadRequest(new { message = err });
    }

    [HttpGet("api/v1/ops-deep/rma")]
    public async Task<IActionResult> GetRma(CancellationToken ct)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true });
        return Ok(await _svc.GetRmaAndDebitNotesAsync(_db, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/rma")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateRma([FromBody] CreateRmaCaseRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        return StatusCode(201, await _svc.CreateRmaCaseAsync(_db, req, ct));
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/rma/{id:int}/transition")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> TransitionRma(int id, [FromBody] TransitionRmaRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.TransitionRmaCaseAsync(_db, id, req, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [Authorize]
    [HttpPost("api/v1/ops-deep/rma/debit-notes/{id:int}/status")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateDebitNoteStatus(int id, [FromBody] UpdateDebitNoteStatusRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.UpdateDebitNoteStatusAsync(_db, id, req.Status, ct);
        return ok ? Ok(res) : BadRequest(new { message = err });
    }

    [AllowAnonymous]
    [HttpGet("api/v1/public/verify")]
    public async Task<IActionResult> VerifyQrCodeQuery([FromQuery] string? code, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        if (string.IsNullOrWhiteSpace(code)) return BadRequest(new { message = "Vui lòng truyền tham số ?code=..." });
        var result = await _svc.LookupPublicWarrantyQrAsync(_db, code, ct);
        return result == null ? NotFound(new { message = $"Không tìm thấy mã QR / lô '{code}'." }) : Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("api/v1/public/verify/{code}")]
    public async Task<IActionResult> VerifyQrCode(string code, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var result = await _svc.LookupPublicWarrantyQrAsync(_db, code, ct);
        return result == null ? NotFound(new { message = $"Không tìm thấy mã QR / lô '{code}'." }) : Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("api/v1/public/verify/{code}/activate")]
    [EnableRateLimiting("warranty-activate")]
    public async Task<IActionResult> ActivateQrCode(string code, [FromBody] ActivateWarrantyRequest req, CancellationToken ct)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var (ok, err, res) = await _svc.ActivatePublicWarrantyAsync(_db, code, req.Phone, ct);
        if (ok) return Ok(res);
        return err!.StartsWith("Không tìm thấy", StringComparison.Ordinal) ? NotFound(new { message = err }) : BadRequest(new { message = err });
    }
}
