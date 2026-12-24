using DropshipOpsVN.Data;
using DropshipOpsVN.Models;
using DropshipOpsVN.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>
/// Quản lý Đơn hàng Đa kênh &amp; Động cơ Chống Bom COD (chấm điểm rủi ro 0–100, ZNS, chuyển đổi VietQR).
/// </summary>
[ApiController]
[Route("api/v1/orders")]
public class OrdersController : ControllerBase
{
    private static readonly string[] AllowedOrderStatuses =
    {
        "Mới tạo",
        "Chờ xác nhận ZNS",
        "Đã đóng gói",
        "Đang giao",
        "Giao thành công",
        "Hoàn COD"
    };

    private readonly AppDbContext _db;
    private readonly OrderCodService _codService;
    private readonly LiveFxRateService _fxService;
    private readonly DatabaseReadyState _readyState;

    public OrdersController(
        AppDbContext db,
        OrderCodService codService,
        LiveFxRateService fxService,
        DatabaseReadyState readyState)
    {
        _db = db;
        _codService = codService;
        _fxService = fxService;
        _readyState = readyState;
    }

    [HttpGet]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? status,
        [FromQuery] string? channel,
        [FromQuery] string? riskLevel,
        [FromQuery] string? q,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return Ok(new OrdersListResponse
            {
                WarmingUp = true,
                LastError = _readyState.LastError
            });
        }

        var allOrders = await _db.DropshipOrders
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        var codOrders = allOrders.Count(x => x.PaymentMethod == "COD");
        var returnedOrders = allOrders.Count(x => x.Status == "Hoàn COD");
        var summary = new OrdersSummaryDto
        {
            TotalOrders = allOrders.Count,
            PendingOrders = allOrders.Count(x => x.Status is "Mới tạo" or "Chờ xác nhận ZNS"),
            HighRiskOrders = allOrders.Count(x => x.RiskScore > 60 && x.Status != "Giao thành công"),
            CodOrdersCount = codOrders,
            VietQrOrdersCount = allOrders.Count(x => x.PaymentMethod == "VietQR"),
            DeliveredOrdersCount = allOrders.Count(x => x.Status == "Giao thành công"),
            ReturnedOrdersCount = returnedOrders,
            CodReturnRatePct = codOrders > 0 ? Math.Round((returnedOrders * 100m) / codOrders, 1, MidpointRounding.AwayFromZero) : 0m,
            TotalRevenueVnd = allOrders.Where(x => x.Status != "Hoàn COD").Sum(x => x.TotalValueVnd),
            TotalNetProfitVnd = allOrders.Sum(x => x.NetProfitVnd)
        };

        IEnumerable<DropshipOrder> filtered = allOrders;
        if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
        {
            var st = status.Trim();
            filtered = filtered.Where(x => string.Equals(x.Status, st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(channel) && channel != "Tất cả")
        {
            var ch = channel.Trim();
            filtered = filtered.Where(x => string.Equals(x.Channel, ch, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(riskLevel) && riskLevel != "Tất cả")
        {
            var rl = riskLevel.Trim();
            filtered = filtered.Where(x => string.Equals(x.RiskLevel, rl, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(x =>
                x.OrderCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                PublicPrivacy.Name(x.CustomerName).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.SkuCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Province.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return Ok(new OrdersListResponse
        {
            WarmingUp = false,
            Summary = summary,
            Items = filtered.ToList()
        });
    }

    [Authorize]
    [HttpPost]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreateDropshipOrderRequest req,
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

        var fx = await _fxService.GetLiveFxAsync(false, ct);
        var unitSale = offer.TargetSalePriceVnd > 0 ? offer.TargetSalePriceVnd : offer.MarketPriceTikTokVn;
        var unitLanded = offer.LocalWholesaleVnd > 0 && offer.FactoryPriceCny <= 0
            ? offer.LocalWholesaleVnd
            : Math.Round((offer.FactoryPriceCny + offer.DomesticCnShipCny) * fx.CnyToVnd * 1.02m + offer.WeightKg * 30000m, 0, MidpointRounding.AwayFromZero);

        var totalVal = unitSale * req.Quantity;
        var landedTotal = unitLanded * req.Quantity;
        var feeRate = req.Channel.Contains("Facebook", StringComparison.OrdinalIgnoreCase) ? 0.28m
            : req.Channel.Contains("B2B", StringComparison.OrdinalIgnoreCase) ? 0.04m
            : 0.16m;
        var shipFee = req.Channel.Contains("B2B", StringComparison.OrdinalIgnoreCase) ? 45000m : 22000m;
        var platformAndShip = Math.Round(totalVal * feeRate + shipFee, 0, MidpointRounding.AwayFromZero);
        var netProfit = totalVal - landedTotal - platformAndShip;

        var payMethod = OrderCodService.NormalizePaymentMethod(req.PaymentMethod);
        var risk = _codService.EvaluateCodRisk(payMethod, totalVal, req.Channel, req.PriorReturnCount, req.Province);

        var now = DateTime.UtcNow;
        var initialStatus = risk.RiskScore > 60 && payMethod == "COD"
            ? "Chờ xác nhận ZNS"
            : "Mới tạo";

        var entity = new DropshipOrder
        {
            OrderCode = $"DH-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            Channel = req.Channel.Trim(),
            CustomerName = req.CustomerName.Trim(),
            MaskedPhone = OrderCodService.MaskPhone(req.CustomerPhone),
            Province = req.Province.Trim(),
            SkuCode = offer.SkuCode,
            ProductName = offer.ProductName,
            Quantity = req.Quantity,
            UnitSalePriceVnd = unitSale,
            TotalValueVnd = totalVal,
            LandedCostTotalVnd = landedTotal,
            PlatformAndShipCostVnd = platformAndShip,
            NetProfitVnd = netProfit,
            PaymentMethod = payMethod,
            PriorReturnCount = req.PriorReturnCount,
            RiskScore = risk.RiskScore,
            RiskLevel = risk.RiskLevel,
            RecommendedAction = risk.RecommendedAction,
            Status = initialStatus,
            ZnsConfirmed = payMethod == "VietQR",
            CarrierName = string.IsNullOrWhiteSpace(req.CarrierName) ? "SPX Express" : req.CarrierName.Trim(),
            Notes = req.Notes.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.DropshipOrders.Add(entity);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = $"Mã đơn hàng '{entity.OrderCode}' bị trùng hoặc xung đột dữ liệu." });
        }

        return CreatedAtAction(nameof(GetOrders), new { id = entity.Id }, new
        {
            order = entity,
            codRiskEvaluation = risk
        });
    }

    [Authorize]
    [HttpPatch("{id:int}/status")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> UpdateOrderStatus(
        int id,
        [FromBody] UpdateDropshipOrderStatusRequest req,
        CancellationToken ct = default)
    {
        if (!_readyState.IsReady)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Cơ sở dữ liệu đang khởi tạo, vui lòng thử lại sau vài giây." });
        }

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var requestedStatus = req.Status.Trim();
        var normalizedStatus = AllowedOrderStatuses.FirstOrDefault(
            s => string.Equals(s, requestedStatus, StringComparison.OrdinalIgnoreCase));
        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                message = $"Trạng thái đơn hàng '{requestedStatus}' không hợp lệ. Chỉ chấp nhận: {string.Join(", ", AllowedOrderStatuses)}."
            });
        }

        var order = await _db.DropshipOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (order == null)
        {
            return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
        }

        if (req.SwitchToVietQr == true)
        {
            order.PaymentMethod = "VietQR";
            order.ZnsConfirmed = true;
            var newRisk = _codService.EvaluateCodRisk("VietQR", order.TotalValueVnd, order.Channel, order.PriorReturnCount, order.Province);
            order.RiskScore = newRisk.RiskScore;
            order.RiskLevel = newRisk.RiskLevel;
            order.RecommendedAction = newRisk.RecommendedAction;
        }

        if (req.ConfirmZns == true)
        {
            order.ZnsConfirmed = true;
        }

        var wasReturnedCod = string.Equals(order.Status, "Hoàn COD", StringComparison.OrdinalIgnoreCase);
        order.Status = normalizedStatus;
        if (string.Equals(normalizedStatus, "Hoàn COD", StringComparison.OrdinalIgnoreCase))
        {
            order.NetProfitVnd = -(28000m + Math.Round(order.TotalValueVnd * 0.08m, 0, MidpointRounding.AwayFromZero));
        }
        else if (wasReturnedCod)
        {
            order.NetProfitVnd = order.TotalValueVnd - order.LandedCostTotalVnd - order.PlatformAndShipCostVnd;
        }

        if (!string.IsNullOrWhiteSpace(req.Notes))
        {
            order.Notes = req.Notes.Trim();
        }

        order.UpdatedAtUtc = DateTime.UtcNow;
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Xung đột dữ liệu khi cập nhật trạng thái đơn hàng." });
        }

        return Ok(order);
    }
}
