using GymManagementDAL.Entities;

namespace GymManagementBLL.DTOs.Notifications
{
    /// <param name="Payload">The details as text values (memberName, planName, planNameAr, amount, method, sessionName...).</param>
    /// <param name="Link">The app page it is about (relative), or null.</param>
    /// <param name="Read">Whether the CURRENT staff member has read it.</param>
    public sealed record NotificationResponse(
        int Id,
        NotificationType Type,
        IReadOnlyDictionary<string, string?> Payload,
        string? Link,
        DateTime CreatedAt,
        bool Read);

    public sealed record UnreadCountResponse(int Count);

    public sealed class NotificationQuery
    {
        public bool UnreadOnly { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
