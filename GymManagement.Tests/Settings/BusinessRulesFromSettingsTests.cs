using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.Sessions;
using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities.Identity;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Settings
{
    /// <summary>
    /// The business rules now live in the gym settings (database), not in appsettings: changing them in the
    /// dashboard changes what the API accepts at once (the in-memory cache is cleared on save).
    /// Every test puts the default rules back at the end.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class BusinessRulesFromSettingsTests(ApiFactory factory) : IAsyncLifetime
    {
        private const string RulesUrl = "/api/settings/rules";

        private HttpClient _admin = null!;

        public async Task InitializeAsync() => _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);

        public async Task DisposeAsync()
            => Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(RulesUrl, GymSettingsTests.SeedRules, Json)).StatusCode);

        private async Task SetRulesAsync(BusinessRulesDto rules)
            => Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(RulesUrl, rules, Json)).StatusCode);

        private async Task<SaveSessionRequest> NewSessionRequestAsync(int capacity, int minutes)
        {
            int trainerId = 0, categoryId = 0;
            await factory.WithDbAsync(async db =>
            {
                var trainer = await TestData.AddTrainerAsync(db);
                trainerId = trainer.Id;
                categoryId = trainer.CategoryId;
            });

            var start = DateTime.UtcNow.Date.AddDays(10).AddHours(10);
            return new SaveSessionRequest("Rules test session", capacity, start, start.AddMinutes(minutes), categoryId, trainerId);
        }

        [Fact]
        public async Task SessionCapacity_UsesTheSavedLimit()
        {
            var request = await NewSessionRequestAsync(capacity: 15, minutes: 60);

            // Default limit 25: accepted.
            Assert.Equal(HttpStatusCode.Created, (await _admin.PostAsJsonAsync("/api/sessions", request, Json)).StatusCode);

            // The gym lowers it to 12: the same capacity is now refused.
            await SetRulesAsync(GymSettingsTests.SeedRules with { MaxSessionCapacity = 12 });
            var again = await NewSessionRequestAsync(capacity: 15, minutes: 60);
            var response = await _admin.PostAsJsonAsync("/api/sessions", again, Json);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("capacity", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task SessionLength_UsesTheSavedMinimum()
        {
            await SetRulesAsync(GymSettingsTests.SeedRules with { MinSessionMinutes = 45 });

            var tooShort = await NewSessionRequestAsync(capacity: 10, minutes: 30);
            var response = await _admin.PostAsJsonAsync("/api/sessions", tooShort, Json);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("between 45 and 240 minutes", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task CancellationDeadline_UsesTheSavedHours()
        {
            int memberId = 0, bookingId = 0;
            await factory.WithDbAsync(async db =>
            {
                memberId = (await TestData.AddMemberAsync(db)).Id;
                await TestData.AddMembershipToMemberAsync(db, memberId, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30));
                var trainer = await TestData.AddTrainerAsync(db);
                var session = await TestData.AddSessionAsync(db, trainer.Id, startUtc: DateTime.UtcNow.AddHours(1));
                bookingId = (await TestData.AddBookingAsync(db, session.Id, memberId)).Id;
            });
            var member = await factory.CreateClientForMemberAsync(memberId);

            // Default deadline (2 hours) has passed one hour before the start...
            await AssertProblemAsync(await member.PostAsync($"/api/bookings/{bookingId}/cancel", null),
                HttpStatusCode.Conflict, "Booking.CancellationDeadlinePassed");

            // ...but with no deadline the member can cancel.
            await SetRulesAsync(GymSettingsTests.SeedRules with { CancellationDeadlineHours = 0 });
            Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync($"/api/bookings/{bookingId}/cancel", null)).StatusCode);
        }

        [Fact]
        public async Task FreezeLimits_UseTheSavedDays()
        {
            int membershipId = 0;
            await factory.WithDbAsync(async db =>
            {
                var member = await TestData.AddMemberAsync(db);
                membershipId = (await TestData.AddMembershipToMemberAsync(db, member.Id, DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddDays(60))).Id;
            });

            // A 4-day freeze is fine by default (3..30) but too short when the minimum is 5.
            await SetRulesAsync(GymSettingsTests.SeedRules with { MinFreezeDays = 5, MaxFreezeDays = 10, MaxTotalFreezeDays = 12 });
            var tooShort = await _admin.PostAsJsonAsync($"/api/memberships/{membershipId}/freeze", new FreezeMembershipRequest(4, null), Json);
            Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
            Assert.Contains("between 5 and 10 days", await tooShort.Content.ReadAsStringAsync());

            // The total limit (12) is checked by the service: 8 days were already used, so 5 more would be 13.
            await factory.WithDbAsync(async db =>
            {
                var membership = await db.Memberships.FindAsync(membershipId);
                membership!.TotalFrozenDays = 8;
                await db.SaveChangesAsync();
            });
            await AssertProblemAsync(
                await _admin.PostAsJsonAsync($"/api/memberships/{membershipId}/freeze", new FreezeMembershipRequest(5, null), Json),
                HttpStatusCode.Conflict, "Membership.FreezeLimitReached");

            // 4 more days fit exactly (8 + 4 = 12)... but 4 is below the minimum of 5, so the gym raises the total.
            await SetRulesAsync(GymSettingsTests.SeedRules with { MinFreezeDays = 5, MaxFreezeDays = 10, MaxTotalFreezeDays = 13 });
            Assert.Equal(HttpStatusCode.OK,
                (await _admin.PostAsJsonAsync($"/api/memberships/{membershipId}/freeze", new FreezeMembershipRequest(5, null), Json)).StatusCode);
        }
    }
}
