using GymManagement.Tests.Infrastructure;
using GymManagementBLL.Auditing;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.AuditLogs;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementBLL.DTOs.Plans;
using GymManagementBLL.DTOs.Settings;
using GymManagementBLL.DTOs.Users;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.AuditLogs
{
    /// <summary>
    /// The audit log of sensitive staff actions: each key action writes one row (who, what, old → new) in the same
    /// transaction, a failed action writes none, secrets never appear, and only the SuperAdmin can read the log.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class AuditLogTests(ApiFactory factory)
    {
        private const string Url = "/api/audit-logs";

        private async Task<(HttpClient Client, string Email, int UserId)> NewAdminAsync()
        {
            var email = await factory.CreateUserAsync(AppRoles.Admin);
            var client = ApiFactory.WithToken(factory.CreateHttpsClient(), (await factory.LoginAsync(email)).AccessToken);
            var id = 0;
            await factory.WithDbAsync(async db => id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).FirstAsync());
            return (client, email, id);
        }

        private Task<HttpClient> SuperAdminAsync() => factory.CreateClientForRoleAsync(AppRoles.SuperAdmin);

        private async Task<List<AuditLogResponse>> LogsAsync(string query)
        {
            var superAdmin = await SuperAdminAsync();
            var response = await superAdmin.GetAsync($"{Url}?pageSize=100&{query}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.ReadAsAsync<PagedResult<AuditLogResponse>>()).Items.ToList();
        }

        private Task<List<AuditLogResponse>> LogsForAsync(string entityType, int id) => LogsAsync($"entityType={entityType}&entityId={id}");

        private static AuditChange Change(AuditLogResponse log, string field)
            => log.Changes.Single(c => c.Field == field);

        #region Actions write a row with the actor and old / new values

        [Fact]
        public async Task PlanPriceChange_IsAudited_WithTheAdminAndOldAndNewPrice()
        {
            var (admin, email, userId) = await NewAdminAsync();
            Plan plan = null!;
            await factory.WithDbAsync(async db => plan = await TestData.AddPlanAsync(db, price: 300));

            var response = await admin.PutAsJsonAsync($"/api/plans/{plan.Id}",
                new UpdatePlanRequest(plan.Name, "Test plan", plan.DurationDays, 350m), Json);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var log = Assert.Single(await LogsForAsync(AuditEntities.Plan, plan.Id));
            Assert.Equal(AuditActions.PlanPriceChanged, log.Action);
            Assert.Equal(userId, log.ActorUserId);
            Assert.Equal(email, log.ActorEmail);
            Assert.Equal("Test Admin", log.ActorName);
            Assert.Equal(new AuditChange("Price", "300.00", "350.00"), Change(log, "Price"));
            Assert.Single(log.Changes); // only what changed
            Assert.Contains("300.00", log.Summary);
            Assert.True(log.CreatedAt > DateTime.UtcNow.AddMinutes(-5));
        }

        [Fact]
        public async Task PlanEdit_WithoutPriceChange_IsPlanUpdated_AndANoOpSaveWritesNothing()
        {
            var (admin, _, _) = await NewAdminAsync();
            Plan plan = null!;
            await factory.WithDbAsync(async db => plan = await TestData.AddPlanAsync(db, price: 300));

            // Same values: no audit row.
            await admin.PutAsJsonAsync($"/api/plans/{plan.Id}", new UpdatePlanRequest(plan.Name, "Test plan", plan.DurationDays, 300m), Json);
            Assert.Empty(await LogsForAsync(AuditEntities.Plan, plan.Id));

            await admin.PutAsJsonAsync($"/api/plans/{plan.Id}", new UpdatePlanRequest(plan.Name, "Better plan", 60, 300m), Json);

            var log = Assert.Single(await LogsForAsync(AuditEntities.Plan, plan.Id));
            Assert.Equal(AuditActions.PlanUpdated, log.Action);
            Assert.Equal(new AuditChange("Description", "Test plan", "Better plan"), Change(log, "Description"));
            Assert.Equal(new AuditChange("DurationDays", "30", "60"), Change(log, "DurationDays"));
            Assert.DoesNotContain(log.Changes, c => c.Field == "Price");
        }

        [Fact]
        public async Task RulesChange_IsAudited_WithOnlyTheChangedRule()
        {
            var (admin, email, _) = await NewAdminAsync();
            BusinessRulesDto original = null!;
            await factory.WithDbAsync(async db =>
            {
                var s = await db.GymSettings.AsNoTracking().FirstAsync();
                original = new BusinessRulesDto(s.MaxSessionCapacity, s.MinSessionMinutes, s.MaxSessionMinutes,
                    s.CancellationDeadlineHours, s.MinFreezeDays, s.MaxFreezeDays, s.MaxTotalFreezeDays, s.ExpiryReminderDays);
            });
            var changed = original with { ExpiryReminderDays = original.ExpiryReminderDays == 5 ? 6 : 5 };

            try
            {
                Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/settings/rules", changed, Json)).StatusCode);

                var log = (await LogsAsync($"action={AuditActions.SettingsRulesUpdated}&actor={email}")).First();
                Assert.Equal(AuditEntities.GymSettings, log.EntityType);
                Assert.Null(log.EntityId);
                var change = Assert.Single(log.Changes);
                Assert.Equal(new AuditChange("ExpiryReminderDays", original.ExpiryReminderDays.ToString(), changed.ExpiryReminderDays.ToString()), change);
            }
            finally
            {
                await admin.PutAsJsonAsync("/api/settings/rules", original, Json);
            }
        }

        [Fact]
        public async Task PaymentSettingsChange_IsAudited()
        {
            var (admin, email, _) = await NewAdminAsync();
            var original = await admin.GetFromJsonAsync<PaymentSettingsDto>("/api/settings/payments", Json);
            var address = "audit" + Guid.NewGuid().ToString("N")[..6] + "@instapay";

            try
            {
                var put = await admin.PutAsJsonAsync("/api/settings/payments", original! with { InstaPayEnabled = true, InstaPayAddress = address }, Json);
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);

                var log = (await LogsAsync($"action={AuditActions.SettingsPaymentsUpdated}&actor={email}")).First();
                Assert.Equal(new AuditChange("InstaPayAddress", original.InstaPayAddress, address), Change(log, "InstaPayAddress"));
            }
            finally
            {
                await admin.PutAsJsonAsync("/api/settings/payments", original, Json);
            }
        }

        [Fact]
        public async Task CancelWithRefund_IsAuditedAsRefund_CancelWithoutRefundAsCancel()
        {
            var (admin, email, _) = await NewAdminAsync();
            Membership refunded = null!, cancelled = null!;
            await factory.WithDbAsync(async db =>
            {
                var plan = await TestData.AddPlanAsync(db, price: 400);
                refunded = await TestData.AddMembershipAsync(db, plan.Id, DateTime.UtcNow.AddDays(20));
                cancelled = await TestData.AddMembershipAsync(db, plan.Id, DateTime.UtcNow.AddDays(20));
            });

            var refund = await admin.PostAsJsonAsync($"/api/memberships/{refunded.Id}/cancel",
                new CancelMembershipRequest(150m, PaymentMethod.Cash, "Moving abroad"), Json);
            Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
            var cancel = await admin.PostAsJsonAsync($"/api/memberships/{cancelled.Id}/cancel",
                new CancelMembershipRequest(null, null, "Changed mind"), Json);
            Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

            var refundLog = Assert.Single(await LogsForAsync(AuditEntities.Membership, refunded.Id));
            Assert.Equal(AuditActions.MembershipRefunded, refundLog.Action);
            Assert.Equal(email, refundLog.ActorEmail);
            Assert.Equal(new AuditChange("Status", "Active", "Cancelled"), Change(refundLog, "Status"));
            Assert.Equal(new AuditChange("RefundAmount", null, "150.00"), Change(refundLog, "RefundAmount"));
            Assert.Equal(new AuditChange("RefundMethod", null, "Cash"), Change(refundLog, "RefundMethod"));
            Assert.Equal("Moving abroad", Change(refundLog, "CancellationReason").New);

            var cancelLog = Assert.Single(await LogsForAsync(AuditEntities.Membership, cancelled.Id));
            Assert.Equal(AuditActions.MembershipCancelled, cancelLog.Action);
            Assert.DoesNotContain(cancelLog.Changes, c => c.Field == "RefundAmount");
        }

        [Fact]
        public async Task FailedAction_WritesNoAuditRow()
        {
            var (admin, _, _) = await NewAdminAsync();
            Membership membership = null!;
            await factory.WithDbAsync(async db =>
            {
                var plan = await TestData.AddPlanAsync(db, price: 100);
                membership = await TestData.AddMembershipAsync(db, plan.Id, DateTime.UtcNow.AddDays(20));
            });

            // Refund higher than the price paid: rejected, nothing saved, nothing audited.
            var response = await admin.PostAsJsonAsync($"/api/memberships/{membership.Id}/cancel",
                new CancelMembershipRequest(5000m, PaymentMethod.Cash, "Too much"), Json);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            Assert.Empty(await LogsForAsync(AuditEntities.Membership, membership.Id));
        }

        [Fact]
        public async Task DisableAndEnableAccount_AreAudited_WithTheSuperAdminAsActor()
        {
            var superAdmin = await SuperAdminAsync();
            var (_, email, userId) = await NewAdminAsync();

            Assert.Equal(HttpStatusCode.OK, (await superAdmin.PatchAsJsonAsync($"/api/users/{userId}/status", new SetUserStatusRequest(false), Json)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await superAdmin.PatchAsJsonAsync($"/api/users/{userId}/status", new SetUserStatusRequest(true), Json)).StatusCode);
            // Setting the same status again changes nothing and writes nothing.
            Assert.Equal(HttpStatusCode.OK, (await superAdmin.PatchAsJsonAsync($"/api/users/{userId}/status", new SetUserStatusRequest(true), Json)).StatusCode);

            var logs = await LogsForAsync(AuditEntities.User, userId);
            Assert.Equal([AuditActions.UserEnabled, AuditActions.UserDisabled], logs.Select(l => l.Action)); // newest first
            Assert.All(logs, l => Assert.Equal(ApiFactory.SuperAdminEmail, l.ActorEmail));
            Assert.Equal(new AuditChange("IsActive", "true", "false"), Change(logs[1], "IsActive"));
            Assert.Equal(new AuditChange("IsActive", "false", "true"), Change(logs[0], "IsActive"));
            Assert.Contains(email, logs[0].Summary);
        }

        [Fact]
        public async Task TemporaryPassword_IsAudited_ButThePasswordIsNeverStored()
        {
            var superAdmin = await SuperAdminAsync();
            var (_, _, userId) = await NewAdminAsync();
            const string password = "Temp@Audit2026x";

            var response = await superAdmin.PostAsJsonAsync($"/api/users/{userId}/temporary-password", new TemporaryPasswordRequest(password), Json);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var log = Assert.Single(await LogsForAsync(AuditEntities.User, userId));
            Assert.Equal(AuditActions.UserTemporaryPasswordSet, log.Action);
            Assert.Equal(new AuditChange("MustChangePassword", "false", "true"), Change(log, "MustChangePassword"));

            // Nowhere: not in the API response, not in any column of the stored row.
            var raw = await (await superAdmin.GetAsync($"{Url}?entityType=User&entityId={userId}")).Content.ReadAsStringAsync();
            Assert.DoesNotContain(password, raw);
            await factory.WithDbAsync(async db =>
            {
                var row = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Id == log.Id);
                Assert.DoesNotContain(password, row.Changes ?? "");
                Assert.DoesNotContain(password, row.Summary);
            });
        }

        [Fact]
        public async Task ApproveAndReject_PaymentRequests_AreAudited()
        {
            var (admin, email, _) = await NewAdminAsync();
            PaymentRequest toApprove = null!, toReject = null!;
            await factory.WithDbAsync(async db =>
            {
                var plan = await TestData.AddPlanAsync(db, price: 450);
                foreach (var _ in new[] { 1, 2 })
                {
                    var member = await TestData.AddMemberAsync(db);
                    db.PaymentRequests.Add(new PaymentRequest
                    {
                        MemberId = member.Id, PlanId = plan.Id, PlanName = plan.Name, Amount = plan.Price,
                        Method = PaymentMethod.InstaPay, Status = PaymentRequestStatus.PendingReview, Reference = "IPN-AUDIT-1",
                    });
                }
                await db.SaveChangesAsync();
                var requests = await db.PaymentRequests.Where(r => r.PlanId == plan.Id).OrderBy(r => r.Id).ToListAsync();
                (toApprove, toReject) = (requests[0], requests[1]);
            });

            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/payment-requests/{toApprove.Id}/approve", new ApprovePaymentRequestRequest("Checked the bank app"), Json)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/payment-requests/{toReject.Id}/reject", new RejectPaymentRequestRequest("No transfer found"), Json)).StatusCode);

            var approved = Assert.Single(await LogsForAsync(AuditEntities.PaymentRequest, toApprove.Id));
            Assert.Equal(AuditActions.PaymentRequestApproved, approved.Action);
            Assert.Equal(email, approved.ActorEmail);
            Assert.Equal(new AuditChange("Status", "PendingReview", "Approved"), Change(approved, "Status"));
            Assert.Equal("450.00", Change(approved, "Amount").New);
            Assert.Equal("Checked the bank app", Change(approved, "ReviewNote").New);

            var rejected = Assert.Single(await LogsForAsync(AuditEntities.PaymentRequest, toReject.Id));
            Assert.Equal(AuditActions.PaymentRequestRejected, rejected.Action);
            Assert.Equal(new AuditChange("Status", "PendingReview", "Rejected"), Change(rejected, "Status"));
            Assert.Equal("No transfer found", Change(rejected, "RejectionReason").New);
        }

        #endregion

        #region Who can read it

        [Theory]
        [InlineData(AppRoles.Admin)]
        [InlineData(AppRoles.Trainer)]
        [InlineData(AppRoles.Member)]
        public async Task OnlyTheSuperAdmin_CanReadTheLog(string role)
        {
            var client = await factory.CreateClientForRoleAsync(role);

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Url}/actions")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Url}/export?format=csv")).StatusCode);
        }

        [Fact]
        public async Task Anonymous_Gets401()
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateHttpsClient().GetAsync(Url)).StatusCode);
        }

        [Fact]
        public async Task SuperAdmin_GetsTheLog_TheFilterValues_AndAnExport()
        {
            var superAdmin = await SuperAdminAsync();

            var filters = await superAdmin.GetFromJsonAsync<AuditLogFiltersResponse>($"{Url}/actions", Json);
            Assert.Contains(AuditActions.MembershipRefunded, filters!.Actions);
            Assert.Contains(AuditActions.UserTemporaryPasswordSet, filters.Actions);
            Assert.Contains(AuditEntities.GymSettings, filters.EntityTypes);

            var csv = await superAdmin.GetAsync($"{Url}/export?format=csv");
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            Assert.StartsWith("Id,Time,Actor", (await csv.Content.ReadAsStringAsync()).TrimStart('\uFEFF'));
        }

        [Fact]
        public async Task Filters_ByActionActorEntityAndDate_Work()
        {
            var (admin, email, userId) = await NewAdminAsync();
            Plan plan = null!;
            await factory.WithDbAsync(async db => plan = await TestData.AddPlanAsync(db, price: 300));
            await admin.PatchAsJsonAsync($"/api/plans/{plan.Id}/status", new SetPlanStatusRequest(false), Json);
            await admin.PutAsJsonAsync($"/api/plans/{plan.Id}", new UpdatePlanRequest(plan.Name, "Test plan", plan.DurationDays, 320m), Json);

            var byActor = await LogsAsync($"actorUserId={userId}");
            Assert.Equal([AuditActions.PlanPriceChanged, AuditActions.PlanDeactivated], byActor.Select(l => l.Action));
            Assert.Equal(2, (await LogsAsync($"actor={Uri.EscapeDataString(email)}")).Count);

            var byAction = await LogsAsync($"actorUserId={userId}&action={AuditActions.PlanDeactivated}");
            Assert.Equal(AuditActions.PlanDeactivated, Assert.Single(byAction).Action);

            Assert.Equal(2, (await LogsAsync($"entityType=Plan&entityId={plan.Id}")).Count);
            Assert.Equal(2, (await LogsAsync($"search={Uri.EscapeDataString(plan.Name)}")).Count);

            var future = DateTime.UtcNow.AddDays(1).ToString("O");
            Assert.Empty(await LogsAsync($"actorUserId={userId}&from={Uri.EscapeDataString(future)}"));
            var past = DateTime.UtcNow.AddMinutes(-10).ToString("O");
            Assert.Equal(2, (await LogsAsync($"actorUserId={userId}&from={Uri.EscapeDataString(past)}")).Count);
        }

        [Theory]
        [InlineData("action=Nope.Nothing")]
        [InlineData("entityType=Spaceship")]
        [InlineData("pageSize=1000")]
        [InlineData("from=2026-12-10T00:00:00Z&to=2026-12-01T00:00:00Z")]
        public async Task InvalidFilters_Get400(string query)
        {
            var superAdmin = await SuperAdminAsync();
            Assert.Equal(HttpStatusCode.BadRequest, (await superAdmin.GetAsync($"{Url}?{query}")).StatusCode);
        }

        #endregion

        #region Secrets are masked

        [Theory]
        [InlineData("Password")]
        [InlineData("TemporaryPassword")]
        [InlineData("RefreshToken")]
        [InlineData("ApiKey")]
        [InlineData("HmacSecret")]
        [InlineData("InviteLink")]
        [InlineData("PasswordHash")]
        [InlineData("CheckInToken")]
        public void SecretFields_AreMasked(string field)
        {
            var change = Assert.Single(AuditDiff.Compare(
                new Dictionary<string, string?> { [field] = "old-secret-value" },
                new Dictionary<string, string?> { [field] = "new-secret-value" }));

            Assert.Equal(new AuditChange(field, AuditDiff.Masked, AuditDiff.Masked), change);
        }

        [Fact]
        public void Snapshot_ComparesOnlyChangedSimpleValues_AndMasksSecretProperties()
        {
            var before = new { Name = "Gold", Price = 500m, ApiKey = "k1", Features = new[] { "a" }, UpdatedAt = DateTime.UtcNow };
            var after = new { Name = "Gold", Price = 550m, ApiKey = "k2", Features = new[] { "b" }, UpdatedAt = DateTime.UtcNow.AddHours(1) };

            var changes = AuditDiff.Compare(before, after);

            Assert.Equal(
            [
                new AuditChange("Price", "500.00", "550.00"),
                new AuditChange("ApiKey", AuditDiff.Masked, AuditDiff.Masked),
            ], changes);
        }

        [Fact]
        public async Task StoredChanges_NeverContainSecrets_EvenWhenACallerPassesThemInClear()
        {
            var id = 0;
            await factory.WithDbAsync(async db =>
            {
                var unitOfWork = new GymManagementDAL.UnitOfWorkPattern.UnitOfWork(db);
                var trail = new AuditTrail(unitOfWork, new NoActor(), new GymManagementBLL.Abstractions.SystemClock());
                await trail.RecordAsync(new AuditEntry(AuditActions.UserCreated, AuditEntities.User, "0", "masking check",
                    [new AuditChange("InviteLink", null, "https://gym/accept?token=SECRET123"), new AuditChange("FullName", null, "Mona")]));
                id = await db.AuditLogs.Where(a => a.Summary == "masking check").OrderByDescending(a => a.Id).Select(a => a.Id).FirstAsync();
            });

            var row = (await LogsAsync("search=masking%20check")).First(l => l.Id == id);
            Assert.Equal("System", row.ActorName);
            Assert.Null(row.ActorUserId);
            Assert.Equal(new AuditChange("InviteLink", null, AuditDiff.Masked), Change(row, "InviteLink"));
            Assert.Equal("Mona", Change(row, "FullName").New);
        }

        private sealed class NoActor : GymManagementBLL.Abstractions.IAuditActorAccessor
        {
            public GymManagementBLL.Abstractions.AuditActor? Current => null;
        }

        #endregion
    }
}
