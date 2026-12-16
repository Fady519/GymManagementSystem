using GymManagementBLL.Errors;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// When a new membership starts. Today (or no date) = right now, as always; a later gym-local date = 00:00 gym time
    /// of that day. Allowed: today .. today + MaxStartDelayDays (a gym rule in the settings). The end is always
    /// start + the plan's days, computed on the server.
    /// </summary>
    public static class MembershipStart
    {
        /// <summary>Checks a requested start date (gym-local) against today and the rule.</summary>
        public static Result Validate(DateOnly? requested, DateTime nowUtc, GymTimeZone gymTime, int maxDelayDays)
        {
            if (requested is null)
                return Result.Success();

            var today = gymTime.LocalDate(nowUtc);
            if (requested.Value < today)
                return MembershipErrors.StartDateInPast;
            if (requested.Value > today.AddDays(maxDelayDays))
                return MembershipErrors.StartDateTooLate(maxDelayDays);
            return Result.Success();
        }

        /// <summary>
        /// The start instant for a (validated, or approved later) requested date: now when the date is today, empty or
        /// already past (e.g. a payment request approved after its date), otherwise the start of that gym-local day.
        /// </summary>
        public static DateTime Resolve(DateOnly? requested, DateTime nowUtc, GymTimeZone gymTime)
            => requested is { } day && day > gymTime.LocalDate(nowUtc) ? gymTime.StartOfDayUtc(day) : nowUtc;

        /// <summary>The gym-local date a membership would start if created now.</summary>
        public static DateOnly StartsOn(DateOnly? requested, DateTime nowUtc, GymTimeZone gymTime)
        {
            var today = gymTime.LocalDate(nowUtc);
            return requested is { } day && day > today ? day : today;
        }
    }
}
