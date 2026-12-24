using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Quản lý KOC / Affiliate Seeding kèm tự động tính thuế NĐ 117/2025 (7% Affiliate) và TT 111/2013 (10% TNCN booking >= 2 triệu).
/// </summary>
[ApiController]
[Route("api/v1/koc")]
public class KocController : ControllerBase
{
    private static readonly string[] AllowedKocStatuses =
    {
        "Đã gửi mẫu",
        "Đang lên video",
        "Đang chạy Ads",
        "Đã đối soát"
    };

    private readonly AppDbContext _db;
    private readonly DatabaseReadyState _readyState;

    public KocController(AppDbContext db, DatabaseReadyState readyState)
    {
        _db = db;
        _readyState = readyState;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? platform,
        [FromQuery] string? status,
        [FromQuery] string? q,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new KocListResponse
            {
                WarmingUp = true,
                LastError = _readyState.LastError
            });
        }

        var all = (await _db.KocCampaigns
            .AsNoTracking()
            .ToListAsync(ct))
            .OrderByDescending(x => x.GmvVnd)
            .ThenByDescending(x => x.Id)
            .ToList();

        var summary = new KocSummaryDto
        {
            TotalCampaigns = all.Count,
            ActiveCampaigns = all.Count(x => x.Status != "Đã đối soát"),
            TotalGmvVnd = all.Sum(x => x.GmvVnd),
            TotalCommissionVnd = all.Sum(x => x.CommissionVnd),
            TotalAffiliateTax7PctVnd = all.Sum(x => x.AffiliateTax7PctVnd),
            TotalBookingPit10PctVnd = all.Sum(x => x.BookingPit10PctVnd),
            TotalNetPayoutVnd = all.Sum(x => x.NetPayoutToKocVnd),
            AvgRoiPct = all.Count > 0 ? Math.Round(all.Average(x => x.RoiPct), 1, MidpointRounding.AwayFromZero) : 0m
        };

        IEnumerable<KocCampaign> filtered = all;
        if (!string.IsNullOrWhiteSpace(platform) && platform != "Tất cả")
        {
            var pl = platform.Trim();
            filtered = filtered.Where(x => string.Equals(x.Platform, pl, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
        {
            var st = status.Trim();
            filtered = filtered.Where(x => string.Equals(x.Status, st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(x =>
                x.CampaignCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                PublicPrivacy.Name(x.KocName).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.KocHandle.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SkuCode.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return Ok(new KocListResponse
        {
            WarmingUp = false,
            Summary = summary,
            Items = filtered.ToList()
        });
    }

    [Authorize]
    [HttpPost]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> Create(
        [FromBody] CreateKocCampaignRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var requestedStatus = string.IsNullOrWhiteSpace(req.Status) ? "Đã gửi mẫu" : req.Status.Trim();
        var normalizedStatus = AllowedKocStatuses.FirstOrDefault(
            s => string.Equals(s, requestedStatus, StringComparison.OrdinalIgnoreCase));
        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                message = $"Trạng thái chiến dịch KOC '{requestedStatus}' không hợp lệ. Chỉ chấp nhận: {string.Join(", ", AllowedKocStatuses)}."
            });
        }

        var skuKey = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == skuKey, ct);
        if (offer == null)
        {
            return NotFound(new { message = $"Không tìm thấy SKU '{skuKey}' trong danh mục nguồn hàng." });
        }

        var now = DateTime.UtcNow;
        var code = $"KOC-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var entity = DropshipOpsSeeder.BuildKocEntity(
            code,
            req.KocName.Trim(),
            req.KocHandle.Trim(),
            req.Platform.Trim(),
            offer.SkuCode,
            offer.ProductName,
            req.BookingFeeVnd,
            req.SampleCostVnd,
            req.CommissionPct,
            req.GmvVnd,
            req.OrdersGenerated,
            normalizedStatus,
            req.Notes.Trim(),
            now);

        _db.KocCampaigns.Add(entity);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = $"Mã chiến dịch '{code}' bị trùng hoặc xung đột dữ liệu." });
        }

        return CreatedAtAction(nameof(GetAll), new { id = entity.Id }, entity);
    }

    [Authorize]
    [HttpPatch("{id:int}/status")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateStatus(
        int id,
        [FromBody] UpdateKocStatusRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var requestedStatus = req.Status.Trim();
        var normalizedStatus = AllowedKocStatuses.FirstOrDefault(
            s => string.Equals(s, requestedStatus, StringComparison.OrdinalIgnoreCase));
        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                message = $"Trạng thái chiến dịch KOC '{requestedStatus}' không hợp lệ. Chỉ chấp nhận: {string.Join(", ", AllowedKocStatuses)}."
            });
        }

        var entity = await _db.KocCampaigns.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null)
        {
            return NotFound(new { message = $"Không tìm thấy chiến dịch KOC #{id}." });
        }

        entity.Status = normalizedStatus;
        var gmv = req.GmvVnd ?? entity.GmvVnd;
        var orders = req.OrdersGenerated ?? entity.OrdersGenerated;
        var recalculated = DropshipOpsSeeder.BuildKocEntity(
            entity.CampaignCode,
            entity.KocName,
            entity.KocHandle,
            entity.Platform,
            entity.SkuCode,
            entity.ProductName,
            entity.BookingFeeVnd,
            entity.SampleCostVnd,
            entity.CommissionPct,
            gmv,
            orders,
            entity.Status,
            string.IsNullOrWhiteSpace(req.Notes) ? entity.Notes : req.Notes.Trim(),
            entity.CreatedAtUtc);

        entity.GmvVnd = recalculated.GmvVnd;
        entity.OrdersGenerated = recalculated.OrdersGenerated;
        entity.CommissionVnd = recalculated.CommissionVnd;
        entity.RoiPct = recalculated.RoiPct;
        entity.AffiliateTax7PctVnd = recalculated.AffiliateTax7PctVnd;
        entity.BookingPit10PctVnd = recalculated.BookingPit10PctVnd;
        entity.NetPayoutToKocVnd = recalculated.NetPayoutToKocVnd;
        entity.Notes = recalculated.Notes;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Xung đột dữ liệu khi cập nhật chiến dịch KOC." });
        }

        return Ok(entity);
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

        var entity = await _db.KocCampaigns.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null)
        {
            return NotFound(new { message = $"Không tìm thấy chiến dịch KOC #{id}." });
        }

        _db.KocCampaigns.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
