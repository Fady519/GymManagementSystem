using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Visits;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>A member's visit history (check-ins) with this month's count and the week streak.</summary>
    public interface IVisitService
    {
        Task<Result<VisitsResponse>> GetAsync(int memberId, VisitsQuery query, CancellationToken ct = default);
    }

    public class VisitService(IUnitOfWork unitOfWork, GymTimeZone gymTime, IClock clock) : IVisitService
    {
        /// <summary>The gym week starts on Saturday (like the class calendar).</summary>
        private const DayOfWeek WeekStart = DayOfWeek.Saturday;

        public async Task<Result<VisitsResponse>> GetAsync(int memberId, VisitsQuery query, CancellationToken ct = default)
        {
            // History stays readable for a deleted member (same rule as payments and bookings).
            if (!await unitOfWork.GetRepository<Member>().Query().IgnoreQueryFilters().AnyAsync(m => m.Id == memberId, ct))
                return MemberErrors.NotFound(memberId);

            var checkIns = unitOfWork.GetRepository<CheckIn>().Query().IgnoreQueryFilters().Where(c => c.MemberId == memberId);

            // One allowed check-in per day exists at most, so the distinct days are small (a few hundred a year).
            var visitDays = await checkIns
                .Where(c => c.Result == CheckInResult.Allowed)
                .Select(c => c.Day)
                .Distinct()
                .ToListAsync(ct);

            var lastVisit = await checkIns
                .Where(c => c.Result == CheckInResult.Allowed)
                .MaxAsync(c => (DateTime?)c.CheckedInAt, ct);

            var today = gymTime.LocalDate(clock.UtcNow);
            var monthStart = new DateOnly(today.Year, today.Month, 1);

            var page = await checkIns
                .OrderByDescending(c => c.CheckedInAt).ThenByDescending(c => c.Id)
                .Select(c => new VisitItem(c.Id, c.CheckedInAt, c.Day, c.Result, c.DenyReason))
                .ToPagedResultAsync(query.Page, query.PageSize, ct);

            return new VisitsResponse(
                visitDays.Count(d => d >= monthStart && d <= today),
                WeekStreak(visitDays, today),
                visitDays.Count,
                lastVisit,
                page);
        }

        /// <summary>
        /// Consecutive weeks with at least one visit, counting back from the current week. The current week
        /// only counts when it already has a visit; without one the streak continues from last week (the week isn't over yet).
        /// </summary>
        public static int WeekStreak(IEnumerable<DateOnly> visitDays, DateOnly today)
        {
            var weeks = visitDays.Select(StartOfWeek).ToHashSet();
            var week = StartOfWeek(today);

            if (!weeks.Contains(week))
                week = week.AddDays(-7);

            var streak = 0;
            while (weeks.Contains(week))
            {
                streak++;
                week = week.AddDays(-7);
            }
            return streak;
        }

        private static DateOnly StartOfWeek(DateOnly day)
            => day.AddDays(-(((int)day.DayOfWeek - (int)WeekStart + 7) % 7));
    }
}
