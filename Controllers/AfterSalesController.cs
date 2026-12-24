using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Quản lý Hậu mãi CSKH, Đổi trả 7 ngày, Bảo hành điện tử &amp; Sinh Nhãn phụ Tiếng Việt chuẩn NĐ 43/2017 - NĐ 111/2021.
/// </summary>
[ApiController]
[Route("api/v1/after-sales")]
public class AfterSalesController : ControllerBase
{
    private static readonly string[] AllowedTicketStatuses =
    {
        "Mới tiếp nhận",
        "Đang kiểm tra QC",
        "Chờ gửi đổi mới",
        "Đã hoàn tất",
        "Yêu cầu xưởng đền bù"
    };

    private readonly AppDbContext _db;
    private readonly DatabaseReadyState _readyState;

    public AfterSalesController(AppDbContext db, DatabaseReadyState readyState)
    {
        _db = db;
        _readyState = readyState;
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> GetTickets(
        [FromQuery] string? status,
        [FromQuery] string? issueType,
        [FromQuery] string? q,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new AfterSalesListResponse
            {
                WarmingUp = true,
                LastError = _readyState.LastError
            });
        }

        var all = await _db.AfterSalesTickets
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        var resolved = all.Where(x => x.Status == "Đã hoàn tất").ToList();
        var resolvedHours = resolved.Where(x => x.ResolutionHours > 0).ToList();

        var summary = new AfterSalesSummaryDto
        {
            TotalTickets = all.Count,
            OpenTickets = all.Count(x => x.Status != "Đã hoàn tất"),
            ResolvedTickets = resolved.Count,
            Exchange7DaysCount = all.Count(x => x.IssueType == "Đổi mới 7 ngày"),
            WarrantyCount = all.Count(x => x.IssueType.Contains("Bảo hành", StringComparison.OrdinalIgnoreCase)),
            FraudQrMismatchCount = all.Count(x => x.IssueType.Contains("QR", StringComparison.OrdinalIgnoreCase)),
            AvgResolutionHours = resolvedHours.Count > 0
                ? Math.Round((decimal)resolvedHours.Average(x => x.ResolutionHours), 1, MidpointRounding.AwayFromZero)
                : 0m,
            TotalClaimVnd = all.Sum(x => x.RefundOrClaimVnd),
            TopDefectSkus = all
                .GroupBy(x => new { x.SkuCode, x.ProductName })
                .Select(g => new SkuDefectStatDto
                {
                    SkuCode = g.Key.SkuCode,
                    ProductName = g.Key.ProductName,
                    TicketCount = g.Count()
                })
                .OrderByDescending(x => x.TicketCount)
                .Take(5)
                .ToList()
        };

