using GymManagement.Tests.Infrastructure;
using GymManagementAPI.Infrastructure;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Auth;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Security
{
    /// <summary>
    /// Phase 3 security review: temporary passwords enforced by the API, CSRF origin check on the cookie
    /// endpoints, upload sanitising (structure + metadata) and the production configuration guard.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class HardeningTests(ApiFactory factory)
    {
        #region API root

        [Fact]
        public async Task ApiRoot_RedirectsToTheWebsite_InsteadOfA401()
        {
            var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

            var response = await client.GetAsync("/");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("http://localhost:3000/", response.Headers.Location?.ToString());
        }

        #endregion

        #region Temporary password (MustChangePassword)

        [Fact]
        public async Task TemporaryPassword_BlocksEveryEndpoint_UntilItIsChanged()
        {
            var email = await factory.CreateUserAsync(AppRoles.Admin, mustChangePassword: true);
            var login = await factory.LoginAsync(email);
            Assert.True(ReadJwtPayload(login.AccessToken).TryGetProperty(AppClaims.MustChangePassword, out _));

            var client = ApiFactory.WithToken(factory.CreateHttpsClient(), login.AccessToken);

            // Everything that isn't "change your password" is refused...
            await AssertProblemAsync(await client.GetAsync("/api/members"), HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");
            await AssertProblemAsync(await client.GetAsync("/api/settings/gym"), HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");
            await AssertProblemAsync(await client.PutAsJsonAsync("/api/account", new { fullName = "Hacker" }),
                HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");

            // ...but the account page still works, and public pages stay public.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/account")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/public/gym")).StatusCode);

            var changed = await client.PostAsJsonAsync("/api/auth/change-password",
                new ChangePasswordRequest(ApiFactory.DefaultPassword, "MyOwnPass@2026"));
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            var fresh = await changed.ReadAsAsync<AuthResponse>();
            Assert.False(ReadJwtPayload(fresh.AccessToken).TryGetProperty(AppClaims.MustChangePassword, out _));

            var unlocked = ApiFactory.WithToken(factory.CreateHttpsClient(), fresh.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await unlocked.GetAsync("/api/members")).StatusCode);
        }

        #endregion

        #region CSRF: origin check on the cookie endpoints

        [Fact]
        public async Task Refresh_FromAnotherWebsite_Returns403_EvenWithAValidCookie()
        {
            var email = await factory.CreateUserAsync(AppRoles.Member);
            var login = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/login",
                new LoginRequest(email, ApiFactory.DefaultPassword));
            var cookie = GetRefreshCookie(login)!;

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            request.Headers.Add("Cookie", cookie);
            request.Headers.Add("Origin", "https://evil.example");
            var response = await factory.CreateHttpsClient().SendAsync(request);
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.UntrustedOrigin");

            var crossSite = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
            crossSite.Headers.Add("Cookie", cookie);
            crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
            Assert.Equal(HttpStatusCode.Forbidden, (await factory.CreateHttpsClient().SendAsync(crossSite)).StatusCode);

            // The real website (Email:FrontendBaseUrl) is trusted, and the cookie still works there.
            var fromSite = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            fromSite.Headers.Add("Cookie", cookie);
            fromSite.Headers.Add("Origin", "http://localhost:3000");
            Assert.Equal(HttpStatusCode.OK, (await factory.CreateHttpsClient().SendAsync(fromSite)).StatusCode);
        }

        [Fact]
        public async Task Refresh_FromATabStillShowingTheOldAccount_ChangesNothing()
        {
            // Two accounts signed in one after the other in the same browser: the cookie is now B's.
            var emailA = await factory.CreateUserAsync(AppRoles.Admin);
            var emailB = await factory.CreateUserAsync(AppRoles.Member);
            var loginA = await factory.LoginAsync(emailA);
            var userIdA = ReadJwtPayload(loginA.AccessToken).GetProperty(AppClaims.UserId).GetString();
            var loginB = await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(emailB, ApiFactory.DefaultPassword));
            var cookieB = GetRefreshCookie(loginB)!;

            // The old admin tab refreshes, saying who it thinks it is: refused, and B's cookie isn't touched or revoked.
            var stale = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            stale.Headers.Add("Cookie", cookieB);
            stale.Headers.Add("X-Session-User", userIdA);
            var refused = await factory.CreateHttpsClient().SendAsync(stale);
            await AssertProblemAsync(refused, HttpStatusCode.Conflict, "Auth.SessionChanged");
            Assert.False(refused.Headers.Contains("Set-Cookie"));

            // B's own tab still refreshes fine with the same cookie.
            var fresh = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            fresh.Headers.Add("Cookie", cookieB);
            var ok = await factory.CreateHttpsClient().SendAsync(fresh);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Equal(emailB, (await ok.ReadAsAsync<AuthResponse>()).User.Email);
        }

        #endregion

        #region Invite language

        [Fact]
        public async Task Invite_UsesTheLanguageOfTheAdminsPage_ForANewAccount()
        {
            var superAdmin = await factory.CreateClientForRoleAsync(AppRoles.SuperAdmin);
            var email = TestData.UniqueEmail();
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/admins")
            {
                Content = JsonContent.Create(new GymManagementBLL.DTOs.Users.CreateAdminRequest("Arabic Admin", email)),
            };
            request.Headers.Add("X-UI-Language", "ar");
            Assert.Equal(HttpStatusCode.Created, (await superAdmin.SendAsync(request)).StatusCode);

            var invite = factory.Emails.LastSentTo(email);
            Assert.Contains("dir=\"rtl\"", invite.HtmlBody);
            Assert.Contains("/ar/set-password", invite.HtmlBody);
        }

        #endregion

        #region Uploads

        private async Task<HttpClient> NewAdminAsync()
            => ApiFactory.WithToken(factory.CreateHttpsClient(),
                (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken);

        private static MultipartFormDataContent Form(byte[] bytes, string field = "photo", string fileName = "me.jpg")
        {
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return new MultipartFormDataContent { { file, field, fileName } };
        }

        [Fact]
        public async Task PhotoUpload_RemovesExifGpsAndComments_ButKeepsTheOrientation()
        {
            var admin = await NewAdminAsync();
            var original = TestImages.Jpeg(2048, orientation: 6, exifSecret: "GPS 30.0566N 31.3301E SECRET");

            var response = await admin.PutAsync("/api/account/photo", Form(original));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var photoUrl = (await response.ReadAsAsync<JsonElement>()).GetProperty("photoUrl").GetString()!;

            var served = await factory.CreateHttpsClient().GetAsync(photoUrl);
            Assert.Equal(HttpStatusCode.OK, served.StatusCode);
            Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Contains("sandbox", served.Headers.GetValues("Content-Security-Policy").Single());

            var bytes = await served.Content.ReadAsByteArrayAsync();
            var text = Encoding.ASCII.GetString(bytes);
            Assert.DoesNotContain("SECRET", text);
            Assert.DoesNotContain("Taken with a phone", text);       // the JPEG comment
            Assert.Contains("Exif", text);                            // a minimal EXIF block with only the orientation
            Assert.Equal([0xFF, 0xD8], bytes[..2]);
            Assert.Equal([0xFF, 0xD9], bytes[^2..]);
            Assert.True(bytes.Length < original.Length);
        }

        [Theory]
        [InlineData("html")]     // JPEG magic bytes followed by a web page
        [InlineData("truncated")]
        [InlineData("svg")]
        public async Task PhotoUpload_ThatOnlyLooksLikeAnImage_Returns400(string kind)
        {
            var admin = await NewAdminAsync();
            byte[] bytes = kind switch
            {
                "html" => [0xFF, 0xD8, 0xFF, 0xE0, .. Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>")],
                "truncated" => TestImages.Jpeg(512)[..200],
                _ => Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"),
            };

            var response = await admin.PutAsync("/api/account/photo", Form(bytes, fileName: "photo.jpg"));
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "File.NotAnImage");
        }

        [Fact]
        public async Task PngUpload_DropsTextChunksAndAnythingHiddenAfterTheEnd()
        {
            var admin = await NewAdminAsync();
            byte[] withPayload = [.. TestImages.Png("Author: secret person"), .. Encoding.ASCII.GetBytes("PK\x03\x04hidden.zip")];

            var response = await admin.PutAsync("/api/account/photo", Form(withPayload, fileName: "me.png"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var photoUrl = (await response.ReadAsAsync<JsonElement>()).GetProperty("photoUrl").GetString()!;
            Assert.EndsWith(".png", photoUrl);

            var text = Encoding.ASCII.GetString(await factory.CreateHttpsClient().GetByteArrayAsync(photoUrl));
            Assert.DoesNotContain("secret person", text);
            Assert.DoesNotContain("hidden.zip", text);
            Assert.EndsWith("IEND\0\0\0\0", text);
        }

        [Theory]
        [InlineData("page.html")]
        [InlineData("image.svg")]
        [InlineData("script.js")]
        public async Task UploadsFolder_NeverServesFilesThatAreNotImages(string fileName)
        {
            var folder = Path.Combine(ApiFactory.UploadsPath, "members");
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, fileName), "<script>alert(1)</script>");

            var response = await factory.CreateHttpsClient().GetAsync($"/uploads/members/{fileName}");

            // Not a served file: the request falls through to the API's "login required" fallback (401).
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Unauthorized });
            Assert.DoesNotContain("<script>", await response.Content.ReadAsStringAsync());
        }

        #endregion

        #region Production configuration

        private static IConfiguration Config(params (string Key, string? Value)[] values)
            => new ConfigurationBuilder()
                .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
                .Build();

        [Theory]
        [InlineData(null)]
        [InlineData("short-key")]
        [InlineData("change-me-change-me-change-me-change-me")]
        [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
        [InlineData("test-signing-key-that-is-long-enough-for-hmac-sha256")]
        public void ProductionCheck_RejectsWeakOrSampleJwtKeys(string? key)
            => Assert.Contains(ProductionSafetyChecks.Check(Config(("Jwt:Key", key))), p => p.StartsWith("Jwt:Key"));

        [Fact]
        public void ProductionCheck_AcceptsARandomKey_AndRefusesTheFakeGateway()
        {
            var randomKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
            Assert.Empty(ProductionSafetyChecks.Check(Config(("Jwt:Key", randomKey))));

            Assert.Contains(ProductionSafetyChecks.Check(Config(("Jwt:Key", randomKey), ("Payments:Gateway:Provider", "Fake"))),
                p => p.Contains("Fake"));
            Assert.Empty(ProductionSafetyChecks.Check(Config(("Jwt:Key", randomKey), ("Payments:Gateway:Provider", "Fake"),
                ("Payments:Gateway:AllowFakeInProduction", "true"))));
            Assert.Equal(2, ProductionSafetyChecks.Check(Config(("Jwt:Key", randomKey), ("Payments:Gateway:Provider", "Paymob"))).Count);
        }

        #endregion
    }
}
