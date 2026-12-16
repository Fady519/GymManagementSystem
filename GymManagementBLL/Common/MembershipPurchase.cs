using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Buys a plan for a member from a self-service request or an online payment. Same rule as the reception:
    /// ONE membership at a time. A new membership can only start when the member has nothing running, i.e. no
    /// membership that is active, frozen or upcoming (not cancelled and not ended yet). It then starts at Timing.Start
    /// (now, or the requested later start day; see MembershipStart).
    /// It only ADDS the entities; the caller saves everything in one SaveChanges (one transaction).
    /// </summary>
    public static class MembershipPurchase
    {
        /// <param name="CanBuy">False while a membership is still running (active, frozen or upcoming).</param>
        /// <param name="CurrentEndsAt">When the running membership ends (UTC), or null when nothing is running.</param>
        /// <param name="CurrentStartsAt">When the running membership started / starts (UTC), or null.</param>
        public sealed record Timing(DateTime Start, PaymentType Type, bool CanBuy, DateTime? CurrentEndsAt,
            DateTime? CurrentStartsAt = null, string? CurrentPlanName = null, string? CurrentPlanNameAr = null);

        public static async Task<Timing> TimingAsync(IUnitOfWork unitOfWork, int memberId, DateTime now, CancellationToken ct)
        {
            var memberships = unitOfWork.GetRepository<Membership>().Query()
                .Where(m => m.MemberId == memberId && m.Status != MembershipStatus.Cancelled);

            // "Running" = not cancelled and not ended yet: active, frozen or waiting to start.
            var current = await memberships
                .Where(m => m.EndDate > now)
                .OrderByDescending(m => m.EndDate)
                .Select(m => new { m.StartDate, m.EndDate, m.PlanName, m.PlanNameAr })
                .FirstOrDefaultAsync(ct);
            var currentEnd = current?.EndDate;

            // A member who had a membership before buys a "renewal"; a first-timer a "purchase".
            var type = currentEnd is not null || await memberships.AnyAsync(ct) ? PaymentType.Renewal : PaymentType.Purchase;

            return new Timing(now, type, CanBuy: currentEnd is null, currentEnd, current?.StartDate, current?.PlanName, current?.PlanNameAr);
        }

        /// <summary>Adds the membership (with a snapshot of the plan) starting now, and its payment. Not saved yet.</summary>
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
