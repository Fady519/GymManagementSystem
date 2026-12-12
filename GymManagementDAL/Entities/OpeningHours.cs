namespace GymManagementDAL.Entities
{
    /// <summary>
    /// The regular opening hours of one day of the week (gym local time). There are always 7 rows,
    /// one per day, created by the PerDayOpeningHours migration. Both times null = closed that day.
    /// Overnight hours (e.g. until 02:00) are not supported: closing is later the same day.
    /// </summary>
    public class OpeningHours : BaseEntity
    {
        public DayOfWeek Day { get; set; }

        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
    }

    /// <summary>
    /// Different hours for a date range (e.g. Ramadan, Eid, a holiday). They take precedence
    /// over the regular OpeningHours on those dates. Both times null = closed on those dates.
    /// </summary>
    public class SpecialHours : BaseEntity
    {
        /// <summary>First day (gym local date).</summary>
        public DateOnly StartDate { get; set; }

        /// <summary>Last day, inclusive (gym local date).</summary>
        public DateOnly EndDate { get; set; }

        public string? LabelEn { get; set; }
        public string? LabelAr { get; set; }

        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
    }
}
