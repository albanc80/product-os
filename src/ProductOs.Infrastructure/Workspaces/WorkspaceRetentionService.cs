using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProductOs.Application.Workspaces;

namespace ProductOs.Infrastructure.Workspaces;

/// <summary>
/// Periodically hard-deletes workspaces whose 30-day soft-delete retention window has lapsed,
/// together with all of their scoped rows. Runs shortly after startup and every 6 hours thereafter.
/// A failure in one sweep is logged and swallowed so the timer keeps running.
/// </summary>
public sealed class WorkspaceRetentionService(
    IServiceScopeFactory scopeFactory,
    ILogger<WorkspaceRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small initial delay so startup/migrations settle before the first sweep.
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(Interval);
        do
        {
            await PurgeOnceAsync(stoppingToken);
        }
        while (await SafeWaitAsync(timer, stoppingToken));
    }

    private async Task PurgeOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IWorkspaceService>();
            var purged = await service.PurgeExpiredAsync(WorkspaceService.RetentionWindow, ct);
            if (purged > 0)
                logger.LogInformation("Workspace retention: purged {Count} expired workspace(s).", purged);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Workspace retention sweep failed; will retry on the next interval.");
        }
    }

    private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
