using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using System.Security.Claims;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// The audit log's "who": account id, name and email from the access token, and the client IP of the connection
    /// (UseForwardedHeaders replaces it with the real client IP when ReverseProxy:TrustForwardedHeaders is on).
    /// </summary>
    public sealed class HttpAuditActorAccessor(IHttpContextAccessor accessor) : IAuditActorAccessor
    {
        public AuditActor? Current
        {
            get
            {
                var context = accessor.HttpContext;
                if (context is null)
                    return null;

                var ip = context.Connection.RemoteIpAddress;
                var ipText = ip is null ? null : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();

                var user = context.User;
                if (user.Identity?.IsAuthenticated != true || !int.TryParse(user.FindFirstValue(AppClaims.UserId), out var userId))
                    return AuditActor.System with { Ip = ipText };

                return new AuditActor(userId,
                    user.FindFirstValue(AppClaims.Name) ?? user.FindFirstValue(AppClaims.Email) ?? $"User #{userId}",
                    user.FindFirstValue(AppClaims.Email),
                    ipText);
            }
        }
    }
}
