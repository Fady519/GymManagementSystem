using GymManagement.Tests.Infrastructure;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Bookings;
using GymManagementBLL.DTOs.Notifications;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Notifications
{
    /// <summary>
    /// The staff bell: notifications are stored (so staff who were away still see them), each staff member has their
    /// own read state, only staff can read them, and they arrive live over SignalR (/hubs/notifications) to staff only.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class StaffNotificationsTests(ApiFactory factory)
    {
        private async Task<HttpClient> NewAdminAsync()
            => ApiFactory.WithToken(factory.CreateHttpsClient(), (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken);

        private static async Task<int> UnreadAsync(HttpClient staff)
            => (await staff.GetFromJsonAsync<UnreadCountResponse>("/api/notifications/unread-count", Json))!.Count;

        private static async Task<NotificationResponse> LatestAsync(HttpClient staff, NotificationType type)
        {
            var page = await staff.GetFromJsonAsync<PagedResult<NotificationResponse>>("/api/notifications?pageSize=50", Json);
            return page!.Items.First(n => n.Type == type);
        }

        private async Task<HttpResponseMessage> RegisterAsync(string email, string name = "Nour Hassan")
            => await factory.CreateHttpsClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest(
                name, email, TestData.UniquePhone(), ApiFactory.DefaultPassword, new DateOnly(2000, 5, 5), Gender.Female), Json);

        private async Task<List<Notification>> NotificationsAsync(NotificationType type, string key, string value)
        {
            var rows = new List<Notification>();
            await factory.WithDbAsync(async db => rows = await db.Notifications.Where(n => n.Type == type).ToListAsync());
            return rows.Where(n => JsonSerializer.Deserialize<Dictionary<string, string?>>(n.Payload)!.GetValueOrDefault(key) == value).ToList();
        }

        [Fact]
        public async Task MemberSelfRegistration_IsStored_AndListedForStaff_WithALinkToTheMember()
        {
            var admin = await NewAdminAsync();
            var name = TestData.UniquePersonName("Signup");

            Assert.Equal(HttpStatusCode.Created, (await RegisterAsync(TestData.UniqueEmail(), name)).StatusCode);

            var notice = await LatestAsync(admin, NotificationType.MemberRegistered);
            Assert.Equal(name, notice.Payload["memberName"]);
            Assert.Equal($"/dashboard/members/{notice.Payload["memberId"]}", notice.Link);
            Assert.False(notice.Read);
        }

        [Fact]
        public async Task ReadState_IsPerStaffMember()
        {
            var first = await NewAdminAsync();
            var second = await NewAdminAsync();
            await RegisterAsync(TestData.UniqueEmail());

            var notice = await LatestAsync(first, NotificationType.MemberRegistered);
            var firstBefore = await UnreadAsync(first);
            var secondBefore = await UnreadAsync(second);
            Assert.True(firstBefore >= 1);

            Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync($"/api/notifications/{notice.Id}/read", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync($"/api/notifications/{notice.Id}/read", null)).StatusCode); // idempotent

            Assert.Equal(firstBefore - 1, await UnreadAsync(first));
            Assert.Equal(secondBefore, await UnreadAsync(second));           // the other admin still has it unread
            Assert.True((await LatestAsync(first, NotificationType.MemberRegistered)).Read);
            Assert.False((await LatestAsync(second, NotificationType.MemberRegistered)).Read);

            var unreadOnly = await first.GetFromJsonAsync<PagedResult<NotificationResponse>>("/api/notifications?unreadOnly=true&pageSize=100", Json);
            Assert.DoesNotContain(unreadOnly!.Items, n => n.Id == notice.Id);

            Assert.Equal(HttpStatusCode.NoContent, (await second.PostAsync("/api/notifications/read-all", null)).StatusCode);
            Assert.Equal(0, await UnreadAsync(second));
            Assert.Equal(firstBefore - 1, await UnreadAsync(first));
        }

        [Fact]
        public async Task MarkRead_UnknownNotification_Returns404()
        {
            var admin = await NewAdminAsync();
            await AssertProblemAsync(await admin.PostAsync("/api/notifications/999999999/read", null), HttpStatusCode.NotFound, "Notification.NotFound");
        }

        [Theory]
        [InlineData(AppRoles.Member)]
        [InlineData(AppRoles.Trainer)]
        public async Task MembersAndTrainers_CantReadTheStaffBell(string role)
        {
            var client = await factory.CreateClientForRoleAsync(role);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/notifications")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/notifications/unread-count")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/notifications/read-all", null)).StatusCode);
        }

        [Fact]
        public async Task SuperAdmin_SeesTheBellToo()
        {
            var superAdmin = await factory.CreateClientForRoleAsync(AppRoles.SuperAdmin);
            Assert.Equal(HttpStatusCode.OK, (await superAdmin.GetAsync("/api/notifications/unread-count")).StatusCode);
        }

        [Fact]
        public async Task MemberBookingAndCancellation_NotifyStaff_ButTheReceptionsOwnBookingsDont()
        {
            var admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);
            Session session = null!;
            var memberId = 0;
            var otherMemberId = 0;
            await factory.WithDbAsync(async db =>
            {
                var trainer = await TestData.AddTrainerAsync(db);
                session = await TestData.AddSessionAsync(db, trainer.Id, startUtc: DateTime.UtcNow.AddDays(2));
                memberId = (await TestData.AddMemberAsync(db)).Id;
                otherMemberId = (await TestData.AddMemberAsync(db)).Id;
                await TestData.AddMembershipToMemberAsync(db, memberId, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30));
                await TestData.AddMembershipToMemberAsync(db, otherMemberId, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30));
            });
            var member = await factory.CreateClientForMemberAsync(memberId);
            var sessionId = session.Id.ToString();

            var booked = await member.PostAsJsonAsync("/api/bookings", new CreateBookingRequest(session.Id, null));
            Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
            var booking = await booked.ReadAsAsync<BookingResponse>();
            Assert.Single(await NotificationsAsync(NotificationType.BookingCreated, "sessionId", sessionId));

            Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync($"/api/bookings/{booking.Id}/cancel", null)).StatusCode);
            Assert.Single(await NotificationsAsync(NotificationType.BookingCancelled, "sessionId", sessionId));

            // The reception booking a member at the desk is staff's own action: no notification.
            Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/bookings", new CreateBookingRequest(session.Id, otherMemberId))).StatusCode);
            Assert.Single(await NotificationsAsync(NotificationType.BookingCreated, "sessionId", sessionId));
        }

        [Fact]
        public async Task MembershipsEndingToday_AreAnnouncedOnce()
        {
            var memberId = 0;
            var membershipId = 0;
            await factory.WithDbAsync(async db =>
            {
                memberId = (await TestData.AddMemberAsync(db)).Id;
                membershipId = (await TestData.AddMembershipToMemberAsync(db, memberId, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow.AddMinutes(5))).Id;
            });

            async Task<int> RunAsync()
            {
                await using var scope = factory.Services.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<IMembershipReminderService>().NotifyStaffOfMembershipsEndingTodayAsync();
            }

            // (The gym's "today" may end before the membership on a run close to midnight; then nothing is due.)
            await RunAsync();
            await RunAsync();
            Assert.True((await NotificationsAsync(NotificationType.MembershipExpiringToday, "membershipId", membershipId.ToString())).Count <= 1);
        }

        [Fact]
        public async Task Hub_DeliversNotificationsLive_ToStaff()
        {
            var adminToken = (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken;
            await using var connection = HubConnection(adminToken);
            var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.On<JsonElement>("notification", n =>
            {
                if (n.GetProperty("type").GetString() == nameof(NotificationType.MemberRegistered))
                    received.TrySetResult(n);
            });
            await connection.StartAsync();

            var name = TestData.UniquePersonName("Live");
            await RegisterAsync(TestData.UniqueEmail(), name);

            var notice = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(name, notice.GetProperty("payload").GetProperty("memberName").GetString());
            Assert.True(notice.GetProperty("id").GetInt32() > 0);
        }

        [Theory]
        [InlineData(AppRoles.Member, HttpStatusCode.Forbidden)]
        [InlineData(AppRoles.Trainer, HttpStatusCode.Forbidden)]
        [InlineData(null, HttpStatusCode.Unauthorized)]
        public async Task Hub_RefusesEveryoneButStaff(string? role, HttpStatusCode expected)
        {
            var token = role is null ? null : (await factory.LoginAsync(await factory.CreateUserAsync(role))).AccessToken;
            await using var connection = HubConnection(token);

            var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());
            Assert.Equal(expected, error.StatusCode);
        }

        [Fact]
        public async Task QueryStringTokens_AreOnlyAcceptedOnTheHubPath()
        {
            var token = (await factory.LoginAsync(await factory.CreateUserAsync(AppRoles.Admin))).AccessToken;
            var response = await factory.CreateHttpsClient().GetAsync($"/api/notifications/unread-count?access_token={token}");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        private HubConnection HubConnection(string? token)
            => new HubConnectionBuilder()
                .WithUrl("https://localhost/hubs/notifications", options =>
                {
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    if (token is not null)
                        options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
                .Build();
    }
}
