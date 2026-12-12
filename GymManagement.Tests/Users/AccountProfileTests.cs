using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Account;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Plans;
using GymManagementBLL.DTOs.Public;
using GymManagementBLL.DTOs.Trainers;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Users
{
    /// <summary>
    /// "My account" for every role (name, photo, trainer bio), trainer photos managed by admins
    /// (shown on the public coach cards) and the per-plan feature lines.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class AccountProfileTests(ApiFactory factory) : IAsyncLifetime
    {
        private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0];

        private HttpClient _admin = null!;

        public async Task InitializeAsync() => _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);

        public Task DisposeAsync() => Task.CompletedTask;

        private static MultipartFormDataContent Photo(byte[]? content = null)
        {
            var bytes = content ?? new byte[512];
            if (content is null)
                JpegHeader.CopyTo(bytes, 0);

            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return new MultipartFormDataContent { { file, "photo", "me.jpg" } };
        }

        private async Task<HttpClient> NewStaffClientAsync(string role)
        {
            var email = await factory.CreateUserAsync(role);
            return ApiFactory.WithToken(factory.CreateHttpsClient(), (await factory.LoginAsync(email)).AccessToken);
        }

        private async Task<(int TrainerId, HttpClient Client)> NewTrainerAsync()
        {
            var trainerId = 0;
            await factory.WithDbAsync(async db => trainerId = (await TestData.AddTrainerAsync(db)).Id);
            return (trainerId, await factory.CreateClientForTrainerAsync(trainerId));
        }

        #region My account

        [Theory]
        [InlineData(AppRoles.Admin)]
        [InlineData(AppRoles.SuperAdmin)]
        public async Task Staff_CanChangeTheirNameAndPhoto(string role)
        {
            var client = role == AppRoles.SuperAdmin
                ? await factory.CreateClientForRoleAsync(AppRoles.SuperAdmin)
                : await NewStaffClientAsync(role);

            var name = TestData.UniquePersonName("Desk");
            var updated = await client.PutAsJsonAsync("/api/account", new UpdateAccountProfileRequest(name), Json);
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            Assert.Equal(name, (await updated.ReadAsAsync<AccountProfileResponse>()).FullName);

            var photo = await client.PutAsync("/api/account/photo", Photo());
            Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
            var profile = await photo.ReadAsAsync<AccountProfileResponse>();
            Assert.StartsWith("/uploads/users/", profile.PhotoUrl);

            // The header (auth/me) shows the same name and photo.
            var me = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Json);
            Assert.Equal(name, me!.FullName);
            Assert.Equal(profile.PhotoUrl, me.PhotoUrl);

            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/account/photo")).StatusCode);
            Assert.Null((await client.GetFromJsonAsync<AccountProfileResponse>("/api/account", Json))!.PhotoUrl);
        }

        [Fact]
        public async Task Member_NameAndPhoto_AreSavedOnTheMemberProfile()
        {
            var memberId = 0;
            await factory.WithDbAsync(async db => memberId = (await TestData.AddMemberAsync(db)).Id);
            var client = await factory.CreateClientForMemberAsync(memberId);
            var name = TestData.UniquePersonName("Member");

            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/account", new UpdateAccountProfileRequest(name), Json)).StatusCode);
            var profile = await (await client.PutAsync("/api/account/photo", Photo())).ReadAsAsync<AccountProfileResponse>();

            Assert.Equal(memberId, profile.MemberId);
            Assert.StartsWith("/uploads/members/", profile.PhotoUrl);
            Assert.Null(profile.BioEn);

            // Reception sees the same name and photo.
            await factory.WithDbAsync(async db =>
            {
                var member = await db.Members.SingleAsync(m => m.Id == memberId);
                Assert.Equal(name, member.Name);
                Assert.NotNull(member.Photo);
            });
        }

        [Fact]
        public async Task Trainer_EditsOwnBio_AndPhoto_ShownOnThePublicCoachCards()
        {
            var (trainerId, client) = await NewTrainerAsync();

            var update = new UpdateAccountProfileRequest(TestData.UniquePersonName("Coach"), "Ten years of strength coaching.", "عشر سنوات في تدريب القوة.");
            var saved = await (await client.PutAsJsonAsync("/api/account", update, Json)).ReadAsAsync<AccountProfileResponse>();
            Assert.Equal(trainerId, saved.TrainerId);
            Assert.Equal(update.BioAr, saved.BioAr);

            var withPhoto = await (await client.PutAsync("/api/account/photo", Photo())).ReadAsAsync<AccountProfileResponse>();
            Assert.StartsWith("/uploads/trainers/", withPhoto.PhotoUrl);

            var cards = await factory.CreateHttpsClient().GetFromJsonAsync<List<PublicTrainerResponse>>("/api/public/trainers", Json);
            var card = Assert.Single(cards!, c => c.Id == trainerId);
            Assert.Equal(update.FullName, card.Name);
            Assert.Equal(update.BioEn, card.BioEn);
            Assert.Equal(withPhoto.PhotoUrl, card.PhotoUrl);
        }

        [Fact]
        public async Task UpdateAccount_InvalidName_Returns400()
        {
            var client = await NewStaffClientAsync(AppRoles.Admin);

            var response = await client.PutAsJsonAsync("/api/account", new UpdateAccountProfileRequest("R2-D2 <script>"), Json);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        [Fact]
        public async Task AccountPhoto_NotAnImage_Returns400()
        {
            var client = await NewStaffClientAsync(AppRoles.Admin);

            var response = await client.PutAsync("/api/account/photo", Photo("MZ this is not an image"u8.ToArray()));

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "File.NotAnImage");
        }

        [Fact]
        public async Task Account_WithoutToken_Returns401()
        {
            var response = await factory.CreateHttpsClient().GetAsync("/api/account");

            await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.Unauthenticated");
        }

        #endregion

        #region Trainer photo and bio (admin)

        [Fact]
        public async Task Admin_UploadsTrainerPhoto_AndEditsBio()
        {
            var (trainerId, _) = await NewTrainerAsync();

            var photo = await _admin.PutAsync($"/api/trainers/{trainerId}/photo", Photo());
            Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
            var trainer = await photo.ReadAsAsync<TrainerResponse>();
            Assert.StartsWith("/uploads/trainers/", trainer.PhotoUrl);

            var update = new SaveTrainerRequest(TestData.UniquePersonName("Coach"), trainer.Email, trainer.Phone, trainer.DateOfBirth, trainer.Gender,
                trainer.CategoryId, trainer.Address, "  Yoga and mobility.  ", null);
            var saved = await (await _admin.PutAsJsonAsync($"/api/trainers/{trainerId}", update, Json)).ReadAsAsync<TrainerResponse>();
            Assert.Equal("Yoga and mobility.", saved.BioEn);
            Assert.Null(saved.BioAr);
            Assert.Equal(trainer.PhotoUrl, saved.PhotoUrl);

            Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/trainers/{trainerId}/photo")).StatusCode);
            Assert.Null((await _admin.GetFromJsonAsync<TrainerResponse>($"/api/trainers/{trainerId}", Json))!.PhotoUrl);
        }

        [Fact]
        public async Task TrainerBio_TooLong_Returns400()
        {
            var (trainerId, _) = await NewTrainerAsync();
            var trainer = (await _admin.GetFromJsonAsync<TrainerResponse>($"/api/trainers/{trainerId}", Json))!;

            var update = new SaveTrainerRequest(TestData.UniquePersonName("Coach"), trainer.Email, trainer.Phone, trainer.DateOfBirth, trainer.Gender,
                trainer.CategoryId, null, new string('a', 301));

            await AssertProblemAsync(await _admin.PutAsJsonAsync($"/api/trainers/{trainerId}", update, Json),
                HttpStatusCode.BadRequest, "Validation.Failed");
        }

        [Fact]
        public async Task TrainerPhoto_AsTrainer_Returns403()
        {
            var (trainerId, client) = await NewTrainerAsync();

            await AssertProblemAsync(await client.PutAsync($"/api/trainers/{trainerId}/photo", Photo()),
                HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        #endregion

        #region Plan features

        [Fact]
        public async Task PlanFeatures_AreSavedInOrder_TrimmedAndShownPublicly()
        {
            var request = new CreatePlanRequest(TestData.UniqueName(), "Plan with features", 30, 450m,
            [
                new PlanFeatureDto("  Unlimited classes ", "حصص بلا حدود"),
                new PlanFeatureDto(null, "متابعة مع مدرب"),
                new PlanFeatureDto("   ", "  "), // empty in both languages: dropped
            ]);

            var created = await (await _admin.PostAsJsonAsync("/api/plans", request, Json)).ReadAsAsync<PlanResponse>();

            Assert.Equal(
                [new PlanFeatureDto("Unlimited classes", "حصص بلا حدود"), new PlanFeatureDto(null, "متابعة مع مدرب")],
                created.Features);

            var publicPlan = await factory.CreateHttpsClient().GetFromJsonAsync<PlanResponse>($"/api/plans/{created.Id}", Json);
            Assert.Equal(created.Features, publicPlan!.Features);

            // Updating replaces the list.
            var update = new UpdatePlanRequest(created.Name, created.Description, 30, 450m, [new PlanFeatureDto("Sauna", "ساونا")]);
            var updated = await (await _admin.PutAsJsonAsync($"/api/plans/{created.Id}", update, Json)).ReadAsAsync<PlanResponse>();
            Assert.Equal([new PlanFeatureDto("Sauna", "ساونا")], updated.Features);
        }

        [Fact]
        public async Task PlanWithoutFeatures_HasAnEmptyList()
        {
            var created = await (await _admin.PostAsJsonAsync("/api/plans",
                new CreatePlanRequest(TestData.UniqueName(), "No features", 30, 300m), Json)).ReadAsAsync<PlanResponse>();

            Assert.Empty(created.Features);
        }

        [Theory]
        [InlineData("too-many")]
        [InlineData("too-long")]
        public async Task PlanFeatures_Invalid_Returns400(string invalidCase)
        {
            List<PlanFeatureDto> features = invalidCase == "too-many"
                ? Enumerable.Range(1, 9).Select(i => new PlanFeatureDto($"Feature {i}", null)).ToList()
                : [new PlanFeatureDto(new string('x', 81), null)];

            var response = await _admin.PostAsJsonAsync("/api/plans",
                new CreatePlanRequest(TestData.UniqueName(), "Bad features", 30, 300m, features), Json);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        #endregion
    }
}
