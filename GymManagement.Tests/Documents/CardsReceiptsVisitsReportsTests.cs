using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Memberships;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.DTOs.Documents;
using GymManagementBLL.DTOs.Members;
using GymManagementBLL.DTOs.Payments;
using GymManagementBLL.DTOs.Reports;
using GymManagementBLL.DTOs.Visits;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Documents
{
    /// <summary>Printable membership card and receipts, the visit history and the admin reports.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class CardsReceiptsVisitsReportsTests(ApiFactory factory) : MembershipTestBase(factory)
    {
        #region Card

        [Fact]
        public async Task Card_AsAdmin_ShowsTheMemberNumberPlanAndQrCode()
        {
            var membership = await NewRunningMembershipAsync();

            var card = await Admin.GetFromJsonAsync<MembershipCardResponse>($"/api/members/{membership.MemberId}/card", Json);

            Assert.Equal($"M-{membership.MemberId:D6}", card!.MemberNumber);
            Assert.Equal(MemberMembershipState.Active, card.MembershipState);
            Assert.Equal(membership.PlanName, card.PlanName);
            AssertCloseTo(membership.EndDate, card.MembershipEndDate!.Value, 1);
            Assert.Equal(32, card.CheckInCode.Length);
            Assert.False(string.IsNullOrWhiteSpace(card.Gym.GymName));
            Assert.Equal("Africa/Cairo", card.Gym.TimeZoneId);
        }

        [Fact]
        public async Task Card_AsMember_UsesTheSameCodeAsTheQrPage()
        {
            var memberId = await NewMemberAsync();
            var client = await Factory.CreateClientForMemberAsync(memberId);

            var card = await client.GetFromJsonAsync<MembershipCardResponse>("/api/me/card", Json);
            var qr = await client.GetFromJsonAsync<GymManagementBLL.DTOs.CheckIns.CheckInCodeResponse>("/api/me/qr", Json);

            Assert.Equal(qr!.Code, card!.CheckInCode);
            Assert.Equal(MemberMembershipState.None, card.MembershipState);
            Assert.Null(card.PlanName);
        }

        [Fact]
        public async Task Card_UnknownMember_Returns404()
            => await AssertProblemAsync(await Admin.GetAsync("/api/members/999999/card"), HttpStatusCode.NotFound, "Member.NotFound");

        #endregion

        #region Receipts

        private async Task<PaymentResponse> FirstPaymentAsync(int memberId)
            => (await Admin.GetFromJsonAsync<List<PaymentResponse>>($"/api/members/{memberId}/payments", Json))!.Last();

        [Fact]
        public async Task Receipt_ShowsTheGymMemberPlanMethodAndWhoReceivedIt()
        {
            var membership = await NewRunningMembershipAsync(price: 450);
            var payment = await FirstPaymentAsync(membership.MemberId);

            var receipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{payment.Id}/receipt", Json);

            Assert.Equal($"R-{payment.Id:D6}", receipt!.ReceiptNumber);
            Assert.Equal(PaymentType.Purchase, receipt.Type);
            Assert.Equal(450m, receipt.Amount);
            Assert.Equal(0m, receipt.RefundedAmount);
            Assert.Equal(membership.PlanName, receipt.PlanName);
            Assert.Equal(PaymentMethod.Cash, receipt.Method);
            Assert.False(string.IsNullOrWhiteSpace(receipt.ReceivedBy));
            Assert.False(string.IsNullOrWhiteSpace(receipt.Gym.Address));
        }

        [Fact]
        public async Task Receipt_AfterACancellationWithRefund_ShowsTheRefund()
        {
            var membership = await NewRunningMembershipAsync(price: 600);
            Assert.Equal(HttpStatusCode.OK, (await CancelAsync(membership.Id, refund: 200, method: PaymentMethod.Card)).StatusCode);

            var payments = await Admin.GetFromJsonAsync<List<PaymentResponse>>($"/api/members/{membership.MemberId}/payments", Json);
            var purchase = payments!.Single(p => p.Type == PaymentType.Purchase);
            var refund = payments!.Single(p => p.Type == PaymentType.Refund);

            var purchaseReceipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{purchase.Id}/receipt", Json);
            var refundReceipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{refund.Id}/receipt", Json);

            Assert.Equal(200m, purchaseReceipt!.RefundedAmount);
            Assert.Equal(PaymentType.Refund, refundReceipt!.Type);
            Assert.Equal(200m, refundReceipt.Amount);
        }

        [Fact]
        public async Task Receipt_MemberSeesOnlyTheirOwn()
        {
            var mine = await NewRunningMembershipAsync();
            var someoneElse = await NewRunningMembershipAsync();
            var myPayment = await FirstPaymentAsync(mine.MemberId);
            var otherPayment = await FirstPaymentAsync(someoneElse.MemberId);
            var client = await Factory.CreateClientForMemberAsync(mine.MemberId);

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/me/payments/{myPayment.Id}/receipt")).StatusCode);
            await AssertProblemAsync(await client.GetAsync($"/api/me/payments/{otherPayment.Id}/receipt"),
                HttpStatusCode.NotFound, "Payment.NotFound");
            await AssertProblemAsync(await client.GetAsync($"/api/payments/{myPayment.Id}/receipt"),
                HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        #endregion

        #region Visits

        [Fact]
        public void WeekStreak_CountsConsecutiveWeeks_AndTheCurrentWeekDoesNotBreakIt()
        {
            var today = new DateOnly(2026, 12, 10); // Thursday; the week started on Saturday 5 Dec
            DateOnly[] visits =
            [
                new(2026, 12, 7),                    // this week
                new(2026, 12, 1), new(2026, 11, 29), // last week
                new(2026, 11, 24),                   // two weeks ago
                new(2026, 11, 3),                    // after a gap: not counted
            ];

            Assert.Equal(3, VisitService.WeekStreak(visits, today));
            Assert.Equal(2, VisitService.WeekStreak(visits.Skip(1), today)); // nothing yet this week: still 2
            Assert.Equal(0, VisitService.WeekStreak([new DateOnly(2026, 11, 3)], today));
        }

        [Fact]
        public async Task Visits_CountAllowedCheckInsOnly_AndListEveryScan()
        {
            var memberId = await NewMemberAsync();
            var now = DateTime.UtcNow;
            await Factory.WithDbAsync(async db =>
            {
                var today = DateOnly.FromDateTime(now.AddHours(2));
                db.CheckIns.AddRange(
                    new CheckIn { MemberId = memberId, CheckedInAt = now.AddMinutes(-5), Day = today, Result = CheckInResult.Allowed },
                    new CheckIn { MemberId = memberId, CheckedInAt = now.AddMinutes(-1), Day = today, Result = CheckInResult.Denied,
                        DenyReason = CheckInDenyReason.AlreadyCheckedInToday },
                    new CheckIn { MemberId = memberId, CheckedInAt = now.AddDays(-7), Day = today.AddDays(-7), Result = CheckInResult.Allowed });
                await db.SaveChangesAsync();
            });

            var admin = await Admin.GetFromJsonAsync<VisitsResponse>($"/api/members/{memberId}/visits", Json);
            var client = await Factory.CreateClientForMemberAsync(memberId);
            var mine = await client.GetFromJsonAsync<VisitsResponse>("/api/me/visits", Json);

            Assert.Equal(2, admin!.TotalVisits);
            Assert.Equal(3, admin.Items.TotalCount);
            Assert.Equal(CheckInResult.Denied, admin.Items.Items[0].Result);
            Assert.Equal(2, admin.WeekStreak);
            Assert.InRange(admin.VisitsThisMonth, 1, 2);
            Assert.Equal(admin.TotalVisits, mine!.TotalVisits);
        }

        #endregion

        #region Reports

        [Fact]
        public async Task Report_SumsMoneyMembershipsAndAttendance_ForThePeriod()
        {
            // A quiet period in the past, so other tests' data doesn't interfere.
            var from = new DateOnly(2021, 3, 1);
            var to = new DateOnly(2021, 3, 31);
            await Factory.WithDbAsync(async db =>
            {
                var plan = await TestData.AddPlanAsync(db, price: 500);
                var member = await TestData.AddMemberAsync(db);
                var membership = new Membership
                {
                    MemberId = member.Id, PlanId = plan.Id, PlanName = plan.Name, PricePaid = 500, DurationDays = 30,
                    StartDate = new DateTime(2021, 3, 3, 8, 0, 0, DateTimeKind.Utc), EndDate = new DateTime(2021, 4, 2, 8, 0, 0, DateTimeKind.Utc),
                    Status = MembershipStatus.Cancelled, CancelledAt = new DateTime(2021, 3, 20, 8, 0, 0, DateTimeKind.Utc),
                };
                membership.Payments.Add(new Payment { Amount = 500, Method = PaymentMethod.Cash, Type = PaymentType.Purchase,
                    PaidAt = new DateTime(2021, 3, 3, 8, 0, 0, DateTimeKind.Utc) });
                membership.Payments.Add(new Payment { Amount = 100, Method = PaymentMethod.Card, Type = PaymentType.Refund,
                    PaidAt = new DateTime(2021, 3, 20, 8, 0, 0, DateTimeKind.Utc) });
                db.Memberships.Add(membership);
                await db.SaveChangesAsync();

                var trainer = await TestData.AddTrainerAsync(db);
                var session = await TestData.AddSessionAsync(db, trainer.Id, startUtc: new DateTime(2021, 3, 10, 16, 0, 0, DateTimeKind.Utc));
                db.Bookings.Add(new Booking { SessionId = session.Id, MemberId = member.Id, Status = BookingStatus.Attended });
                db.CheckIns.Add(new CheckIn { MemberId = member.Id, CheckedInAt = new DateTime(2021, 3, 10, 15, 0, 0, DateTimeKind.Utc),
                    Day = new DateOnly(2021, 3, 10), Result = CheckInResult.Allowed });
                db.Expenses.Add(new Expense { Category = ExpenseCategory.Electricity, Amount = 150m, SpentOn = new DateOnly(2021, 3, 5) });
                await db.SaveChangesAsync();
            });

            var report = await Owner.GetFromJsonAsync<ReportResponse>($"/api/reports?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}", Json);

            Assert.Equal(500m, report!.Revenue.Income);
            Assert.Equal(100m, report.Revenue.Refunds);
            Assert.Equal(400m, report.Revenue.Net);
            // Money out: the profit is the net revenue minus the expenses.
            Assert.Equal(150m, report.Revenue.Expenses);
            Assert.Equal(250m, report.Revenue.Profit);
            Assert.Equal(150m, report.RevenueByDay.Single(d => d.Day == new DateOnly(2021, 3, 5)).Expenses);
            var category = Assert.Single(report.ExpensesByCategory);
            Assert.Equal(ExpenseCategory.Electricity, category.Category);
            Assert.Equal(1, category.Count);
            Assert.Equal(31, report.RevenueByDay.Count);
            Assert.Equal(500m, report.RevenueByDay.Single(d => d.Day == new DateOnly(2021, 3, 3)).Income);
            Assert.Contains(report.RevenueByMethod, m => m.Method == PaymentMethod.Card && m.Refunds == 100m);
            Assert.Equal(1, report.Memberships.Sold);
            Assert.Equal(1, report.Memberships.Cancelled);
            Assert.Equal(1, report.Attendance.CheckIns);
            Assert.Equal(1, report.Attendance.ClassesHeld);
            Assert.Equal(100m, report.Attendance.AttendanceRate);
            var trainerRow = Assert.Single(report.Trainers);
            Assert.Equal(1, trainerRow.ClassesTaught);
            Assert.Equal(1, trainerRow.Attended);
        }

        [Theory]
        [InlineData("from=2026-03-10&to=2026-03-01")]
        [InlineData("from=2025-01-01&to=2026-06-01")]
        [InlineData("to=2026-03-01")]
        public async Task Report_InvalidRange_Returns400(string query)
            => await AssertProblemAsync(await Owner.GetAsync($"/api/reports?{query}"), HttpStatusCode.BadRequest, "Validation.Failed");

        [Fact]
        public async Task ReportExport_IsAnExcelWorkbook()
        {
            var response = await Owner.GetAsync("/api/exports/report?from=2021-03-01&to=2021-03-31");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', bytes[0]); // xlsx = zip ("PK")
        }

        [Theory]
        [InlineData(AppRoles.Member)]
        [InlineData(AppRoles.Trainer)]
        [InlineData(AppRoles.Admin)] // staff: the gym's money is the owner's
        public async Task Report_AsNotTheOwner_Returns403(string role)
        {
            var client = await Factory.CreateClientForRoleAsync(role);
            await AssertProblemAsync(await client.GetAsync("/api/reports?from=2021-03-01&to=2021-03-31"), HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        #endregion
    }
}
