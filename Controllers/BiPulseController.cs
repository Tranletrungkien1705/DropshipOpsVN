using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

public sealed record UpsertPulseRequest(
    string Name,
    string? ReportKey,
    string? ChannelFilter,
    string? CategoryFilter,
    string? Cadence,
    string? ScheduleTimeUtc,
    string? DayOfWeek,
    string? DeliveryChannel,
    string RecipientTarget,
    bool IsEnabled = true);

public sealed record UpsertThresholdRuleRequest(
    string RuleName,
    string MetricType,
    string? ComparisonOp,
    decimal ThresholdValue,
    string? ChannelFilter,
    string? Severity,
    int CooldownMinutes = 60,
    bool IsEnabled = true);

public sealed record AckAlertEventRequest(string? Status);

[ApiController]
[Route("api/v1/bi")]
public sealed class BiPulseController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BiGovernanceService _gov;
    private readonly DatabaseReadyState _readyState;

    public BiPulseController(AppDbContext db, BiGovernanceService gov, DatabaseReadyState readyState)
    {
        _db = db;
        _gov = gov;
        _readyState = readyState;
    }

    [HttpGet("pulses")]
    public async Task<IActionResult> ListPulses(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true, items = Array.Empty<object>() });

        var items = await _db.ReportPulseSubscriptions
            .AsNoTracking()
            .OrderByDescending(x => x.IsEnabled)
            .ThenByDescending(x => x.UpdatedAtUtc)
            .ToListAsync(ct);

        return Ok(new
        {
            warmingUp = false,
            total = items.Count,
            enabledCount = items.Count(x => x.IsEnabled),
            items = items.Select(x => new
            {
                x.Id,
                x.Code,
                x.Name,
                x.ReportKey,
                x.ChannelFilter,
                x.CategoryFilter,
                x.Cadence,
                x.ScheduleTimeUtc,
                x.DayOfWeek,
                schedule = x.ToSchedule(),
                x.DeliveryChannel,
                x.RecipientTarget,
                x.IsEnabled,
                x.SendCount,
                x.LastDigestSummary,
                x.LastSentAtUtc,
                x.NextRunAtUtc,
                x.CreatedAtUtc,
                x.UpdatedAtUtc
            })
        });
    }

    [Authorize]
    [HttpPost("pulses")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreatePulse([FromBody] UpsertPulseRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.RecipientTarget))
        {
            return BadRequest(new { message = "Tên lịch Pulse và người nhận không được để trống." });
        }

        var now = DateTime.UtcNow;
        var cadence = NormalizeCadence(req.Cadence);
        var entity = new ReportPulseSubscription
        {
            Code = $"PULSE-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            Name = req.Name.Trim(),
            ReportKey = string.IsNullOrWhiteSpace(req.ReportKey) ? "revenue-pnl" : req.ReportKey.Trim(),
            ChannelFilter = string.IsNullOrWhiteSpace(req.ChannelFilter) ? "Tất cả" : req.ChannelFilter.Trim(),
            CategoryFilter = string.IsNullOrWhiteSpace(req.CategoryFilter) ? "Tất cả" : req.CategoryFilter.Trim(),
            Cadence = cadence,
            ScheduleTimeUtc = string.IsNullOrWhiteSpace(req.ScheduleTimeUtc) ? "01:00" : req.ScheduleTimeUtc.Trim(),
            DayOfWeek = string.IsNullOrWhiteSpace(req.DayOfWeek) ? "MON" : req.DayOfWeek.Trim().ToUpperInvariant(),
            DeliveryChannel = NormalizeDeliveryChannel(req.DeliveryChannel),
            RecipientTarget = req.RecipientTarget.Trim(),
            IsEnabled = req.IsEnabled,
            NextRunAtUtc = BiGovernanceService.ComputeNextRunAtUtc(cadence, req.ScheduleTimeUtc, req.DayOfWeek, now),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.ReportPulseSubscriptions.Add(entity);
        await _db.SaveChangesAsync(ct);

        return StatusCode(201, new
        {
            entity.Id,
            entity.Code,
            entity.Name,
            entity.ReportKey,
            entity.ChannelFilter,
            entity.CategoryFilter,
            entity.Cadence,
            entity.ScheduleTimeUtc,
            entity.DayOfWeek,
            schedule = entity.ToSchedule(),
            entity.DeliveryChannel,
            entity.RecipientTarget,
            entity.IsEnabled,
            entity.SendCount,
            entity.LastDigestSummary,
            entity.LastSentAtUtc,
            entity.NextRunAtUtc,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc
        });
    }

    [Authorize]
    [HttpPut("pulses/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdatePulse(int id, [FromBody] UpsertPulseRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.ReportPulseSubscriptions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy lịch Pulse #{id}." });

        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.RecipientTarget))
        {
            return BadRequest(new { message = "Tên lịch Pulse và người nhận không được để trống." });
        }

        var now = DateTime.UtcNow;
        var cadence = NormalizeCadence(req.Cadence);
        entity.Name = req.Name.Trim();
        entity.ReportKey = string.IsNullOrWhiteSpace(req.ReportKey) ? entity.ReportKey : req.ReportKey.Trim();
        entity.ChannelFilter = string.IsNullOrWhiteSpace(req.ChannelFilter) ? "Tất cả" : req.ChannelFilter.Trim();
        entity.CategoryFilter = string.IsNullOrWhiteSpace(req.CategoryFilter) ? "Tất cả" : req.CategoryFilter.Trim();
        entity.Cadence = cadence;
        entity.ScheduleTimeUtc = string.IsNullOrWhiteSpace(req.ScheduleTimeUtc) ? entity.ScheduleTimeUtc : req.ScheduleTimeUtc.Trim();
        entity.DayOfWeek = string.IsNullOrWhiteSpace(req.DayOfWeek) ? entity.DayOfWeek : req.DayOfWeek.Trim().ToUpperInvariant();
        entity.DeliveryChannel = NormalizeDeliveryChannel(req.DeliveryChannel);
        entity.RecipientTarget = req.RecipientTarget.Trim();
        entity.IsEnabled = req.IsEnabled;
        entity.NextRunAtUtc = BiGovernanceService.ComputeNextRunAtUtc(cadence, entity.ScheduleTimeUtc, entity.DayOfWeek, now);
        entity.UpdatedAtUtc = now;

        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            entity.Id,
            entity.Code,
            entity.Name,
            entity.ReportKey,
            entity.ChannelFilter,
            entity.CategoryFilter,
            entity.Cadence,
            entity.ScheduleTimeUtc,
            entity.DayOfWeek,
            schedule = entity.ToSchedule(),
            entity.DeliveryChannel,
            entity.RecipientTarget,
            entity.IsEnabled,
            entity.SendCount,
            entity.LastDigestSummary,
            entity.LastSentAtUtc,
            entity.NextRunAtUtc,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc
        });
    }

    [Authorize]
    [HttpDelete("pulses/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> DeletePulse(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.ReportPulseSubscriptions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy lịch Pulse #{id}." });

        _db.ReportPulseSubscriptions.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return Ok(new { deleted = true, id });
    }

    [Authorize]
    [HttpPost("pulses/{id:int}/send-test")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SendTestPulse(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.ReportPulseSubscriptions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy lịch Pulse #{id}." });

        var digest = await _gov.BuildAndDispatchPulseAsync(_db, entity, ct);
        return Ok(new
        {
            sent = false, // app chưa nối kênh gửi email/Zalo, chỉ tổng hợp nội dung
            digest
        });
    }

    [HttpGet("alert-rules")]
    public async Task<IActionResult> ListAlertRules(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return Ok(new { warmingUp = true, items = Array.Empty<object>() });

        var items = await _db.ThresholdAlertRules
            .AsNoTracking()
            .OrderByDescending(x => x.IsEnabled)
            .ThenBy(x => x.Id)
            .ToListAsync(ct);

        var openEvents = await _db.ThresholdAlertEvents
            .AsNoTracking()
            .CountAsync(x => x.Status == "OPEN", ct);

        return Ok(new
        {
            warmingUp = false,
            total = items.Count,
            enabledCount = items.Count(x => x.IsEnabled),
            openEventsCount = openEvents,
            items
        });
    }

    [Authorize]
    [HttpPost("alert-rules")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateAlertRule([FromBody] UpsertThresholdRuleRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        if (string.IsNullOrWhiteSpace(req.RuleName))
        {
            return BadRequest(new { message = "Tên quy tắc cảnh báo không được để trống." });
        }

        var now = DateTime.UtcNow;
        var entity = new ThresholdAlertRule
        {
            Code = $"RULE-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            RuleName = req.RuleName.Trim(),
            MetricType = NormalizeMetricType(req.MetricType),
            ComparisonOp = NormalizeOp(req.ComparisonOp),
            ThresholdValue = req.ThresholdValue,
            ChannelFilter = string.IsNullOrWhiteSpace(req.ChannelFilter) ? "Tất cả" : req.ChannelFilter.Trim(),
            Severity = NormalizeSeverity(req.Severity),
            CooldownMinutes = Math.Clamp(req.CooldownMinutes <= 0 ? 60 : req.CooldownMinutes, 1, 10080),
            IsEnabled = req.IsEnabled,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.ThresholdAlertRules.Add(entity);
        await _db.SaveChangesAsync(ct);
        return StatusCode(201, entity);
    }

    [Authorize]
    [HttpPut("alert-rules/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateAlertRule(int id, [FromBody] UpsertThresholdRuleRequest req, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.ThresholdAlertRules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy quy tắc #{id}." });
        if (string.IsNullOrWhiteSpace(req.RuleName))
        {
            return BadRequest(new { message = "Tên quy tắc cảnh báo không được để trống." });
        }

        entity.RuleName = req.RuleName.Trim();
        entity.MetricType = NormalizeMetricType(req.MetricType);
        entity.ComparisonOp = NormalizeOp(req.ComparisonOp);
        entity.ThresholdValue = req.ThresholdValue;
        entity.ChannelFilter = string.IsNullOrWhiteSpace(req.ChannelFilter) ? "Tất cả" : req.ChannelFilter.Trim();
        entity.Severity = NormalizeSeverity(req.Severity);
        entity.CooldownMinutes = Math.Clamp(req.CooldownMinutes <= 0 ? 60 : req.CooldownMinutes, 1, 10080);
        entity.IsEnabled = req.IsEnabled;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(entity);
    }

    [Authorize]
    [HttpDelete("alert-rules/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> DeleteAlertRule(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var entity = await _db.ThresholdAlertRules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = $"Không tìm thấy quy tắc #{id}." });

        _db.ThresholdAlertRules.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return Ok(new { deleted = true, id });
    }

    [Authorize]
    [HttpPost("alert-rules/evaluate")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> EvaluateRulesNow(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var triggered = await _gov.EvaluateThresholdRulesAsync(_db, forceBypassCooldown: true, ct);
        return Ok(new
        {
            evaluatedAtUtc = DateTime.UtcNow,
            triggeredCount = triggered.Count,
            events = triggered
        });
    }

    [HttpGet("alert-rules/events")]
    public async Task<IActionResult> ListAlertEvents(
        [FromQuery] string? metricType = null,
        [FromQuery] string? status = null,
        [FromQuery] string? severity = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new { warmingUp = true, items = Array.Empty<object>(), totalItems = 0, page = 1, pageSize });
        }

        var query = _db.ThresholdAlertEvents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(metricType) && metricType != "ALL")
        {
            var m = metricType.Trim().ToUpperInvariant();
            query = query.Where(x => x.MetricType == m);
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "ALL")
        {
            var s = status.Trim().ToUpperInvariant();
            query = query.Where(x => x.Status == s);
        }

        if (!string.IsNullOrWhiteSpace(severity) && severity != "ALL")
        {
            var sev = severity.Trim().ToUpperInvariant();
            query = query.Where(x => x.Severity == sev);
        }

        var safeSize = Math.Clamp(pageSize <= 0 ? 15 : pageSize, 1, 100);
        var total = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safeSize));
        var safePage = Math.Clamp(page <= 0 ? 1 : page, 1, totalPages);

        var items = await query
            .OrderByDescending(x => x.TriggeredAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        return Ok(new
        {
            warmingUp = false,
            page = safePage,
            pageSize = safeSize,
            totalItems = total,
            totalPages,
            items
        });
    }

    [Authorize]
    [HttpPost("alert-rules/events/{id:int}/ack")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> AcknowledgeAlertEvent(
        int id,
        [FromBody] AckAlertEventRequest? req = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return StatusCode(503, new { message = "DB đang khởi tạo." });
        var evt = await _db.ThresholdAlertEvents.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (evt == null) return NotFound(new { message = $"Không tìm thấy sự kiện cảnh báo #{id}." });

        var nextStatus = string.IsNullOrWhiteSpace(req?.Status) ? "RESOLVED" : req.Status.Trim().ToUpperInvariant();
        if (nextStatus is not ("OPEN" or "ACKNOWLEDGED" or "RESOLVED"))
        {
            nextStatus = "RESOLVED";
        }

        evt.Status = nextStatus;
        evt.ResolvedAtUtc = nextStatus == "RESOLVED" ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync(ct);
        return Ok(evt);
    }

    private static string NormalizeCadence(string? cadence) =>
        (cadence ?? "DAILY").Trim().ToUpperInvariant() switch
        {
            "HOURLY" => "HOURLY",
            "WEEKLY" => "WEEKLY",
            _ => "DAILY"
        };

    private static string NormalizeDeliveryChannel(string? channel) =>
        (channel ?? "ZALO_ZNS").Trim().ToUpperInvariant() switch
        {
            "EMAIL" => "EMAIL",
            "WEBHOOK" => "WEBHOOK",
            "IN_APP" => "IN_APP",
            _ => "ZALO_ZNS"
        };

    private static string NormalizeMetricType(string? metric) =>
        (metric ?? "COD_RETURN_RATE").Trim().ToUpperInvariant() switch
        {
            "MARGIN_DROP" => "MARGIN_DROP",
            "SKU_STOCKOUT" => "SKU_STOCKOUT",
            _ => "COD_RETURN_RATE"
        };

    private static string NormalizeOp(string? op) =>
        (op ?? "GT").Trim().ToUpperInvariant() switch
        {
            "GTE" => "GTE",
            "LT" => "LT",
            "LTE" => "LTE",
            _ => "GT"
        };

    private static string NormalizeSeverity(string? sev) =>
        (sev ?? "HIGH").Trim().ToUpperInvariant() switch
        {
            "CRITICAL" => "CRITICAL",
            "MEDIUM" => "MEDIUM",
            _ => "HIGH"
        };
}
