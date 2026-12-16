using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Plans;
using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Performance
{
    /// <summary>
    /// The public output cache (anonymous landing-page data) and response compression:
    /// cached responses are reused, every change through the API evicts them at once, signed-in requests are
    /// never cached, and the auth endpoints are never compressed.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class PublicCacheTests(ApiFactory factory)
    {
        private WebApplicationFactory<Program> WithCache() => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Caching:PublicSeconds"] = "60",
            })));

        private static HttpClient Https(WebApplicationFactory<Program> app, string? token = null)
        {
            var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            if (token is not null)
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        private async Task<string> AdminTokenAsync() => (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken;

        [Fact]
        public async Task PublicPlans_AreCached_UntilAPlanChangesThroughTheApi()
        {
            await using var app = WithCache();
            var anonymous = Https(app);
            var admin = Https(app, await AdminTokenAsync());

            var before = await anonymous.GetFromJsonAsync<List<PlanResponse>>("/api/plans", Json);

            // A row added behind the API's back is not visible yet: the cached copy is served.
            await factory.WithDbAsync(async db => await TestData.AddPlanAsync(db, 123));
            var cached = await anonymous.GetFromJsonAsync<List<PlanResponse>>("/api/plans", Json);
            Assert.Equal(before!.Count, cached!.Count);

            // A signed-in request is never served from the cache.
            var fresh = await admin.GetFromJsonAsync<List<PlanResponse>>("/api/plans", Json);
            Assert.Equal(before.Count + 1, fresh!.Count);

            // Creating a plan through the API evicts the cache before answering.
            var name = TestData.UniqueName("Cached");
            var created = await admin.PostAsJsonAsync("/api/plans", new CreatePlanRequest(name, "Created while cached", 30, 400), Json);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

            var after = await anonymous.GetFromJsonAsync<List<PlanResponse>>("/api/plans", Json);
            Assert.Contains(after!, p => p.Name == name);
            Assert.Equal(before.Count + 2, after!.Count);
        }

        [Fact]
        public async Task PublicRules_FollowASettingsChange_Immediately()
        {
            await using var app = WithCache();
            var anonymous = Https(app);
            var admin = Https(app, await AdminTokenAsync());

            var original = (await anonymous.GetFromJsonAsync<BusinessRulesDto>("/api/public/rules", Json))!;
            try
            {
                var changed = original with { CancellationDeadlineHours = original.CancellationDeadlineHours == 5 ? 6 : 5 };
                Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/settings/rules", changed, Json)).StatusCode);

                var now = await anonymous.GetFromJsonAsync<BusinessRulesDto>("/api/public/rules", Json);
                Assert.Equal(changed.CancellationDeadlineHours, now!.CancellationDeadlineHours);
            }
            finally
            {
                await admin.PutAsJsonAsync("/api/settings/rules", original, Json);
            }
        }

        [Fact]
        public async Task ASecondAnonymousRequest_IsServedFromTheCache()
        {
            await using var app = WithCache();
            var anonymous = Https(app);
            await anonymous.GetAsync("/api/public/gym");
            var second = await anonymous.GetAsync("/api/public/gym");

            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.True(second.Headers.Age is not null, "the second response should come from the output cache (Age header)");
        }

        [Fact]
        public async Task JsonIsCompressed_ButAuthResponsesNeverAre()
        {
            var client = factory.CreateHttpsClient();

            var gym = new HttpRequestMessage(HttpMethod.Get, "/api/public/gym");
            gym.Headers.AcceptEncoding.ParseAdd("br, gzip");
            var compressed = await client.SendAsync(gym);
            Assert.Equal("br", Assert.Single(compressed.Content.Headers.ContentEncoding));

            var email = await factory.CreateUserAsync(AppRoles.Member);
            var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new LoginRequest(email, ApiFactory.DefaultPassword)) };
            login.Headers.AcceptEncoding.ParseAdd("br, gzip");
            var auth = await client.SendAsync(login);
            Assert.Equal(HttpStatusCode.OK, auth.StatusCode);
            Assert.Empty(auth.Content.Headers.ContentEncoding);
        }
    }
}
