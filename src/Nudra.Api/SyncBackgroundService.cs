using Nudra.Application;

namespace Nudra.Api;

/// <summary>
/// Scheduled store sync. Interval from Settings ("sync_interval_minutes",
/// admin-editable) or StoreSync:IntervalMinutes (default 30). Lightweight:
/// one run at a time, failures are logged in SyncRuns and never crash the app.
/// </summary>
public class SyncBackgroundService(IServiceScopeFactory scopes, IConfiguration config,
    ILogger<SyncBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let the app start and seed first.
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var interval = config.GetValue("StoreSync:IntervalMinutes", 30);
            try
            {
                using var scope = scopes.CreateScope();
                var settings = scope.ServiceProvider.GetRequiredService<ISettingsRepository>();
                if (int.TryParse(await settings.GetAsync("sync_interval_minutes"), out var saved) && saved >= 5)
                    interval = saved;
                var sync = scope.ServiceProvider.GetRequiredService<SyncService>();
                var result = await sync.RunAsync(stoppingToken);
                logger.LogInformation("Store sync {Status}: seen {Seen}, created {Created}, updated {Updated}, missing {Missing}",
                    result.Status, result.Seen, result.Created, result.Updated, result.Missing);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Scheduled store sync failed; will retry next interval."); }
            await Task.Delay(TimeSpan.FromMinutes(Math.Max(5, interval)), stoppingToken);
        }
    }
}
