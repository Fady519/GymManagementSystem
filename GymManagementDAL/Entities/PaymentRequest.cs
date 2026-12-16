using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;

namespace GymManagementDAL.Entities
{
    /// <summary>
    /// A member asks to buy or renew a plan without coming to the reception: they transfer the money
    /// (InstaPay, mobile wallet, bank) and send the reference + a screenshot, or pay online through the gateway.
    /// Staff approve it (membership + payment are created together) or reject it with a reason.
    /// The row is the audit trail: who reviewed it, when, and what it produced.
    /// </summary>
    public class PaymentRequest : BaseEntity
    {
        public int MemberId { get; set; }
        public Member Member { get; set; } = null!;

        public int PlanId { get; set; }
        public Plan Plan { get; set; } = null!;

        #region Snapshot of the plan when the member asked (the price they were told to pay)

        public string PlanName { get; set; } = null!;
        public string? PlanNameAr { get; set; }

        /// <summary>Always the plan price computed by the server, never a value sent by the client.</summary>
        public decimal Amount { get; set; }

        #endregion

        public PaymentMethod Method { get; set; }
        public PaymentRequestStatus Status { get; set; }

        /// <summary>The transfer / transaction number the member typed (or the gateway's transaction id).</summary>
        public string? Reference { get; set; }

        /// <summary>A note from the member to the gym.</summary>
        public string? MemberNote { get; set; }

        /// <summary>
        /// The gym-local date the member wants the membership to start (null = as soon as it is approved).
        /// On approval the membership starts on the later of this date and the approval day.
        /// </summary>
        public DateOnly? RequestedStartDate { get; set; }

        /// <summary>File name of the screenshot in the PRIVATE uploads folder (never public).</summary>
        public string? ProofFile { get; set; }

        #region Review (audit trail)

        public int? ReviewedByUserId { get; set; }
        public ApplicationUser? ReviewedByUser { get; set; }

        /// <summary>UTC.</summary>
        public DateTime? ReviewedAt { get; set; }

        public string? RejectionReason { get; set; }

        /// <summary>A note from staff when approving (e.g. "checked the InstaPay app").</summary>
        public string? ReviewNote { get; set; }

        #endregion

        #region Result

        public int? MembershipId { get; set; }
        public Membership? Membership { get; set; }

        public int? PaymentId { get; set; }
        public Payment? Payment { get; set; }

        #endregion

        #region Online gateway

        /// <summary>"Paymob", "Fake"... (null for manual transfers).</summary>
        public string? GatewayProvider { get; set; }

        /// <summary>Our reference sent to the gateway (unique, random): the webhook finds the request with it.</summary>
        public string? GatewayReference { get; set; }

        /// <summary>The gateway's transaction id (unique): a webhook delivered twice is processed once.</summary>
        public string? GatewayTransactionId { get; set; }

        #endregion

        /// <summary>
        /// Optimistic concurrency: two staff members clicking "Approve" at the same moment (or a webhook arriving
        /// twice) can't both succeed; the second save fails and nothing is created twice.
        /// </summary>
        public byte[] RowVersion { get; set; } = null!;
    }
}
