using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>
    /// "Your membership ends in N days" emails. Run once a day by a background job (and safe to run more often):
    /// each membership gets at most ONE reminder, because the time it was sent is stored (ExpiryReminderSentAt).
    /// </summary>
    public interface IMembershipReminderService
    {
        /// <returns>How many reminders were sent.</returns>
        Task<int> SendDueRemindersAsync(CancellationToken ct = default);

        /// <summary>
        /// Tells the staff (bell + live) about every membership that ends TODAY in the gym's time zone. Safe to run
        /// several times a day: a membership is announced once per day.
        /// </summary>
        /// <returns>How many notifications were raised.</returns>
        Task<int> NotifyStaffOfMembershipsEndingTodayAsync(CancellationToken ct = default);
    }

    public class MembershipReminderService(
        IUnitOfWork unitOfWork,
        IAppEmailService emails,
        IGymSettingsCache settings,
        MemberRecipients recipients,
        IClock clock,
        ILogger<MembershipReminderService> logger,
        GymTimeZone gymTime,
        IStaffNotifier staff) : IMembershipReminderService
    {
        public async Task<int> NotifyStaffOfMembershipsEndingTodayAsync(CancellationToken ct = default)
        {
            var now = clock.UtcNow;
            var today = gymTime.LocalDate(now);
            var dayStart = gymTime.StartOfDayUtc(today);
            var dayEnd = gymTime.StartOfDayUtc(today.AddDays(1));

            // Ends today and nothing continues after it (the member hasn't renewed).
            var ending = await unitOfWork.GetRepository<Membership>().Query()
                .Where(m => m.Status != MembershipStatus.Cancelled && m.EndDate >= dayStart && m.EndDate < dayEnd
                            && !m.Member.IsDeleted
                            && !m.Member.Memberships.Any(o => o.Id != m.Id && o.Status != MembershipStatus.Cancelled && o.EndDate > m.EndDate))
                .Select(m => new { m.Id, m.MemberId, MemberName = m.Member.Name, m.PlanName, m.PlanNameAr, m.EndDate })
                .ToListAsync(ct);
            if (ending.Count == 0)
                return 0;

            // Already announced today (the job may run again after a restart)?
            var announced = (await unitOfWork.GetRepository<Notification>().Query()
                    .Where(n => n.Type == NotificationType.MembershipExpiringToday && n.CreatedAt >= dayStart)
                    .Select(n => n.Payload)
                    .ToListAsync(ct))
                .Select(p => NotificationService.ParsePayload(p).GetValueOrDefault("membershipId"))
                .ToHashSet();

            var raised = 0;
            foreach (var m in ending.Where(m => !announced.Contains(m.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))))
            {
                await staff.NotifyAsync(StaffNotices.MembershipExpiringToday(m.Id, m.MemberId, m.MemberName, m.PlanName, m.PlanNameAr, m.EndDate), ct);
                raised++;
            }
            return raised;
        }

        public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
        {
            var days = (await settings.GetAsync(ct)).Rules.ExpiryReminderDays;
            if (days <= 0)
                return 0; // reminders are switched off in the settings

            var now = clock.UtcNow;
            var limit = now.AddDays(days);
            var memberships = unitOfWork.GetRepository<Membership>().Query(asTracking: true);

            // Running memberships that end within the window and haven't been reminded yet.
            // Skipped: members who already renewed (another membership continues after this one).
            var due = await memberships
                .Where(m => m.Status != MembershipStatus.Cancelled
                            && m.EndDate > now && m.EndDate <= limit
                            && m.ExpiryReminderSentAt == null
                            && !m.Member.IsDeleted
                            && !m.Member.Memberships.Any(o => o.Id != m.Id && o.Status != MembershipStatus.Cancelled && o.EndDate > m.EndDate))
                .OrderBy(m => m.EndDate)
                .ToListAsync(ct);

            if (due.Count == 0)
                return 0;

            var people = await recipients.GetAsync(due.Select(m => m.MemberId), ct);
            var sent = 0;

            foreach (var membership in due)
            {
                if (!people.TryGetValue(membership.MemberId, out var recipient))
                    continue;

                var daysLeft = Math.Max(1, (int)Math.Ceiling((membership.EndDate - now).TotalDays));
                bool ok;
                try
                {
                    ok = await emails.SendExpiryReminderAsync(recipient, membership.PlanName, membership.PlanNameAr, membership.EndDate, daysLeft, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Expiry reminder for membership {MembershipId} failed", membership.Id);
                    ok = false;
                }

                // Only a sent email counts: when the mail server is down (or Smtp:Enabled = false) the
                // membership is tried again the next day, still at most one email ever.
                if (ok)
                {
                    membership.ExpiryReminderSentAt = now;
                    sent++;
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            logger.LogInformation("Expiry reminders: {Sent} sent of {Due} due", sent, due.Count);
            return sent;
        }
    }
}
