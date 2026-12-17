using DropshipOpsVN.Data;
using DropshipOpsVN.Interfaces;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Studio Quy trình Dropshipping cấu hình đầy đủ (tạo/sửa/xóa/bật tắt/tùy biến bước &amp; chạy live theo SKU).
/// </summary>
[ApiController]
[Route("api/v1/workflows")]
public class WorkflowsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly DropshipWorkflowService _workflowService;
    private readonly ISourcingCalculatorService _calc;
    private readonly LiveFxRateService _fxService;
    private readonly DatabaseReadyState _readyState;

    public WorkflowsController(
        AppDbContext db,
        DropshipWorkflowService workflowService,
        ISourcingCalculatorService calc,
        LiveFxRateService fxService,
        DatabaseReadyState readyState)
    {
        _db = db;
        _workflowService = workflowService;
        _calc = calc;
        _fxService = fxService;
        _readyState = readyState;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                lastError = _readyState.LastError,
                workflows = Array.Empty<DropshipWorkflowDto>(),
                recentLogs = Array.Empty<DropshipWorkflowRunLogDto>()
            });
        }

        var (workflows, recentLogs) = await _workflowService.GetAllAsync(_db, ct);
        return Ok(new
        {
            warmingUp = false,
            total = workflows.Count,
            activeCount = workflows.Count(w => w.IsActive),
            workflows,
            recentLogs
        });
    }

    [Authorize]
    [HttpPost]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Create(
        [FromBody] UpsertDropshipWorkflowRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (!string.IsNullOrWhiteSpace(req.Code))
        {
            var code = req.Code.Trim().ToUpperInvariant();
            if (await _db.DropshipWorkflows.AnyAsync(x => x.Code == code, ct))
            {
                return Conflict(new { message = $"Mã quy trình '{code}' đã tồn tại." });
            }
        }

        try
        {
            var created = await _workflowService.CreateAsync(_db, req, ct);
            return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Mã quy trình bị trùng hoặc xung đột dữ liệu." });
        }
    }

    [Authorize]
    [HttpPut("{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpsertDropshipWorkflowRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (!string.IsNullOrWhiteSpace(req.Code))
        {
            var code = req.Code.Trim().ToUpperInvariant();
            if (await _db.DropshipWorkflows.AnyAsync(x => x.Code == code && x.Id != id, ct))
            {
                return Conflict(new { message = $"Mã quy trình '{code}' đã tồn tại." });
            }
        }

        try
        {
            var updated = await _workflowService.UpdateAsync(_db, id, req, ct);
            if (updated == null)
            {
                return NotFound(new { message = $"Không tìm thấy quy trình #{id}." });
            }

            return Ok(updated);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Mã quy trình bị trùng hoặc xung đột dữ liệu." });
        }
    }

    [Authorize]
    [HttpPost("{id:int}/toggle")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Toggle(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var toggled = await _workflowService.ToggleAsync(_db, id, ct);
        if (toggled == null)
        {
            return NotFound(new { message = $"Không tìm thấy quy trình #{id}." });
        }

        return Ok(toggled);
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var deleted = await _workflowService.DeleteAsync(_db, id, ct);
        if (!deleted)
        {
            return NotFound(new { message = $"Không tìm thấy quy trình #{id}." });
        }

        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:int}/run")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Run(
        int id,
        [FromBody] RunDropshipWorkflowRequest? req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (req != null && !ModelState.IsValid) return ValidationProblem(ModelState);

        var (found, error, result) = await _workflowService.ExecuteWorkflowAsync(_db, id, req, _calc, _fxService, ct);
        if (!found)
        {
            return NotFound(new { message = $"Không tìm thấy quy trình #{id}." });
        }
        if (!string.IsNullOrWhiteSpace(error))
        {
            return BadRequest(new { message = error });
        }

        return Ok(result);
    }
}