        IEnumerable<AfterSalesTicket> filtered = all;
        if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
        {
            var st = status.Trim();
            filtered = filtered.Where(x => string.Equals(x.Status, st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(issueType) && issueType != "Tất cả")
        {
            var it = issueType.Trim();
            filtered = filtered.Where(x => string.Equals(x.IssueType, it, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(x =>
                x.TicketCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.OrderCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SkuCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                PublicPrivacy.Name(x.CustomerName).Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return Ok(new AfterSalesListResponse
        {
            WarmingUp = false,
            Summary = summary,
            Items = filtered.ToList()
        });
    }

    [Authorize]
    [HttpPost("tickets")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateTicket(
        [FromBody] CreateAfterSalesTicketRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var skuKey = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == skuKey, ct);
        if (offer == null)
        {
            return NotFound(new { message = $"Không tìm thấy SKU '{skuKey}' trong danh mục nguồn hàng." });
        }

        var now = DateTime.UtcNow;
        var ticket = new AfterSalesTicket
        {
            TicketCode = $"TK-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            OrderCode = req.OrderCode.Trim().ToUpperInvariant(),
            SkuCode = offer.SkuCode,
            ProductName = offer.ProductName,
            CustomerName = req.CustomerName.Trim(),
            IssueType = req.IssueType.Trim(),
            MiniStampCode = string.IsNullOrWhiteSpace(req.MiniStampCode) ? $"MS-{now:yyyy}-{offer.SkuCode}" : req.MiniStampCode.Trim().ToUpperInvariant(),
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "Trung bình" : req.Priority.Trim(),
            Status = "Mới tiếp nhận",
            RefundOrClaimVnd = req.RefundOrClaimVnd,
            SlaTargetHours = string.Equals(req.Priority, "Cao", StringComparison.OrdinalIgnoreCase) ? 12 : 24,
            ResolutionHours = 0,
            Description = req.Description.Trim(),
            ResolutionNote = string.Empty,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.AfterSalesTickets.Add(ticket);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = $"Mã phiếu CSKH '{ticket.TicketCode}' bị trùng hoặc xung đột dữ liệu." });
        }

        return CreatedAtAction(nameof(GetTickets), new { id = ticket.Id }, ticket);
    }

    [Authorize]
    [HttpPatch("tickets/{id:int}/status")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateTicketStatus(
        int id,
        [FromBody] UpdateAfterSalesTicketStatusRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var requestedStatus = req.Status.Trim();
        var normalizedStatus = AllowedTicketStatuses.FirstOrDefault(
            s => string.Equals(s, requestedStatus, StringComparison.OrdinalIgnoreCase));
        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                message = $"Trạng thái phiếu CSKH '{requestedStatus}' không hợp lệ. Chỉ chấp nhận: {string.Join(", ", AllowedTicketStatuses)}."
            });
        }

        var ticket = await _db.AfterSalesTickets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (ticket == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiếu CSKH #{id}." });
        }

        ticket.Status = normalizedStatus;
        if (req.ResolutionHours.HasValue)
        {
            ticket.ResolutionHours = req.ResolutionHours.Value;
        }
        else if (string.Equals(ticket.Status, "Đã hoàn tất", StringComparison.OrdinalIgnoreCase) && ticket.ResolutionHours == 0)
        {
            ticket.ResolutionHours = Math.Max(1, (int)Math.Ceiling((DateTime.UtcNow - ticket.CreatedAtUtc).TotalHours));
        }

        if (!string.IsNullOrWhiteSpace(req.ResolutionNote))
        {
            ticket.ResolutionNote = req.ResolutionNote.Trim();
        }

        ticket.UpdatedAtUtc = DateTime.UtcNow;
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Xung đột dữ liệu khi cập nhật phiếu CSKH." });
        }

        return Ok(ticket);
    }

