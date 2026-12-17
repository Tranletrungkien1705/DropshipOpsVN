using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Quản lý CRUD đầy đủ cho 10 danh mục Master Data DropshipOpsVN (Public Workspace).
/// </summary>
[ApiController]
[Route("api/v1/masters")]
public class MastersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly MasterDataService _masters;
    private readonly DatabaseReadyState _readyState;

    public MastersController(AppDbContext db, MasterDataService masters, DatabaseReadyState readyState)
    {
        _db = db;
        _masters = masters;
        _readyState = readyState;
    }

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new { warmingUp = true, lastError = _readyState.LastError, items = Array.Empty<object>() });
        }

        var items = await _masters.GetCatalogAsync(_db, ct);
        return Ok(new
        {
            warmingUp = false,
            totalTables = items.Count,
            totalRecords = items.Sum(x => x.Count),
            items
        });
    }

    [HttpGet("{key}")]
    public async Task<IActionResult> GetList(
        string key,
        [FromQuery] string? q = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new { warmingUp = true, lastError = _readyState.LastError, items = Array.Empty<object>(), totalItems = 0, page = 1, pageSize });
        }

        var result = await _masters.GetPagedAsync(_db, key, q, page, pageSize, ct);
        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy danh mục Master '{key}'." });
        }

        return Ok(result);
    }

    [Authorize]
    [HttpPost("{key}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Create(string key, [FromBody] JsonElement body, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        try
        {
            var created = await _masters.CreateAsync(_db, key, body, ct);
            var canonical = _masters.ResolveCanonicalKey(key) ?? key;
            return Created($"/api/v1/masters/{canonical}", created);
        }
        catch (MasterCrudException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [Authorize]
    [HttpPut("{key}/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Update(string key, int id, [FromBody] JsonElement body, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        try
        {
            var updated = await _masters.UpdateAsync(_db, key, id, body, ct);
            return Ok(updated);
        }
        catch (MasterCrudException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [Authorize]
    [HttpDelete("{key}/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Delete(string key, int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        try
        {
            var deleted = await _masters.DeleteAsync(_db, key, id, ct);
            if (!deleted)
            {
                return NotFound(new { message = $"Không tìm thấy bản ghi #{id} trong '{key}'." });
            }
            return NoContent();
        }
        catch (MasterCrudException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    private IActionResult DbWarmingUpResponse()
        => StatusCode(StatusCodes.Status503ServiceUnavailable,
            new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
}
