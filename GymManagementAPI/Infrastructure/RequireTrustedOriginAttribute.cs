using GymManagementBLL.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// CSRF defence for the endpoints that act on the refresh cookie (refresh, logout), on top of SameSite=Lax.
    /// Browsers always send Origin (or Sec-Fetch-Site) with a POST: a request coming from another website is
    /// refused with 403. Requests without these headers (curl, mobile apps, server-to-server) are not browsers
    /// riding on a victim's cookie, so they are allowed.
    /// Trusted origins: Email:FrontendBaseUrl plus Security:AllowedOrigins (comma separated).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public sealed class RequireTrustedOriginAttribute : Attribute, IAsyncResourceFilter
    {
        public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
        {
            var request = context.HttpContext.Request;

            if (request.Headers.TryGetValue("Sec-Fetch-Site", out var site) &&
                string.Equals(site.ToString(), "cross-site", StringComparison.OrdinalIgnoreCase))
            {
                context.Result = Forbidden(context.HttpContext);
                return;
            }

            var origin = request.Headers.Origin.ToString();
            if (origin.Length > 0 && !IsTrusted(origin, context.HttpContext))
            {
                context.Result = Forbidden(context.HttpContext);
                return;
            }

            await next();
        }

        private static bool IsTrusted(string origin, HttpContext http)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
                return false;

            // Same host as the API itself (e.g. Swagger, or the API and the site on one domain).
            if (string.Equals(originUri.Authority, http.Request.Host.Value, StringComparison.OrdinalIgnoreCase))
                return true;

            return TrustedOrigins.IsTrusted(origin, http.RequestServices);
        }

        private static ObjectResult Forbidden(HttpContext http)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = "This request must come from the gym's website.",
                Instance = $"{http.Request.Method} {http.Request.Path}",
                Extensions = { ["code"] = "Auth.UntrustedOrigin" },
            };
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
        }
    }

    /// <summary>The website origins the API trusts: Email:FrontendBaseUrl plus Security:AllowedOrigins (comma separated).</summary>
    public static class TrustedOrigins
    {
        public static bool IsTrusted(string origin, IServiceProvider services)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
                return false;

            var trusted = new List<string>();
            var frontend = services.GetRequiredService<IOptions<EmailOptions>>().Value.FrontendBaseUrl;
            if (!string.IsNullOrWhiteSpace(frontend))
                trusted.Add(frontend);

            var extra = services.GetRequiredService<IConfiguration>()["Security:AllowedOrigins"];
            if (!string.IsNullOrWhiteSpace(extra))
                trusted.AddRange(extra.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

            return trusted.Any(t => Uri.TryCreate(t, UriKind.Absolute, out var uri)
                && string.Equals(uri.Scheme, originUri.Scheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(uri.Authority, originUri.Authority, StringComparison.OrdinalIgnoreCase));
        }
    }
}