    [AllowAnonymous]
    [HttpPost("sub-label")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> GenerateNd43SubLabel(
        [FromBody] SubLabelRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var skuKey = req.SkuCode.Trim().ToUpperInvariant();
        var offer = await _db.SupplierOffers.AsNoTracking().FirstOrDefaultAsync(x => x.SkuCode == skuKey, ct);
        if (offer == null)
        {
            return NotFound(new { message = $"Không tìm thấy SKU '{skuKey}' trong danh mục nguồn hàng." });
        }

        var batch = await _db.ShipmentBatches.AsNoTracking()
            .Where(b => b.SkuCode == skuKey)
            .OrderByDescending(b => b.UpdatedAtUtc)
            .FirstOrDefaultAsync(ct);

        var hsCode = !string.IsNullOrWhiteSpace(req.HsCode)
            ? req.HsCode.Trim()
            : (!string.IsNullOrWhiteSpace(batch?.HsCode) ? batch.HsCode : GuessHsCode(offer.Category));

        var stampCode = !string.IsNullOrWhiteSpace(req.MiniStampBatchCode)
            ? req.MiniStampBatchCode.Trim().ToUpperInvariant()
            : (!string.IsNullOrWhiteSpace(batch?.MiniStampBatchCode) ? batch.MiniStampBatchCode : $"MS-{req.ManufactureYear}-{offer.SkuCode}");

        var verifyUrl = DropshipOpsVN.Services.AppUrls.MiniStampVerify(stampCode);

        var specs = BuildTechnicalSpecs(offer);
        var usage = BuildUsageInstructions(offer);
        var safety = BuildSafetyWarning(offer);

        var printable =
$@"==================================================
NHÃN PHỤ TIẾNG VIỆT (NĐ 43/2017 & NĐ 111/2021)
==================================================
Tên hàng hóa: {offer.ProductName}
Xuất xứ: Trung Quốc (Made in China)
Đơn vị nhập khẩu & phân phối: {req.ImporterName.Trim()}
Địa chỉ: {req.ImporterAddress.Trim()}
Mã SKU: {offer.SkuCode} | Mã HS: {hsCode} | Năm SX: {req.ManufactureYear}
Thông số / Thành phần: {specs}
Hướng dẫn sử dụng: {usage}
Cảnh báo an toàn: {safety}
Mã QR MiniStamp: {stampCode}
Tra cứu bảo hành & nguồn gốc: {verifyUrl}
==================================================";

        return Ok(new SubLabelResponse
        {
            TenHangHoa = offer.ProductName,
            XuatXu = "Trung Quốc (Made in China)",
            DonViNhapKhau = req.ImporterName.Trim(),
            DiaChiNhapKhau = req.ImporterAddress.Trim(),
            MaSku = offer.SkuCode,
            HsCode = hsCode,
            ThanhPhanThongSo = specs,
            HuongDanSuDung = usage,
            CanhBaoAnToan = safety,
            NamSanXuat = req.ManufactureYear,
            MaXacThucQrMiniStamp = stampCode,
            VerifyUrl = verifyUrl,
            LegalComplianceNote = "Đáp ứng đủ nội dung bắt buộc đối với hàng hóa nhập khẩu lưu thông tại Việt Nam theo Nghị định 43/2017/NĐ-CP và Nghị định 111/2021/NĐ-CP.",
            PrintableText = printable
        });
    }

    private static string GuessHsCode(string category)
    {
        if (category.Contains("Công nghệ", StringComparison.OrdinalIgnoreCase) || category.Contains("Livestream", StringComparison.OrdinalIgnoreCase))
            return "8504.40.90";
        if (category.Contains("Gia dụng", StringComparison.OrdinalIgnoreCase))
            return "8422.30.00";
        if (category.Contains("Ô tô", StringComparison.OrdinalIgnoreCase))
            return "8508.11.00";
        if (category.Contains("Chăm sóc", StringComparison.OrdinalIgnoreCase))
            return "9019.10.10";
        if (category.Contains("Decor", StringComparison.OrdinalIgnoreCase))
            return "9405.42.90";
        return "3926.90.99";
    }

    private static string BuildTechnicalSpecs(SupplierOffer offer)
        => $"Khối lượng tịnh: {offer.WeightKg:0.##} kg | Ngành hàng: {offer.Category} ({offer.SubNiche}) | Chất liệu: Hợp kim / Nhựa ABS nguyên sinh đạt chuẩn kiểm định xưởng.";

    private static string BuildUsageInstructions(SupplierOffer offer)
        => $"Mở hộp kiểm tra đủ phụ kiện cho '{offer.ProductName}', sử dụng nguồn điện 5V/USB-C chuẩn (nếu là thiết bị điện tử) và quét mã QR MiniStamp để xem video hướng dẫn chi tiết & kích hoạt bảo hành 12 tháng.";

    private static string BuildSafetyWarning(SupplierOffer offer)
    {
        if (offer.Category.Contains("Mẹ & Bé", StringComparison.OrdinalIgnoreCase) || offer.Category.Contains("STEM", StringComparison.OrdinalIgnoreCase))
            return "Dành cho trẻ theo đúng độ tuổi khuyến nghị; rửa sạch/tiệt trùng nhẹ trước khi dùng và có người lớn giám sát với chi tiết nhỏ.";
        if (offer.Category.Contains("Công nghệ", StringComparison.OrdinalIgnoreCase) || offer.Category.Contains("Smart Home", StringComparison.OrdinalIgnoreCase) || offer.Category.Contains("Chăm sóc", StringComparison.OrdinalIgnoreCase))
            return "Tránh ẩm ướt, không dùng củ sạc quá áp hoặc nguồn điện không ổn định; ngắt kết nối khi không sử dụng thời gian dài.";
        return "Bảo quản nơi khô ráo, tránh va đập mạnh và nguồn nhiệt cao trực tiếp.";
    }
}
