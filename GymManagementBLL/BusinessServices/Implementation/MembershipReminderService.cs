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
    }

    public class MembershipReminderService(
        IUnitOfWork unitOfWork,
        IAppEmailService emails,
        IGymSettingsCache settings,
        MemberRecipients recipients,
        IClock clock,
        ILogger<MembershipReminderService> logger) : IMembershipReminderService
    {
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
