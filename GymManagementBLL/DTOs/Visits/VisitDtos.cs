using GymManagementBLL.Common;
using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Visits
{
    /// <summary>One scan at the reception (allowed or refused, with the reason).</summary>
    public sealed record VisitItem(int Id, DateTime CheckedInAt, DateOnly Day, CheckInResult Result, CheckInDenyReason? DenyReason);

    /// <summary>
    /// A member's visits. Only ALLOWED check-ins count as visits.
    /// VisitsThisMonth = visits in the current calendar month (gym time).
    /// WeekStreak = consecutive weeks (Saturday to Friday, gym time) with at least one visit, counting back from this
    /// week; a week with no visit YET doesn't break the streak until it is over.
    /// Items = all scans (allowed and refused), newest first.
    /// </summary>
    public sealed record VisitsResponse(
        int VisitsThisMonth,
        int WeekStreak,
        int TotalVisits,
        DateTime? LastVisitAt,
        PagedResult<VisitItem> Items);

    public sealed class VisitsQuery
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
