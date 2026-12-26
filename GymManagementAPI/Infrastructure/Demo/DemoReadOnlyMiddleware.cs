using GymManagementAPI.Hubs;
using GymManagementBLL.Common;
using GymManagementDAL.Data.SeedData;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GymManagementAPI.Infrastructure.Demo
{
    /// <summary>
    /// The public demo is for looking, not changing (DemoMode:Enabled). Enforced here, on the server, so it can't
    /// be bypassed by calling the API directly:
    /// - a demo login (@demo.gym) may read everything, but every POST / PUT / PATCH / DELETE answers 403
    ///   "Demo.ReadOnly", except signing in and out;
    /// - an anonymous visitor may only sign in (no registration, no password-reset emails);
    /// - any other account (the site's real owner) is not affected.
    /// </summary>
    internal sealed class DemoReadOnlyMiddleware(RequestDelegate next, IOptions<DemoModeOptions> options)
    {
        public const string ErrorCode = "Demo.ReadOnly";

        /// <summary>Signing in and out, for everyone.</summary>
        private static readonly string[] Allowed = ["/api/auth/login", "/api/auth/refresh", "/api/auth/logout"];

        public async Task InvokeAsync(HttpContext context, IProblemDetailsService problemDetails)
        {
            if (!options.Value.Enabled || IsAllowed(context))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await problemDetails.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Forbidden",
                    Detail = "This is a read-only demo: you can open every page, but changes aren't saved.",
                    Extensions = { ["code"] = ErrorCode },
                },
            });
        }

        private static bool IsAllowed(HttpContext context)
        {
            var method = context.Request.Method;
            if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
                return true;

            var path = context.Request.Path;
            // Live notifications: SignalR's connection handshake is a POST; it changes nothing.
            if (path.StartsWithSegments(NotificationsHub.Path, StringComparison.OrdinalIgnoreCase))
                return true;
            if (Allowed.Any(a => path.Equals(a, StringComparison.OrdinalIgnoreCase)))
                return true;

            // Signed in with a real (non-demo) account: the site's owner keeps full access.
            var user = context.User;
            return user.Identity?.IsAuthenticated == true
                   && !DemoShowcase.IsDemoEmail(user.FindFirst(AppClaims.Email)?.Value);
        }
    }
}
