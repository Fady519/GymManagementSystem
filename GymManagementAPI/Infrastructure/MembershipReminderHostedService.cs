using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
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

        /// <summary>SQL Server application lock held while a run is in progress (one runner across all instances).</summary>
        internal const string LockResource = "gym:reminders";

        /// <summary>
        /// One run. With several API instances each one has this job, so the run holds a SQL Server application lock
        /// (sp_getapplock, session owned, on its own connection, no waiting): the instance that gets it does the work,
        /// the others skip this run. Within one instance runs are already sequential (one loop, awaited).
        /// Returns false when another instance was running it (or it failed).
        /// </summary>
        internal async Task<bool> RunOnceAsync(CancellationToken ct)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var connectionString = scope.ServiceProvider.GetRequiredService<GymDbContext>().Database.GetConnectionString();

                await using var lockConnection = new SqlConnection(connectionString);
                await lockConnection.OpenAsync(ct);
                if (!await TryGetAppLockAsync(lockConnection, ct))
                {
                    logger.LogInformation("Membership reminders skipped: another instance is sending them");
                    return false;
                }

                try
                {
                    var reminders = scope.ServiceProvider.GetRequiredService<IMembershipReminderService>();
                    await reminders.SendDueRemindersAsync(ct);
                    await reminders.NotifyStaffOfMembershipsEndingTodayAsync(ct);
                    return true;
                }
                finally
                {
                    // Released explicitly: a pooled connection keeps its session (and a session lock) after Close.
                    await ReleaseAppLockAsync(lockConnection);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never crash the app because of reminders; try again tomorrow.
                logger.LogError(ex, "The membership reminder job failed");
                return false;
            }
        }

        private static async Task<bool> TryGetAppLockAsync(SqlConnection connection, CancellationToken ct)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0;
                SELECT @result;
                """;
            command.Parameters.AddWithValue("@resource", LockResource);
            // 0 = granted, 1 = granted after waiting; negative = not granted (another session holds it).
            return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) >= 0;
        }

        private static async Task ReleaseAppLockAsync(SqlConnection connection)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';";
            command.Parameters.AddWithValue("@resource", LockResource);
            await command.ExecuteNonQueryAsync(CancellationToken.None);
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
