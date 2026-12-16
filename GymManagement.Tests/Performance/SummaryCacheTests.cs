using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Analytics;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Performance
{
    /// <summary>The dashboard summary is kept for Caching:SummarySeconds per instance (0 = always computed).</summary>
    [Collection(ApiCollection.Name)]
    public sealed class SummaryCacheTests(ApiFactory factory)
    {
        [Fact]
        public async Task Summary_IsServedFromTheCache_WithinItsLifetime()
        {
            await using var app = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Caching:SummarySeconds"] = "60",
                })));
            var admin = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken);

            var first = await admin.GetFromJsonAsync<AnalyticsSummaryResponse>("/api/analytics/summary", Json);
            await factory.WithDbAsync(async db => await TestData.AddMemberAsync(db));
            var second = await admin.GetFromJsonAsync<AnalyticsSummaryResponse>("/api/analytics/summary", Json);

            Assert.Equal(first!.GeneratedAt, second!.GeneratedAt);        // the same cached copy
            Assert.Equal(first.TotalMembers, second.TotalMembers);
        }
    }
}
