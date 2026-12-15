using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.PaymentRequests
{
    /// <summary>One self-service payment request (admin inbox and the member's own list).</summary>
    public sealed record PaymentRequestResponse(
        int Id,
        int MemberId,
        string MemberName,
        string MemberPhone,
        int PlanId,
        string PlanName,
        string? PlanNameAr,
        decimal Amount,
        PaymentMethod Method,
        PaymentRequestStatus Status,
        string? Reference,
        string? MemberNote,
        bool HasProof,
        DateTime CreatedAt,
        string? ReviewedBy,
        DateTime? ReviewedAt,
        string? RejectionReason,
        string? ReviewNote,
        int? MembershipId,
        int? PaymentId,
        string? GatewayProvider);

    /// <summary>Counts for the inbox tabs and the sidebar badge.</summary>
    public sealed record PaymentRequestCountsResponse(int PendingReview, int AwaitingPayment);

    public sealed class PaymentRequestQuery
    {
        public PaymentRequestStatus? Status { get; set; }

        /// <summary>Member name, phone or the transfer reference.</summary>
        public string? Search { get; set; }

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    /// <summary>Approve: the membership and the payment are created now. The note is optional.</summary>
    public sealed record ApprovePaymentRequestRequest(string? Note);

    /// <summary>Reject: the member gets this reason by email.</summary>
    public sealed record RejectPaymentRequestRequest(string Reason);

    /// <summary>A manual transfer the member already made (InstaPay, mobile wallet or bank transfer).</summary>
    public sealed record CreatePaymentRequestRequest(int PlanId, PaymentMethod Method, string Reference, string? Note);

    /// <summary>Pay by card / wallet online through the payment gateway.</summary>
    public sealed record StartOnlinePaymentRequest(int PlanId);

    /// <summary>Where to go to pay online. The membership is created only when the gateway confirms the payment.</summary>
    public sealed record OnlineCheckoutResponse(int RequestId, string CheckoutUrl);

    /// <summary>A plan the member can buy, with the price the server will charge.</summary>
    public sealed record PayablePlan(int Id, string Name, string? NameAr, decimal Price, int DurationDays);

    /// <summary>What the member sees on the "pay for a plan" page: the enabled methods and the gym's payment details.</summary>
    public sealed record PaymentOptionsResponse(
        bool InstaPayEnabled,
        string? InstaPayAddress,
        bool WalletEnabled,
        string? WalletNumbers,
        bool BankTransferEnabled,
        string? BankDetailsEn,
        string? BankDetailsAr,
        string? NotesEn,
        string? NotesAr,
        bool OnlineEnabled,
        IReadOnlyList<PayablePlan> Plans,
        // A request that is still open (only one at a time), or null.
        PaymentRequestResponse? OpenRequest,
        // When the member's current membership (active, frozen or upcoming) ends, or null when they have none.
        DateTime? CurrentMembershipEndsAt,
        // One membership at a time: false while a membership hasn't ended yet (a new plan can be paid after it ends).
        bool CanRequest);

    /// <summary>Simulates the gateway's answer (Fake provider only, for demos and local development).</summary>
    public sealed record FakeGatewayPaymentRequest(string Reference, bool Success);
}
