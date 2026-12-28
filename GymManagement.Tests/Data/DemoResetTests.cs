using GymManagement.Tests.Infrastructure;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Data.SeedData;
using GymManagementDAL.Entities;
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
using System.Net.Http.Json;

namespace GymManagement.Tests.Data
{
    /// <summary>
    /// Starting the public demo again (--reset-demo) on its OWN database (GymManagement_DemoResetTests): the demo is
    /// seeded, someone's test data is added (a member with a real-looking email, a staff login, an expense by the
    /// site's owner), then the demo is reset and seeded again, the same steps as the command.
    /// </summary>
    public sealed class DemoResetFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private static readonly string ConnectionString = TestSql.ConnectionString("GymManagement_DemoResetTests");

        public const string DemoPassword = "Demo@12345";
        public const string TestMemberEmail = "someone.testing@gmail.com";
        public const string TestStaffEmail = "staff.testing@gmail.com";

        public string ResetMessage { get; private set; } = "";
        public int PlansBefore { get; private set; }
        public int CategoriesBefore { get; private set; }
        public int SiteOwnerId { get; private set; }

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

        private Task SeedDemoAsync() => WithScopeAsync(async s =>
        {
            await DemoDataSeeding.SeedAsync(s.Db, s.Users, DemoPassword, s.Zone, s.Now);
            await DemoDataExtrasSeeding.SeedAsync(s.Db, s.Zone, s.Now);
            return await DemoShowcase.EnsureAsync(s.Db, s.Users, DemoPassword, s.Zone, s.Now);
        });

        public async Task InitializeAsync()
        {
            var options = new DbContextOptionsBuilder<GymDbContext>().UseSqlServer(ConnectionString).Options;
            await using (var db = new GymDbContext(options))
            {
                await db.Database.EnsureDeletedAsync();
            }

            _ = Services; // migrations + reference data + the site's owner (SuperAdmin)
            await SeedDemoAsync();

            // Someone's tests on the demo: a member with a real-looking email, a staff login, an expense.
            await WithScopeAsync(async s =>
            {
                var owner = await s.Users.FindByEmailAsync(ApiFactory.SuperAdminEmail);
                SiteOwnerId = owner!.Id;

                var staff = new ApplicationUser
                {
                    UserName = TestStaffEmail, Email = TestStaffEmail, EmailConfirmed = true, FullName = "Staff Testing", IsActive = true,
                };
                Assert.True((await s.Users.CreateAsync(staff, DemoPassword)).Succeeded);
                await s.Users.AddToRoleAsync(staff, AppRoles.Admin);

                s.Db.Members.Add(new Member { Name = "Someone Testing", Email = TestMemberEmail, Phone = "01599887766" });
                s.Db.Expenses.Add(new Expense
                {
                    Category = ExpenseCategory.Water, Amount = 99, SpentOn = DateOnly.FromDateTime(s.Now),
                    Description = "test", CreatedByUserId = owner.Id,
                });
                await s.Db.SaveChangesAsync();

                PlansBefore = await s.Db.Plans.IgnoreQueryFilters().CountAsync();
                CategoriesBefore = await s.Db.Categories.IgnoreQueryFilters().CountAsync();
                return 0;
            });

            ResetMessage = await WithScopeAsync(s => DemoShowcase.ResetAsync(s.Db, s.Users));
            await SeedDemoAsync();
        }

        public async Task<HttpStatusCode> LoginStatusAsync(string email, string password)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            return (await client.PostAsJsonAsync("/api/auth/login", new { email, password })).StatusCode;
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();

