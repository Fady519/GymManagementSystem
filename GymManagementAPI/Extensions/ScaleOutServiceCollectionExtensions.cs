using GymManagementBLL.Common;
using GymManagementBLL.Options;
using StackExchange.Redis;

namespace GymManagementAPI.Extensions
{
    /// <summary>
    /// Everything needed to run several API instances behind a load balancer (docs/ARCHITECTURE.md, "Scaling path").
    /// All of it is OFF unless configured: with no "Redis:ConnectionString" a single instance works exactly as before.
    /// </summary>
    public static class ScaleOutServiceCollectionExtensions
    {
        /// <summary>Prefix of every Redis key / channel this API uses, so one Redis can serve other apps too.</summary>
        public const string RedisPrefix = "gym:";

        /// <summary>Redis pub/sub channel: "the gym settings changed, drop your cached copy".</summary>
        public const string SettingsChangedChannel = "gym:settings-changed";

        /// <summary>Called from Program.cs after the other registrations (it replaces the output cache store).</summary>
        public static IServiceCollection AddScaleOut(this IServiceCollection services, IConfiguration configuration)
        {
            // Lifetime of the in-memory gym settings copy (default 60 s), see CachingOptions.
            services.AddOptions<CachingOptions>()
                .BindConfiguration(CachingOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            var redisConnectionString = configuration["Redis:ConnectionString"];
            if (string.IsNullOrWhiteSpace(redisConnectionString))
                return services;   // single instance: in-memory SignalR, output cache and settings cache

            // One shared connection. AbortOnConnectFail = false: the API still starts (and retries in the background)
            // if Redis is briefly unavailable; only the cross-instance features wait for it.
            var redisOptions = ConfigurationOptions.Parse(redisConnectionString);
            redisOptions.AbortOnConnectFail = false;
            redisOptions.ClientName ??= "gym-api";
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));

            // SignalR backplane: a notification sent by one instance reaches staff connected to any instance.
            services.AddSignalR().AddStackExchangeRedis(options =>
            {
                options.Configuration = redisOptions.Clone();
                options.Configuration.ChannelPrefix = RedisChannel.Literal(RedisPrefix + "signalr");
            });

            // Output cache in Redis (replaces the in-memory store registered by AddOutputCache): one cached copy
            // of the public pages for all instances, and evicting the "public-site" tag clears it everywhere.
            services.AddStackExchangeRedisOutputCache(options =>
            {
                options.ConfigurationOptions = redisOptions.Clone();
                options.InstanceName = RedisPrefix + "output:";
            });

            // Settings saved on one instance clear the settings cache on every instance.
            services.AddSingleton<RedisGymSettingsChannel>();
            services.AddSingleton<IGymSettingsChangeBroadcaster>(sp => sp.GetRequiredService<RedisGymSettingsChannel>());
            services.AddHostedService(sp => sp.GetRequiredService<RedisGymSettingsChannel>());

            return services;
        }
    }

    /// <summary>
    /// Redis pub/sub on <see cref="ScaleOutServiceCollectionExtensions.SettingsChangedChannel"/>: publishes when this
    /// instance saved the settings, and drops the local copy when any instance (including this one) announces a change.
    /// </summary>
    public sealed class RedisGymSettingsChannel(
        IConnectionMultiplexer redis,
        IServiceProvider services,
        ILogger<RedisGymSettingsChannel> logger) : IGymSettingsChangeBroadcaster, IHostedService
    {
        private static readonly RedisChannel Channel = RedisChannel.Literal(ScaleOutServiceCollectionExtensions.SettingsChangedChannel);

        public void SettingsChanged()
            // Fire and forget: never slows down or fails the save; a lost message is covered by the cache lifetime.
            => redis.GetSubscriber().Publish(Channel, Environment.MachineName, CommandFlags.FireAndForget);

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Resolved here (not in the constructor): the cache itself depends on this broadcaster.
                var cache = services.GetRequiredService<IGymSettingsCache>();
                await redis.GetSubscriber().SubscribeAsync(Channel, (_, _) => cache.InvalidateLocal());
            }
            catch (Exception ex)
            {
                // Redis down at startup: the instance still works; the settings copy simply expires on its own.
                logger.LogError(ex, "Could not subscribe to {Channel}; settings changes from other instances arrive only when the cache expires",
                    ScaleOutServiceCollectionExtensions.SettingsChangedChannel);
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
            => redis.GetSubscriber().UnsubscribeAsync(Channel);
    }
}
