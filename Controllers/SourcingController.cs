using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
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
/// Quản lý nguồn hàng 120 SKU (1688, TikTok Shop VN, Tổng kho VN), Quét thị trường Live đa nguồn, Kịch bản Video 9:16 và Nhập hàng loạt.
/// </summary>
[ApiController]
[Route("api/v1/sourcing")]
public class SourcingController : ControllerBase
{
    private static readonly string[] CategoryOrder =
    {
        "Vật dụng văn phòng",
        "Công nghệ & Desk Setup",
        "Gia dụng thông minh",
        "Chăm sóc cá nhân",
        "Phụ kiện Ô tô & Du lịch",
        "Thú cưng & Học tập",
        "Mẹ & Bé",
        "Sức khỏe & Thể thao",
        "Thời trang & Phụ kiện (Không size)",
        "Smart Home & Decor",
        "Cắm trại & Outdoor",
        "Dụng cụ DIY & Sửa chữa",
        "Thiết bị Livestream & Creator",
        "Quà tặng Doanh nghiệp B2B",
        "Đồ chơi Giáo dục & STEM"
    };

    private readonly AppDbContext _db;
    private readonly ISourcingCalculatorService _calc;
    private readonly IUrlSafetyValidator _urlSafety;
    private readonly DatabaseReadyState _readyState;
    private readonly LiveFxRateService _fxService;
    private readonly SourcingIntelligenceService _intelligence;
    private readonly LiveMarketCrawlerService _crawler;
    private readonly VideoScriptService _videoScript;

    public SourcingController(
        AppDbContext db,
        ISourcingCalculatorService calc,
        IUrlSafetyValidator urlSafety,
        DatabaseReadyState readyState,
        LiveFxRateService fxService,
        SourcingIntelligenceService intelligence,
        LiveMarketCrawlerService crawler,
        VideoScriptService videoScript)
    {
        _db = db;
        _calc = calc;
        _urlSafety = urlSafety;
        _readyState = readyState;
        _fxService = fxService;
        _intelligence = intelligence;
        _crawler = crawler;
        _videoScript = videoScript;
    }