            var options = new DbContextOptionsBuilder<GymDbContext>().UseSqlServer(ConnectionString).Options;
            await using var db = new GymDbContext(options);
            await db.Database.EnsureDeletedAsync();
        }
    }

    public sealed class DemoResetTests(DemoResetFactory factory) : IClassFixture<DemoResetFactory>
    {
        [Fact]
        public async Task Reset_RemovesEveryonesTestData_ButKeepsTheSitesOwner()
        {
            Assert.StartsWith("Demo reset:", factory.ResetMessage);

            await factory.WithScopeAsync(async s =>
            {
                Assert.False(await s.Db.Members.IgnoreQueryFilters().AnyAsync(m => m.Email == DemoResetFactory.TestMemberEmail));
                Assert.Null(await s.Users.FindByEmailAsync(DemoResetFactory.TestStaffEmail));
                Assert.False(await s.Db.Expenses.AnyAsync(e => e.CreatedByUserId == factory.SiteOwnerId));

                // Only demo people and demo logins, plus the site's owner.
                Assert.True(await s.Db.Members.IgnoreQueryFilters()
                    .AllAsync(m => m.Email == null || m.Email.EndsWith("@" + DemoDataSeeding.EmailDomain)));
                var accounts = await s.Db.Users.Select(u => new { u.Id, u.Email }).ToListAsync();
                Assert.All(accounts, a => Assert.True(a.Id == factory.SiteOwnerId || DemoShowcase.IsDemoEmail(a.Email), a.Email));
                return 0;
            });

            Assert.Equal(HttpStatusCode.OK, await factory.LoginStatusAsync(ApiFactory.SuperAdminEmail, ApiFactory.DefaultPassword));
        }

        [Fact]
        public async Task Reset_SeedsTheDemoAgain_AndKeepsTheGymSetup()
        {
            foreach (var email in new[] { DemoShowcase.OwnerEmail, DemoDataSeeding.AdminEmail, DemoDataSeeding.TrainerEmail, DemoDataSeeding.MemberEmail })
                Assert.Equal(HttpStatusCode.OK, await factory.LoginStatusAsync(email, DemoResetFactory.DemoPassword));

            await factory.WithScopeAsync(async s =>
            {
                Assert.Equal(factory.PlansBefore, await s.Db.Plans.IgnoreQueryFilters().CountAsync());
                Assert.Equal(factory.CategoriesBefore, await s.Db.Categories.IgnoreQueryFilters().CountAsync());
                Assert.True(await s.Db.Members.CountAsync() >= DemoDataSeeding.MemberCount);
                Assert.True(await s.Db.Expenses.CountAsync() >= 20);
                Assert.Equal(5, await s.Db.Memberships.CountAsync(m => m.AmountDue > 0));
                return 0;
            });
        }

        [Fact]
        public async Task DemoData_HasNothingEnteredInTheFuture()
        {
            await factory.WithScopeAsync(async s =>
            {
                var now = s.Now.AddMinutes(1);
                var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(s.Now, s.Zone));
                Assert.False(await s.Db.Expenses.AnyAsync(e => e.CreatedAt > now || e.SpentOn > today));
                Assert.False(await s.Db.Members.IgnoreQueryFilters().AnyAsync(m => m.CreatedAt > now));
                Assert.False(await s.Db.Payments.AnyAsync(p => p.PaidAt > now));
                return 0;
            });
        }

        [Fact]
        public async Task DemoExpenses_LeaveTheGymAProfit()
        {
            await factory.WithScopeAsync(async s =>
            {
                // Over the last two full months (whatever day of the month the tests run).
                var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(s.Now, s.Zone));
                var to = new DateOnly(today.Year, today.Month, 1);
                var from = to.AddMonths(-2);
                var fromUtc = TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), s.Zone);
                var toUtc = TimeZoneInfo.ConvertTimeToUtc(to.ToDateTime(TimeOnly.MinValue), s.Zone);

                var spent = await s.Db.Expenses.Where(e => e.SpentOn >= from && e.SpentOn < to).SumAsync(e => e.Amount);
                var income = await s.Db.Payments.Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtc).SumAsync(p => p.Amount);
                Assert.True(income > spent, $"income {income} vs expenses {spent}");
                return 0;
            });
        }
    }
}
