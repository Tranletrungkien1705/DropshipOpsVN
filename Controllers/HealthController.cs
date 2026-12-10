using DropshipOpsVN.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Controllers;

/// <summary>Kiểm tra sức khỏe dịch vụ và kết nối cơ sở dữ liệu DropshipOpsVN.</summary>
[ApiController]
[Route("api/v1/health")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly DatabaseReadyState _readyState;
    private readonly ILogger<HealthController> _logger;

    public HealthController(AppDbContext db, DatabaseReadyState readyState, ILogger<HealthController> logger)
    {
        _db = db;
        _readyState = readyState;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var provider = _db.Database.IsNpgsql() ? "PostgreSQL (Neon - schema dropshipops)" : "SQLite (dropshipops.db)";
        var dbConnected = false;
        var skuCount = 0;
        var workflowCount = 0;
        var orderCount = 0;
        var batchCount = 0;

        try
        {
            dbConnected = await _db.Database.CanConnectAsync(ct);
            if (dbConnected && _readyState.IsReady)
            {
                skuCount = await _db.SupplierOffers.CountAsync(ct);
                workflowCount = await _db.DropshipWorkflows.CountAsync(ct);
                orderCount = await _db.DropshipOrders.CountAsync(ct);
                batchCount = await _db.ShipmentBatches.CountAsync(ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check kiểm tra DB tạm thời chưa sẵn sàng.");
        }

        return Ok(new
        {
            status = "healthy",
            service = "DropshipOpsVN",
            publicAccess = true,
            provider,
            dbConnected,
            dbReady = _readyState.IsReady,
            lastError = _readyState.LastError,
            skuCount,
            workflowCount,
            orderCount,
            batchCount,
            utcNow = DateTime.UtcNow
        });
    }
}
