using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.Common;
using System.ComponentModel.DataAnnotations;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>"Reminders" config section.</summary>
    public sealed class ReminderOptions
    {
        public const string SectionName = "Reminders";

        /// <summary>false = the daily job doesn't run (the integration tests call the service directly).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>The hour of the day (gym local time) when the reminders go out.</summary>
        [Range(0, 23)]
        public int RunAtHour { get; set; } = 9;
    }

    /// <summary>
    /// Sends the membership expiry reminders once a day at Reminders:RunAtHour (gym time), plus once shortly
    /// after the app starts (a host that sleeps when idle may miss the exact hour). The work itself is idempotent
    /// (one reminder per membership, stored in the database), so running it again never sends duplicates.
    /// </summary>
    public sealed class MembershipReminderHostedService(
        IServiceScopeFactory scopeFactory,
        GymTimeZone gymTime,
        Microsoft.Extensions.Options.IOptions<ReminderOptions> options,
        ILogger<MembershipReminderHostedService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!options.Value.Enabled)
                return;

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    await RunOnceAsync(stoppingToken);
                    await Task.Delay(UntilNextRun(DateTime.UtcNow), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The app is shutting down.
            }
        }

        private async Task RunOnceAsync(CancellationToken ct)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var reminders = scope.ServiceProvider.GetRequiredService<IMembershipReminderService>();
                await reminders.SendDueRemindersAsync(ct);
                await reminders.NotifyStaffOfMembershipsEndingTodayAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never crash the app because of reminders; try again tomorrow.
                logger.LogError(ex, "The membership reminder job failed");
            }
        }

        /// <summary>Time until the next RunAtHour:00 in the gym's time zone (handles summer time via TimeZoneInfo).</summary>
        private TimeSpan UntilNextRun(DateTime utcNow)
        {
            var today = gymTime.LocalDate(utcNow);
            var next = gymTime.StartOfDayUtc(today).AddHours(options.Value.RunAtHour);
            if (next <= utcNow)
                next = gymTime.StartOfDayUtc(today.AddDays(1)).AddHours(options.Value.RunAtHour);
            return next - utcNow;
        }
    }
}
