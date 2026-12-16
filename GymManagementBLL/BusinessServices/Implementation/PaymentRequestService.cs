using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;
using System.Security.Cryptography;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public sealed class PaymentRequestService(
        IUnitOfWork unitOfWork,
        IClock clock,
        IPrivateFileStorage privateFiles,
        IPaymentGateway gateway,
        IAppEmailService emails,
        MemberRecipients recipients,
        ILogger<PaymentRequestService> logger,
        IStaffNotifier staff,
        IAuditTrail audit,
        IGymSettingsCache gymSettings,
        GymTimeZone gymTime) : IPaymentRequestService
    {
        /// <summary>Folder inside the PRIVATE uploads root (never served as static files).</summary>
        public const string ProofFolder = "payment-proofs";

        /// <summary>Phone screenshots are often bigger than profile photos.</summary>
        public const int MaxProofSizeMb = 5;

        public const string Currency = "EGP";

        private static readonly PaymentMethod[] ManualMethods = [PaymentMethod.InstaPay, PaymentMethod.MobileWallet, PaymentMethod.BankTransfer];

        private static readonly PaymentRequestStatus[] OpenStatuses = [PaymentRequestStatus.PendingReview, PaymentRequestStatus.AwaitingPayment];

        private IQueryable<PaymentRequest> Requests(bool asTracking = false)
            => unitOfWork.GetRepository<PaymentRequest>().Query(asTracking).IgnoreQueryFilters();

        private static readonly Expression<Func<PaymentRequest, PaymentRequestResponse>> ToResponse = r => new PaymentRequestResponse(
            r.Id, r.MemberId, r.Member.Name, r.Member.Phone, r.PlanId, r.PlanName, r.PlanNameAr, r.Amount, r.Method, r.Status,
            r.Reference, r.MemberNote, r.ProofFile != null, r.CreatedAt,
            r.ReviewedByUser != null ? r.ReviewedByUser.FullName : null, r.ReviewedAt, r.RejectionReason, r.ReviewNote,
            r.MembershipId, r.PaymentId, r.GatewayProvider,
            r.RequestedStartDate, r.Membership != null ? r.Membership.StartDate : null, null);

        /// <summary>Adds the gym-local start day (needs the gym's time zone, so it is computed after the query).</summary>
        private PaymentRequestResponse Finish(PaymentRequestResponse response) => response with
        {
            StartsOn = response.MembershipStartsAt is { } start ? gymTime.LocalDate(start)
                : OpenStatuses.Contains(response.Status) ? MembershipStart.StartsOn(response.RequestedStartDate, clock.UtcNow, gymTime)
                : null,
        };

        private PaymentRequestResponse? FinishOrNull(PaymentRequestResponse? response) => response is null ? null : Finish(response);

        private async Task<PaymentRequestResponse> FindResponseAsync(int id, CancellationToken ct)
            => Finish(await Requests().Where(r => r.Id == id).Select(ToResponse).FirstAsync(ct));

        #region Member

        public async Task<Result<PaymentOptionsResponse>> GetOptionsAsync(int memberId, CancellationToken ct = default)
        {
            var now = clock.UtcNow;
            var settings = await unitOfWork.GetRepository<GymSettings>().Query().FirstAsync(ct);

            var plans = await unitOfWork.GetRepository<Plan>().Query()
                .Where(p => p.IsActive)
                .OrderBy(p => p.Price)
                .Select(p => new PayablePlan(p.Id, p.Name, p.NameAr, p.Price, p.DurationDays))
                .ToListAsync(ct);

            var open = await Requests()
                .Where(r => r.MemberId == memberId && r.Status == PaymentRequestStatus.PendingReview)
                .OrderByDescending(r => r.Id)
                .Select(ToResponse)
                .FirstOrDefaultAsync(ct);
            open = FinishOrNull(open);

            var timing = await MembershipPurchase.TimingAsync(unitOfWork, memberId, now, ct);

            return new PaymentOptionsResponse(
                settings.InstaPayEnabled && !string.IsNullOrWhiteSpace(settings.InstaPayAddress), settings.InstaPayAddress,
                settings.WalletEnabled && !string.IsNullOrWhiteSpace(settings.WalletNumbers), settings.WalletNumbers,
                settings.BankTransferEnabled && !string.IsNullOrWhiteSpace(settings.BankDetailsEn ?? settings.BankDetailsAr),
                settings.BankDetailsEn, settings.BankDetailsAr,
                settings.PaymentNotesEn, settings.PaymentNotesAr,
                gateway.IsEnabled,
                plans, open, timing.CurrentEndsAt, timing.CanBuy,
                timing.CurrentStartsAt, timing.CurrentPlanName, timing.CurrentPlanNameAr);
        }

        public async Task<IReadOnlyList<PaymentRequestResponse>> GetMineAsync(int memberId, CancellationToken ct = default)
            => (await Requests()
                .Where(r => r.MemberId == memberId)
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Take(50)
                .Select(ToResponse)
                .ToListAsync(ct))
                .Select(Finish)
                .ToList();

        public async Task<Result<PaymentRequestResponse>> GetMineByIdAsync(int memberId, int id, CancellationToken ct = default)
        {
            // Someone else's request answers exactly like a missing one (no hint that the id exists).
            var request = await Requests().Where(r => r.Id == id && r.MemberId == memberId).Select(ToResponse).FirstOrDefaultAsync(ct);
            return request is null ? PaymentRequestErrors.NotFound(id) : Finish(request);
        }

        public async Task<Result<PaymentRequestResponse>> GetMineByReferenceAsync(int memberId, string reference, CancellationToken ct = default)
        {
            var request = await Requests()
                .Where(r => r.GatewayReference == reference && r.MemberId == memberId)
                .Select(ToResponse)
                .FirstOrDefaultAsync(ct);
            return request is null ? PaymentRequestErrors.NotFound(0) : Finish(request);
        }

        public async Task<Result<PaymentRequestResponse>> CreateAsync(int memberId, CreatePaymentRequestRequest request,
            Stream? proof, long proofLength, CancellationToken ct = default)
        {
            var now = clock.UtcNow;

            var settings = await unitOfWork.GetRepository<GymSettings>().Query().FirstAsync(ct);
            if (!IsManualMethodEnabled(settings, request.Method))
                return PaymentRequestErrors.MethodNotAvailable;

            var startCheck = MembershipStart.Validate(request.StartDate, now, gymTime, (await gymSettings.GetAsync(ct)).Rules.MaxStartDelayDays);
            if (startCheck.IsFailure)
                return startCheck.Error;

            var check = await CheckCanRequestAsync(memberId, request.PlanId, now, ct);
            if (check.IsFailure)
                return check.Error;
            var plan = check.Value;

            // The screenshot is checked like every upload (real image, metadata removed) and kept PRIVATE.
            string? proofFile = null;
            if (proof is not null && proofLength > 0)
            {
                var image = await PhotoUpload.ReadCleanAsync(proof, proofLength, MaxProofSizeMb, ct);
                if (image.IsFailure)
                    return image.Error;

                using var clean = new MemoryStream(image.Value.Content);
                proofFile = await privateFiles.SaveAsync(clean, ProofFolder, image.Value.Extension, ct);
            }

            var entity = new PaymentRequest
            {
                MemberId = memberId,
                PlanId = plan.Id,
                PlanName = plan.Name,
                PlanNameAr = plan.NameAr,
                Amount = plan.Price, // the server's price, never the client's
                Method = request.Method,
                Status = PaymentRequestStatus.PendingReview,
                Reference = request.Reference.Trim(),
                MemberNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                ProofFile = proofFile,
                RequestedStartDate = request.StartDate,
            };

            unitOfWork.GetRepository<PaymentRequest>().Add(entity);
            await unitOfWork.SaveChangesAsync(ct);

            await NotifyStaffAsync(NotificationType.PaymentRequestCreated, entity.Id, ct: ct);
            return await FindResponseAsync(entity.Id, ct);
        }

        public async Task<Result<OnlineCheckoutResponse>> StartOnlineAsync(int memberId, StartOnlinePaymentRequest request,
            string language, CancellationToken ct = default)
        {
            if (!gateway.IsEnabled)
                return PaymentRequestErrors.OnlineNotAvailable;

            var now = clock.UtcNow;

            var startCheck = MembershipStart.Validate(request.StartDate, now, gymTime, (await gymSettings.GetAsync(ct)).Rules.MaxStartDelayDays);
            if (startCheck.IsFailure)
                return startCheck.Error;

            // An abandoned checkout (the member closed the payment page) doesn't block a new one.
            var abandoned = await Requests(asTracking: true)
                .Where(r => r.MemberId == memberId && r.Status == PaymentRequestStatus.AwaitingPayment)
                .ToListAsync(ct);
            foreach (var old in abandoned)
                old.Status = PaymentRequestStatus.Cancelled;

            var check = await CheckCanRequestAsync(memberId, request.PlanId, now, ct);
            if (check.IsFailure)
                return check.Error;
            var plan = check.Value;

            var member = await unitOfWork.GetRepository<Member>().Query().FirstAsync(m => m.Id == memberId, ct);

            var entity = new PaymentRequest
            {
                MemberId = memberId,
                PlanId = plan.Id,
                PlanName = plan.Name,
                PlanNameAr = plan.NameAr,
                Amount = plan.Price,
                Method = PaymentMethod.Online,
                Status = PaymentRequestStatus.AwaitingPayment,
                // Kept here, on the server: the webhook starts the membership from this value, never from the client.
                RequestedStartDate = request.StartDate,
                GatewayProvider = gateway.Name,
                // Random and unguessable: it identifies the request in the gateway's webhook.
                GatewayReference = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            };
            unitOfWork.GetRepository<PaymentRequest>().Add(entity);
            await unitOfWork.SaveChangesAsync(ct);

            var checkout = await gateway.CreateCheckoutAsync(new GatewayCheckoutRequest(
                entity.GatewayReference, ToCents(entity.Amount), Currency,
                $"{plan.Name} ({plan.DurationDays} days)", member.Name, member.Email, member.Phone, language), ct);

            if (checkout.IsFailure)
            {
                entity.Status = PaymentRequestStatus.Failed;
                await unitOfWork.SaveChangesAsync(ct);
                return checkout.Error;
            }

            return new OnlineCheckoutResponse(entity.Id, checkout.Value.CheckoutUrl);
        }

        public async Task<Result> CancelMineAsync(int memberId, int id, CancellationToken ct = default)
        {
            var request = await Requests(asTracking: true).FirstOrDefaultAsync(r => r.Id == id && r.MemberId == memberId, ct);
            if (request is null)
                return PaymentRequestErrors.NotFound(id);

            if (!OpenStatuses.Contains(request.Status))
                return PaymentRequestErrors.CannotCancel;

            var wasPendingReview = request.Status == PaymentRequestStatus.PendingReview;
            request.Status = PaymentRequestStatus.Cancelled;
            var saved = await SaveReviewAsync(ct);

            // Staff only care about requests that were waiting in their inbox (not abandoned online checkouts).
            if (saved.IsSuccess && wasPendingReview)
                await NotifyStaffAsync(NotificationType.PaymentRequestCancelled, id, ct: ct);
            return saved;
        }

        private static bool IsManualMethodEnabled(GymSettings s, PaymentMethod method) => method switch
        {
            PaymentMethod.InstaPay => s.InstaPayEnabled && !string.IsNullOrWhiteSpace(s.InstaPayAddress),
            PaymentMethod.MobileWallet => s.WalletEnabled && !string.IsNullOrWhiteSpace(s.WalletNumbers),
            PaymentMethod.BankTransfer => s.BankTransferEnabled && !string.IsNullOrWhiteSpace(s.BankDetailsEn ?? s.BankDetailsAr),
            _ => false,
        };

        /// <summary>One open request at a time, an active plan, and room for one more membership.</summary>
        private async Task<Result<Plan>> CheckCanRequestAsync(int memberId, int planId, DateTime now, CancellationToken ct)
        {
            if (await Requests().AnyAsync(r => r.MemberId == memberId && r.Status == PaymentRequestStatus.PendingReview, ct))
                return PaymentRequestErrors.AlreadyOpen;

            var plan = await unitOfWork.GetRepository<Plan>().GetByIdAsync(planId, ct);
            if (plan is null)
                return MembershipErrors.PlanNotFound(planId);
            if (!plan.IsActive)
                return MembershipErrors.PlanInactive;

            // One membership at a time: nothing can be bought while one is active, frozen or upcoming.
            var timing = await MembershipPurchase.TimingAsync(unitOfWork, memberId, now, ct);
            if (!timing.CanBuy)
                return PaymentRequestErrors.HasActiveMembership;

            return plan;
        }

        #endregion

        #region Staff

        public async Task<PagedResult<PaymentRequestResponse>> GetAllAsync(PaymentRequestQuery query, CancellationToken ct = default)
        {
            var requests = Requests();

            if (query.Status is not null)
                requests = requests.Where(r => r.Status == query.Status);

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                requests = requests.Where(r => r.Member.Name.Contains(search) || r.Member.Phone.Contains(search)
                                               || (r.Reference != null && r.Reference.Contains(search)));
            }

            var page = await requests
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Select(ToResponse)
                .ToPagedResultAsync(query.Page, query.PageSize, ct);
            return new PagedResult<PaymentRequestResponse>(page.Items.Select(Finish).ToList(), page.Page, page.PageSize, page.TotalCount);
        }

        public async Task<PaymentRequestCountsResponse> GetCountsAsync(CancellationToken ct = default)
        {
            var counts = await Requests()
                .Where(r => OpenStatuses.Contains(r.Status))
                .GroupBy(r => r.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            return new PaymentRequestCountsResponse(
                counts.FirstOrDefault(c => c.Status == PaymentRequestStatus.PendingReview)?.Count ?? 0,
                counts.FirstOrDefault(c => c.Status == PaymentRequestStatus.AwaitingPayment)?.Count ?? 0);
        }

        public async Task<Result<PaymentRequestResponse>> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var request = await Requests().Where(r => r.Id == id).Select(ToResponse).FirstOrDefaultAsync(ct);
            return request is null ? PaymentRequestErrors.NotFound(id) : Finish(request);
        }

        public async Task<Result<PaymentRequestResponse>> ApproveAsync(int id, ApprovePaymentRequestRequest request, int staffUserId,
            CancellationToken ct = default)
        {
            var entity = await Requests(asTracking: true).Include(r => r.Plan).FirstOrDefaultAsync(r => r.Id == id, ct);
            if (entity is null)
                return PaymentRequestErrors.NotFound(id);

            if (entity.Status != PaymentRequestStatus.PendingReview)
                return entity.Status is PaymentRequestStatus.AwaitingPayment
                    ? PaymentRequestErrors.NotPendingReview
                    : PaymentRequestErrors.AlreadyReviewed;

            var approved = await ApproveCoreAsync(entity, staffUserId, entity.Method, entity.Reference,
                string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), ct);
            if (approved.IsFailure)
                return approved.Error;

            return await FindResponseAsync(id, ct);
        }

        public async Task<Result<PaymentRequestResponse>> RejectAsync(int id, RejectPaymentRequestRequest request, int staffUserId,
            CancellationToken ct = default)
        {
            var entity = await Requests(asTracking: true).FirstOrDefaultAsync(r => r.Id == id, ct);
            if (entity is null)
                return PaymentRequestErrors.NotFound(id);

            if (entity.Status != PaymentRequestStatus.PendingReview)
                return entity.Status is PaymentRequestStatus.AwaitingPayment
                    ? PaymentRequestErrors.NotPendingReview
                    : PaymentRequestErrors.AlreadyReviewed;

            entity.Status = PaymentRequestStatus.Rejected;
            entity.RejectionReason = request.Reason.Trim();
            entity.ReviewedByUserId = staffUserId;
            entity.ReviewedAt = clock.UtcNow;

            await RecordReviewAsync(entity, AuditActions.PaymentRequestRejected, ct);
            var saved = await SaveReviewAsync(ct);
            if (saved.IsFailure)
                return saved.Error;

            await NotifyAsync(entity, approved: false, membership: null, ct);
            return await FindResponseAsync(id, ct);
        }

        #endregion

        public async Task<Result<(Stream Content, string ContentType)>> GetProofAsync(int id, int? memberId, CancellationToken ct = default)
        {
            var request = await Requests()
                .Where(r => r.Id == id && (memberId == null || r.MemberId == memberId))
                .Select(r => new { r.ProofFile })
                .FirstOrDefaultAsync(ct);

            if (request is null)
                return PaymentRequestErrors.NotFound(id);
            if (request.ProofFile is null)
                return PaymentRequestErrors.NoProof;

            var stream = await privateFiles.OpenReadAsync(ProofFolder, request.ProofFile, ct);
            if (stream is null)
                return PaymentRequestErrors.NoProof;

            var contentType = Path.GetExtension(request.ProofFile) switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg",
            };
            return (stream, contentType);
        }

        #region Gateway

        public async Task<Result> HandleGatewayEventAsync(GatewayPaymentEvent paymentEvent, CancellationToken ct = default)
        {
            var entity = await Requests(asTracking: true).Include(r => r.Plan)
                .FirstOrDefaultAsync(r => r.GatewayReference == paymentEvent.Reference, ct);

            if (entity is null)
            {
                logger.LogWarning("Gateway event for an unknown reference (transaction {TransactionId})", paymentEvent.TransactionId);
                return PaymentRequestErrors.NotFound(0);
            }

            // Idempotency: an event delivered twice (or a second event after approval) changes nothing.
            if (entity.Status == PaymentRequestStatus.Approved)
                return Result.Success();

            // Never trust the gateway's amount blindly either: it must be exactly what the server asked for.
            if (paymentEvent.AmountCents != ToCents(entity.Amount) ||
                !string.Equals(paymentEvent.Currency, Currency, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Gateway amount mismatch for payment request {RequestId}: got {Amount} {Currency}",
                    entity.Id, paymentEvent.AmountCents, paymentEvent.Currency);
                entity.Status = PaymentRequestStatus.Failed;
                entity.ReviewNote = "The paid amount didn't match the plan price. Please check it in the gateway dashboard.";
                var mismatch = await SaveReviewAsync(ct);
                if (mismatch.IsSuccess)
                    await NotifyStaffAsync(NotificationType.OnlinePaymentFailed, entity.Id, "AmountMismatch", ct);
                return mismatch;
            }

            if (!paymentEvent.Success)
            {
                if (entity.Status == PaymentRequestStatus.AwaitingPayment)
                {
                    entity.Status = PaymentRequestStatus.Failed;
                    entity.GatewayTransactionId ??= paymentEvent.TransactionId;
                    var failed = await SaveReviewAsync(ct);
                    if (failed.IsSuccess)
                        await NotifyStaffAsync(NotificationType.OnlinePaymentFailed, entity.Id, "Declined", ct);
                    return failed;
                }
                return Result.Success();
            }

            // Paid. Even if the member cancelled the request meanwhile, the money was taken: create the membership.
            entity.GatewayTransactionId = paymentEvent.TransactionId;
            var approved = await ApproveCoreAsync(entity, staffUserId: null, PaymentMethod.Online, paymentEvent.TransactionId,
                note: null, ct); // the method (Online) and the gateway's transaction id say it all; no English text on receipts

            if (approved.IsSuccess)
                await NotifyStaffAsync(entity.Status == PaymentRequestStatus.Approved
                    ? NotificationType.OnlinePaymentSucceeded : NotificationType.OnlinePaymentFailed, entity.Id,
                    entity.Status == PaymentRequestStatus.Approved ? null : "MembershipRunning", ct);

            // A concurrent delivery already approved it: that's fine.
            return approved.IsFailure && approved.Error == PaymentRequestErrors.AlreadyReviewed ? Result.Success() : approved;
        }

        /// <summary>Tells the staff (bell + live) about a request; never throws.</summary>
        private async Task NotifyStaffAsync(NotificationType type, int requestId, string? reason = null, CancellationToken ct = default)
        {
            var info = await Requests().Where(r => r.Id == requestId)
                .Select(r => new { MemberName = r.Member.Name, r.PlanName, r.PlanNameAr, r.Amount, r.Method })
                .FirstOrDefaultAsync(ct);
            if (info is not null)
                await staff.NotifyAsync(StaffNotices.PaymentRequest(type, requestId, info.MemberName, info.PlanName, info.PlanNameAr,
                    info.Amount, info.Method.ToString(), reason), ct);
        }

        #endregion

        #region Approval

        /// <summary>
        /// Creates the membership + payment and marks the request approved in ONE SaveChanges (one transaction).
        /// The row version makes a second, simultaneous approval fail instead of creating everything twice.
        /// </summary>
        private async Task<Result> ApproveCoreAsync(PaymentRequest entity, int? staffUserId, PaymentMethod method, string? reference,
            string? note, CancellationToken ct)
        {
            var now = clock.UtcNow;

            // One membership at a time. The member may have got a membership after asking (e.g. bought at the reception).
            var timing = await MembershipPurchase.TimingAsync(unitOfWork, entity.MemberId, now, ct);
            if (!timing.CanBuy)
            {
                if (staffUserId is not null)
                    return PaymentRequestErrors.HasActiveMembership;

                // Paid online meanwhile: the money was taken but no second membership may start. Staff must refund it.
                logger.LogWarning("Online payment for request {RequestId} arrived while the member already has a running membership", entity.Id);
                entity.Status = PaymentRequestStatus.Failed;
                entity.ReviewNote = "Paid online while another membership was still running: refund this payment in the gateway dashboard.";
                return await SaveReviewAsync(ct);
            }

            // Starts on the day the member chose, or now when that day is today or already past (approved late).
            timing = timing with { Start = MembershipStart.Resolve(entity.RequestedStartDate, now, gymTime) };

            var membership = MembershipPurchase.Add(unitOfWork, entity.MemberId, entity.Plan, timing, entity.Amount, method,
                reference, note, staffUserId, now); // only the staff's own note goes on the receipt

            entity.Status = PaymentRequestStatus.Approved;
            entity.ReviewedByUserId = staffUserId;
            entity.ReviewedAt = now;
            entity.ReviewNote = note;
            entity.Membership = membership;
            entity.Payment = membership.Payments.First();

            // Staff approvals are audited in the same transaction (the gateway's automatic approvals are not staff actions).
            if (staffUserId is not null)
                await RecordReviewAsync(entity, AuditActions.PaymentRequestApproved, ct);

            var saved = await SaveReviewAsync(ct);
            if (saved.IsFailure)
                return saved.Error;

            await NotifyAsync(entity, approved: true, membership, ct);
            return Result.Success();
        }

        /// <summary>Adds the audit row of a staff review (saved by the review's own SaveChanges).</summary>
        private async Task RecordReviewAsync(PaymentRequest entity, string action, CancellationToken ct)
        {
            var memberName = await unitOfWork.GetRepository<Member>().Query().IgnoreQueryFilters()
                .Where(m => m.Id == entity.MemberId).Select(m => m.Name).FirstOrDefaultAsync(ct) ?? $"Member #{entity.MemberId}";
            var approved = action == AuditActions.PaymentRequestApproved;

            List<AuditChange> changes =
            [
                AuditDiff.Field(nameof(PaymentRequest.Status), PaymentRequestStatus.PendingReview, entity.Status),
                AuditDiff.Field("Member", null, memberName),
                AuditDiff.Field(nameof(PaymentRequest.PlanName), null, entity.PlanName),
                AuditDiff.Field(nameof(PaymentRequest.Amount), null, entity.Amount),
                AuditDiff.Field(nameof(PaymentRequest.Method), null, entity.Method),
                AuditDiff.Field(nameof(PaymentRequest.Reference), null, entity.Reference),
            ];
            if (approved && entity.ReviewNote is not null)
                changes.Add(AuditDiff.Field(nameof(PaymentRequest.ReviewNote), null, entity.ReviewNote));
            if (!approved)
                changes.Add(AuditDiff.Field(nameof(PaymentRequest.RejectionReason), null, entity.RejectionReason));

            audit.Record(new AuditEntry(action, AuditEntities.PaymentRequest, entity.Id.ToString(),
                $"{memberName}: {entity.Method} payment of {entity.Amount:0.00} for {entity.PlanName} {(approved ? "approved" : "rejected")}",
                changes.Where(c => c.Old is not null || c.New is not null).ToList()));
        }

        private async Task<Result> SaveReviewAsync(CancellationToken ct)
        {
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }
            catch (DbUpdateConcurrencyException)
            {
                return PaymentRequestErrors.AlreadyReviewed;
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_PaymentRequests_GatewayTransactionId") == true)
            {
                return PaymentRequestErrors.AlreadyReviewed;
            }
        }

        /// <summary>After the commit; emails never break the request.</summary>
        private async Task NotifyAsync(PaymentRequest entity, bool approved, Membership? membership, CancellationToken ct)
        {
            try
            {
                var recipient = await recipients.GetAsync(entity.MemberId, ct);
                if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
                    return;

                if (approved && membership is not null)
                    await emails.SendPaymentApprovedAsync(recipient, entity.PlanName, entity.PlanNameAr, entity.Amount,
                        membership.StartDate, membership.EndDate, ct);
                else if (!approved)
                    await emails.SendPaymentRejectedAsync(recipient, entity.PlanName, entity.PlanNameAr, entity.Amount,
                        entity.RejectionReason ?? "", ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not send the email for payment request {RequestId}", entity.Id);
            }
        }

        #endregion

        public static long ToCents(decimal amount) => (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
    }
}
