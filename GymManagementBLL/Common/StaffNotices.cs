using GymManagementBLL.Abstractions;
using GymManagementDAL.Entities;
using System.Globalization;

namespace GymManagementBLL.Common
{
    /// <summary>The staff notifications the services raise (payload keys are read by the website per type).</summary>
    public static class StaffNotices
    {
        private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
        private static string Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

        public static StaffNotice MemberRegistered(int memberId, string memberName)
            => new(NotificationType.MemberRegistered,
                new Dictionary<string, string?> { ["memberId"] = memberId.ToString(CultureInfo.InvariantCulture), ["memberName"] = memberName },
                $"/dashboard/members/{memberId}");

        public static StaffNotice PaymentRequest(NotificationType type, int requestId, string memberName, string planName, string? planNameAr,
            decimal amount, string method, string? reason = null)
            => new(type,
                new Dictionary<string, string?>
                {
                    ["requestId"] = requestId.ToString(CultureInfo.InvariantCulture),
                    ["memberName"] = memberName,
                    ["planName"] = planName,
                    ["planNameAr"] = planNameAr,
                    ["amount"] = Money(amount),
                    ["method"] = method,
                    ["reason"] = reason,
                },
                "/dashboard/payment-requests");

        public static StaffNotice Booking(NotificationType type, int sessionId, string memberName, string category, string? categoryAr,
            DateTime startUtc)
            => new(type,
                new Dictionary<string, string?>
                {
                    ["sessionId"] = sessionId.ToString(CultureInfo.InvariantCulture),
                    ["memberName"] = memberName,
                    ["category"] = category,
                    ["categoryAr"] = categoryAr,
                    ["start"] = Utc(startUtc),
                },
                $"/dashboard/sessions/{sessionId}");

        public static StaffNotice MembershipExpiringToday(int membershipId, int memberId, string memberName, string planName,
            string? planNameAr, DateTime endUtc)
            => new(NotificationType.MembershipExpiringToday,
                new Dictionary<string, string?>
                {
                    ["membershipId"] = membershipId.ToString(CultureInfo.InvariantCulture),
                    ["memberId"] = memberId.ToString(CultureInfo.InvariantCulture),
                    ["memberName"] = memberName,
                    ["planName"] = planName,
                    ["planNameAr"] = planNameAr,
                    ["end"] = Utc(endUtc),
                },
                $"/dashboard/members/{memberId}");
    }
}
