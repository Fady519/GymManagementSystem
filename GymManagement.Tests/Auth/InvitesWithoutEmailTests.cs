using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Settings;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Members;
using GymManagementBLL.DTOs.Trainers;
using GymManagementBLL.DTOs.Users;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Auth
{
    /// <summary>
    /// Accounts without a working mail server: when the invite email can't be sent the admin gets the
    /// one-time link in the response (to share by WhatsApp / copy), or sets a temporary password that
    /// must be changed at the first login. Emails use the gym name and colour from the settings.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed partial class InvitesWithoutEmailTests(ApiFactory factory) : IAsyncLifetime
    {
        private const string TempPassword = "Temp@Pass123";

        private HttpClient _superAdmin = null!;
        private HttpClient _admin = null!;

        public async Task InitializeAsync()
        {
            _superAdmin = await factory.CreateClientForRoleAsync(AppRoles.SuperAdmin);
            _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);
        }

        public Task DisposeAsync()
        {
            factory.Emails.SimulateFailure = false;
            return Task.CompletedTask;
        }

        [GeneratedRegex("[?&]token=([^&]+)")]
        private static partial Regex TokenInLink();

        private async Task AcceptFromLinkAsync(string link, string email, string password)
        {
            Assert.Contains("/set-password?email=", link);
            var token = TokenInLink().Match(link).Groups[1].Value;
            var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/accept-invite", new AcceptInviteRequest(email, token, password));
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        private async Task<int> NewMemberAsync()
        {
            var id = 0;
            await factory.WithDbAsync(async db => id = (await TestData.AddMemberAsync(db)).Id);
            return id;
        }

        private async Task<SaveTrainerRequest> NewTrainerRequestAsync(string? temporaryPassword = null)
        {
            var categoryId = 0;
            await factory.WithDbAsync(db => { categoryId = db.Categories.Select(c => c.Id).First(); return Task.CompletedTask; });
            return new SaveTrainerRequest(TestData.UniquePersonName("Coach"), TestData.UniqueEmail(), TestData.UniquePhone(),
                new DateOnly(1990, 5, 5), Gender.Female, categoryId, null, "Strength coach.", "مدربة قوة.", temporaryPassword);
        }

        #region Invite link when the email is not sent

        [Fact]
        public async Task CreateAdmin_MailServerDown_ReturnsAWorkingInviteLink()
        {
            factory.Emails.SimulateFailure = true;
            var response = await _superAdmin.PostAsJsonAsync("/api/users/admins", new CreateAdminRequest("Desk Admin", TestData.UniqueEmail()));
            factory.Emails.SimulateFailure = false;

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.ReadAsAsync<CreatedUserResponse>();
            Assert.False(created.InviteSent);
            Assert.NotNull(created.InviteLink);

            // The admin shares the link (e.g. WhatsApp); it works exactly like the emailed one.
            await AcceptFromLinkAsync(created.InviteLink!, created.User.Email, "MyOwn@Pass1");
            var login = await factory.LoginAsync(created.User.Email, "MyOwn@Pass1");
            Assert.False(login.User.MustChangePassword);
        }

        [Fact]
        public async Task CreateAdmin_EmailSent_DoesNotReturnTheLink()
        {
            var response = await _superAdmin.PostAsJsonAsync("/api/users/admins", new CreateAdminRequest("Desk Admin", TestData.UniqueEmail()));

            var created = await response.ReadAsAsync<CreatedUserResponse>();
            Assert.True(created.InviteSent);
            Assert.Null(created.InviteLink);
        }

        [Fact]
        public async Task ResendInvite_MailServerDown_ReturnsTheLink()
        {
            var created = await (await _superAdmin.PostAsJsonAsync("/api/users/admins",
                new CreateAdminRequest("Desk Admin", TestData.UniqueEmail()))).ReadAsAsync<CreatedUserResponse>();

            factory.Emails.SimulateFailure = true;
            var resend = await _superAdmin.PostAsync($"/api/users/{created.User.Id}/resend-invite", null);
            factory.Emails.SimulateFailure = false;

            var invite = await resend.ReadAsAsync<InviteResponse>();
            Assert.False(invite.InviteSent);
            Assert.NotNull(invite.InviteLink);
        }

        [Fact]
        public async Task MemberAccount_MailServerDown_ReturnsTheLinkToTheAdmin()
        {
            var memberId = await NewMemberAsync();

            factory.Emails.SimulateFailure = true;
            var response = await _admin.PostAsync($"/api/members/{memberId}/account", null);
            factory.Emails.SimulateFailure = false;

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.ReadAsAsync<MemberWithAccountResponse>();
            Assert.False(result.InviteSent);
            Assert.True(result.Member.HasAccount);
            await AcceptFromLinkAsync(result.InviteLink!, result.Member.Email!, "Member@Pass1");
            Assert.NotNull((await factory.LoginAsync(result.Member.Email!, "Member@Pass1")).User.MemberId);
        }

        [Fact]
        public async Task CreateTrainer_MailServerDown_ReturnsTheLink()
        {
            var request = await NewTrainerRequestAsync();

            factory.Emails.SimulateFailure = true;
            var response = await _admin.PostAsJsonAsync("/api/trainers", request, Json);
            factory.Emails.SimulateFailure = false;

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.ReadAsAsync<TrainerWithAccountResponse>();
            Assert.False(created.InviteSent);
            Assert.NotNull(created.InviteLink);
            Assert.Equal("Strength coach.", created.Trainer.BioEn);
            Assert.Equal("مدربة قوة.", created.Trainer.BioAr);
        }

        #endregion

        #region Temporary password

        [Fact]
        public async Task CreateAdmin_WithTemporaryPassword_SendsNoEmail_AndMustChangeItAtFirstLogin()
        {
            var email = TestData.UniqueEmail();
            var response = await _superAdmin.PostAsJsonAsync("/api/users/admins", new CreateAdminRequest("Desk Admin", email, TempPassword));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.ReadAsAsync<CreatedUserResponse>();
            Assert.False(created.InviteSent);
            Assert.Null(created.InviteLink);
            Assert.False(created.User.InvitePending);
            Assert.True(created.User.MustChangePassword);
            Assert.Empty(factory.Emails.SentTo(email));

            var login = await factory.LoginAsync(email, TempPassword);
            Assert.True(login.User.MustChangePassword);

            // Choosing a new password clears the flag.
            var client = ApiFactory.WithToken(factory.CreateHttpsClient(), login.AccessToken);
            var changed = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(TempPassword, "MyOwn@Pass9"));
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            Assert.False((await changed.ReadAsAsync<AuthResponse>()).User.MustChangePassword);
        }

        [Fact]
        public async Task MemberTemporaryPassword_CreatesTheAccount_AndCanResetAForgottenPassword()
        {
            var memberId = await NewMemberAsync();

            var response = await _admin.PostAsJsonAsync($"/api/members/{memberId}/account/temporary-password", new TemporaryPasswordRequest(TempPassword));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.ReadAsAsync<MemberWithAccountResponse>();
            Assert.True(result.Member.HasAccount);
            Assert.Empty(factory.Emails.SentTo(result.Member.Email!));

            var login = await factory.LoginAsync(result.Member.Email!, TempPassword);
            Assert.True(login.User.MustChangePassword);
            Assert.Equal(memberId, login.User.MemberId);

            // The member changes it, forgets it, and the reception sets a new temporary one.
            var member = ApiFactory.WithToken(factory.CreateHttpsClient(), login.AccessToken);
            await member.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(TempPassword, "Forgot@Pass1"));
            var reset = await _admin.PostAsJsonAsync($"/api/members/{memberId}/account/temporary-password", new TemporaryPasswordRequest("Second@Temp1"));
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
            Assert.True((await factory.LoginAsync(result.Member.Email!, "Second@Temp1")).User.MustChangePassword);
        }

        [Fact]
        public async Task CreateTrainer_WithTemporaryPassword_SendsNoEmail()
        {
            var request = await NewTrainerRequestAsync(TempPassword);

            var response = await _admin.PostAsJsonAsync("/api/trainers", request, Json);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.ReadAsAsync<TrainerWithAccountResponse>();
            Assert.False(created.InviteSent);
            Assert.Null(created.InviteLink);
            Assert.Empty(factory.Emails.SentTo(request.Email));

            var login = await factory.LoginAsync(request.Email, TempPassword);
            Assert.True(login.User.MustChangePassword);
            Assert.Equal(created.Trainer.Id, login.User.TrainerId);
        }

        [Fact]
        public async Task TrainerTemporaryPassword_Endpoint_Works()
        {
            var created = await (await _admin.PostAsJsonAsync("/api/trainers", await NewTrainerRequestAsync(), Json))
                .ReadAsAsync<TrainerWithAccountResponse>();

            var response = await _admin.PostAsJsonAsync($"/api/trainers/{created.Trainer.Id}/account/temporary-password",
                new TemporaryPasswordRequest(TempPassword));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True((await factory.LoginAsync(created.Trainer.Email, TempPassword)).User.MustChangePassword);
        }

        [Fact]
        public async Task TemporaryPassword_ThatIsWeak_Returns400()
        {
            var memberId = await NewMemberAsync();

            var response = await _admin.PostAsJsonAsync($"/api/members/{memberId}/account/temporary-password", new TemporaryPasswordRequest("short"));

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        [Fact]
        public async Task CreateAdmin_WeakTemporaryPassword_Returns400()
        {
            var response = await _superAdmin.PostAsJsonAsync("/api/users/admins", new CreateAdminRequest("Desk Admin", TestData.UniqueEmail(), "abc"));

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        [Fact]
        public async Task TemporaryPassword_ForASuperAdmin_Returns403()
        {
            var page = await _superAdmin.GetFromJsonAsync<GymManagementBLL.Common.PagedResult<UserResponse>>("/api/users?role=SuperAdmin", Json);
            var superAdminId = page!.Items.Single(u => u.Email == ApiFactory.SuperAdminEmail).Id;

            var response = await _superAdmin.PostAsJsonAsync($"/api/users/{superAdminId}/temporary-password", new TemporaryPasswordRequest(TempPassword));

            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "User.CannotChangeSuperAdminPassword");
        }

        [Theory]
        [InlineData(AppRoles.Member)]
        [InlineData(AppRoles.Trainer)]
        public async Task TemporaryPassword_AsNonAdmin_Returns403(string role)
        {
            var client = await factory.CreateClientForRoleAsync(role);

            var response = await client.PostAsJsonAsync("/api/members/1/account/temporary-password", new TemporaryPasswordRequest(TempPassword));

            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        #endregion

        #region Email branding from the settings

        [Fact]
        public async Task InviteEmail_UsesTheGymNameAndColourFromTheSettings()
        {
            var name = TestData.UniqueName("Iron House");
            var put = await _admin.PutAsJsonAsync("/api/settings/gym", GymSettingsTests.Seed with { GymName = name, BrandColor = "#B91C1C" }, Json);
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            try
            {
                var email = TestData.UniqueEmail();
                await _superAdmin.PostAsJsonAsync("/api/users/admins", new CreateAdminRequest("Desk Admin", email));

                var message = factory.Emails.LastSentTo(email);
                Assert.Equal("You're invited to " + name, message.Subject);
                Assert.Contains("#B91C1C", message.HtmlBody);
            }
            finally
            {
                await _admin.PutAsJsonAsync("/api/settings/gym", GymSettingsTests.Seed, Json);
            }
        }

        #endregion
    }
}
