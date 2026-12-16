using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Memberships;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.CheckIns;
using GymManagementBLL.DTOs.Documents;
using GymManagementBLL.DTOs.Members;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementBLL.DTOs.Payments;
using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Memberships
{
    /// <summary>
    /// A new membership can start today or on a later day (up to MaxStartDelayDays): admin sell / renew, member payment
    /// requests and online checkout. A membership that hasn't started yet counts as running (one at a time), is shown
    /// as Upcoming, refuses check-in before its start, and keeps the real dates on receipts.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class MembershipStartDateTests(ApiFactory factory) : MembershipTestBase(factory), IAsyncLifetime
    {
        private static readonly PaymentSettingsDto Instructions = new(
            InstaPayEnabled: true, InstaPayAddress: "powerfitness@instapay",
            WalletEnabled: false, WalletNumbers: null,
            BankTransferEnabled: false, BankDetailsEn: null, BankDetailsAr: null,
            PaymentNotesEn: null, PaymentNotesAr: null);

        async Task IAsyncLifetime.InitializeAsync()
        {
            await InitializeAsync();
            Assert.Equal(HttpStatusCode.OK, (await Admin.PutAsJsonAsync("/api/settings/payments", Instructions, Json)).StatusCode);
        }

        private GymTimeZone GymTime => Factory.Services.GetRequiredService<GymTimeZone>();
        private DateOnly Today => GymTime.LocalDate(DateTime.UtcNow);
        private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd");

        private Task<HttpResponseMessage> SellAsync(int memberId, int planId, DateOnly? start)
            => Admin.PostAsJsonAsync("/api/memberships", new CreateMembershipRequest(memberId, planId, PaymentMethod.Cash, null, null, start), Json);

        private static MultipartFormDataContent RequestForm(int planId, DateOnly? start)
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent(planId.ToString()), "planId" },
                { new StringContent(nameof(PaymentMethod.InstaPay)), "method" },
                { new StringContent("IPN-START-1"), "reference" },
            };
            if (start is not null)
                form.Add(new StringContent(Iso(start.Value)), "startDate");
            return form;
        }

        private async Task<(int MemberId, HttpClient Client)> NewMemberClientAsync()
        {
            var memberId = await NewMemberAsync();
            return (memberId, await Factory.CreateClientForMemberAsync(memberId));
        }

        [Fact]
        public async Task Admin_SellsWithALaterStart_MembershipIsUpcoming_AndCountsAsRunning()
        {
            var plan = await NewPlanAsync(400, days: 30);
            var memberId = await NewMemberAsync();
            var day = Today.AddDays(5);

            var response = await SellAsync(memberId, plan.Id, day);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var membership = await response.ReadAsAsync<MembershipResponse>();

            Assert.Equal(MembershipState.Upcoming, membership.State);
            Assert.Equal(GymTime.StartOfDayUtc(day), membership.StartDate);
            Assert.Equal(GymTime.StartOfDayUtc(day).AddDays(30), membership.EndDate);

            // One membership at a time: the upcoming one blocks a second sale.
            await AssertProblemAsync(await SellAsync(memberId, plan.Id, null), HttpStatusCode.Conflict, "Membership.AlreadyHasMembership");

            // The member shows as Upcoming with the start, in the list and the profile.
            var member = await Admin.GetFromJsonAsync<MemberResponse>($"/api/members/{memberId}", Json);
            Assert.Equal(MemberMembershipState.Upcoming, member!.MembershipState);
            Assert.Equal(GymTime.StartOfDayUtc(day), member.UpcomingStartsAt);
            var list = await Admin.GetFromJsonAsync<PagedResult<MemberListItem>>("/api/members?membershipState=Upcoming&pageSize=100", Json);
            Assert.Contains(list!.Items, m => m.Id == memberId && m.UpcomingStartsAt == GymTime.StartOfDayUtc(day));

            // The receipt shows the real period.
            var payment = (await Admin.GetFromJsonAsync<PagedResult<PaymentResponse>>($"/api/payments?memberId={memberId}", Json))!.Items.Single();
            var receipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{payment.Id}/receipt", Json);
            Assert.Equal(membership.StartDate, receipt!.MembershipStartDate);
            Assert.Equal(membership.EndDate, receipt.MembershipEndDate);
        }

        [Fact]
        public async Task StartDate_MustBeBetweenToday_AndTheRule()
        {
            var plan = await NewPlanAsync();
            var memberId = await NewMemberAsync();

            await AssertProblemAsync(await SellAsync(memberId, plan.Id, Today.AddDays(-1)), HttpStatusCode.BadRequest, "Membership.StartDateInPast");
            await AssertProblemAsync(await SellAsync(memberId, plan.Id, Today.AddDays(31)), HttpStatusCode.BadRequest, "Membership.StartDateTooLate");

            // Today = starts now.
            var today = await (await SellAsync(memberId, plan.Id, Today)).ReadAsAsync<MembershipResponse>();
            Assert.Equal(MembershipState.Active, today.State);
            Assert.True(today.StartDate <= DateTime.UtcNow);
        }

        [Fact]
        public async Task TheRule_IsEditable_AndPublic()
        {
            var rules = (await Admin.GetFromJsonAsync<BusinessRulesDto>("/api/public/rules", Json))!;
            Assert.Equal(30, rules.MaxStartDelayDays);
            try
            {
                Assert.Equal(HttpStatusCode.OK, (await Admin.PutAsJsonAsync("/api/settings/rules", rules with { MaxStartDelayDays = 2 }, Json)).StatusCode);
                var plan = await NewPlanAsync();
                await AssertProblemAsync(await SellAsync(await NewMemberAsync(), plan.Id, Today.AddDays(3)), HttpStatusCode.BadRequest, "Membership.StartDateTooLate");
                Assert.Equal(HttpStatusCode.Created, (await SellAsync(await NewMemberAsync(), plan.Id, Today.AddDays(2))).StatusCode);

                await AssertProblemAsync(await Admin.PutAsJsonAsync("/api/settings/rules", rules with { MaxStartDelayDays = 366 }, Json),
                    HttpStatusCode.BadRequest, "Validation.Failed");
            }
            finally
            {
                await Admin.PutAsJsonAsync("/api/settings/rules", rules, Json);
            }
        }

        [Fact]
        public async Task Renew_AnEndedMembership_CanStartLater()
        {
            var plan = await NewPlanAsync(300, days: 30);
            var memberId = await NewMemberAsync();
            var ended = await InsertMembershipAsync(memberId, plan, DateTime.UtcNow.AddDays(-40), DateTime.UtcNow.AddDays(-10));

            var response = await Admin.PostAsJsonAsync($"/api/memberships/{ended.Id}/renew",
                new RenewMembershipRequest(null, PaymentMethod.Card, null, null, Today.AddDays(7)), Json);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var renewal = await response.ReadAsAsync<MembershipResponse>();
            Assert.Equal(MembershipState.Upcoming, renewal.State);
            Assert.Equal(GymTime.StartOfDayUtc(Today.AddDays(7)), renewal.StartDate);
        }

        [Fact]
        public async Task CancelBeforeTheStart_AllowsAFullRefund()
        {
            var plan = await NewPlanAsync(500);
            var memberId = await NewMemberAsync();
            var membership = await (await SellAsync(memberId, plan.Id, Today.AddDays(3))).ReadAsAsync<MembershipResponse>();

            await AssertProblemAsync(await FreezeAsync(membership.Id, 5), HttpStatusCode.Conflict, "Membership.NotActive");

            var cancelled = await CancelAsync(membership.Id, refund: 500, PaymentMethod.Cash, "Changed plans");
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
            Assert.Equal(MembershipState.Cancelled, (await cancelled.ReadAsAsync<MembershipResponse>()).State);
        }

        [Fact]
        public async Task MemberRequest_WithALaterStart_IsApprovedIntoAnUpcomingMembership_AndCheckInWaitsForIt()
        {
            var plan = await NewPlanAsync(350, days: 30);
            var (memberId, member) = await NewMemberClientAsync();
            var day = Today.AddDays(5);

            var created = await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, day));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var request = await created.ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(day, request.RequestedStartDate);
            Assert.Equal(day, request.StartsOn);

            var approved = await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve", new ApprovePaymentRequestRequest(null), Json);
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
            var result = await approved.ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(GymTime.StartOfDayUtc(day), result.MembershipStartsAt);
            Assert.Equal(day, result.StartsOn);

            // Before the start, the desk refuses with the start date.
            var code = "";
            await Factory.WithDbAsync(async db => code = (await db.Members.SingleAsync(m => m.Id == memberId)).CheckInToken);
            var checkIn = await (await Admin.PostAsJsonAsync("/api/check-ins", new CheckInRequest(code))).ReadAsAsync<CheckInResultResponse>();
            Assert.Equal(CheckInResult.Denied, checkIn.Result);
            Assert.Equal(CheckInDenyReason.MembershipNotStarted, checkIn.DenyReason);
            Assert.Equal(GymTime.StartOfDayUtc(day), checkIn.StartsAt);
            Assert.Equal(plan.Name, checkIn.PlanName);

            // The member's pay page explains the upcoming membership.
            var options = await member.GetFromJsonAsync<PaymentOptionsResponse>("/api/me/payment-options", Json);
            Assert.False(options!.CanRequest);
            Assert.Equal(GymTime.StartOfDayUtc(day), options.CurrentMembershipStartsAt);
            Assert.Equal(plan.Name, options.CurrentPlanName);
        }

        [Fact]
        public async Task MemberRequest_RejectsDatesOutsideTheRule()
        {
            var plan = await NewPlanAsync();
            var (_, member) = await NewMemberClientAsync();
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, Today.AddDays(-1))),
                HttpStatusCode.BadRequest, "Membership.StartDateInPast");
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, Today.AddDays(45))),
                HttpStatusCode.BadRequest, "Membership.StartDateTooLate");
        }

        [Fact]
        public async Task ApprovedAfterTheRequestedDay_StartsToday()
        {
            var plan = await NewPlanAsync(250, days: 30);
            var (memberId, member) = await NewMemberClientAsync();
            var request = await (await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, Today.AddDays(2)))).ReadAsAsync<PaymentRequestResponse>();

            // The admin only gets to it after the chosen day.
            await Factory.WithDbAsync(async db =>
            {
                var row = await db.PaymentRequests.SingleAsync(r => r.Id == request.Id);
                row.RequestedStartDate = Today.AddDays(-3);
                await db.SaveChangesAsync();
            });
            var inbox = await Admin.GetFromJsonAsync<PaymentRequestResponse>($"/api/payment-requests/{request.Id}", Json);
            Assert.Equal(Today.AddDays(-3), inbox!.RequestedStartDate);
            Assert.Equal(Today, inbox.StartsOn);              // "will start today"

            var before = DateTime.UtcNow;
            var approved = await (await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest(null), Json)).ReadAsAsync<PaymentRequestResponse>();
            Assert.True(approved.MembershipStartsAt >= before.AddSeconds(-5) && approved.MembershipStartsAt <= DateTime.UtcNow);

            await Factory.WithDbAsync(async db =>
            {
                var membership = await db.Memberships.SingleAsync(m => m.MemberId == memberId);
                Assert.Equal(membership.StartDate.AddDays(30), membership.EndDate);
            });
        }

        [Fact]
        public async Task OnlineCheckout_KeepsTheStartDate_OnTheServer()
        {
            await using var app = Factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Payments:Gateway:Provider"] = "Fake",
                })));
            var plan = await NewPlanAsync(600, days: 30);
            var memberId = await NewMemberAsync();
            var token = (await Factory.CreateClientForMemberAsync(memberId)).DefaultRequestHeaders.Authorization!.Parameter;
            var member = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            member.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var day = Today.AddDays(10);

            await AssertProblemAsync(await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id, Today.AddDays(99)), Json),
                HttpStatusCode.BadRequest, "Membership.StartDateTooLate");

            var checkout = await (await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id, day), Json))
                .ReadAsAsync<OnlineCheckoutResponse>();
            var reference = checkout.CheckoutUrl.Split("ref=")[1];
            var paid = await (await member.PostAsJsonAsync("/api/payments/gateway/fake/complete",
                new FakeGatewayPaymentRequest(reference, true), Json)).ReadAsAsync<PaymentRequestResponse>();

            Assert.Equal(PaymentRequestStatus.Approved, paid.Status);
            await Factory.WithDbAsync(async db =>
            {
                var membership = await db.Memberships.SingleAsync(m => m.MemberId == memberId);
                Assert.Equal(GymTime.StartOfDayUtc(day), membership.StartDate);
                Assert.Equal(GymTime.StartOfDayUtc(day).AddDays(30), membership.EndDate);
            });
        }
    }
}