    [HttpGet("suppliers")]
    public async Task<IActionResult> GetSuppliers(
        [FromQuery] string? category,
        [FromQuery] string? platform,
        [FromQuery] string? verdict,
        [FromQuery] string? q,
        [FromQuery] string? sort,
        [FromQuery] decimal? cnyRate,
        [FromQuery] string? mode,
        [FromQuery] string? channel,
        [FromQuery] decimal? returnRatePct,
        CancellationToken ct = default)
    {
        var options = _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct);

        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                lastError = _readyState.LastError,
                options,
                total = 0,
                items = Array.Empty<SupplierOfferEvaluatedDto>()
            });
        }

        var query = _db.SupplierOffers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(category) && category != "Tất cả")
        {
            var catTrim = category.Trim();
            query = query.Where(x => x.Category == catTrim);
        }

        if (!string.IsNullOrWhiteSpace(platform) && platform != "Tất cả")
        {
            var platTrim = platform.Trim();
            query = query.Where(x => x.SourcePlatform == platTrim);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = _db.Database.IsNpgsql()
                ? query.Where(x =>
                    EF.Functions.ILike(x.SkuCode, pattern) ||
                    EF.Functions.ILike(x.ProductName, pattern) ||
                    EF.Functions.ILike(x.SupplierName, pattern) ||
                    EF.Functions.ILike(x.SupplierRegion, pattern) ||
                    EF.Functions.ILike(x.SubNiche, pattern) ||
                    EF.Functions.ILike(x.SearchKeywordCn, pattern))
                : query.Where(x =>
                    EF.Functions.Like(x.SkuCode, pattern) ||
                    EF.Functions.Like(x.ProductName, pattern) ||
                    EF.Functions.Like(x.SupplierName, pattern) ||
                    EF.Functions.Like(x.SupplierRegion, pattern) ||
                    EF.Functions.Like(x.SubNiche, pattern) ||
                    EF.Functions.Like(x.SearchKeywordCn, pattern));
        }

        var rows = await query.AsNoTracking().ToListAsync(ct);
        var evaluated = rows.Select(r => _calc.Evaluate(r, options)).ToList();

        if (!string.IsNullOrWhiteSpace(verdict) && verdict != "Tất cả")
        {
            var vTrim = verdict.Trim();
            evaluated = evaluated
                .Where(x => string.Equals(x.Verdict, vTrim, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var sortKey = (sort ?? "cheapest").Trim().ToLowerInvariant();
        evaluated = sortKey switch
        {
            "margin" => evaluated.OrderByDescending(x => x.NetMarginPct).ThenByDescending(x => x.NetProfitVnd).ToList(),
            "trust" => evaluated.OrderByDescending(x => x.TrustScore).ThenByDescending(x => x.RepeatBuyerRatePct).ToList(),
            "price_multiple" => evaluated.OrderByDescending(x => x.PriceMultiple).ThenByDescending(x => x.NetMarginPct).ToList(),
            _ => evaluated.OrderBy(x => x.ActiveLandedCostVnd).ThenByDescending(x => x.NetMarginPct).ToList()
        };

        return Ok(new
        {
            options,
            total = evaluated.Count,
            items = evaluated
        });
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] decimal? cnyRate,
        [FromQuery] string? mode,
        [FromQuery] string? channel,
        [FromQuery] decimal? returnRatePct,
        CancellationToken ct = default)
    {
        var options = _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct);

        if (!_readyState.IsReady)
        {
            return Ok(new
            {
                warmingUp = true,
                lastError = _readyState.LastError,
                options,
                summary = new SourcingSummaryResponse()
            });
        }

        var allRows = await _db.SupplierOffers.AsNoTracking().ToListAsync(ct);
        var evaluated = allRows.Select(r => _calc.Evaluate(r, options)).ToList();
        var summary = BuildSummaryResponse(evaluated);

        return Ok(new { options, summary });
    }

    [HttpGet("fx-live")]
    public async Task<IActionResult> GetLiveFx(CancellationToken ct = default)
    {
        var fx = await _fxService.GetLiveFxAsync(false, ct);
        return Ok(fx);
    }

    [HttpGet("scanner")]
    public async Task<IActionResult> GetPublicScanner(CancellationToken ct = default)
    {
        var result = await _crawler.GetScannerStatusAsync(_db, _calc, _fxService, _readyState, ct);
        return Ok(result);
    }

    [HttpGet("competitor-probe")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> ProbeCompetitors(
        [FromQuery] string? q,
        [FromQuery] string? category = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new { message = "Vui lòng nhập từ khóa sản phẩm (q) để dò đối thủ đa nguồn." });
        }

        var result = await _crawler.ProbeCompetitorsLiveAsync(q, category, ct);
        return Ok(result);
    }

    [Authorize]
    [HttpPost("scanner/run")]
    [EnableRateLimiting("public-scan")]
    public async Task<IActionResult> RunPublicMarketScan(CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var result = await _crawler.RunLiveScanAsync(_db, _calc, _fxService, _readyState, ct);
        return Ok(result);
    }

    [HttpGet("workflows")]
    public IActionResult GetSourcingWorkflowTemplates()
    {
        var workflows = _intelligence.GetWorkflowTemplates();
        return Ok(new
        {
            total = workflows.Count,
            items = workflows
        });
    }

    [Authorize]
    [HttpPost("workflows/simulate")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SimulateSourcingWorkflow(
        [FromBody] WorkflowSimulateRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        if (string.IsNullOrWhiteSpace(req.SkuCode))
        {
            return BadRequest(new { message = "Vui lòng chọn mã SKU để mô phỏng quy trình." });
        }

        var offer = await FindSupplierOfferBySkuAsync(req.SkuCode, ct);
        if (offer == null)
        {
            return NotFound(new { message = $"Không tìm thấy nguồn hàng với mã SKU '{req.SkuCode.Trim()}'." });
        }

        var cnyRate = req.CnyRate;
        if (!cnyRate.HasValue)
        {
            var fx = await _fxService.GetLiveFxAsync(false, ct);
            cnyRate = fx.CnyToVnd;
        }

        var options = _calc.NormalizeOptions(cnyRate, req.Mode, req.Channel, req.ReturnRatePct);
        var evaluated = _calc.Evaluate(offer, options);
        var result = _intelligence.SimulateWorkflow(req, offer, evaluated, options);
        return Ok(result);
    }

    [Authorize]
    [HttpPost("video/script")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> GenerateVideoScript(
        [FromBody] VideoScriptRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        if (string.IsNullOrWhiteSpace(req.SkuCode))
        {
            return BadRequest(new { message = "Vui lòng chọn mã SKU để tạo kịch bản video." });
        }

        var offer = await FindSupplierOfferBySkuAsync(req.SkuCode, ct);
        if (offer == null)
        {
            return NotFound(new { message = $"Không tìm thấy nguồn hàng với mã SKU '{req.SkuCode.Trim()}'." });
        }

        var cnyRate = req.CnyRate;
        if (!cnyRate.HasValue)
        {
            var fx = await _fxService.GetLiveFxAsync(false, ct);
            cnyRate = fx.CnyToVnd;
        }

        var options = _calc.NormalizeOptions(cnyRate, req.Mode, req.Channel, null);
        var evaluated = _calc.Evaluate(offer, options);
        var script = _videoScript.GenerateScript(req, offer, evaluated);
        return Ok(script);
    }

    [Authorize]
    [HttpPost("suppliers")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateSupplier(
        [FromBody] UpsertSupplierOfferRequest req,
        [FromQuery] decimal? cnyRate = null,
        [FromQuery] string? mode = null,
        [FromQuery] string? channel = null,
        [FromQuery] decimal? returnRatePct = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var skuCode = req.SkuCode.Trim().ToUpperInvariant();
        if (await _db.SupplierOffers.AnyAsync(x => x.SkuCode == skuCode, ct))
        {
            return Conflict(new { message = $"Mã nguồn hàng '{skuCode}' đã tồn tại." });
        }

        var urlError = await ValidateOptionalHttpsUrlsAsync(req.SourceUrl, req.TikTokBenchmarkUrl, ct);
        if (urlError != null)
        {
            return BadRequest(new { message = urlError });
        }

        var entity = MapToEntity(req, skuCode);
        _db.SupplierOffers.Add(entity);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = $"Mã nguồn hàng '{skuCode}' đã tồn tại hoặc xung đột dữ liệu." });
        }

        var evaluated = _calc.Evaluate(entity, _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct));
        return CreatedAtAction(nameof(GetSuppliers), new { id = entity.Id }, evaluated);
    }

    [Authorize]
    [HttpPut("suppliers/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateSupplier(
        int id,
        [FromBody] UpsertSupplierOfferRequest req,
        [FromQuery] decimal? cnyRate = null,
        [FromQuery] string? mode = null,
        [FromQuery] string? channel = null,
        [FromQuery] decimal? returnRatePct = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var entity = await _db.SupplierOffers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = "Không tìm thấy hồ sơ nguồn hàng." });

        var skuCode = req.SkuCode.Trim().ToUpperInvariant();
        if (!string.Equals(entity.SkuCode, skuCode, StringComparison.OrdinalIgnoreCase) &&
            await _db.SupplierOffers.AnyAsync(x => x.SkuCode == skuCode && x.Id != id, ct))
        {
            return Conflict(new { message = $"Mã nguồn hàng '{skuCode}' đã tồn tại." });
        }

        var urlError = await ValidateOptionalHttpsUrlsAsync(req.SourceUrl, req.TikTokBenchmarkUrl, ct);
        if (urlError != null)
        {
            return BadRequest(new { message = urlError });
        }

        ApplyRequestToEntity(entity, req, skuCode);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = $"Mã nguồn hàng '{skuCode}' đã tồn tại hoặc xung đột dữ liệu." });
        }

        var evaluated = _calc.Evaluate(entity, _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct));
        return Ok(evaluated);
    }

    [Authorize]
    [HttpDelete("suppliers/{id:int}")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> DeleteSupplier(int id, CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        var entity = await _db.SupplierOffers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound(new { message = "Không tìm thấy hồ sơ nguồn hàng." });

        _db.SupplierOffers.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize]
    [HttpPost("suppliers/bulk-import")]
    [EnableRateLimiting("public-bulk")]
    public async Task<IActionResult> BulkImportSuppliers(
        [FromBody] BulkImportSuppliersRequest req,
        [FromQuery] decimal? cnyRate = null,
        [FromQuery] string? mode = null,
        [FromQuery] string? channel = null,
        [FromQuery] decimal? returnRatePct = null,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var rows = new List<UpsertSupplierOfferRequest>();
        if (req.Items != null && req.Items.Count > 0)
        {
            if (req.Items.Count > 50)
            {
                return BadRequest(new { message = $"Mỗi lần nhập hàng loạt chỉ cho phép tối đa 50 nguồn hàng (hiện gửi {req.Items.Count})." });
            }
            rows.AddRange(req.Items);
        }
        else if (!string.IsNullOrWhiteSpace(req.CsvContent))
        {
            var dataLines = SplitNonHeaderCsvLines(req.CsvContent);
            if (dataLines.Count > 50)
            {
                return BadRequest(new { message = $"Mỗi lần nhập hàng loạt chỉ cho phép tối đa 50 nguồn hàng (hiện gửi {dataLines.Count})." });
            }
            rows.AddRange(ParseSuppliersCsv(dataLines));
        }

        if (rows.Count == 0)
        {
            return BadRequest(new { message = "Vui lòng cung cấp danh sách nguồn hàng (JSON items hoặc CsvContent) để nhập." });
        }

        var result = new BulkImportSuppliersResultDto { TotalProcessed = rows.Count };
        var evalOpts = _calc.NormalizeOptions(cnyRate, mode, channel, returnRatePct);
        var existingBySku = await _db.SupplierOffers.ToDictionaryAsync(x => x.SkuCode, StringComparer.OrdinalIgnoreCase, ct);
        var savedEntities = new List<SupplierOffer>();

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var validationErrors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(row, new ValidationContext(row), validationErrors, validateAllProperties: true))
            {
                result.SkippedCount++;
                result.Errors.Add($"Dòng {i + 1} ({row.SkuCode}): {string.Join("; ", validationErrors.Select(v => v.ErrorMessage))}");
                continue;
            }

            var urlError = await ValidateOptionalHttpsUrlsAsync(row.SourceUrl, row.TikTokBenchmarkUrl, ct);
            if (urlError != null)
            {
                result.SkippedCount++;
                result.Errors.Add($"Dòng {i + 1} ({row.SkuCode}): {urlError}");
                continue;
            }

            var skuKey = row.SkuCode.Trim().ToUpperInvariant();
            if (existingBySku.TryGetValue(skuKey, out var existing))
            {
                if (!req.UpdateExisting)
                {
                    result.SkippedCount++;
                    result.Errors.Add($"Dòng {i + 1}: Mã SKU '{skuKey}' đã tồn tại (bỏ qua).");
                    continue;
                }

                ApplyRequestToEntity(existing, row, skuKey);
                result.UpdatedCount++;
                savedEntities.Add(existing);
            }
            else
            {
                var entity = MapToEntity(row, skuKey);
                _db.SupplierOffers.Add(entity);
                existingBySku[skuKey] = entity;
                result.ImportedCount++;
                savedEntities.Add(entity);
            }
        }

        if (result.ImportedCount > 0 || result.UpdatedCount > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        result.ImportedItems = savedEntities.Select(e => _calc.Evaluate(e, evalOpts)).ToList();
        return Ok(result);
    }

    private static List<string> SplitNonHeaderCsvLines(string csv)
    {
        return csv
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith("SkuCode", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static List<UpsertSupplierOfferRequest> ParseSuppliersCsv(List<string> lines)
    {
        var list = new List<UpsertSupplierOfferRequest>();

        foreach (var line in lines)
        {
            var cols = ParseCsvLine(line);
            if (cols.Length < 4) continue;

            decimal Dec(int idx, decimal def = 0m) =>
                idx < cols.Length && decimal.TryParse(cols[idx], NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : def;

            list.Add(new UpsertSupplierOfferRequest
            {
                SkuCode = cols[0],
                ProductName = cols[1],
                Category = string.IsNullOrWhiteSpace(cols[2]) ? "Vật dụng văn phòng" : cols[2],
                SourcePlatform = string.IsNullOrWhiteSpace(cols[3]) ? "1688" : cols[3],
                SupplierName = cols.Length > 4 && !string.IsNullOrWhiteSpace(cols[4]) ? cols[4] : "Xưởng 1688 Import",
                FactoryPriceCny = Dec(5, 20m),
                DomesticCnShipCny = Dec(6, 3m),
                LocalWholesaleVnd = Dec(7, 0m),
                WeightKg = Math.Max(0.01m, Dec(8, 0.35m)),
                MarketPriceTikTokVn = Dec(9, 250000m),
                TargetSalePriceVnd = Math.Max(1m, Dec(10, 299000m)),
                SourceUrl = cols.Length > 11 ? cols[11] : string.Empty
            });
        }

        return list;
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"' && string.IsNullOrWhiteSpace(current.ToString()))
                {
                    current.Clear();
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        fields.Add(current.ToString().Trim());
        return fields.ToArray();
    }

    private static SupplierOffer MapToEntity(UpsertSupplierOfferRequest req, string skuCode)
    {
        var entity = new SupplierOffer();
        ApplyRequestToEntity(entity, req, skuCode);
        return entity;
    }

    private static void ApplyRequestToEntity(SupplierOffer entity, UpsertSupplierOfferRequest req, string skuCode)
    {
        entity.SkuCode = skuCode;
        entity.ProductName = req.ProductName.Trim();
        entity.Category = req.Category.Trim();
        entity.SubNiche = req.SubNiche.Trim();
        entity.SourcePlatform = req.SourcePlatform.Trim();
        entity.SupplierName = req.SupplierName.Trim();
        entity.SupplierRegion = req.SupplierRegion.Trim();
        entity.BadgeTier = req.BadgeTier.Trim();
        entity.TrustScore = req.TrustScore;
        entity.YearsInBusiness = req.YearsInBusiness;
        entity.RepeatBuyerRatePct = req.RepeatBuyerRatePct;
        entity.Moq = req.Moq;
        entity.FactoryPriceCny = req.FactoryPriceCny;
        entity.DomesticCnShipCny = req.DomesticCnShipCny;
        entity.LocalWholesaleVnd = req.LocalWholesaleVnd;
        entity.WeightKg = req.WeightKg;
        entity.MarketPriceTikTokVn = req.MarketPriceTikTokVn;
        entity.TargetSalePriceVnd = req.TargetSalePriceVnd;
        entity.SearchKeywordCn = req.SearchKeywordCn.Trim();
        entity.SourceUrl = req.SourceUrl.Trim();
        entity.TikTokBenchmarkUrl = req.TikTokBenchmarkUrl.Trim();
        entity.CostDownStrategy = req.CostDownStrategy.Trim();
        entity.ComboIdea = req.ComboIdea.Trim();
        entity.IsRedOceanTrap = req.IsRedOceanTrap;
        entity.Notes = req.Notes.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<SupplierOffer?> FindSupplierOfferBySkuAsync(string rawSkuCode, CancellationToken ct)
    {
        var trimmed = rawSkuCode.Trim();
        var upper = trimmed.ToUpperInvariant();
        var exact = await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == upper, ct);
        if (exact != null) return exact;

        return _db.Database.IsNpgsql()
            ? await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => EF.Functions.ILike(x.SkuCode, trimmed), ct)
            : await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => EF.Functions.Like(x.SkuCode, trimmed), ct);
    }

    private async Task<string?> ValidateOptionalHttpsUrlsAsync(string? sourceUrl, string? tiktokUrl, CancellationToken ct)
    {
        foreach (var (label, raw) in new[] { ("SourceUrl", sourceUrl), ("TikTokBenchmarkUrl", tiktokUrl) })
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;

            if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var parsed) ||
                !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return $"{label} phải là liên kết HTTPS hợp lệ (bắt đầu bằng https://).";
            }

            var (isSafe, reason) = await _urlSafety.ValidatePublicHttpUrlAsync(raw, ct);
            if (!isSafe)
            {
                return $"{label} không an toàn: {reason}";
            }
        }

        return null;
    }

    private SourcingSummaryResponse BuildSummaryResponse(List<SupplierOfferEvaluatedDto> evaluated)
    {
        var winners = evaluated.Where(x => x.Verdict == "NÊN LÀM").ToList();
        var combos = evaluated.Where(x => x.Verdict == "COMBO / GOM LÔ").ToList();
        var traps = evaluated.Where(x => x.Verdict == "LOẠI").ToList();

        var grouped = evaluated
            .GroupBy(x => x.Category)
            .Select(g =>
            {
                var list = g.ToList();
                var winCount = list.Count(x => x.Verdict == "NÊN LÀM");
                var comboCount = list.Count(x => x.Verdict == "COMBO / GOM LÔ");
                var trapCount = list.Count(x => x.Verdict == "LOẠI");
                var nonTrap = list.Where(x => !x.IsRedOceanTrap).ToList();
                var metricPool = nonTrap.Count > 0 ? nonTrap : list;

                var catDto = new SourcingCategorySummaryDto
                {
                    Category = g.Key,
                    TotalOffers = list.Count,
                    WinnerCount = winCount,
                    ComboOrBulkCount = comboCount,
                    TrapCount = trapCount,
                    WinnerRatePct = list.Count > 0
                        ? Math.Round((winCount * 100m) / list.Count, 1, MidpointRounding.AwayFromZero)
                        : 0m,
                    CheapestLandedCostVnd = list.Min(x => x.ActiveLandedCostVnd),
                    BestNetMarginPct = list.Max(x => x.NetMarginPct),
                    AvgNetMarginPct = Math.Round(metricPool.Average(x => x.NetMarginPct), 1, MidpointRounding.AwayFromZero),
                    AvgPriceMultiple = Math.Round(metricPool.Average(x => x.PriceMultiple), 2, MidpointRounding.AwayFromZero)
                };
                _intelligence.EnrichCategorySummary(catDto);
                return catDto;
            })
            .OrderBy(c =>
            {
                var idx = Array.IndexOf(CategoryOrder, c.Category);
                return idx >= 0 ? idx : 99;
            })
            .ThenBy(c => c.Category)
            .ToList();

        var topWinners = winners
            .OrderByDescending(x => x.NetMarginPct)
            .ThenByDescending(x => x.TrustScore)
            .Take(5)
            .ToList();

        return new SourcingSummaryResponse
        {
            TotalOffers = evaluated.Count,
            WinnerCount = winners.Count,
            ComboOrBulkCount = combos.Count,
            TrapCount = traps.Count,
            AvgWinnerMarginPct = winners.Count > 0
                ? Math.Round(winners.Average(x => x.NetMarginPct), 1, MidpointRounding.AwayFromZero)
                : 0m,
            CheapestWinnerLandedVnd = winners.Count > 0
                ? winners.Min(x => x.ActiveLandedCostVnd)
                : 0m,
            Categories = grouped,
            TopWinners = topWinners
        };
    }
}
