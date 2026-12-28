using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.SeedData;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymManagementAPI.Infrastructure.Demo
{
    /// <summary>
    /// DemoMode:Maintain (the public demo only): shortly after start-up and then every 6 hours, completes the demo
    /// data once (DemoShowcase.EnsureAsync) and moves its dates to today (DemoShowcase.KeepCurrentAsync).
    /// Also clears the client IPs from the audit log: anyone with the demo owner login can read it.
    /// A failed run is logged and retried next time; it never stops the site.
    /// </summary>
    public sealed class DemoMaintenanceHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<DemoModeOptions> options,
        ILogger<DemoMaintenanceHostedService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!options.Value.Maintain)
                return;

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                while (!stoppingToken.IsCancellationRequested)
                {
                    await RunOnceAsync(stoppingToken);
                    await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The app is shutting down.
            }
        }

        internal async Task RunOnceAsync(CancellationToken ct)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var services = scope.ServiceProvider;
                var db = services.GetRequiredService<GymDbContext>();
                var gymTime = services.GetRequiredService<GymTimeZone>();
                var now = services.GetRequiredService<IClock>().UtcNow;

                // Move the old data to today FIRST: rows the showcase adds are already dated today, so moving them
                // afterwards would push them into the future.
                var moved = await DemoShowcase.KeepCurrentAsync(db, gymTime.Zone, now, ct);
                var showcase = await DemoShowcase.EnsureAsync(db, services.GetRequiredService<UserManager<ApplicationUser>>(),
                    services.GetRequiredService<IConfiguration>()["DemoData:Password"], gymTime.Zone, now, ct);
                var ips = await db.AuditLogs.Where(a => a.ActorIp != null).ExecuteUpdateAsync(s => s.SetProperty(a => a.ActorIp, (string?)null), ct);

                logger.LogInformation("Demo maintenance: {Showcase} Dates moved {Days} days. Audit IPs cleared: {Ips}.", showcase, moved, ips);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Demo maintenance failed; it runs again in 6 hours.");
            }
        }
    }
}
