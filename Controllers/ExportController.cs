using System.Text;
using DropshipOpsVN.Data;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Xuất báo cáo Excel (.xlsx via ClosedXML) và PDF (.pdf via PdfSharpCore) cho toàn bộ phân hệ DropshipOpsVN (100% Công khai).
/// </summary>
[ApiController]
[Route("api/v1/export")]
public class ExportController : ControllerBase
{
    private const string XlsxMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfMimeType = "application/pdf";
    private const string XmlMimeType = "application/xml";

    // Trang /verify nhúng PDF này; "attachment" làm khung trống và tự tải file.
    private FileContentResult InlinePdf(byte[] bytes, string fileName)
    {
        var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(fileName);
        Response.Headers.ContentDisposition = disposition.ToString();
        return File(bytes, PdfMimeType);
    }

    private readonly AppDbContext _db;
    private readonly DropshipExportService _export;
    private readonly Tt78HiloXmlService _tt78Xml;
    private readonly MasterDataService _masters;
    private readonly BiReportsService _reports;
    private readonly DatabaseReadyState _readyState;

    public ExportController(
        AppDbContext db,
        DropshipExportService export,
        Tt78HiloXmlService tt78Xml,
        MasterDataService masters,
        BiReportsService reports,
        DatabaseReadyState readyState)
    {
        _db = db;
        _export = export;
        _tt78Xml = tt78Xml;
        _masters = masters;
        _reports = reports;
        _readyState = readyState;
    }

    [HttpGet("sourcing.xlsx")]
    public async Task<IActionResult> ExportSourcingXlsx(
        [FromQuery] decimal? cnyRate,
        [FromQuery] string? mode,
        [FromQuery] string? channel,
        [FromQuery] decimal? returnRatePct,
        [FromQuery] string? category,
        [FromQuery] string? verdict,
        [FromQuery] string? search,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportSourcingWorkbookAsync(
            _db, cnyRate, mode, channel, returnRatePct, category, verdict, search, ct);

        return File(bytes, XlsxMimeType, $"DropshipOpsVN-NguonHang-1688-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("sku/{id:int}/report.pdf")]
    public async Task<IActionResult> ExportSkuReportPdf(
        int id,
        [FromQuery] decimal? cnyRate,
        [FromQuery] string? mode,
        [FromQuery] string? channel,
        [FromQuery] decimal? returnRatePct,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportSkuReportPdfAsync(
            _db, id, cnyRate, mode, channel, returnRatePct, ct);

        if (bytes == null)
        {
            return NotFound(new { message = $"Không tìm thấy nguồn hàng SKU #{id}." });
        }

        return InlinePdf(bytes, $"DropshipOpsVN-BaoCao-SKU-{id}.pdf");
    }

    [HttpGet("ledger.xlsx")]
    public async Task<IActionResult> ExportLedgerXlsx(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportLedgerWorkbookAsync(_db, ct);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-SoLo-Thue2026-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("batches/{id:int}/pnl.pdf")]
    public async Task<IActionResult> ExportBatchPnlPdf(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportBatchPnlPdfAsync(_db, id, ct);
        if (bytes == null)
        {
            return NotFound(new { message = $"Không tìm thấy lô hàng #{id}." });
        }

        return File(bytes, PdfMimeType, $"DropshipOpsVN-QuyetToan-LoHang-{id}.pdf");
    }

    [HttpGet("batches/{id:int}/tt78-hilo.xml")]
    public async Task<IActionResult> ExportBatchTt78HiloXml(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var result = await _tt78Xml.BuildForBatchAsync(_db, id, ct);
        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy lô hàng #{id}." });
        }

        return File(Encoding.UTF8.GetBytes(result.Xml), XmlMimeType, $"DropshipOpsVN-TT78-Hilo-{result.DocumentCode}.xml");
    }

    [HttpGet("batches/{id:int}/tt78-hilo-preview")]
    public async Task<IActionResult> PreviewBatchTt78Hilo(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var result = await _tt78Xml.BuildForBatchAsync(_db, id, ct);
        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy lô hàng #{id}." });
        }

        return Ok(result);
    }

