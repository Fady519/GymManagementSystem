using GymManagementDAL.Entities.Identity;

namespace GymManagementDAL.Entities
{
    /// <summary>What happened (the website shows a localized sentence for each type).</summary>
    public enum NotificationType
    {
        MemberRegistered = 0,
        PaymentRequestCreated = 1,
        OnlinePaymentSucceeded = 2,
        OnlinePaymentFailed = 3,
        PaymentRequestCancelled = 4,
        BookingCreated = 5,
        BookingCancelled = 6,
        MembershipExpiringToday = 7
    }

    /// <summary>
    /// Something staff (Admin / SuperAdmin) should know about, e.g. "a member sent an InstaPay payment request".
    /// Sent live over SignalR to the staff who have the app open, and kept here so missed ones show in the bell later.
    /// Read state is per staff member (<see cref="NotificationRead"/>).
    /// </summary>
    public class Notification : BaseEntity
    {
        public NotificationType Type { get; set; }

        /// <summary>Small JSON object with the details (member name, plan, amount...). Shown by the website per type.</summary>
        public string Payload { get; set; } = "{}";

        /// <summary>The app page to open (relative, e.g. /dashboard/payment-requests?id=12), or null.</summary>
        public string? Link { get; set; }

        public ICollection<NotificationRead> Reads { get; set; } = new List<NotificationRead>();
    }

    /// <summary>"This staff member has read this notification" (no row = unread).</summary>
    public class NotificationRead
    {
        public int NotificationId { get; set; }
        public Notification Notification { get; set; } = null!;

        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        /// <summary>UTC.</summary>
        public DateTime ReadAt { get; set; }
    }
}
