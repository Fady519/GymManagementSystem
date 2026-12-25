using GymManagement.Tests.Infrastructure;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Analytics;
using GymManagementBLL.DTOs.CheckIns;
using GymManagementBLL.DTOs.Documents;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.Payments;
using GymManagementDAL.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Memberships
{
    /// <summary>A membership sold with a part payment: what is still due, paying it later, and where it shows.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class AmountDueTests(ApiFactory factory) : MembershipTestBase(factory)
    {
        private async Task<MembershipResponse> BuyPartAsync(int memberId, int planId, decimal paid)
        {
            var response = await Admin.PostAsJsonAsync("/api/memberships",
                new CreateMembershipRequest(memberId, planId, PaymentMethod.Cash, null, AmountPaid: paid), Json);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return await response.ReadAsAsync<MembershipResponse>();
        }

        private Task<HttpResponseMessage> CollectAsync(int id, decimal amount, PaymentMethod method = PaymentMethod.Cash)
            => Admin.PostAsJsonAsync($"/api/memberships/{id}/payments", new CollectPaymentRequest(amount, method), Json);

        [Fact]
        public async Task PartPayment_LeavesTheRestDue_AndCollectingInParts_PaysItOff()
        {
            var plan = await NewPlanAsync(price: 600);
            var membership = await BuyPartAsync(await NewMemberAsync(), plan.Id, paid: 200);

            Assert.Equal(600, membership.PricePaid);
            Assert.Equal(400, membership.AmountDue);
            Assert.Equal(200, Assert.Single((await GetDetailsAsync(membership.Id)).Payments).Amount);

            var first = await CollectAsync(membership.Id, 150, PaymentMethod.InstaPay);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            var payment = await first.ReadAsAsync<PaymentResponse>();
            Assert.Equal(PaymentType.Installment, payment.Type);
            Assert.Equal(150, payment.Amount);

            var receipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{payment.Id}/receipt", Json);
            Assert.Equal(250, receipt!.AmountDueAfter);

            Assert.Equal(HttpStatusCode.BadRequest, (await CollectAsync(membership.Id, 251)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await CollectAsync(membership.Id, 250)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await CollectAsync(membership.Id, 1)).StatusCode);

            var details = await GetDetailsAsync(membership.Id);
            Assert.Equal(0, details.Membership.AmountDue);
            Assert.Equal(600, details.Payments.Sum(p => p.Amount));
        }

        [Fact]
        public async Task NothingPaid_SavesNoPayment_AndMoreThanThePrice_IsRefused()
        {
            var plan = await NewPlanAsync(price: 300);

            var tooMuch = await Admin.PostAsJsonAsync("/api/memberships",
                new CreateMembershipRequest(await NewMemberAsync(), plan.Id, PaymentMethod.Cash, null, AmountPaid: 301), Json);
            Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);

            var membership = await BuyPartAsync(await NewMemberAsync(), plan.Id, paid: 0);
            Assert.Equal(300, membership.AmountDue);
            Assert.Empty((await GetDetailsAsync(membership.Id)).Payments);
        }

        [Fact]
        public async Task Cancel_RefundsOnlyWhatWasPaid_AndClearsTheAmountDue()
        {
            var plan = await NewPlanAsync(price: 500);
            var membership = await BuyPartAsync(await NewMemberAsync(), plan.Id, paid: 100);

            Assert.Equal(HttpStatusCode.BadRequest, (await CancelAsync(membership.Id, refund: 101, PaymentMethod.Cash)).StatusCode);

            var cancelled = await CancelAsync(membership.Id, refund: 100, PaymentMethod.Cash);
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
            Assert.Equal(0, (await cancelled.ReadAsAsync<MembershipResponse>()).AmountDue);
            Assert.Equal(HttpStatusCode.Conflict, (await CollectAsync(membership.Id, 50)).StatusCode);
        }

        [Fact]
        public async Task CheckIn_IsAllowed_AndShowsTheAmountDue()
        {
            var plan = await NewPlanAsync(price: 400);
            var memberId = await NewMemberAsync();
            await BuyPartAsync(memberId, plan.Id, paid: 300);

            var code = "";
            await Factory.WithDbAsync(async db => code = await db.Members.Where(m => m.Id == memberId).Select(m => m.CheckInToken).FirstAsync());
            var response = await Admin.PostAsJsonAsync("/api/check-ins", new CheckInRequest(code), Json);
            var result = await response.ReadAsAsync<CheckInResultResponse>();

            Assert.Equal(CheckInResult.Allowed, result.Result);
            Assert.Equal(100, result.AmountDue);
        }

        [Fact]
        public async Task OwnerSeesTheTotalDue_StaffOnlyHowManyOwe_AndTheListFilters()
        {
            var plan = await NewPlanAsync(price: 700);
            var membership = await BuyPartAsync(await NewMemberAsync(), plan.Id, paid: 500);

            var owner = await Owner.GetFromJsonAsync<AnalyticsSummaryResponse>("/api/analytics/summary", Json);
            var staff = await Admin.GetFromJsonAsync<AnalyticsSummaryResponse>("/api/analytics/summary", Json);
            Assert.True(owner!.AmountDueTotal >= 200);
            Assert.True(owner.MembersWithDue >= 1);
            Assert.Null(staff!.AmountDueTotal);
            Assert.True(staff.MembersWithDue >= 1);

            var list = await Admin.GetFromJsonAsync<PagedResult<MembershipResponse>>("/api/memberships?hasDue=true&pageSize=100", Json);
            Assert.Contains(list!.Items, m => m.Id == membership.Id);
            Assert.All(list.Items, m => Assert.True(m.AmountDue > 0));
        }

        [Fact]
        public async Task Renewal_CanAlsoBePartPaid()
        {
            var plan = await NewPlanAsync(price: 300);
            var memberId = await NewMemberAsync();
            var old = await InsertMembershipAsync(memberId, plan, DateTime.UtcNow.AddDays(-40), DateTime.UtcNow.AddDays(-10));

            var response = await Admin.PostAsJsonAsync($"/api/memberships/{old.Id}/renew",
                new RenewMembershipRequest(null, PaymentMethod.Cash, null, AmountPaid: 120), Json);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(180, (await response.ReadAsAsync<MembershipResponse>()).AmountDue);
        }
    }
}
