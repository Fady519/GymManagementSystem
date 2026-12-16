using GymManagementAPI.Infrastructure;
using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Text.Json;

namespace GymManagementAPI.Hubs
{
    /// <summary>
    /// Live notifications for staff. Only Admin / SuperAdmin can connect (anyone else gets 401/403 on connect).
    /// The browser connects straight to the API host (Vercel's rewrites can't carry WebSockets) with the access token
    /// in the query string (?access_token=..., read only for /hubs paths); long polling is the automatic fallback.
    /// Server → client messages:
    ///   "notification" { id, type, payload, link, createdAt }   (also saved: GET /api/notifications)
    ///   "refresh"      { topic }                                (live counters, e.g. "check-ins"; not saved)
    /// </summary>
    [Authorize(Policy = AppPolicies.AdminAccess)]
    public sealed class NotificationsHub : Hub
    {
        public const string Path = "/hubs/notifications";
        public const string StaffGroup = "staff";

        public override async Task OnConnectedAsync()
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
            await base.OnConnectedAsync();
        }
    }

    /// <summary>Saves a staff notification (own DbContext scope, after the caller's commit) and pushes it to the staff group.</summary>
    public sealed class StaffNotifier(
        IServiceScopeFactory scopes,
        IHubContext<NotificationsHub> hub,
        ILogger<StaffNotifier> logger) : IStaffNotifier
    {
        public async Task NotifyAsync(StaffNotice notice, CancellationToken ct = default)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();

                var notification = new Notification
                {
                    Type = notice.Type,
                    Payload = JsonSerializer.Serialize(notice.Payload),
                    Link = notice.Link,
                };
                db.Notifications.Add(notification);
                await db.SaveChangesAsync(ct);

                await hub.Clients.Group(NotificationsHub.StaffGroup).SendAsync("notification", new
                {
                    id = notification.Id,
                    type = notification.Type.ToString(),
                    payload = NotificationService.ParsePayload(notification.Payload),
                    link = notification.Link,
                    createdAt = notification.CreatedAt,
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not save or send the staff notification {Type}", notice.Type);
            }
        }

        public async Task SignalAsync(string topic, CancellationToken ct = default)
        {
            try
            {
                await hub.Clients.Group(NotificationsHub.StaffGroup).SendAsync("refresh", new { topic }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not send the live refresh signal {Topic}", topic);
            }
        }
    }
}
