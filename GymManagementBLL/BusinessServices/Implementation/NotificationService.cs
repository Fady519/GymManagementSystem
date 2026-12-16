using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Notifications;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public interface INotificationService
    {
        Task<PagedResult<NotificationResponse>> GetAllAsync(int userId, NotificationQuery query, CancellationToken ct = default);
        Task<UnreadCountResponse> GetUnreadCountAsync(int userId, CancellationToken ct = default);
        Task<Result> MarkReadAsync(int userId, int id, CancellationToken ct = default);
        Task MarkAllReadAsync(int userId, CancellationToken ct = default);
    }

    /// <summary>The staff bell: the latest notifications with this staff member's read state.</summary>
    public sealed class NotificationService(IUnitOfWork unitOfWork, IClock clock) : INotificationService
    {
        /// <summary>Older notifications don't count as unread (and "mark all read" stays small).</summary>
        public const int UnreadWindowDays = 30;

        private IQueryable<Notification> Notifications(bool asTracking = false)
            => unitOfWork.GetRepository<Notification>().Query(asTracking);

        public async Task<PagedResult<NotificationResponse>> GetAllAsync(int userId, NotificationQuery query, CancellationToken ct = default)
        {
            var notifications = Notifications();
            if (query.UnreadOnly)
            {
                var since = clock.UtcNow.AddDays(-UnreadWindowDays);
                notifications = notifications.Where(n => n.CreatedAt >= since && !n.Reads.Any(r => r.UserId == userId));
            }

            var page = await notifications
                .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                .Select(n => new
                {
                    n.Id,
                    n.Type,
                    n.Payload,
                    n.Link,
                    n.CreatedAt,
                    Read = n.Reads.Any(r => r.UserId == userId),
                })
                .ToPagedResultAsync(query.Page, query.PageSize, ct);

            var items = page.Items
                .Select(n => new NotificationResponse(n.Id, n.Type, ParsePayload(n.Payload), n.Link, n.CreatedAt, n.Read))
                .ToList();
            return new PagedResult<NotificationResponse>(items, page.Page, page.PageSize, page.TotalCount);
        }

        public async Task<UnreadCountResponse> GetUnreadCountAsync(int userId, CancellationToken ct = default)
        {
            var since = clock.UtcNow.AddDays(-UnreadWindowDays);
            var count = await Notifications().CountAsync(n => n.CreatedAt >= since && !n.Reads.Any(r => r.UserId == userId), ct);
            return new UnreadCountResponse(count);
        }

        public async Task<Result> MarkReadAsync(int userId, int id, CancellationToken ct = default)
        {
            var notification = await Notifications(asTracking: true)
                .Include(n => n.Reads.Where(r => r.UserId == userId))
                .FirstOrDefaultAsync(n => n.Id == id, ct);
            if (notification is null)
                return Error.NotFound("Notification.NotFound", $"Notification {id} was not found.");

            if (notification.Reads.Count == 0)
            {
                notification.Reads.Add(new NotificationRead { UserId = userId, ReadAt = clock.UtcNow });
                await unitOfWork.SaveChangesAsync(ct);
            }
            return Result.Success();
        }

        public async Task MarkAllReadAsync(int userId, CancellationToken ct = default)
        {
            var now = clock.UtcNow;
            var since = now.AddDays(-UnreadWindowDays);
            var unread = await Notifications(asTracking: true)
                .Where(n => n.CreatedAt >= since && !n.Reads.Any(r => r.UserId == userId))
                .ToListAsync(ct);

            foreach (var notification in unread)
                notification.Reads.Add(new NotificationRead { UserId = userId, ReadAt = now });

            if (unread.Count > 0)
                await unitOfWork.SaveChangesAsync(ct);
        }

        public static IReadOnlyDictionary<string, string?> ParsePayload(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? new Dictionary<string, string?>();
            }
            catch (JsonException)
            {
                return new Dictionary<string, string?>();
            }
        }
    }
}
