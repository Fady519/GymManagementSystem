using GymManagementBLL.DTOs.Members;
using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Documents
{
    /// <summary>The gym's details printed on cards and receipts (from the gym settings).</summary>
    public sealed record GymHeaderDto(string GymName, string Address, string Phone, string Email, string? LogoUrl, string TimeZoneId);

    /// <summary>
    /// Everything on the printable membership card. MemberNumber is a short readable number ("M-000042").
    /// The membership fields describe the current (or next) running membership, or are null when there is none.
    /// CheckInCode is the secret inside the QR code (the same as GET /api/me/qr).
    /// </summary>
    public sealed record MembershipCardResponse(
        GymHeaderDto Gym,
        int MemberId,
        string MemberNumber,
        string MemberName,
        string? PhotoUrl,
        MemberMembershipState MembershipState,
        string? PlanName,
        string? PlanNameAr,
        DateTime? MembershipEndDate,
        string CheckInCode,
        // Start of that membership (UTC): an Upcoming card prints "Starts on".
        DateTime? MembershipStartDate = null);

    /// <summary>
    /// A printable receipt for one payment. ReceiptNumber is "R-000123" (from the payment id, so it never changes).
    /// PaidAt is UTC: show it in Gym.TimeZoneId. For a purchase / renewal, RefundedAmount is what was later given back
    /// on the same membership (0 when nothing); a refund receipt has Type = Refund and the amount given back.
    /// </summary>
    public sealed record ReceiptResponse(
        GymHeaderDto Gym,
        string ReceiptNumber,
        int PaymentId,
        DateTime PaidAt,
        PaymentType Type,
        PaymentMethod Method,
        decimal Amount,
        decimal RefundedAmount,
        string? Notes,
        string? Reference,
        string? ReceivedBy,
        int MemberId,
        string MemberNumber,
        string MemberName,
        string MemberPhone,
        int MembershipId,
        string PlanName,
        string? PlanNameAr,
        DateTime MembershipStartDate,
        DateTime MembershipEndDate,
        decimal PricePaid,
        // What was still due for the membership right after this payment (0 = paid in full).
        decimal AmountDueAfter);

    public static class DocumentNumbers
    {
        public static string Member(int id) => "M-" + id.ToString("D6");
        public static string Receipt(int paymentId) => "R-" + paymentId.ToString("D6");
    }
}
