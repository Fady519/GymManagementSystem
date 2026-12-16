using GymManagementAPI.Infrastructure;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;

namespace GymManagementAPI.Extensions
{
    /// <summary>Response compression and the public output cache (see <see cref="PublicCache"/>).</summary>
    public static class PerformanceServiceCollectionExtensions
    {
        public static IServiceCollection AddPerformance(this IServiceCollection services)
        {
            // Brotli first, gzip for older clients. "Fastest" keeps CPU low: JSON shrinks ~80% even at that level.
            services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;     // the auth endpoints are excluded in UsePerformance (BREACH)
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
                options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/problem+json"]);
            });
            services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
            services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

            services.AddMemoryCache();   // the dashboard summary (AnalyticsService, Caching:SummarySeconds)
            services.AddOutputCache();
            services.AddOptions<OutputCacheOptions>().Configure<IConfiguration>((options, configuration) =>
            {
                // Caching:PublicSeconds (default 60; 0 switches the public cache off).
                var seconds = configuration.GetValue("Caching:PublicSeconds", PublicCache.Seconds);

                // Starts from the default policy: GET/HEAD only, anonymous requests only, 200 without Set-Cookie.
                options.AddPolicy(PublicCache.Policy, policy =>
                {
                    if (seconds <= 0)
                    {
                        policy.NoCache();
                        return;
                    }
                    policy.Expire(TimeSpan.FromSeconds(seconds)).SetVaryByQuery("*").Tag(PublicCache.Tag);
                });
            });

            return services;
        }

        /// <summary>
        /// Compression for every response except the auth endpoints (tokens in the body: no compression there, so a
        /// BREACH-style length attack has nothing to measure), the SignalR hub and the uploads (already-compressed images).
        /// </summary>
        public static IApplicationBuilder UseResponseCompressionExceptSecrets(this IApplicationBuilder app)
            => app.UseWhen(
                context => !context.Request.Path.StartsWithSegments("/api/auth")
                           && !context.Request.Path.StartsWithSegments("/hubs")
                           && !context.Request.Path.StartsWithSegments(LocalFileStorage.RequestPath),
                branch => branch.UseResponseCompression());
    }
}
