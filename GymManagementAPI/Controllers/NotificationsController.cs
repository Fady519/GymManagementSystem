using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// The staff bell: notifications about member activity (sign-ups, payment requests, online payments, bookings,
    /// memberships ending today), newest first, with the current staff member's read state. They also arrive live
    /// over SignalR at /hubs/notifications.
    /// </summary>
    [Route("api/notifications")]
    [Authorize(Policy = AppPolicies.AdminAccess)]
    public sealed class NotificationsController(INotificationService notifications) : ApiControllerBase
    {
        [HttpGet]
        [ProducesResponseType<PagedResult<NotificationResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<PagedResult<NotificationResponse>>> GetAll([FromQuery] NotificationQuery query, CancellationToken ct)
            => Ok(await notifications.GetAllAsync(CurrentUserId, query, ct));

        /// <summary>Unread notifications of the last 30 days (the bell's badge).</summary>
        [HttpGet("unread-count")]
        [ProducesResponseType<UnreadCountResponse>(StatusCodes.Status200OK)]
        public async Task<ActionResult<UnreadCountResponse>> GetUnreadCount(CancellationToken ct)
            => Ok(await notifications.GetUnreadCountAsync(CurrentUserId, ct));

        [HttpPost("{id:int}/read")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
        {
            var result = await notifications.MarkReadAsync(CurrentUserId, id, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }

        [HttpPost("read-all")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> MarkAllRead(CancellationToken ct)
        {
            await notifications.MarkAllReadAsync(CurrentUserId, ct);
            return NoContent();
        }
    }
}
