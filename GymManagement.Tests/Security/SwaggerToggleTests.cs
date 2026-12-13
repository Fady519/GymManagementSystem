using GymManagement.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net;

namespace GymManagement.Tests.Security
{
    /// <summary>Swagger is configurable ("Swagger:Enabled") and off in Production unless switched on.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class SwaggerToggleTests(ApiFactory factory)
    {
        /// <summary>Production refuses to start with the test JWT key (ProductionSafetyChecks), so these runs get a random one.</summary>
        private static void UseProductionSafeSecrets(IWebHostBuilder builder)
            => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)),
            }));

        [Fact]
        public async Task Swagger_IsOn_ByDefaultOutsideProduction()
        {
            var response = await factory.CreateHttpsClient().GetAsync("/swagger/v1/swagger.json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [InlineData("Testing", "false")]
        [InlineData("Production", null)]
        public async Task Swagger_IsOff_WhenDisabled_OrInProduction(string environment, string? enabled)
        {
            await using var app = factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                UseProductionSafeSecrets(builder);
                if (enabled is not null)
                    builder.UseSetting("Swagger:Enabled", enabled);
            });

            var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            var response = await client.GetAsync("/swagger/v1/swagger.json");

            // No Swagger endpoint: the request falls through to the API's "login required" fallback (401), never the document.
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Unauthorized });
        }

        [Fact]
        public async Task Swagger_CanBeSwitchedOn_InProduction()
        {
            await using var app = factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                UseProductionSafeSecrets(builder);
                builder.UseSetting("Swagger:Enabled", "true");
            });

            var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            var response = await client.GetAsync("/swagger/v1/swagger.json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
