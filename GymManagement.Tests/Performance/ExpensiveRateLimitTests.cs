using GymManagement.Tests.Infrastructure;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;

namespace GymManagement.Tests.Performance
{
    /// <summary>Reports and exports have their own per-user rate limit (they scan many rows).</summary>
    [Collection(ApiCollection.Name)]
    public sealed class ExpensiveRateLimitTests(ApiFactory factory)
    {
        [Fact]
        public async Task ReportsAndExports_ArePerUserRateLimited()
        {
            await using var app = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:ExpensivePermitLimit"] = "2",
                })));

            HttpClient Client(string token)
            {
                var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                return client;
            }

            var first = Client((await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken);
            var second = Client((await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken);
            var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
            var report = $"/api/reports?from={today}&to={today}";

            Assert.Equal(HttpStatusCode.OK, (await first.GetAsync(report)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/exports/members?format=csv")).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await first.GetAsync(report)).StatusCode);

            // Another admin has their own budget, and ordinary lists aren't limited.
            Assert.Equal(HttpStatusCode.OK, (await second.GetAsync(report)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/members")).StatusCode);
        }
    }
}
