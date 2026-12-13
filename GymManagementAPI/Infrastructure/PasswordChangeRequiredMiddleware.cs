using GymManagementBLL.Common;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// Enforces "change your temporary password first" on the server, not only in the web app.
    /// A token with the <see cref="AppClaims.MustChangePassword"/> claim may only call the few endpoints
    /// needed to choose a new password; everything else answers 403 with the code "Auth.PasswordChangeRequired".
    /// Anonymous endpoints (the public website, login, refresh...) are not affected.
    /// </summary>
    internal sealed class PasswordChangeRequiredMiddleware(RequestDelegate next)
    {
        /// <summary>What the /account page needs to let the user pick a new password.</summary>
        private static readonly (string Method, string Path)[] Allowed =
        [
            (HttpMethods.Get, "/api/auth/me"),
            (HttpMethods.Post, "/api/auth/change-password"),
            (HttpMethods.Post, "/api/auth/logout"),
            (HttpMethods.Post, "/api/auth/refresh"),
            (HttpMethods.Get, "/api/account"),
        ];

        public async Task InvokeAsync(HttpContext context, IProblemDetailsService problemDetails)
        {
            if (MustChangePassword(context) && !IsAllowed(context))
            {
                var error = AuthErrors.PasswordChangeRequired;
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await problemDetails.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Forbidden",
                        Detail = error.Message,
                        Extensions = { ["code"] = error.Code },
                    },
                });
                return;
            }

            await next(context);
        }

        private static bool MustChangePassword(HttpContext context)
            => context.User.Identity?.IsAuthenticated == true
               && context.User.HasClaim(AppClaims.MustChangePassword, "true");

        private static bool IsAllowed(HttpContext context)
        {
            // Public endpoints stay public (they don't depend on who is logged in).
            if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
                return true;

            var path = context.Request.Path;
            return Allowed.Any(a => HttpMethods.Equals(a.Method, context.Request.Method)
                                    && path.Equals(a.Path, StringComparison.OrdinalIgnoreCase));
        }
    }
}
