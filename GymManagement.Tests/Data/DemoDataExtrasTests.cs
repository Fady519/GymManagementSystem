using GymManagement.Tests.Infrastructure;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.SeedData;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace GymManagement.Tests.Data
{
    /// <summary>
    /// The API on its OWN database (GymManagement_DemoExtrasTests): the base demo data, then the extras TWICE.
    /// Nothing else uses this database (the settings the extras fill can't affect the other tests), and it is
    /// dropped at the end.
    /// </summary>
    public sealed class DemoDataExtrasFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private static readonly string ConnectionString = TestSql.ConnectionString("GymManagement_DemoExtrasTests");

        public const string DemoPassword = "Demo@12345";

        public string BaseMessage { get; private set; } = "";
        public string FirstRunMessage { get; private set; } = "";
        public string SecondRunMessage { get; private set; } = "";
        public Dictionary<string, int> CountsBefore { get; private set; } = [];
        public Dictionary<string, int> CountsAfterFirstRun { get; private set; } = [];
        public Dictionary<string, int> CountsAfterSecondRun { get; private set; } = [];

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                    ["Database:MigrateOnStartup"] = "true",
                    ["Jwt:Key"] = "test-signing-key-that-is-long-enough-for-hmac-sha256",
                    ["Jwt:Issuer"] = "GymManagementAPI",
                    ["Jwt:Audience"] = "GymManagementClient",
                    ["SuperAdmin:Email"] = ApiFactory.SuperAdminEmail,
                    ["SuperAdmin:Password"] = ApiFactory.DefaultPassword,
                    ["RateLimiting:AuthPermitLimit"] = "100000",
                    ["FileStorage:RootPath"] = ApiFactory.UploadsPath,
                }));

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(new FakeEmailSender());
            });
        }

        public async Task InitializeAsync()
        {
            var options = new DbContextOptionsBuilder<GymDbContext>().UseSqlServer(ConnectionString).Options;
            await using (var db = new GymDbContext(options))
            {
                await db.Database.EnsureDeletedAsync();
            }

            _ = Services; // starts the host: migrations + plans/categories/roles seeding

            await using (var scope = Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                BaseMessage = await DemoDataSeeding.SeedAsync(
                    services.GetRequiredService<GymDbContext>(),
                    services.GetRequiredService<UserManager<ApplicationUser>>(),
                    DemoPassword,
                    services.GetRequiredService<GymTimeZone>().Zone,
                    services.GetRequiredService<IClock>().UtcNow);
            }

            CountsBefore = await CountAsync();
            FirstRunMessage = await SeedExtrasAsync();
            CountsAfterFirstRun = await CountAsync();
            SecondRunMessage = await SeedExtrasAsync();
            CountsAfterSecondRun = await CountAsync();
        }

        private async Task<string> SeedExtrasAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            return await DemoDataExtrasSeeding.SeedAsync(
                services.GetRequiredService<GymDbContext>(),
                services.GetRequiredService<GymTimeZone>().Zone,
                services.GetRequiredService<IClock>().UtcNow);
        }

        private Task<Dictionary<string, int>> CountAsync() => WithDbAsync(async db => new Dictionary<string, int>
        {
            ["Members"] = await db.Members.IgnoreQueryFilters().CountAsync(),
            ["Memberships"] = await db.Memberships.CountAsync(),
            ["MembershipFreezes"] = await db.MembershipFreezes.CountAsync(),
            ["Payments"] = await db.Payments.CountAsync(),
            ["PaymentRequests"] = await db.PaymentRequests.CountAsync(),
            ["Sessions"] = await db.Sessions.CountAsync(),
            ["Bookings"] = await db.Bookings.CountAsync(),
            ["CheckIns"] = await db.CheckIns.CountAsync(),
            ["SpecialHours"] = await db.SpecialHours.CountAsync(),
            ["Trainers"] = await db.Trainers.IgnoreQueryFilters().CountAsync(),
            ["Plans"] = await db.Plans.IgnoreQueryFilters().CountAsync(),
            ["Users"] = await db.Users.CountAsync(),
        });

        public async Task<T> WithDbAsync<T>(Func<GymDbContext, Task<T>> query)
        {
            await using var scope = Services.CreateAsyncScope();
            return await query(scope.ServiceProvider.GetRequiredService<GymDbContext>());
        }

        public async Task<HttpClient> LoginAsync(string email)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = DemoPassword });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        /// <summary>Stops the API, then drops GymManagement_DemoExtrasTests so it doesn't stay in SQL Server.</summary>
        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();

            var options = new DbContextOptionsBuilder<GymDbContext>().UseSqlServer(ConnectionString).Options;
            await using var db = new GymDbContext(options);
            await db.Database.EnsureDeletedAsync();
        }
    }

    public sealed class DemoDataExtrasTests(DemoDataExtrasFactory factory) : IClassFixture<DemoDataExtrasFactory>
    {
        [Fact]
        public async Task FirstRun_AddsData_SecondRun_AddsNothing()
        {
            Assert.StartsWith("Demo data created", factory.BaseMessage);
            Assert.StartsWith("Demo extras added", factory.FirstRunMessage);
            Assert.Equal(DemoDataExtrasSeeding.NothingToAdd, factory.SecondRunMessage);

            // Additive: nothing was removed, and the second run left every table exactly as it was.
            foreach (var (table, before) in factory.CountsBefore)
                Assert.True(factory.CountsAfterFirstRun[table] >= before, $"{table}: {before} -> {factory.CountsAfterFirstRun[table]}");
            Assert.Equal(factory.CountsAfterFirstRun, factory.CountsAfterSecondRun);

            var added = factory.FirstRunMessage;
            Assert.True(factory.CountsAfterFirstRun["PaymentRequests"] > factory.CountsBefore["PaymentRequests"], added);
            Assert.True(factory.CountsAfterFirstRun["Payments"] > factory.CountsBefore["Payments"], added);
            // Today shows a few check-ins, one of them refused. The extras add them only when the base data doesn't
            // already have that (it depends on the time of day the tests run).
            await factory.WithDbAsync(async db =>
            {
                var lastDay = await db.CheckIns.MaxAsync(c => c.Day);
                Assert.True(await db.CheckIns.CountAsync(c => c.Day == lastDay) >= DemoDataExtrasSeeding.MinimumRows, added);
                Assert.True(await db.CheckIns.AnyAsync(c => c.Day == lastDay && c.Result == CheckInResult.Denied), added);
                return 0;
            });
            Assert.Equal(factory.CountsBefore["Users"], factory.CountsAfterFirstRun["Users"]); // no new logins
        }

        [Fact]
        public async Task PaymentRequests_AreInMixedStates_AndApprovalsAreConsistent()
        {
            await factory.WithDbAsync(async db =>
            {
                var requests = await db.PaymentRequests.Include(r => r.Payment).Include(r => r.Membership).ToListAsync();

                Assert.True(requests.Count >= DemoDataExtrasSeeding.MinimumRows, $"requests: {requests.Count}");
                Assert.True(requests.Count(r => r.Status == PaymentRequestStatus.PendingReview) >= 2);
                Assert.Contains(requests, r => r.Status == PaymentRequestStatus.Approved);
                Assert.Contains(requests, r => r.Status == PaymentRequestStatus.Rejected);
                Assert.All(requests, r => Assert.Contains(r.Method, new[] { PaymentMethod.InstaPay, PaymentMethod.MobileWallet, PaymentMethod.BankTransfer }));

                // One open request per member at most.
                Assert.DoesNotContain(requests.Where(r => r.Status == PaymentRequestStatus.PendingReview).GroupBy(r => r.MemberId), g => g.Count() > 1);

                foreach (var approved in requests.Where(r => r.Status == PaymentRequestStatus.Approved))
                {
                    Assert.NotNull(approved.ReviewedByUserId);
                    Assert.NotNull(approved.ReviewedAt);
                    Assert.NotNull(approved.Membership);
                    Assert.NotNull(approved.Payment);
                    Assert.Equal(approved.MemberId, approved.Membership!.MemberId);
                    Assert.Equal(approved.MembershipId, approved.Payment!.MembershipId);
                    Assert.Equal(approved.Amount, approved.Payment.Amount);
                    Assert.Equal(approved.Method, approved.Payment.Method);
                    Assert.Equal(approved.Reference, approved.Payment.Reference);
                    Assert.Equal(approved.PlanId, approved.Membership.PlanId);
                }

                foreach (var rejected in requests.Where(r => r.Status == PaymentRequestStatus.Rejected))
                {
                    Assert.False(string.IsNullOrWhiteSpace(rejected.RejectionReason));
                    Assert.Null(rejected.MembershipId);
                }

                // Snapshot of the plan.
                var plans = await db.Plans.ToDictionaryAsync(p => p.Id);
                Assert.All(requests, r => Assert.Equal(plans[r.PlanId].Price, r.Amount));
                return true;
            });
        }

        [Fact]
        public async Task Payments_WithReferences_UseTheNewMethods()
        {
            var payments = await factory.WithDbAsync(db => db.Payments.Where(p => p.Reference != null).ToListAsync());

            Assert.True(payments.Count >= DemoDataExtrasSeeding.MinimumRows, $"payments with a reference: {payments.Count}");
            Assert.Contains(payments, p => p.Method == PaymentMethod.InstaPay && p.Reference!.StartsWith("IPN-"));
            Assert.Contains(payments, p => p.Method == PaymentMethod.MobileWallet && p.Reference!.StartsWith("VC-"));
            Assert.Contains(payments, p => p.Method == PaymentMethod.BankTransfer && p.Reference!.StartsWith("BT-"));
            Assert.Contains(payments, p => p.Method == PaymentMethod.Card && p.Reference!.StartsWith("POS-"));
        }

        [Fact]
        public async Task Schedule_HasAtLeastThreeClassesOnEachOfTheNextSevenDays()
        {
            await factory.WithDbAsync(async db =>
            {
                var zone = factory.Services.GetRequiredService<GymTimeZone>();
                var now = factory.Services.GetRequiredService<IClock>().UtcNow;
                var today = zone.LocalDate(now);

                var upcoming = await db.Sessions
                    .Where(s => s.Status == SessionStatus.Scheduled && s.StartDate > now && s.StartDate < now.AddDays(9))
                    .Select(s => s.StartDate).ToListAsync();

                for (var d = 1; d <= DemoDataExtrasSeeding.ScheduleDays; d++)
                {
                    var day = today.AddDays(d);
                    var count = upcoming.Count(s => zone.LocalDate(s) == day);
                    Assert.True(count >= DemoDataExtrasSeeding.MinimumClassesPerDay, $"{day}: {count} classes");
                }

                Assert.True(await db.Sessions.AnyAsync(s => s.Status == SessionStatus.Cancelled && s.StartDate > now && s.CancelReason != null));
                return true;
            });
        }

        [Fact]
        public async Task Data_StillFollowsTheBusinessRules()
        {
            await factory.WithDbAsync(async db =>
            {
                // A session's category is always its trainer's speciality; a trainer never has two classes at once.
                Assert.False(await db.Sessions.AnyAsync(s => s.CategoryId != s.Trainer.CategoryId));
                Assert.False(await db.Sessions.AnyAsync(a => a.Status == SessionStatus.Scheduled && db.Sessions.Any(b =>
                    b.Id != a.Id && b.TrainerId == a.TrainerId && b.Status == SessionStatus.Scheduled
                    && b.StartDate < a.EndDate && a.StartDate < b.EndDate)));

                // No session has more active bookings than places.
                Assert.False(await db.Sessions.AnyAsync(s => s.Bookings.Count(b => b.Status != BookingStatus.Cancelled) > s.Capacity));

                // Every membership was paid, and every allowed check-in had a membership.
                Assert.False(await db.Memberships.AnyAsync(m => !m.Payments.Any(p => p.Type != PaymentType.Refund)));
                Assert.False(await db.CheckIns.AnyAsync(c => c.Result == CheckInResult.Allowed && c.MembershipId == null));

                // Nobody has two memberships at the same time, and nothing waits to start (one membership at a time).
                Assert.False(await db.Memberships.AnyAsync(a => a.Status != MembershipStatus.Cancelled && db.Memberships.Any(b =>
                    b.Id != a.Id && b.MemberId == a.MemberId && b.Status != MembershipStatus.Cancelled
                    && b.StartDate < a.EndDate && a.StartDate < b.EndDate)));

                var now = DateTime.UtcNow;
                Assert.False(await db.Memberships.GroupBy(m => m.MemberId)
                    .AnyAsync(g => g.Count(m => m.Status != MembershipStatus.Cancelled && m.StartDate > now) > 0));

                // Frozen memberships have their freeze row.
                Assert.False(await db.Memberships.AnyAsync(m => m.Status == MembershipStatus.Frozen && !m.Freezes.Any()));

                // Nothing happened in the future (except bookings for upcoming classes).
                Assert.False(await db.Payments.AnyAsync(p => p.PaidAt > now));
                Assert.False(await db.CheckIns.AnyAsync(c => c.CheckedInAt > now));

                // Special-hours periods never overlap.
                Assert.False(await db.SpecialHours.AnyAsync(a => db.SpecialHours.Any(b =>
                    b.Id != a.Id && b.StartDate <= a.EndDate && a.StartDate <= b.EndDate)));
                return true;
            });
        }

        [Fact]
        public async Task EmptyTexts_AreFilled()
        {
            await factory.WithDbAsync(async db =>
            {
                var settings = await db.GymSettings.FirstAsync();
                Assert.False(string.IsNullOrWhiteSpace(settings.TaglineEn));
                Assert.False(string.IsNullOrWhiteSpace(settings.AboutAr));
                Assert.True(settings.InstaPayEnabled && settings.WalletEnabled && settings.BankTransferEnabled);
                Assert.StartsWith("https://www.google.com/maps", settings.MapEmbedUrl);
                Assert.Contains("output=embed", settings.MapEmbedUrl);

                Assert.True(await db.SpecialHours.CountAsync() >= 2);
                Assert.False(await db.Trainers.AnyAsync(t => t.BioEn == null || t.BioAr == null));
                Assert.All(await db.Plans.ToListAsync(), p =>
                {
                    Assert.InRange(p.Features.Count, 2, 5);
                    Assert.False(string.IsNullOrWhiteSpace(p.NameAr));
                });
                Assert.False(await db.Categories.AnyAsync(c => c.NameAr == null || c.DescriptionAr == null));
                return true;
            });
        }

        [Fact]
        public async Task DemoAdmin_SeesFullLists()
        {
            var client = await factory.LoginAsync(DemoDataSeeding.AdminEmail);

            var summary = await client.GetFromJsonAsync<JsonElement>("/api/analytics/summary");
            Assert.True(summary.GetProperty("frozenMembers").GetInt32() >= DemoDataExtrasSeeding.MinimumRows);
            Assert.True(summary.GetProperty("expiringSoon").GetInt32() >= DemoDataExtrasSeeding.MinimumRows);

            var expiring = await client.GetFromJsonAsync<JsonElement>("/api/memberships/expiring-soon");
            Assert.True(expiring.GetArrayLength() >= DemoDataExtrasSeeding.MinimumRows);

            var counts = await client.GetFromJsonAsync<JsonElement>("/api/payment-requests/counts");
            Assert.True(counts.GetProperty("pendingReview").GetInt32() >= 2);

            var zone = factory.Services.GetRequiredService<GymTimeZone>();
            var today = zone.LocalDate(DateTime.UtcNow);
            var todayCheckIns = await factory.WithDbAsync(db => db.CheckIns.CountAsync(c => c.Day == today));
            Assert.True(todayCheckIns >= DemoDataExtrasSeeding.MinimumRows, $"check-ins today: {todayCheckIns}");
            Assert.True(await factory.WithDbAsync(db => db.CheckIns.AnyAsync(c => c.Day == today && c.Result == CheckInResult.Denied)));
        }

        [Fact]
        public async Task DemoMember_HasRequests_AndCantBuyASecondPlanWhileTheirsRuns()
        {
            var client = await factory.LoginAsync(DemoDataSeeding.MemberEmail);

            var requests = await client.GetFromJsonAsync<JsonElement>("/api/me/payment-requests");
            Assert.True(requests.GetArrayLength() >= 2);
            Assert.DoesNotContain(requests.EnumerateArray(), r => r.GetProperty("status").GetString() == nameof(PaymentRequestStatus.PendingReview));

            var options = await client.GetFromJsonAsync<JsonElement>("/api/me/payment-options");
            // The demo member's plan is still running: one membership at a time, so no new request until it ends.
            Assert.False(options.GetProperty("canRequest").GetBoolean());
            Assert.Equal(JsonValueKind.String, options.GetProperty("currentMembershipEndsAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, options.GetProperty("openRequest").ValueKind);
            Assert.True(options.GetProperty("instaPayEnabled").GetBoolean());

            var visits = await factory.WithDbAsync(async db =>
            {
                var memberId = await db.Members.Where(m => m.Email == DemoDataSeeding.MemberEmail).Select(m => m.Id).FirstAsync();
                var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-28));
                return await db.CheckIns.CountAsync(c => c.MemberId == memberId && c.Result == CheckInResult.Allowed && c.Day >= since);
            });
            Assert.True(visits >= 8, $"demo member visits in the last 4 weeks: {visits}");
        }
    }
}
