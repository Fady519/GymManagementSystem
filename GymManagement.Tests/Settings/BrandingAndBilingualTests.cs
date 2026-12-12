using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Settings;
using GymManagementBLL.DTOs.Categories;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.Plans;
using GymManagementBLL.DTOs.Sessions;
using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Settings
{
    /// <summary>Logo / hero image uploads, the Google Maps embed setting and bilingual plans, programs and classes.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class BrandingAndBilingualTests(ApiFactory factory) : IAsyncLifetime
    {
        private HttpClient _admin = null!;

        public async Task InitializeAsync() => _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);

        public async Task DisposeAsync()
        {
            await _admin.DeleteAsync("/api/settings/logo");
            await _admin.DeleteAsync("/api/settings/hero-image");
            await _admin.PutAsJsonAsync("/api/settings/gym", GymSettingsTests.Seed, Json);
        }

        private static MultipartFormDataContent Image(byte[]? bytes = null)
        {
            var content = bytes ?? [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return new MultipartFormDataContent { { file, "file", "logo.png" } };
        }

        #region Logo and hero image

        [Theory]
        [InlineData("logo")]
        [InlineData("hero-image")]
        public async Task Upload_ReplacesAndRemovesTheImage(string kind)
        {
            var first = await (await _admin.PutAsync($"/api/settings/{kind}", Image())).ReadAsAsync<GymSettingsResponse>();
            var url = kind == "logo" ? first.LogoUrl : first.HeroImageUrl;
            Assert.StartsWith("/uploads/branding/", url);

            // Public and served as a file.
            var publicGym = await factory.CreateHttpsClient().GetFromJsonAsync<GymSettingsResponse>("/api/public/gym", Json);
            Assert.Equal(url, kind == "logo" ? publicGym!.LogoUrl : publicGym!.HeroImageUrl);
            Assert.Equal(HttpStatusCode.OK, (await factory.CreateHttpsClient().GetAsync(url)).StatusCode);

            var second = await (await _admin.PutAsync($"/api/settings/{kind}", Image())).ReadAsAsync<GymSettingsResponse>();
            Assert.NotEqual(url, kind == "logo" ? second.LogoUrl : second.HeroImageUrl);
            Assert.False(File.Exists(Path.Combine(ApiFactory.UploadsPath, "branding", Path.GetFileName(url!))));

            var removed = await (await _admin.DeleteAsync($"/api/settings/{kind}")).ReadAsAsync<GymSettingsResponse>();
            Assert.Null(kind == "logo" ? removed.LogoUrl : removed.HeroImageUrl);
        }

        [Fact]
        public async Task Upload_NotAnImage_Returns400()
            => await AssertProblemAsync(await _admin.PutAsync("/api/settings/logo", Image("MZ not an image"u8.ToArray())),
                HttpStatusCode.BadRequest, "File.NotAnImage");

        [Fact]
        public async Task Upload_AsMember_Returns403()
        {
            var member = await factory.CreateClientForRoleAsync(AppRoles.Member);
            await AssertProblemAsync(await member.PutAsync("/api/settings/logo", Image()), HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        [Fact]
        public async Task LogoIsUsedInTheEmailHeader()
        {
            var settings = await (await _admin.PutAsync("/api/settings/logo", Image())).ReadAsAsync<GymSettingsResponse>();
            var email = TestData.UniqueEmail();

            var superAdmin = await factory.CreateClientForRoleAsync(AppRoles.SuperAdmin);
            await superAdmin.PostAsJsonAsync("/api/users/admins", new GymManagementBLL.DTOs.Users.CreateAdminRequest("Desk Admin", email));

            Assert.Contains(settings.LogoUrl!, factory.Emails.LastSentTo(email).HtmlBody);
        }

        #endregion

        #region Map embed

        [Theory]
        [InlineData("https://www.google.com/maps/embed?pb=!1m18!1m12")]
        [InlineData("https://maps.google.com/maps?q=Cairo&output=embed")]
        public async Task MapEmbed_GoogleMapsLinks_AreSaved(string url)
        {
            var response = await _admin.PutAsJsonAsync("/api/settings/gym", GymSettingsTests.Seed with { MapEmbedUrl = url }, Json);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(url, (await response.ReadAsAsync<GymSettingsResponse>()).MapEmbedUrl);
        }

        [Theory]
        [InlineData("http://www.google.com/maps/embed?pb=1")]
        [InlineData("https://evil.example.com/maps/embed?pb=1")]
        [InlineData("https://www.google.com.evil.com/maps/embed")]
        [InlineData("https://www.google.com/search?q=gym")]
        [InlineData("javascript:alert(1)")]
        public async Task MapEmbed_OtherLinks_Return400(string url)
        {
            var response = await _admin.PutAsJsonAsync("/api/settings/gym", GymSettingsTests.Seed with { MapEmbedUrl = url }, Json);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        #endregion

        #region Bilingual content

        [Fact]
        public async Task Plan_ArabicNameAndDescription_RoundTrip_AndAreCopiedOntoMemberships()
        {
            var created = await (await _admin.PostAsJsonAsync("/api/plans", new CreatePlanRequest(
                TestData.UniqueName(), "Monthly access", 30, 350m, null, "  باقة شهرية  ", "دخول لمدة شهر"), Json)).ReadAsAsync<PlanResponse>();

            Assert.Equal("باقة شهرية", created.NameAr);
            Assert.Equal("دخول لمدة شهر", created.DescriptionAr);

            int memberId = 0;
            await factory.WithDbAsync(async db => memberId = (await TestData.AddMemberAsync(db)).Id);
            var membership = await (await _admin.PostAsJsonAsync("/api/memberships",
                new CreateMembershipRequest(memberId, created.Id, PaymentMethod.Cash, null), Json)).ReadAsAsync<MembershipResponse>();

            Assert.Equal("باقة شهرية", membership.PlanNameAr);
        }

        [Fact]
        public async Task SeededPlansAndPrograms_HaveArabicNames()
        {
            var plans = await factory.CreateHttpsClient().GetFromJsonAsync<List<PlanResponse>>("/api/plans", Json);
            var categories = await factory.CreateHttpsClient().GetFromJsonAsync<List<CategoryResponse>>("/api/categories", Json);

            Assert.Contains(plans!, p => p.Name == "Basic Plan" && p.NameAr == "الباقة الأساسية");
            Assert.Contains(categories!, c => c.Name == "Yoga" && c.NameAr == "يوجا");
        }

        [Fact]
        public async Task Category_ArabicNameAndDescriptions_RoundTrip()
        {
            var response = await _admin.PostAsJsonAsync("/api/categories",
                new SaveCategoryRequest(TestData.UniqueName("Pilates"), "بيلاتس", "Core and posture.", "تمارين الثبات والقوام."), Json);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.ReadAsAsync<CategoryResponse>();
            Assert.Equal("بيلاتس", created.NameAr);
            Assert.Equal("Core and posture.", created.Description);
            Assert.Equal("تمارين الثبات والقوام.", created.DescriptionAr);
        }

        [Fact]
        public async Task Session_ArabicDescription_RoundTrip_AndShowsTheProgramArabicName()
        {
            int trainerId = 0, categoryId = 0;
            await factory.WithDbAsync(async db =>
            {
                var trainer = await TestData.AddTrainerAsync(db, db.Categories.Single(c => c.Name == "Yoga").Id);
                trainerId = trainer.Id;
                categoryId = trainer.CategoryId;
            });
            var start = DateTime.UtcNow.Date.AddDays(20).AddHours(9);

            var response = await _admin.PostAsJsonAsync("/api/sessions",
                new SaveSessionRequest("Morning flow", 10, start, start.AddHours(1), categoryId, trainerId, "يوجا الصباح"), Json);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var session = await response.ReadAsAsync<SessionResponse>();
            Assert.Equal("يوجا الصباح", session.DescriptionAr);
            Assert.Equal("يوجا", session.CategoryNameAr);
        }

        [Fact]
        public async Task Plan_InvalidArabicName_Returns400()
        {
            var response = await _admin.PostAsJsonAsync("/api/plans",
                new CreatePlanRequest(TestData.UniqueName(), "Monthly access", 30, 350m, null, new string('ب', 51)), Json);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        }

        #endregion
    }
}
