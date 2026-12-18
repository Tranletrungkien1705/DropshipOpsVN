using DropshipOpsVN.Data;
using Microsoft.EntityFrameworkCore;

namespace DropshipOpsVN.Services;

/// <summary>
/// Worker chạy nền định kỳ đánh giá ThresholdAlertRule (Hoàn COD, Tụt biên lãi, Cạn tồn SKU)
/// và tự động phát các ReportPulseSubscription đến hạn.
/// </summary>
public sealed class AlertEvaluationWorker(
    IServiceScopeFactory scopeFactory,
    DatabaseReadyState readyState,
    ILogger<AlertEvaluationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        await RunEvaluationCycleAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunEvaluationCycleAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown
        }
    }

    public async Task<(int AlertsTriggered, int PulsesDispatched)> RunEvaluationCycleAsync(CancellationToken ct = default)
    {
        if (!readyState.IsReady)
        {
            return (0, 0);
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var gov = scope.ServiceProvider.GetRequiredService<BiGovernanceService>();

            var triggered = await gov.EvaluateThresholdRulesAsync(db, forceBypassCooldown: false, ct);

            var now = DateTime.UtcNow;
            var duePulses = await db.ReportPulseSubscriptions
                .AsTracking() // vinacore:tracked-write
                .Where(p => p.IsEnabled && p.NextRunAtUtc <= now)
                .OrderBy(p => p.NextRunAtUtc)
                .Take(10)
                .ToListAsync(ct);

            var dispatchedCount = 0;
            foreach (var sub in duePulses)
            {
                await gov.BuildAndDispatchPulseAsync(db, sub, ct);
                dispatchedCount++;
            }

            if (triggered.Count > 0 || dispatchedCount > 0)
            {
                logger.LogInformation(
                    "AlertEvaluationWorker: kích hoạt {Alerts} cảnh báo ngưỡng, phát {Pulses} bản tin Pulse.",
                    triggered.Count,
                    dispatchedCount);
            }

            return (triggered.Count, dispatchedCount);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return (0, 0);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AlertEvaluationWorker cycle failed.");
            return (0, 0);
        }
    }
}
