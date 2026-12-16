using GymManagement.Tests.Infrastructure;
using GymManagementAPI.Extensions;
using GymManagementAPI.Infrastructure;
using GymManagementBLL.Common;
using GymManagementBLL.Options;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace GymManagement.Tests.ScaleOut
{
    /// <summary>
    /// Running several API instances (docs/ARCHITECTURE.md, "Scaling path"): shared Data Protection keys,
    /// Redis wiring only when configured, settings cache sync and a single runner for the daily reminders.
    /// No Redis server is needed: the Redis wiring is checked by registrations, never by connecting.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class ScaleOutTests(ApiFactory factory)
    {
        #region Redis wiring (registrations only)

        private static ServiceCollection ServicesWith(Dictionary<string, string?> settings)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddLogging();
            services.AddSignalR();
            services.AddOutputCache();   // the in-memory store the API registers before AddScaleOut
            services.AddScaleOut(configuration);
            return services;
        }

        /// <summary>The assembly that provides the LAST (= effective) registration of a service.</summary>
        private static string? EffectiveAssembly(IServiceCollection services, Type serviceType)
        {
            var descriptor = services.Last(d => d.ServiceType == serviceType);
            var type = descriptor.ImplementationType
                ?? descriptor.ImplementationInstance?.GetType()
                ?? descriptor.ImplementationFactory?.Method.DeclaringType;
            return type?.Assembly.GetName().Name;
        }

        [Fact]
        public void WithoutRedis_NothingChanges()
        {
            var services = ServicesWith([]);

            Assert.DoesNotContain(services, d => d.ServiceType == typeof(IConnectionMultiplexer));
            Assert.DoesNotContain(services, d => d.ServiceType == typeof(IGymSettingsChangeBroadcaster));
            Assert.DoesNotContain("Redis", EffectiveAssembly(services, typeof(IOutputCacheStore)));
            Assert.DoesNotContain("Redis", EffectiveAssembly(services, typeof(HubLifetimeManager<>)));

            using var provider = services.BuildServiceProvider();
            Assert.Equal(60, provider.GetRequiredService<IOptions<CachingOptions>>().Value.SettingsSeconds);
        }

        [Fact]
        public void WithRedis_BackplaneOutputCacheAndSettingsSyncAreRegistered()
        {
            var services = ServicesWith(new() { ["Redis:ConnectionString"] = "localhost:6379", ["Caching:SettingsSeconds"] = "30" });

            Assert.Contains(services, d => d.ServiceType == typeof(IConnectionMultiplexer));
            Assert.Contains(services, d => d.ServiceType == typeof(IGymSettingsChangeBroadcaster));
            Assert.Contains(services, d => d.ServiceType == typeof(IHostedService));
            Assert.Contains("StackExchangeRedis", EffectiveAssembly(services, typeof(IOutputCacheStore)));
            Assert.Contains("StackExchangeRedis", EffectiveAssembly(services, typeof(HubLifetimeManager<>)));

            using var provider = services.BuildServiceProvider();
            Assert.Equal(30, provider.GetRequiredService<IOptions<CachingOptions>>().Value.SettingsSeconds);
        }

        #endregion

        #region Settings cache

        private sealed class RecordingBroadcaster(bool fail = false) : IGymSettingsChangeBroadcaster
        {
            public int Calls { get; private set; }

            public void SettingsChanged()
            {
                Calls++;
                if (fail)
                    throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis is down");
            }
        }

        [Fact]
        public async Task SettingsCache_Invalidate_TellsTheOtherInstances_InvalidateLocalDoesNot()
        {
            var broadcaster = new RecordingBroadcaster();
            var cache = new GymSettingsCache(factory.Services.GetRequiredService<IServiceScopeFactory>(),
                Options.Create(new CachingOptions()), [broadcaster]);
            var before = await cache.GetAsync();

            await factory.WithDbAsync(async db =>
            {
                var row = await db.GymSettings.SingleAsync();
                row.GymName += " (other instance)";
                await db.SaveChangesAsync();
            });

            try
            {
                // Still the cached copy until something clears it.
                Assert.Equal(before.GymName, (await cache.GetAsync()).GymName);

                cache.InvalidateLocal();   // what a message from another instance does
                Assert.EndsWith("(other instance)", (await cache.GetAsync()).GymName);
                Assert.Equal(0, broadcaster.Calls);

                cache.Invalidate();        // what saving the settings on this instance does
                Assert.Equal(1, broadcaster.Calls);
            }
            finally
            {
                await factory.WithDbAsync(async db =>
                {
                    var row = await db.GymSettings.SingleAsync();
                    row.GymName = before.GymName;
                    await db.SaveChangesAsync();
                });
                factory.Services.GetRequiredService<IGymSettingsCache>().Invalidate();
            }
        }

        [Fact]
        public void SettingsCache_ABroadcastFailure_NeverFailsTheSave()
        {
            var broadcaster = new RecordingBroadcaster(fail: true);
            var cache = new GymSettingsCache(factory.Services.GetRequiredService<IServiceScopeFactory>(), broadcasters: [broadcaster]);

            cache.Invalidate();

            Assert.Equal(1, broadcaster.Calls);
        }

        [Fact]
        public void SettingsCache_DefaultLifetimeIsOneMinute_InTheApp()
            => Assert.Equal(60, factory.Services.GetRequiredService<IOptions<CachingOptions>>().Value.SettingsSeconds);

        #endregion

        #region Data Protection keys in the database

        private WebApplicationFactory<Program> InstanceWithDatabaseKeys() =>
            factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) =>
                    config.AddInMemoryCollection(new Dictionary<string, string?> { ["DataProtection:Store"] = "Database" })));

        [Fact]
        public async Task DatabaseKeyStore_KeysAreSharedByInstances()
        {
            var email = await factory.CreateUserAsync(AppRoles.Member);

            // Instance 1 protects a payload and makes a password reset token...
            await using var first = InstanceWithDatabaseKeys();
            var payload = first.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("scale-out-test").Protect("hello");
            string token;
            await using (var scope = first.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                token = await users.GeneratePasswordResetTokenAsync((await users.FindByEmailAsync(email))!);
            }

            // ...the key ring is in the DataProtectionKeys table...
            await factory.WithDbAsync(async db => Assert.True(await db.Set<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey>().AnyAsync()));

            // ...and instance 2 (same database) opens both.
            await using var second = InstanceWithDatabaseKeys();
            Assert.Equal("hello", second.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("scale-out-test").Unprotect(payload));
            await using (var scope = second.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                Assert.True(await users.VerifyUserTokenAsync((await users.FindByEmailAsync(email))!,
                    TokenOptions.DefaultProvider, UserManager<ApplicationUser>.ResetPasswordTokenPurpose, token));
            }
        }

        #endregion

        #region Rate limits behind the proxy (per real client IP, per instance)

        private WebApplicationFactory<Program> RefreshLimitedApp(bool trustForwardedHeaders) =>
            factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) =>
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["RateLimiting:RefreshPermitLimit"] = "2",
                        ["ReverseProxy:TrustForwardedHeaders"] = trustForwardedHeaders.ToString(),
                    })));

        private static async Task<System.Net.HttpStatusCode> RefreshFromAsync(WebApplicationFactory<Program> app, string clientIp)
        {
            var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            client.DefaultRequestHeaders.Add("X-Forwarded-For", clientIp);
            return (await client.PostAsync("/api/auth/refresh", null)).StatusCode;
        }

        [Theory]
        [InlineData(true, System.Net.HttpStatusCode.Unauthorized)]        // trusted proxy: B has its own bucket
        [InlineData(false, System.Net.HttpStatusCode.TooManyRequests)]    // header ignored: one shared bucket
        public async Task RefreshLimit_PartitionsByForwardedClientIp_OnlyWhenTrusted(bool trusted, System.Net.HttpStatusCode visitorBResult)
        {
            await using var app = RefreshLimitedApp(trusted);

            for (var i = 0; i < 2; i++)
                Assert.Equal(System.Net.HttpStatusCode.Unauthorized, await RefreshFromAsync(app, "203.0.113.10"));
            Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, await RefreshFromAsync(app, "203.0.113.10"));

            Assert.Equal(visitorBResult, await RefreshFromAsync(app, "198.51.100.20"));
        }

        #endregion

        #region Daily reminders: one runner across instances

        private MembershipReminderHostedService ReminderJob()
            => factory.Services.GetServices<IHostedService>().OfType<MembershipReminderHostedService>().Single();

        private async Task<string> NewDueMembershipAsync()
        {
            var email = "";
            await factory.WithDbAsync(async db =>
            {
                var member = await TestData.AddMemberAsync(db);
                email = member.Email;
                var end = DateTime.UtcNow.AddDays(2);   // inside the default 3-day reminder window
                await TestData.AddMembershipToMemberAsync(db, member.Id, end.AddDays(-30), end);
            });
            return email;
        }

        [Fact]
        public async Task Reminders_WhenAnotherInstanceHoldsTheLock_ThisRunIsSkipped()
        {
            var email = await NewDueMembershipAsync();

            // "Another instance" = another SQL session holding the application lock.
            await using (var otherInstance = new SqlConnection(ApiFactory.ConnectionString))
            {
                await otherInstance.OpenAsync();
                await using var take = otherInstance.CreateCommand();
                take.CommandText = "EXEC sp_getapplock @Resource = 'gym:reminders', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0;";
                await take.ExecuteNonQueryAsync();

                Assert.False(await ReminderJob().RunOnceAsync(CancellationToken.None));
                Assert.Empty(factory.Emails.SentTo(email));

                await using var release = otherInstance.CreateCommand();
                release.CommandText = "EXEC sp_releaseapplock @Resource = 'gym:reminders', @LockOwner = 'Session';";
                await release.ExecuteNonQueryAsync();
            }

            // The other instance finished: the next run sends the reminder.
            Assert.True(await ReminderJob().RunOnceAsync(CancellationToken.None));
            Assert.Single(factory.Emails.SentTo(email));
        }

        [Fact]
        public async Task Reminders_TwoConcurrentRuns_SendOneReminder()
        {
            var email = await NewDueMembershipAsync();

            var runs = await Task.WhenAll(
                ReminderJob().RunOnceAsync(CancellationToken.None),
                ReminderJob().RunOnceAsync(CancellationToken.None));

            Assert.Contains(true, runs);
            Assert.Single(factory.Emails.SentTo(email));

            // And the stored marker keeps a later run from sending it again.
            Assert.True(await ReminderJob().RunOnceAsync(CancellationToken.None));
            Assert.Single(factory.Emails.SentTo(email));
        }

        #endregion
    }
}
