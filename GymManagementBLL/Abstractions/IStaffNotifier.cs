using GymManagementDAL.Entities;

namespace GymManagementBLL.Abstractions
{
    /// <summary>
    /// One staff notification: what happened, its details (all values as text, e.g. amount "450.00") and the app page
    /// it is about. The website turns Type + Payload into a localized sentence.
    /// </summary>
    public sealed record StaffNotice(NotificationType Type, IReadOnlyDictionary<string, string?> Payload, string? Link);

    /// <summary>
    /// Tells the staff (Admin / SuperAdmin) about activity: saves the notification (so it shows in the bell later)
    /// and pushes it live (SignalR) to every staff member who has the app open. Call it AFTER the change was saved.
    /// It never throws: a notification problem must never break the request that caused it.
    /// </summary>
    public interface IStaffNotifier
    {
        Task NotifyAsync(StaffNotice notice, CancellationToken ct = default);

        /// <summary>A live "something changed, refresh" signal that is not saved (e.g. "check-ins" after a scan).</summary>
        Task SignalAsync(string topic, CancellationToken ct = default);
    }
}
