using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Auth;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Auth
{
    /// <summary>
    /// People on different devices / browsers never affect each other's sessions: each client has its own
    /// refresh cookie, and logins, logouts, registrations, password changes or a stolen-token alarm of one user
    /// never sign out anybody else. ("The admin must not get kicked out because someone else signs in.")
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class MultiUserIsolationTests(ApiFactory factory)
    {
        /// <summary>One device: its own cookie jar (the refresh cookie) and its own access token.</summary>
        private sealed class Device(ApiFactory factory)
        {
            public HttpClient Http { get; } = factory.CreateHttpsClient();
            public string? Cookie { get; private set; }
            public string? AccessToken { get; private set; }
            public AuthResponse? LastAuth { get; private set; }

            public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
            {
                var request = new HttpRequestMessage(method, url);
                if (body is not null)
                    request.Content = JsonContent.Create(body);
                if (Cookie is not null)
                    request.Headers.Add("Cookie", Cookie);
                if (AccessToken is not null)
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);

                var response = await Http.SendAsync(request);
                if (GetRefreshCookie(response) is { } cookie)
                    Cookie = cookie;
                if (url.StartsWith("/api/auth/") && response.IsSuccessStatusCode && response.Content.Headers.ContentLength != 0
                    && response.Content.Headers.ContentType?.MediaType == "application/json")
                {
                    LastAuth = await response.ReadAsAsync<AuthResponse>();
                    AccessToken = LastAuth.AccessToken;
                }
                return response;
            }

            public Task<HttpResponseMessage> LoginAsync(string email, string password = ApiFactory.DefaultPassword)
                => SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(email, password));

            public Task<HttpResponseMessage> RefreshAsync() => SendAsync(HttpMethod.Post, "/api/auth/refresh");
        }

        [Fact]
        public async Task OtherUsersSigningInOutAndRegistering_NeverSignTheAdminOut()
        {
            var adminEmail = await factory.CreateUserAsync(AppRoles.Admin);
            var memberEmail = await factory.CreateUserAsync(AppRoles.Member);

            var admin = new Device(factory);
            Assert.Equal(HttpStatusCode.OK, (await admin.LoginAsync(adminEmail)).StatusCode);

            // Another person, on another device: logs in, refreshes, logs out, logs in again, registers a new account,
            // changes their password, and even replays an old refresh token (the stolen-token alarm).
            var member = new Device(factory);
            Assert.Equal(HttpStatusCode.OK, (await member.LoginAsync(memberEmail)).StatusCode);
            var oldMemberCookie = member.Cookie;
            Assert.Equal(HttpStatusCode.OK, (await member.RefreshAsync()).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await member.SendAsync(HttpMethod.Post, "/api/auth/logout")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await member.LoginAsync(memberEmail)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await member.SendAsync(HttpMethod.Post, "/api/auth/change-password",
                new ChangePasswordRequest(ApiFactory.DefaultPassword, "Changed@Pass2026"))).StatusCode);

            var replay = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            replay.Headers.Add("Cookie", oldMemberCookie!);
            Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateHttpsClient().SendAsync(replay)).StatusCode);

            var newcomer = new Device(factory);
            Assert.Equal(HttpStatusCode.Created, (await newcomer.SendAsync(HttpMethod.Post, "/api/auth/register", new RegisterRequest(
                "Brand New", TestData.UniqueEmail(), TestData.UniquePhone(), ApiFactory.DefaultPassword,
                new DateOnly(2001, 1, 1), Gender.Female))).StatusCode);

            // The admin is still signed in: the access token works, and the refresh cookie still refreshes.
            Assert.Equal(HttpStatusCode.OK, (await admin.SendAsync(HttpMethod.Get, "/api/members")).StatusCode);
            var refreshed = await admin.RefreshAsync();
            Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
            Assert.Equal(adminEmail, admin.LastAuth!.User.Email);
            Assert.Equal(HttpStatusCode.OK, (await admin.SendAsync(HttpMethod.Get, "/api/auth/me")).StatusCode);

            // The member's own replay alarm signed out only the member's sessions.
            Assert.Equal(HttpStatusCode.Unauthorized, (await member.RefreshAsync()).StatusCode);
        }

        [Fact]
        public async Task TheSameAdmin_OnTwoDevices_StaysSignedInOnBoth_WhenOneLogsOut()
        {
            var adminEmail = await factory.CreateUserAsync(AppRoles.Admin);
            var laptop = new Device(factory);
            var phone = new Device(factory);
            Assert.Equal(HttpStatusCode.OK, (await laptop.LoginAsync(adminEmail)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await phone.LoginAsync(adminEmail)).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await phone.SendAsync(HttpMethod.Post, "/api/auth/logout")).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await laptop.RefreshAsync()).StatusCode);
        }
    }
}
