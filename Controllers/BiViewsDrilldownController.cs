using System.Text.Json;
using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

public sealed record SaveBiViewRequest(
    string Name,
    string? ScreenKey,
    string? ReportKey,
    string? FiltersJson,
    string? CrossFiltersJson,
    bool IsPinned = false,
    string? OwnerKey = null);

public sealed record CreateSnapshotRequest(
    string? Title,
    string? ReportKey,
    string? Channel,
    string? Category,
    string? Query,
    int ExpiresInHours = 72,
    string? CreatedBy = null,
    DateTime? ExpiresAtUtc = null);

[ApiController]
public sealed class BiViewsDrilldownController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BiGovernanceService _gov;
    private readonly DatabaseReadyState _readyState;

    public BiViewsDrilldownController(AppDbContext db, BiGovernanceService gov, DatabaseReadyState readyState)
    {
        _db = db;
        _gov = gov;
        _readyState = readyState;
    }

    [HttpGet("api/v1/views")]
    public async Task<IActionResult> ListSavedViews(
        [FromQuery] string? screenKey = null,
        [FromQuery] string? reportKey = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true, items = Array.Empty<object>() });

        var query = _db.SavedBiViews.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(screenKey))
        {
            var sk = screenKey.Trim().ToLowerInvariant();
            query = query.Where(x => x.ScreenKey == sk);
        }

        if (!string.IsNullOrWhiteSpace(reportKey))
        {
            var rk = reportKey.Trim().ToLowerInvariant();
            query = query.Where(x => x.ReportKey == rk);
        }

        var items = await query
            .OrderByDescending(x => x.IsPinned)
            .ThenByDescending(x => x.UpdatedAtUtc)
            .ToListAsync(ct);

        return Ok(new
        {
            warmingUp = false,
            total = items.Count,
            items
        });
    }

    [Authorize]
    [HttpPost("api/v1/views")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SaveView([FromBody] SaveBiViewRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        if (string.IsNullOrWhiteSpace(req.Name))
        {
            return BadRequest(new { message = "Tên chế độ xem không được để trống." });
        }

        var filtersJson = string.IsNullOrWhiteSpace(req.FiltersJson) ? "{}" : req.FiltersJson.Trim();
        var crossJson = string.IsNullOrWhiteSpace(req.CrossFiltersJson) ? "[]" : req.CrossFiltersJson.Trim();

        if (!IsValidJson(filtersJson) || !IsValidJson(crossJson))
        {
            return BadRequest(new { message = "Cấu trúc JSON bộ lọc không hợp lệ." });
        }

        var now = DateTime.UtcNow;
        var entity = new SavedBiView
        {
            ViewCode = $"VIEW-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            Name = req.Name.Trim().Length > 140 ? req.Name.Trim()[..140] : req.Name.Trim(),
            ScreenKey = string.IsNullOrWhiteSpace(req.ScreenKey) ? "reports" : req.ScreenKey.Trim().ToLowerInvariant(),
            ReportKey = string.IsNullOrWhiteSpace(req.ReportKey) ? "revenue-pnl" : req.ReportKey.Trim().ToLowerInvariant(),
            FiltersJson = filtersJson,
            CrossFiltersJson = crossJson,
            IsPinned = req.IsPinned,
            OwnerKey = string.IsNullOrWhiteSpace(req.OwnerKey) ? "public-workspace" : req.OwnerKey.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.SavedBiViews.Add(entity);
        await _db.SaveChangesAsync(ct);
        return StatusCode(201, entity);
    }

    [Authorize]
    [HttpDelete("api/v1/views/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> DeleteView(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.SavedBiViews.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy chế độ xem #{id}." });

        _db.SavedBiViews.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return Ok(new { deleted = true, id });
    }

    [HttpGet("api/v1/bi/drilldown")]
    public async Task<IActionResult> Drilldown(
        [FromQuery] string? metric = "revenue",
        [FromQuery] string? dimension = "channel",
        [FromQuery] string? value = "",
        [FromQuery] string? channel = null,
        [FromQuery] string? category = null,
        [FromQuery] string? q = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                metric = metric ?? "revenue",
                dimension = dimension ?? "channel",
                value = value ?? string.Empty,
                columns = Array.Empty<object>(),
                rows = Array.Empty<object>(),
                totalItems = 0,
                page = 1,
                pageSize
            });
        }

        var result = await _gov.ExecuteDrilldownAsync(
            _db,
            new DrilldownQuery(
                Metric: metric ?? "revenue",
                Dimension: dimension ?? "channel",
                Value: value ?? string.Empty,
                Channel: channel,
                Category: category,
                SearchQuery: q,
                Page: page,
                PageSize: pageSize),
            ct);

        return Ok(new
        {
            warmingUp = false,
            result.Metric,
            result.Dimension,
            result.Value,
            result.Title,
            result.Subtitle,
            result.Summary,
            result.Columns,
            result.Rows,
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages
        });
    }

    [Authorize]
    [HttpPost("api/v1/bi/snapshots")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateSnapshot([FromBody] CreateSnapshotRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });

        var (snapshot, token) = await _gov.CreateSnapshotAsync(
            _db,
            title: req.Title ?? string.Empty,
            reportKey: req.ReportKey ?? "revenue-pnl",
            channel: req.Channel,
            category: req.Category,
            searchQuery: req.Query,
            expiresInHours: req.ExpiresInHours,
            createdBy: req.CreatedBy ?? "Chủ Shop Public",
            explicitExpiresAtUtc: req.ExpiresAtUtc,
            ct: ct);

        var encodedToken = token.Encode();
        return StatusCode(201, new
        {
            snapshot.Id,
            snapshot.SnapshotCode,
            snapshot.Title,
            snapshot.ReportKey,
            snapshot.ExpiresAtUtc,
            snapshot.CreatedAtUtc,
            readOnly = true,
            token = encodedToken,
            apiPath = $"/api/v1/bi/snapshots/{Uri.EscapeDataString(encodedToken)}",
            sharePath = $"/?snapshot={Uri.EscapeDataString(encodedToken)}"
        });
    }

    [AllowAnonymous]
    [HttpGet("api/v1/bi/snapshots/{token}")]
    public async Task<IActionResult> GetSnapshotByToken(string token, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });

        var res = await _gov.ResolveSnapshotAsync(_db, token, ct);
        if (!res.IsValid || res.Snapshot == null)
        {
            if (res.ErrorCode == "SNAPSHOT_EXPIRED")
            {
                return StatusCode(410, new { error = res.ErrorCode, message = res.Message });
            }
            if (res.ErrorCode == "SNAPSHOT_NOT_FOUND")
            {
                return NotFound(new { error = res.ErrorCode, message = res.Message });
            }
            return StatusCode(403, new { error = res.ErrorCode, message = res.Message });
        }

        var snap = res.Snapshot;
        return Ok(new
        {
            readOnly = true,
            snap.SnapshotCode,
            snap.Title,
            snap.ReportKey,
            snap.CreatedBy,
            snap.CreatedAtUtc,
            snap.ExpiresAtUtc,
            snap.ViewCount,
            filters = JsonDocument.Parse(snap.FiltersJson).RootElement.Clone(),
            summary = JsonDocument.Parse(snap.SummaryJson).RootElement.Clone(),
            payload = JsonDocument.Parse(snap.PayloadJson).RootElement.Clone()
        });
    }

    private static bool IsValidJson(string raw)
    {
        try
        {
            using var _ = JsonDocument.Parse(raw);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
