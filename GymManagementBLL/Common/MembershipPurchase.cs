using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Buys a plan for a member when the server decides between "new" and "renewal" by itself
    /// (self-service requests and online payments): same rules as the reception's buy / renew.
    /// - no running membership  => a new one starting now;
    /// - a running one           => a renewal that starts when it ends (only one renewal can wait).
    /// It only ADDS the entities; the caller saves everything in one SaveChanges (one transaction).
    /// </summary>
    public static class MembershipPurchase
    {
        public sealed record Timing(DateTime Start, PaymentType Type, bool CanQueue);

        /// <summary>When a membership bought now would start, and whether one can be bought at all.</summary>
        public static async Task<Timing> TimingAsync(IUnitOfWork unitOfWork, int memberId, DateTime now, CancellationToken ct)
        {
            var memberships = unitOfWork.GetRepository<Membership>().Query()
                .Where(m => m.MemberId == memberId && m.Status != MembershipStatus.Cancelled);

            var running = await memberships
                .Where(m => m.EndDate > now)
                .Select(m => new { m.StartDate, m.EndDate })
                .ToListAsync(ct);

            var hadAny = running.Count > 0 || await memberships.AnyAsync(ct);
            var type = hadAny ? PaymentType.Renewal : PaymentType.Purchase;

            if (running.Count == 0)
                return new Timing(now, type, CanQueue: true);

            // A renewal is already waiting to start: a second one can't be queued.
            if (running.Any(m => m.StartDate > now))
                return new Timing(running.Max(m => m.EndDate), type, CanQueue: false);

            return new Timing(running.Max(m => m.EndDate), type, CanQueue: true);
        }

        /// <summary>Adds the membership (with a snapshot of the plan) and its payment. Not saved yet.</summary>
        public static Membership Add(IUnitOfWork unitOfWork, int memberId, Plan plan, Timing when,
            decimal amount, PaymentMethod method, string? reference, string? notes, int? receivedByUserId, DateTime now)
        {
            var membership = new Membership
            {
                MemberId = memberId,
                PlanId = plan.Id,
                StartDate = when.Start,
                EndDate = when.Start.AddDays(plan.DurationDays),
                Status = MembershipStatus.Active,
                PlanName = plan.Name,
                PlanNameAr = plan.NameAr,
                PricePaid = amount,
                DurationDays = plan.DurationDays,
            };

            membership.Payments.Add(new Payment
            {
                Amount = amount,
                Method = method,
                Type = when.Type,
                PaidAt = now,
                ReceivedByUserId = receivedByUserId,
                Notes = notes,
                Reference = reference,
            });

            unitOfWork.GetRepository<Membership>().Add(membership);
            return membership;
        }
    }
}
