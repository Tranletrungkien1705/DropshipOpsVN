using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Mvc;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// 8 Báo cáo Doanh thu, Lợi nhuận Ròng P&amp;L và Vận hành BI thời gian thực từ AppDbContext.
/// </summary>
[ApiController]
[Route("api/v1/reports")]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BiReportsService _reports;
    private readonly DatabaseReadyState _readyState;

    public ReportsController(AppDbContext db, BiReportsService reports, DatabaseReadyState readyState)
    {
        _db = db;
        _reports = reports;
        _readyState = readyState;
    }

    [HttpGet("catalog")]
    public IActionResult GetCatalog()
    {
        var items = _reports.GetCatalog();
        return Ok(new
        {
            warmingUp = !_readyState.IsReady,
            totalReports = items.Count,
            items
        });
    }

    [HttpGet("{reportKey}")]
    public async Task<IActionResult> GetReport(
        string reportKey,
        [FromQuery] string? channel = null,
        [FromQuery] string? category = null,
        [FromQuery] string? q = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                lastError = _readyState.LastError,
                reportKey,
                kpis = Array.Empty<object>(),
                chartSeries = Array.Empty<object>(),
                rows = Array.Empty<object>(),
                totalItems = 0,
                page = 1,
                pageSize
            });
        }

        var result = await _reports.BuildReportAsync(
            _db,
            reportKey,
            new BiReportFilter
            {
                Channel = channel,
                Category = category,
                Query = q,
                FromUtc = from,
                ToUtc = to,
                Page = page,
                PageSize = pageSize
            },
            ct);

        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy báo cáo '{reportKey}'." });
        }

        return Ok(new
        {
            warmingUp = false,
            result.ReportKey,
            result.Title,
            result.Subtitle,
            result.Filters,
            result.AvailableChannels,
            result.AvailableCategories,
            result.Kpis,
            result.PrimaryChartTitle,
            result.SecondaryChartTitle,
            result.ChartSeries,
            result.SecondarySeries,
            result.Columns,
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages,
            result.Rows
        });
    }
}
