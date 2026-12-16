using GymManagementBLL.Options;
using Microsoft.Extensions.Options;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Converts between UTC (what the database stores) and the gym's local time (what people mean
    /// by "today" or "this month"). Egypt has summer time, so the offset is not always +2:
    /// TimeZoneInfo knows the rules for every date.
    /// </summary>
    public sealed class GymTimeZone
    {
        public GymTimeZone(IOptions<GymOptions> options)
        {
            Zone = Find(options.Value.TimeZoneId)
                ?? throw new InvalidOperationException("Unknown time zone '" + options.Value.TimeZoneId + "' (Gym:TimeZoneId).");

            // SQL Server's AT TIME ZONE only understands Windows names (e.g. "Egypt Standard Time").
            SqlServerZoneId = Zone.HasIanaId && TimeZoneInfo.TryConvertIanaIdToWindowsId(Zone.Id, out var windowsId)
                ? windowsId
                : Zone.Id;
        }

        public TimeZoneInfo Zone { get; }

        /// <summary>The same zone with its Windows name, for SQL Server's AT TIME ZONE.</summary>
        public string SqlServerZoneId { get; }

        public DateTime ToLocal(DateTime utc)
            => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

        /// <summary>The gym's calendar date at this UTC moment.</summary>
        public DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

        /// <summary>The UTC moment when this local day starts (00:00 in the gym).</summary>
        public DateTime StartOfDayUtc(DateOnly day)
            => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Zone);

        /// <summary>
        /// Start of the UTC quarter-hour buckets used by grouped SQL queries: <c>DATEDIFF(minute, BucketEpoch, x) / 15</c>.
        /// Grouping by UTC quarter hours in SQL and converting each bucket to the gym's date here gives exactly the same days
        /// as SQL Server's AT TIME ZONE (every real time-zone offset and summer-time switch is a whole quarter hour), but is
        /// many times cheaper: AT TIME ZONE runs per row and costs a lot of CPU under load.
        /// </summary>
        public static readonly DateTime BucketEpoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public const int BucketMinutes = 15;

        /// <summary>The gym's calendar date of a UTC quarter-hour bucket (see <see cref="BucketEpoch"/>).</summary>
        public DateOnly LocalDateOfBucket(int bucket) => LocalDate(BucketEpoch.AddMinutes((double)bucket * BucketMinutes));

        /// <summary>Used at startup to check the setting (accepts IANA or Windows ids).</summary>
        public static TimeZoneInfo? Find(string id)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return null;
            }
        }
    }
}
