namespace GymManagementDAL.Entities.Enums
{
    /// <summary>How the money was paid. Stored as text ("MobileWallet"), so adding methods never renumbers old rows.</summary>
    public enum PaymentMethod
    {
        /// <summary>Cash at the reception.</summary>
        Cash = 0,

        /// <summary>Bank card on the gym's POS machine (Visa / Mastercard / Meeza).</summary>
        Card = 1,

        /// <summary>InstaPay transfer to the gym's InstaPay address (IPA).</summary>
        InstaPay = 2,

        /// <summary>Paid online through the payment gateway (e.g. Paymob: card or wallet).</summary>
        Online = 3,

        /// <summary>Mobile wallet transfer (Vodafone Cash, Etisalat / e&amp; Cash, Orange Cash, WE Pay...).</summary>
        MobileWallet = 4,

        /// <summary>Bank transfer to the gym's account.</summary>
        BankTransfer = 5
    }

    /// <summary>Why the money moved. Refunds are stored as positive amounts and subtracted in reports.</summary>
    public enum PaymentType
    {
        Purchase = 0,
        Renewal = 1,
        Refund = 2,

        /// <summary>Part of the price paid later, for a membership that was sold with an amount still due.</summary>
        Installment = 3
    }

    /// <summary>Where a member's self-service payment request is.</summary>
    public enum PaymentRequestStatus
    {
        /// <summary>Online checkout started; waiting for the gateway to confirm the payment.</summary>
        AwaitingPayment = 0,

        /// <summary>The member says they transferred the money; waiting for staff to check it.</summary>
        PendingReview = 1,

        /// <summary>Accepted: the membership and the payment were created.</summary>
        Approved = 2,

        /// <summary>Refused by staff (with a reason).</summary>
        Rejected = 3,

        /// <summary>Withdrawn by the member before it was reviewed.</summary>
        Cancelled = 4,

        /// <summary>The online payment failed or was declined.</summary>
        Failed = 5
    }
}
