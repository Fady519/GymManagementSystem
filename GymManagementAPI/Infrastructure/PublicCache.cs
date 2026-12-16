using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.OutputCaching;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// Server-side cache of the anonymous, public GET endpoints (landing page data: gym info, plans, coaches,
    /// programs, schedule, stats).
    /// <list type="bullet">
    /// <item>Only anonymous requests are cached (a request with a token, e.g. the admin's plans list, always runs);
    /// only 200 responses without cookies.</item>
    /// <item>Entries live <see cref="Seconds"/> seconds at most and every successful change to the data behind them
    /// (settings, plans, sessions, bookings, trainers, programs, accounts) evicts the whole <see cref="Tag"/> group
    /// BEFORE the response is sent, so the website's own refresh (the Next.js "public-site" cache tag, refreshed by
    /// the settings page) never reads a stale copy.</item>
    /// <item>With several API instances each one has its own memory cache (or a shared Redis store when
    /// <c>Redis:ConnectionString</c> is set); the short lifetime bounds staleness on the other instances.</item>
    /// </list>
    /// </summary>
    public static class PublicCache
    {
        public const string Policy = "public";
        public const string Tag = "public-site";
        public const int Seconds = 60;
    }

    /// <summary>
    /// After a successful POST / PUT / PATCH / DELETE on the decorated controller, drops every cached public
    /// response (see <see cref="PublicCache"/>). GET and failed requests change nothing.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class EvictsPublicCacheAttribute : Attribute, IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();

            var method = context.HttpContext.Request.Method;
            if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
                return;
            if (executed.Exception is not null && !executed.ExceptionHandled)
                return;

            var status = executed.Result switch
            {
                IStatusCodeActionResult { StatusCode: int code } => code,
                IStatusCodeActionResult => StatusCodes.Status200OK,   // e.g. Ok(value) without an explicit code
                null => context.HttpContext.Response.StatusCode,
                _ => StatusCodes.Status200OK,
            };
            if (status is < 200 or >= 300)
                return;

            var store = context.HttpContext.RequestServices.GetRequiredService<IOutputCacheStore>();
            // Not RequestAborted: the change is saved, so the cache must go even if the client hung up.
            await store.EvictByTagAsync(PublicCache.Tag, CancellationToken.None);
        }
    }
}
