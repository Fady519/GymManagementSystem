using GymManagement.Tests.Infrastructure;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Analytics;
using GymManagementBLL.DTOs.Expenses;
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
    /// The public demo: read-only (DemoMode:Enabled) on its OWN database, seeded with the demo data and the showcase
    /// (owner login, expenses, part payments). The other tests' database is not touched.
    /// </summary>
    public sealed class DemoShowcaseFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private static readonly string ConnectionString = TestSql.ConnectionString("GymManagement_DemoShowcaseTests");

        public const string DemoPassword = "Demo@12345";

        public string FirstShowcaseMessage { get; private set; } = "";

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
                    ["DemoMode:Enabled"] = "true",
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

            _ = Services; // migrations + reference data
            await WithScopeAsync(s => DemoDataSeeding.SeedAsync(s.Db, s.Users, DemoPassword, s.Zone, s.Now));
            FirstShowcaseMessage = await EnsureShowcaseAsync();
        }

        public Task<string> EnsureShowcaseAsync()
            => WithScopeAsync(s => DemoShowcase.EnsureAsync(s.Db, s.Users, DemoPassword, s.Zone, s.Now));

        public sealed record Scope(GymDbContext Db, UserManager<ApplicationUser> Users, TimeZoneInfo Zone, DateTime Now);

        public async Task<T> WithScopeAsync<T>(Func<Scope, Task<T>> work)
        {
            await using var scope = Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            return await work(new Scope(
                services.GetRequiredService<GymDbContext>(),
                services.GetRequiredService<UserManager<ApplicationUser>>(),
                services.GetRequiredService<GymTimeZone>().Zone,
                services.GetRequiredService<IClock>().UtcNow));
        }

        public HttpClient Anonymous()
            => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        public async Task<HttpClient> LoginAsync(string email, string password = DemoPassword)
        {
            var client = Anonymous();
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();

            var options = new DbContextOptionsBuilder<GymDbContext>().UseSqlServer(ConnectionString).Options;
            await using var db = new GymDbContext(options);
            await db.Database.EnsureDeletedAsync();
        }
    }

    public sealed class DemoShowcaseTests(DemoShowcaseFactory factory) : IClassFixture<DemoShowcaseFactory>
    {
        private static readonly System.Text.Json.JsonSerializerOptions Json = HttpTestHelpers.Json;

        private static async Task AssertReadOnlyAsync(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Demo.ReadOnly", body.GetProperty("code").GetString());
        }

        private static SaveExpenseRequest Expense() => new()
        {
            Category = ExpenseCategory.Water,
            Amount = 100,
            SpentOn = DateOnly.FromDateTime(DateTime.UtcNow),
            Description = "test",
        };

        [Fact]
        public async Task Showcase_AddsTheOwnerExpensesAndPartPayments_Once()
        {
            Assert.StartsWith("Demo showcase added", factory.FirstShowcaseMessage);
            Assert.Contains("owner login", factory.FirstShowcaseMessage);
            Assert.Equal("Demo showcase already complete.", await factory.EnsureShowcaseAsync());

            await factory.WithScopeAsync(async s =>
            {
                var owner = await s.Users.FindByEmailAsync(DemoShowcase.OwnerEmail);
                Assert.True(await s.Users.IsInRoleAsync(owner!, AppRoles.SuperAdmin));
                Assert.True(await s.Db.Expenses.CountAsync() >= 20);
                Assert.Equal(5, await s.Db.Memberships.CountAsync(m => m.AmountDue > 0));
                Assert.Equal(1, await s.Db.Payments.CountAsync(p => p.Type == PaymentType.Installment));
                Assert.Equal(3, await s.Db.Members.CountAsync(m => m.Email == null && m.DateOfBirth == null && m.Gender == null));

                // Price = paid + still due, for every part-paid membership.
                var partPaid = await s.Db.Memberships.Include(m => m.Payments).Where(m => m.AmountDue > 0).ToListAsync();
                Assert.All(partPaid, m => Assert.Equal(m.PricePaid, m.Payments.Sum(p => p.Amount) + m.AmountDue));
                return 0;
            });
        }

        [Fact]
        public async Task DemoOwner_SeesTheMoney_ButCantChangeAnything()
        {
            var owner = await factory.LoginAsync(DemoShowcase.OwnerEmail);

            var summary = await owner.GetFromJsonAsync<AnalyticsSummaryResponse>("/api/analytics/summary", Json);
            Assert.NotNull(summary!.RevenueThisMonth);
            Assert.True(summary.AmountDueTotal > 0);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/expenses")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/audit-logs")).StatusCode);

            await AssertReadOnlyAsync(await owner.PostAsJsonAsync("/api/expenses", Expense(), Json));
            await AssertReadOnlyAsync(await owner.DeleteAsync("/api/expenses/1"));
            await AssertReadOnlyAsync(await owner.PutAsJsonAsync("/api/settings/gym", new { }, Json));
            await AssertReadOnlyAsync(await owner.PostAsJsonAsync("/api/auth/change-password",
                new { currentPassword = DemoShowcaseFactory.DemoPassword, newPassword = "Other@12345" }, Json));

            // Signing out still works.
            Assert.NotEqual(HttpStatusCode.Forbidden, (await owner.PostAsync("/api/auth/logout", null)).StatusCode);
        }

        [Fact]
        public async Task DemoStaff_CanRead_ButNotWrite()
        {
            var staff = await factory.LoginAsync(DemoDataSeeding.AdminEmail);

            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/members")).StatusCode);
            await AssertReadOnlyAsync(await staff.PostAsJsonAsync("/api/members", new { name = "X", phone = "01012345678" }, Json));
            await AssertReadOnlyAsync(await staff.PostAsJsonAsync("/api/check-ins", new { code = "x" }, Json));
        }

        [Fact]
        public async Task Visitors_CanOnlySignIn()
        {
            var visitor = factory.Anonymous();

            await AssertReadOnlyAsync(await visitor.PostAsJsonAsync("/api/auth/register", new
            {
                name = "Someone", email = "someone@example.com", phone = "01012345678", password = "Strong@12345",
                dateOfBirth = "1995-01-01", gender = "Male",
            }, Json));
            await AssertReadOnlyAsync(await visitor.PostAsJsonAsync("/api/auth/forgot-password", new { email = DemoShowcase.OwnerEmail }, Json));

            var login = await visitor.PostAsJsonAsync("/api/auth/login", new { email = DemoDataSeeding.AdminEmail, password = DemoShowcaseFactory.DemoPassword });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        [Fact]
        public async Task TheSitesRealOwner_KeepsFullAccess_AndNoIpIsRecorded()
        {
            var admin = await factory.LoginAsync(ApiFactory.SuperAdminEmail, ApiFactory.DefaultPassword);

            var created = await admin.PostAsJsonAsync("/api/expenses", Expense(), Json);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

            var ips = await factory.WithScopeAsync(s => s.Db.AuditLogs.Where(a => a.ActorIp != null).CountAsync());
            Assert.Equal(0, ips);
        }

        [Fact]
        public async Task KeepCurrent_MovesEveryActivityDate_ToToday()
        {
            await factory.WithScopeAsync(async s =>
            {
                var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(s.Now, s.Zone));
                var lastDay = await s.Db.CheckIns.MaxAsync(c => c.Day);
                var membership = await s.Db.Memberships.AsNoTracking().OrderBy(m => m.Id).FirstAsync();
                var payment = await s.Db.Payments.AsNoTracking().OrderBy(p => p.Id).FirstAsync();
                var member = await s.Db.Members.AsNoTracking().Where(m => m.DateOfBirth != null).OrderBy(m => m.Id).FirstAsync();

                // As if the demo was last moved 3 days ago.
                await DemoShowcase.ShiftAsync(s.Db, -3);
                var moved = await DemoShowcase.KeepCurrentAsync(s.Db, s.Zone, s.Now);
                var expectedDays = today.DayNumber - lastDay.DayNumber;

                Assert.Equal(expectedDays + 3, moved);
                Assert.Equal(today, await s.Db.CheckIns.MaxAsync(c => c.Day));
                var after = await s.Db.Memberships.AsNoTracking().FirstAsync(m => m.Id == membership.Id);
                Assert.Equal(membership.StartDate.AddDays(expectedDays), after.StartDate);
                Assert.Equal(membership.EndDate.AddDays(expectedDays), after.EndDate);
                Assert.Equal(payment.PaidAt.AddDays(expectedDays), (await s.Db.Payments.AsNoTracking().FirstAsync(p => p.Id == payment.Id)).PaidAt);
                // Birthdays don't move.
                Assert.Equal(member.DateOfBirth, (await s.Db.Members.AsNoTracking().FirstAsync(m => m.Id == member.Id)).DateOfBirth);

                Assert.Equal(0, await DemoShowcase.KeepCurrentAsync(s.Db, s.Zone, s.Now));
                return 0;
            });
        }

        [Fact]
        public async Task ShiftStatements_CoverTheActivity_NotAccountsOrBirthdays()
        {
            var sql = await factory.WithScopeAsync(s => Task.FromResult(DemoShowcase.ShiftStatements(s.Db.Model, 1)));
            var all = string.Join("\n", sql);

            Assert.Contains(sql, x => x.StartsWith("UPDATE [Memberships]") && x.Contains("[StartDate] = DATEADD(day, 1, [StartDate])"));
            Assert.Contains(sql, x => x.StartsWith("UPDATE [CheckIns]") && x.Contains("[Day]"));
            Assert.Contains(sql, x => x.StartsWith("UPDATE [Expenses]") && x.Contains("[SpentOn]"));
            Assert.DoesNotContain("DateOfBirth", all);
            Assert.DoesNotContain("RefreshTokens", all);
            Assert.DoesNotContain("AspNetUsers", all);
            Assert.DoesNotContain("[Plans]", all);
        }
    }
}
