using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Memberships;
using GymManagementAPI.Infrastructure.Payments;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Documents;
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
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Payments
{
    /// <summary>
    /// Manual payment methods with references, the member's self-service payment requests (inbox, approve / reject,
    /// idempotency, private screenshots) and the online gateway (Fake provider + Paymob HMAC).
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class PaymentRequestsTests(ApiFactory factory) : MembershipTestBase(factory), IAsyncLifetime
    {
        private static readonly PaymentSettingsDto Instructions = new(
            InstaPayEnabled: true, InstaPayAddress: "powerfitness@instapay",
            WalletEnabled: true, WalletNumbers: "Vodafone Cash: 010 1234 5678",
            BankTransferEnabled: false, BankDetailsEn: null, BankDetailsAr: null,
            PaymentNotesEn: "Write your phone number in the transfer note.", PaymentNotesAr: "اكتب رقم هاتفك في ملاحظة التحويل.");

        async Task IAsyncLifetime.InitializeAsync()
        {
            await InitializeAsync();
            var saved = await Admin.PutAsJsonAsync("/api/settings/payments", Instructions, Json);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        #region Helpers

        private async Task<(int MemberId, string Email, HttpClient Client)> NewMemberClientAsync()
        {
            var memberId = await NewMemberAsync();
            var email = "";
            await Factory.WithDbAsync(async db => email = (await db.Members.FirstAsync(m => m.Id == memberId)).Email);
            return (memberId, email, await Factory.CreateClientForMemberAsync(memberId));
        }

        private static MultipartFormDataContent RequestForm(int planId, PaymentMethod method, string reference = "IPN-2026-0001",
            byte[]? proof = null, string? note = null)
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent(planId.ToString()), "planId" },
                { new StringContent(method.ToString()), "method" },
                { new StringContent(reference), "reference" },
            };
            if (note is not null)
                form.Add(new StringContent(note), "note");
            if (proof is not null)
            {
                var file = new ByteArrayContent(proof);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                form.Add(file, "proof", "transfer.jpg");
            }
            return form;
        }

        private async Task<PaymentRequestResponse> SendRequestAsync(HttpClient member, int planId,
            PaymentMethod method = PaymentMethod.InstaPay, byte[]? proof = null)
        {
            var response = await member.PostAsync("/api/me/payment-requests", RequestForm(planId, method, proof: proof));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return await response.ReadAsAsync<PaymentRequestResponse>();
        }

        /// <summary>How many staff notifications of this type were raised for the request.</summary>
        private async Task<int> StaffNoticesAsync(GymManagementDAL.Entities.NotificationType type, int requestId)
        {
            var payloads = new List<string>();
            await Factory.WithDbAsync(async db => payloads = await db.Notifications.Where(n => n.Type == type).Select(n => n.Payload).ToListAsync());
            return payloads.Count(p => GymManagementBLL.BusinessServices.Implementation.NotificationService.ParsePayload(p)
                .GetValueOrDefault("requestId") == requestId.ToString());
        }

        #endregion

        #region Manual methods with a reference (reception)

        [Fact]
        public async Task Reception_RecordsWalletPaymentWithReference_ShownInPaymentsAndReceipt()
        {
            var plan = await NewPlanAsync(450);
            var memberId = await NewMemberAsync();

            var created = await Admin.PostAsJsonAsync("/api/memberships",
                new CreateMembershipRequest(memberId, plan.Id, PaymentMethod.MobileWallet, "Vodafone Cash", "VC-998877"), Json);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

            var payments = await Admin.GetFromJsonAsync<PagedResult<PaymentResponse>>($"/api/payments?memberId={memberId}", Json);
            var payment = Assert.Single(payments!.Items);
            Assert.Equal(PaymentMethod.MobileWallet, payment.Method);
            Assert.Equal("VC-998877", payment.Reference);

            var receipt = await Admin.GetFromJsonAsync<ReceiptResponse>($"/api/payments/{payment.Id}/receipt", Json);
            Assert.Equal("VC-998877", receipt!.Reference);
            Assert.Equal(PaymentMethod.MobileWallet, receipt.Method);
        }

        [Fact]
        public async Task PaymentsExport_HasTheReferenceColumn()
        {
            var response = await Admin.GetAsync("/api/exports/payments?format=csv");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var header = (await response.Content.ReadAsStringAsync()).Split("\r\n")[0];
            Assert.Contains("Reference", header);
        }

        #endregion

        #region Member self-service

        [Fact]
        public async Task Options_ShowOnlyTheEnabledMethods_AndActivePlans()
        {
            var plan = await NewPlanAsync(350);
            var (_, _, member) = await NewMemberClientAsync();

            var options = await member.GetFromJsonAsync<PaymentOptionsResponse>("/api/me/payment-options", Json);

            Assert.True(options!.InstaPayEnabled);
            Assert.Equal("powerfitness@instapay", options.InstaPayAddress);
            Assert.True(options.WalletEnabled);
            Assert.False(options.BankTransferEnabled);
            Assert.False(options.OnlineEnabled);            // no gateway in the default test configuration
            Assert.Contains(options.Plans, p => p.Id == plan.Id && p.Price == 350);
            Assert.True(options.CanRequest);
            Assert.Null(options.OpenRequest);
        }

        [Fact]
        public async Task Request_ThenApprove_CreatesMembershipAndPaymentOnce_AndEmailsTheMember()
        {
            var plan = await NewPlanAsync(500, days: 30);
            var (memberId, email, member) = await NewMemberClientAsync();

            var request = await SendRequestAsync(member, plan.Id, proof: TestImages.Jpeg(1024));
            Assert.Equal(PaymentRequestStatus.PendingReview, request.Status);
            Assert.Equal(500, request.Amount);            // the server's price
            Assert.True(request.HasProof);

            // Staff see it in the inbox and the badge count.
            var counts = await Admin.GetFromJsonAsync<PaymentRequestCountsResponse>("/api/payment-requests/counts", Json);
            Assert.True(counts!.PendingReview >= 1);
            var inbox = await Admin.GetFromJsonAsync<PagedResult<PaymentRequestResponse>>(
                "/api/payment-requests?status=PendingReview&search=IPN-2026", Json);
            Assert.Contains(inbox!.Items, r => r.Id == request.Id);

            var approve = await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest("Checked in the InstaPay app"), Json);
            Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
            var approved = await approve.ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(PaymentRequestStatus.Approved, approved.Status);
            Assert.NotNull(approved.ReviewedBy);
            Assert.NotNull(approved.ReviewedAt);
            Assert.NotNull(approved.MembershipId);

            // Approving again is refused, and nothing was created twice.
            await AssertProblemAsync(await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest(null), Json), HttpStatusCode.Conflict, "PaymentRequest.AlreadyReviewed");

            await Factory.WithDbAsync(async db =>
            {
                var memberships = await db.Memberships.Where(m => m.MemberId == memberId).ToListAsync();
                var membership = Assert.Single(memberships);
                Assert.Equal(500, membership.PricePaid);
                var payment = await db.Payments.SingleAsync(p => p.MembershipId == membership.Id);
                Assert.Equal(PaymentMethod.InstaPay, payment.Method);
                Assert.Equal("IPN-2026-0001", payment.Reference);
                Assert.Equal(PaymentType.Purchase, payment.Type);
            });

            Assert.Contains("Payment confirmed", Factory.Emails.LastSentTo(email).Subject);
        }

        // One membership at a time: nothing can be bought while one is active, frozen or upcoming.
        [Fact]
        public async Task MemberWithARunningMembership_CantRequestAnotherPlan()
        {
            var plan = await NewPlanAsync(300, days: 30);
            var (memberId, _, member) = await NewMemberClientAsync();
            var current = await BuyAsync(memberId, plan.Id);

            var options = await member.GetFromJsonAsync<PaymentOptionsResponse>("/api/me/payment-options", Json);
            Assert.False(options!.CanRequest);
            AssertCloseTo(current.EndDate, options.CurrentMembershipEndsAt!.Value, 1);

            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.InstaPay)),
                HttpStatusCode.Conflict, "PaymentRequest.HasActiveMembership");

            // Frozen still counts as running.
            Assert.Equal(HttpStatusCode.OK, (await FreezeAsync(current.Id, 5)).StatusCode);
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.InstaPay)),
                HttpStatusCode.Conflict, "PaymentRequest.HasActiveMembership");

            // Once it is cancelled, the member can pay for a new plan.
            Assert.Equal(HttpStatusCode.OK, (await CancelAsync(current.Id)).StatusCode);
            Assert.True((await member.GetFromJsonAsync<PaymentOptionsResponse>("/api/me/payment-options", Json))!.CanRequest);
            Assert.Equal(HttpStatusCode.Created, (await member.PostAsync("/api/me/payment-requests",
                RequestForm(plan.Id, PaymentMethod.InstaPay))).StatusCode);
        }

        [Fact]
        public async Task Approve_WhenTheMemberGotAMembershipMeanwhile_Returns409_AndCreatesNothing()
        {
            var plan = await NewPlanAsync(300, days: 30);
            var (memberId, _, member) = await NewMemberClientAsync();
            var request = await SendRequestAsync(member, plan.Id);
            await BuyAsync(memberId, plan.Id); // sold at the reception before the request was reviewed

            await AssertProblemAsync(await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest(null), Json), HttpStatusCode.Conflict, "PaymentRequest.HasActiveMembership");

            await Factory.WithDbAsync(async db => Assert.Equal(1, await db.Memberships.CountAsync(m => m.MemberId == memberId)));
        }
        [Fact]
        public async Task Reject_KeepsNothing_AndEmailsTheReason()
        {
            var plan = await NewPlanAsync();
            var (memberId, email, member) = await NewMemberClientAsync();
            var request = await SendRequestAsync(member, plan.Id);

            await AssertProblemAsync(await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/reject",
                new RejectPaymentRequestRequest(""), Json), HttpStatusCode.BadRequest, "Validation.Failed");

            var reject = await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/reject",
                new RejectPaymentRequestRequest("No transfer with this number arrived."), Json);
            Assert.Equal(HttpStatusCode.OK, reject.StatusCode);
            var rejected = await reject.ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(PaymentRequestStatus.Rejected, rejected.Status);

            await Factory.WithDbAsync(async db => Assert.False(await db.Memberships.AnyAsync(m => m.MemberId == memberId)));
            Assert.Contains("No transfer with this number arrived.", Factory.Emails.LastSentTo(email).HtmlBody);

            // Rejected = closed: approving it now is refused.
            Assert.Equal(HttpStatusCode.Conflict, (await Admin.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest(null), Json)).StatusCode);
        }

        [Fact]
        public async Task Request_Rules_DisabledMethod_SecondOpenRequest_MissingReference()
        {
            var plan = await NewPlanAsync();
            var (_, _, member) = await NewMemberClientAsync();

            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.BankTransfer)),
                HttpStatusCode.BadRequest, "PaymentRequest.MethodNotAvailable");
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.Cash)),
                HttpStatusCode.BadRequest, "Validation.Failed");
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.InstaPay, reference: "")),
                HttpStatusCode.BadRequest, "Validation.Failed");

            await SendRequestAsync(member, plan.Id);
            await AssertProblemAsync(await member.PostAsync("/api/me/payment-requests", RequestForm(plan.Id, PaymentMethod.MobileWallet)),
                HttpStatusCode.Conflict, "PaymentRequest.AlreadyOpen");
        }

        [Fact]
        public async Task Member_CanCancelTheirPendingRequest_ButNotSomeoneElses()
        {
            var plan = await NewPlanAsync();
            var (_, _, owner) = await NewMemberClientAsync();
            var (_, _, other) = await NewMemberClientAsync();
            var request = await SendRequestAsync(owner, plan.Id, proof: TestImages.Png());

            // IDOR: another member gets 404 for everything about it.
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/payment-requests/{request.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/payment-requests/{request.Id}/proof")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/me/payment-requests/{request.Id}/cancel", null)).StatusCode);

            // Members can't use the staff inbox.
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/payment-requests")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync($"/api/payment-requests/{request.Id}/approve",
                new ApprovePaymentRequestRequest(null), Json)).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/me/payment-requests/{request.Id}/cancel", null)).StatusCode);
            var mine = await owner.GetFromJsonAsync<IReadOnlyList<PaymentRequestResponse>>("/api/me/payment-requests", Json);
            Assert.Equal(PaymentRequestStatus.Cancelled, mine!.Single(r => r.Id == request.Id).Status);

            // Staff were told about the new request and about its cancellation (once each).
            Assert.Equal(1, await StaffNoticesAsync(GymManagementDAL.Entities.NotificationType.PaymentRequestCreated, request.Id));
            Assert.Equal(1, await StaffNoticesAsync(GymManagementDAL.Entities.NotificationType.PaymentRequestCancelled, request.Id));
        }

        [Fact]
        public async Task Proof_IsPrivate_SanitizedAndOnlyForStaffAndTheOwner()
        {
            var plan = await NewPlanAsync();
            var (_, _, member) = await NewMemberClientAsync();
            var request = await SendRequestAsync(member, plan.Id, proof: TestImages.Jpeg(2048, exifSecret: "GPS SECRET SPOT"));

            var asStaff = await Admin.GetAsync($"/api/payment-requests/{request.Id}/proof");
            Assert.Equal(HttpStatusCode.OK, asStaff.StatusCode);
            Assert.Equal("image/jpeg", asStaff.Content.Headers.ContentType?.MediaType);
            Assert.Contains("no-store", asStaff.Headers.CacheControl?.ToString());
            Assert.DoesNotContain("SECRET", Encoding.ASCII.GetString(await asStaff.Content.ReadAsByteArrayAsync()));

            Assert.Equal(HttpStatusCode.OK, (await member.GetAsync($"/api/me/payment-requests/{request.Id}/proof")).StatusCode);

            // Not under the public /uploads folder, and anonymous users get nothing.
            Assert.Empty(Directory.Exists(Path.Combine(ApiFactory.UploadsPath, "payment-proofs"))
                ? Directory.GetFiles(Path.Combine(ApiFactory.UploadsPath, "payment-proofs")) : []);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Factory.CreateHttpsClient().GetAsync($"/api/payment-requests/{request.Id}/proof")).StatusCode);
        }

        [Fact]
        public async Task Proof_ThatIsNotAnImage_Returns400()
        {
            var plan = await NewPlanAsync();
            var (_, _, member) = await NewMemberClientAsync();

            var response = await member.PostAsync("/api/me/payment-requests",
                RequestForm(plan.Id, PaymentMethod.InstaPay, proof: Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>")));
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "File.NotAnImage");
        }

        [Fact]
        public async Task PaymentSettings_CantSwitchAMethodOnWithoutItsDetails()
        {
            var invalid = Instructions with { BankTransferEnabled = true, BankDetailsEn = null, BankDetailsAr = null };
            await AssertProblemAsync(await Admin.PutAsJsonAsync("/api/settings/payments", invalid, Json),
                HttpStatusCode.BadRequest, "Validation.Failed");
        }

        #endregion

        #region Online gateway

        private WebApplicationFactory<Program> WithFakeGateway() => Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Payments:Gateway:Provider"] = "Fake",
            })));

        private static HttpClient Https(WebApplicationFactory<Program> app, string? token = null)
        {
            var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            if (token is not null)
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        /// <summary>A member logged in on the main test host; the token also works on the Fake-gateway host (same JWT key).</summary>
        private async Task<(int MemberId, HttpClient Client)> FakeGatewayMemberAsync(WebApplicationFactory<Program> app)
        {
            var memberId = await NewMemberAsync();
            var token = (await Factory.CreateClientForMemberAsync(memberId)).DefaultRequestHeaders.Authorization!.Parameter;
            return (memberId, Https(app, token));
        }

        [Fact]
        public async Task FakeGateway_PaidCheckout_CreatesTheMembership_Once()
        {
            await using var app = WithFakeGateway();
            var plan = await NewPlanAsync(600);
            var (memberId, member) = await FakeGatewayMemberAsync(app);

            var options = await member.GetFromJsonAsync<PaymentOptionsResponse>("/api/me/payment-options", Json);
            Assert.True(options!.OnlineEnabled);

            var start = await member.PostAsJsonAsync("/api/me/payment-requests/online?lang=ar", new StartOnlinePaymentRequest(plan.Id), Json);
            Assert.Equal(HttpStatusCode.OK, start.StatusCode);
            var checkout = await start.ReadAsAsync<OnlineCheckoutResponse>();
            Assert.Contains("/ar/me/pay/sandbox?ref=", checkout.CheckoutUrl);
            var reference = checkout.CheckoutUrl.Split("ref=")[1];

            var paid = await member.PostAsJsonAsync("/api/payments/gateway/fake/complete", new FakeGatewayPaymentRequest(reference, true), Json);
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
            var result = await paid.ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(PaymentRequestStatus.Approved, result.Status);
            Assert.Null(result.ReviewedBy);               // approved by the gateway, not a person

            // The same result delivered again changes nothing.
            await member.PostAsJsonAsync("/api/payments/gateway/fake/complete", new FakeGatewayPaymentRequest(reference, true), Json);

            await Factory.WithDbAsync(async db =>
            {
                var membership = await db.Memberships.SingleAsync(m => m.MemberId == memberId);
                Assert.Equal(MembershipStatus.Active, membership.Status);       // active at once, no staff review
                Assert.True(membership.StartDate <= DateTime.UtcNow);
                var payment = await db.Payments.SingleAsync(p => p.MembershipId == membership.Id);
                Assert.Equal(PaymentMethod.Online, payment.Method);
                Assert.Equal(600, payment.Amount);
                Assert.StartsWith("FAKE-", payment.Reference);
            });
            Assert.Equal(1, await StaffNoticesAsync(GymManagementDAL.Entities.NotificationType.OnlinePaymentSucceeded, result.Id));
        }

        [Fact]
        public async Task FakeGateway_MemberWithARunningMembership_CantStartACheckout()
        {
            await using var app = WithFakeGateway();
            var plan = await NewPlanAsync(250);
            var (memberId, member) = await FakeGatewayMemberAsync(app);
            await BuyAsync(memberId, plan.Id);

            await AssertProblemAsync(await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id), Json),
                HttpStatusCode.Conflict, "PaymentRequest.HasActiveMembership");
        }

        [Fact]
        public async Task FakeGateway_FailedPayment_CreatesNothing()
        {
            await using var app = WithFakeGateway();
            var plan = await NewPlanAsync(250);
            var (memberId, member) = await FakeGatewayMemberAsync(app);

            var checkout = await (await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id), Json))
                .ReadAsAsync<OnlineCheckoutResponse>();
            var reference = checkout.CheckoutUrl.Split("ref=")[1];

            var failed = await (await member.PostAsJsonAsync("/api/payments/gateway/fake/complete",
                new FakeGatewayPaymentRequest(reference, false), Json)).ReadAsAsync<PaymentRequestResponse>();
            Assert.Equal(PaymentRequestStatus.Failed, failed.Status);
            await Factory.WithDbAsync(async db => Assert.False(await db.Memberships.AnyAsync(m => m.MemberId == memberId)));
            Assert.Equal(1, await StaffNoticesAsync(GymManagementDAL.Entities.NotificationType.OnlinePaymentFailed, failed.Id));
        }

        [Fact]
        public async Task Webhook_WithoutAValidSignature_IsIgnored()
        {
            await using var app = WithFakeGateway();
            var plan = await NewPlanAsync(250);
            var (memberId, member) = await FakeGatewayMemberAsync(app);
            var checkout = await (await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id), Json))
                .ReadAsAsync<OnlineCheckoutResponse>();
            var reference = checkout.CheckoutUrl.Split("ref=")[1];

            // An attacker posts "paid" for the reference, with a made-up signature.
            var forged = new StringContent(
                $$"""{"Reference":"{{reference}}","TransactionId":"X1","Success":true,"AmountCents":25000,"Currency":"EGP"}""",
                Encoding.UTF8, "application/json");
            forged.Headers.Add(FakePaymentGateway.SignatureHeader, "00");
            var response = await Https(app).PostAsync("/api/payments/gateway/webhook", forged);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Payment.InvalidSignature");
            await Factory.WithDbAsync(async db => Assert.False(await db.Memberships.AnyAsync(m => m.MemberId == memberId)));
        }

        [Fact]
        public async Task GatewayEvent_WithTheWrongAmount_IsNeverApproved()
        {
            await using var app = WithFakeGateway();
            var plan = await NewPlanAsync(800);
            var (memberId, member) = await FakeGatewayMemberAsync(app);
            var checkout = await (await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id), Json))
                .ReadAsAsync<OnlineCheckoutResponse>();
            var reference = checkout.CheckoutUrl.Split("ref=")[1];

            await using var scope = app.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<GymManagementBLL.BusinessServices.Interfaces.IPaymentRequestService>();
            await service.HandleGatewayEventAsync(new GatewayPaymentEvent(reference, "T-1", Success: true, AmountCents: 100, "EGP"));

            await Factory.WithDbAsync(async db =>
            {
                Assert.False(await db.Memberships.AnyAsync(m => m.MemberId == memberId));
                Assert.Equal(PaymentRequestStatus.Failed, (await db.PaymentRequests.SingleAsync(r => r.GatewayReference == reference)).Status);
            });
        }

        [Fact]
        public async Task OnlinePayment_WithoutAGateway_IsNotAvailable()
        {
            var plan = await NewPlanAsync();
            var (_, _, member) = await NewMemberClientAsync();

            await AssertProblemAsync(await member.PostAsJsonAsync("/api/me/payment-requests/online", new StartOnlinePaymentRequest(plan.Id), Json),
                HttpStatusCode.Conflict, "PaymentRequest.OnlineNotAvailable");
            Assert.Equal(HttpStatusCode.NotFound, (await Factory.CreateHttpsClient().PostAsync("/api/payments/gateway/webhook",
                new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);
        }

        [Fact]
        public void Paymob_Hmac_AcceptsTheSignedCallback_AndRejectsATamperedAmount()
        {
            const string secret = "paymob-test-hmac-secret-123";
            var gateway = new PaymobPaymentGateway(new HttpClient(), Options.Create(new PaymobOptions
            {
                SecretKey = "sk", PublicKey = "pk", HmacSecret = secret, IntegrationIds = [1],
            }), NullLogger<PaymobPaymentGateway>.Instance);

            var transaction = JsonNode.Parse("""
                {"id":192036465,"pending":false,"amount_cents":60000,"success":true,"is_auth":false,"is_capture":false,
                 "is_standalone_payment":true,"is_voided":false,"is_refunded":false,"is_3d_secure":true,"integration_id":4097558,
                 "has_parent_transaction":false,"order":{"id":217503754,"merchant_order_id":"abc123ref"},
                 "created_at":"2026-12-13T15:00:00.000000","currency":"EGP","error_occured":false,"owner":302852,
                 "source_data":{"type":"card","pan":"2346","sub_type":"MasterCard"}}
                """)!;
            var hmac = PaymobPaymentGateway.ComputeHmac(transaction, secret);
            var body = new JsonObject { ["type"] = "TRANSACTION", ["obj"] = transaction.DeepClone() }.ToJsonString();

            var ok = gateway.VerifyCallback(new GatewayCallback(body, new Dictionary<string, string> { ["hmac"] = hmac }, new Dictionary<string, string>()));
            Assert.NotNull(ok);
            Assert.Equal("abc123ref", ok!.Reference);
            Assert.Equal(60000, ok.AmountCents);
            Assert.True(ok.Success);

            var tampered = body.Replace("\"amount_cents\":60000", "\"amount_cents\":100");
            Assert.Null(gateway.VerifyCallback(new GatewayCallback(tampered, new Dictionary<string, string> { ["hmac"] = hmac }, new Dictionary<string, string>())));
            Assert.Null(gateway.VerifyCallback(new GatewayCallback(body, new Dictionary<string, string>(), new Dictionary<string, string>())));
        }

        #endregion
    }
}