    [HttpGet("orders.xlsx")]
    public async Task<IActionResult> ExportOrdersXlsx(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportOrdersWorkbookAsync(_db, ct);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-DonHang-COD-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("orders/{id:int}/slip.pdf")]
    public async Task<IActionResult> ExportOrderSlipPdf(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportOrderSlipPdfAsync(_db, id, ct);
        if (bytes == null)
        {
            return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
        }

        return File(bytes, PdfMimeType, $"DropshipOpsVN-PhieuGiaoHang-Don-{id}.pdf");
    }

    [HttpGet("orders/{id:int}/tt78-hilo.xml")]
    public async Task<IActionResult> ExportOrderTt78HiloXml(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var result = await _tt78Xml.BuildForOrderAsync(_db, id, ct);
        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
        }

        return File(Encoding.UTF8.GetBytes(result.Xml), XmlMimeType, $"DropshipOpsVN-TT78-Hilo-{result.DocumentCode}.xml");
    }

    [HttpGet("orders/{id:int}/tt78-hilo-preview")]
    public async Task<IActionResult> PreviewOrderTt78Hilo(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var result = await _tt78Xml.BuildForOrderAsync(_db, id, ct);
        if (result == null)
        {
            return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
        }

        return Ok(result);
    }

    [HttpGet("koc.xlsx")]
    public async Task<IActionResult> ExportKocXlsx(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportKocWorkbookAsync(_db, ct);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-KOC-Affiliate-Thue-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("koc/tax-statement.pdf")]
    public async Task<IActionResult> ExportKocTaxStatementPdf(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportKocTaxStatementPdfAsync(_db, ct);
        return File(bytes, PdfMimeType, $"DropshipOpsVN-BangKe-Thue-KOC-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("after-sales.xlsx")]
    public async Task<IActionResult> ExportAfterSalesXlsx(CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportAfterSalesWorkbookAsync(_db, ct);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-HauMai-CSKH-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("after-sales/{id:int}/warranty.pdf")]
    public async Task<IActionResult> ExportWarrantyPdf(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var bytes = await _export.ExportWarrantyPdfAsync(_db, id, ct);
        if (bytes == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiếu CSKH #{id}." });
        }

        return InlinePdf(bytes, $"DropshipOpsVN-PhieuBaoHanh-{id}.pdf");
    }

    [HttpGet("masters/{key}.xlsx")]
    public async Task<IActionResult> ExportMasterXlsx(
        string key,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var dataset = await _masters.GetExportDatasetAsync(_db, key, q, ct);
        if (dataset == null)
        {
            return NotFound(new { message = $"Không tìm thấy danh mục Master '{key}'." });
        }

        var bytes = _export.ExportMasterWorkbook(dataset);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-Master-{dataset.Key}-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("masters/{key}.pdf")]
    public async Task<IActionResult> ExportMasterPdf(
        string key,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var dataset = await _masters.GetExportDatasetAsync(_db, key, q, ct);
        if (dataset == null)
        {
            return NotFound(new { message = $"Không tìm thấy danh mục Master '{key}'." });
        }

        var bytes = _export.ExportMasterPdf(dataset);
        return File(bytes, PdfMimeType, $"DropshipOpsVN-Master-{dataset.Key}-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("reports/{reportKey}.xlsx")]
    public async Task<IActionResult> ExportReportXlsx(
        string reportKey,
        [FromQuery] string? channel = null,
        [FromQuery] string? category = null,
        [FromQuery] string? q = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var report = await _reports.BuildReportAsync(_db, reportKey, new BiReportFilter
        {
            Channel = channel,
            Category = category,
            Query = q,
            FromUtc = from,
            ToUtc = to,
            Page = 1,
            PageSize = 500
        }, ct);

        if (report == null)
        {
            return NotFound(new { message = $"Không tìm thấy báo cáo '{reportKey}'." });
        }

        var bytes = _export.ExportBiReportWorkbook(report);
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-BaoCao-{report.ReportKey}-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("reports/{reportKey}.pdf")]
    public async Task<IActionResult> ExportReportPdf(
        string reportKey,
        [FromQuery] string? channel = null,
        [FromQuery] string? category = null,
        [FromQuery] string? q = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();

        var report = await _reports.BuildReportAsync(_db, reportKey, new BiReportFilter
        {
            Channel = channel,
            Category = category,
            Query = q,
            FromUtc = from,
            ToUtc = to,
            Page = 1,
            PageSize = 500
        }, ct);

        if (report == null)
        {
            return NotFound(new { message = $"Không tìm thấy báo cáo '{reportKey}'." });
        }

        var bytes = _export.ExportBiReportPdf(report);
        return File(bytes, PdfMimeType, $"DropshipOpsVN-BaoCao-{report.ReportKey}-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("ops-deep/{section}.xlsx")]
    public async Task<IActionResult> ExportOpsDeepXlsx(string section, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();
        var bytes = await _export.ExportOpsDeepWorkbookAsync(_db, section, ct);
        if (bytes == null) return NotFound(new { message = $"Không tìm thấy phân hệ xuất Excel '{section}'." });
        return File(bytes, XlsxMimeType, $"DropshipOpsVN-OpsDeep-{section}-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("ops-deep/{section}.pdf")]
    public async Task<IActionResult> ExportOpsDeepPdf(string section, CancellationToken ct = default)
    {
        if (!_readyState.IsReady) return DbWarmingUpResponse();
        var bytes = await _export.ExportOpsDeepPdfAsync(_db, section, ct);
        if (bytes == null) return NotFound(new { message = $"Không tìm thấy phân hệ xuất PDF '{section}'." });
        return File(bytes, PdfMimeType, $"DropshipOpsVN-OpsDeep-{section}-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    private const int MaxTableExportColumns = 50;
    private const int MaxTableExportRows = 5000;

    [Authorize]
    [HttpPost("table.xlsx")]
    [EnableRateLimiting("public-write")]
    public IActionResult ExportTableXlsx([FromBody] DropshipExportTableRequest request)
    {
        if (request == null) return BadRequest(new { message = "Thiếu dữ liệu xuất Excel." });
        var boundsError = ValidateTableExportBounds(request);
        if (boundsError != null) return BadRequest(new { message = boundsError });
        var bytes = _export.ExportTableWorkbook(request);
        var baseName = SanitizeDownloadBase(request.FileName, "DropshipOpsVN-BaoCao");
        return File(bytes, XlsxMimeType, $"{baseName}-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [Authorize]
    [HttpPost("table.pdf")]
    [EnableRateLimiting("public-write")]
    public IActionResult ExportTablePdf([FromBody] DropshipExportTableRequest request)
    {
        if (request == null) return BadRequest(new { message = "Thiếu dữ liệu xuất PDF." });
        var boundsError = ValidateTableExportBounds(request);
        if (boundsError != null) return BadRequest(new { message = boundsError });
        var bytes = _export.ExportTablePdf(request);
        var baseName = SanitizeDownloadBase(request.FileName, "DropshipOpsVN-BaoCao");
        return File(bytes, PdfMimeType, $"{baseName}-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    private static string? ValidateTableExportBounds(DropshipExportTableRequest request)
    {
        if (request.Columns != null && request.Columns.Count > MaxTableExportColumns)
            return $"Số cột xuất vượt quá giới hạn cho phép ({MaxTableExportColumns}).";
        if (request.Rows != null && request.Rows.Count > MaxTableExportRows)
            return $"Số dòng xuất vượt quá giới hạn cho phép ({MaxTableExportRows}).";
        return null;
    }

    private static string SanitizeDownloadBase(string? raw, string fallback)
    {
        var candidate = string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();
        candidate = candidate.Replace(".xlsx", "", StringComparison.OrdinalIgnoreCase)
                             .Replace(".pdf", "", StringComparison.OrdinalIgnoreCase);
        var clean = new string(candidate.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        return string.IsNullOrWhiteSpace(clean) ? fallback : clean;
    }

    private IActionResult DbWarmingUpResponse()
        => StatusCode(StatusCodes.Status503ServiceUnavailable,
            new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
}
