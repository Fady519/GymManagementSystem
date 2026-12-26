using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Settings;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Bookings;
using GymManagementBLL.DTOs.Settings;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Notifications
{
    /// <summary>
    /// Welcome, booking confirmation and expiry reminder emails, in the person's preferred language,
    /// and never breaking the request when the mail server fails.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class EmailNotificationTests(ApiFactory factory) : IAsyncLifetime
    {
        private HttpClient _admin = null!;

        public async Task InitializeAsync() => _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);

        public async Task DisposeAsync()
        {
            factory.Emails.SimulateFailure = false;
            await _admin.PutAsJsonAsync("/api/settings/rules", GymSettingsTests.SeedRules, Json);
        }

        private static RegisterRequest NewRegistration(string? language = null) => new(
            TestData.UniquePersonName("Member"), TestData.UniqueEmail(), TestData.UniquePhone(), ApiFactory.DefaultPassword,
            new DateOnly(1998, 4, 4), Gender.Female, language);

        private async Task<int> SendRemindersAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IMembershipReminderService>().SendDueRemindersAsync();
        }

        #region Welcome + preferred language

        [Fact]
        public async Task Register_InArabic_SendsAnArabicRightToLeftWelcomeEmail()
        {
            var request = NewRegistration("ar");

            var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/register", request);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("ar", (await response.ReadAsAsync<AuthResponse>()).User.PreferredLanguage);

            var email = factory.Emails.LastSentTo(request.Email);
            Assert.StartsWith("أهلًا بك في", email.Subject);
            Assert.Contains("dir=\"rtl\"", email.HtmlBody);
            Assert.Contains("/ar/me", email.HtmlBody);
        }

        [Fact]
        public async Task Register_WithoutLanguage_DefaultsToEnglish()
        {
            var request = NewRegistration();

            await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/register", request);

            var email = factory.Emails.LastSentTo(request.Email);
            Assert.StartsWith("Welcome to", email.Subject);
            Assert.Contains("dir=\"ltr\"", email.HtmlBody);
        }

        [Fact]
        public async Task Register_WhenTheMailServerIsDown_StillSucceeds()
        {
            factory.Emails.SimulateFailure = true;

            var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/register", NewRegistration());

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task Login_WithALanguage_UpdatesThePreferredLanguage()
        {
            var email = await factory.CreateUserAsync(AppRoles.Member);

            var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/login",
                new LoginRequest(email, ApiFactory.DefaultPassword, "ar-EG"));

            Assert.Equal("ar", (await response.ReadAsAsync<AuthResponse>()).User.PreferredLanguage);
            await factory.WithDbAsync(async db =>
                Assert.Equal("ar", (await db.Users.SingleAsync(u => u.Email == email)).PreferredLanguage));
        }

        #endregion

        #region Booking confirmation

        private async Task<(int SessionId, int MemberId, string MemberEmail)> NewBookableAsync()
        {
            int sessionId = 0, memberId = 0;
            string memberEmail = "";
            await factory.WithDbAsync(async db =>
            {
                var trainer = await TestData.AddTrainerAsync(db);
                sessionId = (await TestData.AddSessionAsync(db, trainer.Id, startUtc: DateTime.UtcNow.AddDays(2))).Id;
                var member = await TestData.AddMemberAsync(db);
                memberId = member.Id;
                memberEmail = member.Email!;
                await TestData.AddMembershipToMemberAsync(db, member.Id, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30));
            });
            return (sessionId, memberId, memberEmail);
        }

        [Fact]
        public async Task Booking_SendsAConfirmationEmail()
        {
            var (sessionId, memberId, memberEmail) = await NewBookableAsync();

            var response = await _admin.PostAsJsonAsync("/api/bookings", new CreateBookingRequest(sessionId, memberId));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var email = factory.Emails.LastSentTo(memberEmail);
            Assert.StartsWith("Booking confirmed:", email.Subject);
            Assert.Contains("Test session", email.HtmlBody);
        }

        [Fact]
        public async Task Booking_WhenTheMailServerIsDown_IsStillCreated()
        {
            var (sessionId, memberId, memberEmail) = await NewBookableAsync();
            factory.Emails.SimulateFailure = true;

            var response = await _admin.PostAsJsonAsync("/api/bookings", new CreateBookingRequest(sessionId, memberId));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Empty(factory.Emails.SentTo(memberEmail));
        }

        #endregion

        #region Expiry reminders

        private async Task<(int MembershipId, string Email)> NewEndingMembershipAsync(double daysLeft, bool renewed = false)
        {
            int membershipId = 0;
            string email = "";
            await factory.WithDbAsync(async db =>
            {
                var member = await TestData.AddMemberAsync(db);
                email = member.Email!;
                var end = DateTime.UtcNow.AddDays(daysLeft);
                membershipId = (await TestData.AddMembershipToMemberAsync(db, member.Id, end.AddDays(-30), end)).Id;
                if (renewed)
                    await TestData.AddMembershipToMemberAsync(db, member.Id, end, end.AddDays(30));
            });
            return (membershipId, email);
        }

        [Fact]
        public async Task Reminders_AreSentOnce_ForMembershipsEndingWithinTheWindow()
        {
            var (dueId, dueEmail) = await NewEndingMembershipAsync(daysLeft: 2);
            var (_, laterEmail) = await NewEndingMembershipAsync(daysLeft: 10);
            var (_, renewedEmail) = await NewEndingMembershipAsync(daysLeft: 1, renewed: true);

            Assert.True(await SendRemindersAsync() >= 1);

            var email = factory.Emails.LastSentTo(dueEmail);
            Assert.Contains("ends soon", email.Subject);
            Assert.Empty(factory.Emails.SentTo(laterEmail));      // outside the 3-day window
            Assert.Empty(factory.Emails.SentTo(renewedEmail));    // already renewed

            await factory.WithDbAsync(async db =>
                Assert.NotNull((await db.Memberships.SingleAsync(m => m.Id == dueId)).ExpiryReminderSentAt));

            // Running the job again never sends a second reminder.
            await SendRemindersAsync();
            Assert.Single(factory.Emails.SentTo(dueEmail));
        }

        [Fact]
        public async Task Reminders_NotSent_AreRetriedTheNextRun()
        {
            var (id, email) = await NewEndingMembershipAsync(daysLeft: 1);

            factory.Emails.SimulateFailure = true;
            await SendRemindersAsync();
            factory.Emails.SimulateFailure = false;

            await factory.WithDbAsync(async db =>
                Assert.Null((await db.Memberships.SingleAsync(m => m.Id == id)).ExpiryReminderSentAt));

            await SendRemindersAsync();
            Assert.Single(factory.Emails.SentTo(email));
        }

        [Fact]
        public async Task Reminders_UseTheConfiguredDays_AndZeroTurnsThemOff()
        {
            var (_, email) = await NewEndingMembershipAsync(daysLeft: 6);

            await _admin.PutAsJsonAsync("/api/settings/rules", GymSettingsTests.SeedRules with { ExpiryReminderDays = 0 }, Json);
            Assert.Equal(0, await SendRemindersAsync());
            Assert.Empty(factory.Emails.SentTo(email));

            await _admin.PutAsJsonAsync("/api/settings/rules", GymSettingsTests.SeedRules with { ExpiryReminderDays = 7 }, Json);
            await SendRemindersAsync();
            Assert.Single(factory.Emails.SentTo(email));
        }

        #endregion
    }
}
