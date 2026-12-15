using GymManagementBLL.Common;

namespace GymManagementBLL.Errors
{
    public static class PaymentRequestErrors
    {
        public static Error NotFound(int id) =>
            Error.NotFound("PaymentRequest.NotFound", $"Payment request {id} was not found.");

        public static readonly Error MethodNotAvailable =
            Error.Validation("PaymentRequest.MethodNotAvailable", "This payment method is not available. Please choose another one.");

        public static readonly Error OnlineNotAvailable =
            Error.Conflict("PaymentRequest.OnlineNotAvailable", "Online payment is not available at the moment.");

        public static readonly Error AlreadyOpen =
            Error.Conflict("PaymentRequest.AlreadyOpen", "You already have a payment request waiting. Please wait for the gym to review it, or cancel it first.");

        /// <summary>One membership at a time: nothing new can be bought while one is active, frozen or upcoming.</summary>
        public static readonly Error HasActiveMembership =
            Error.Conflict("PaymentRequest.HasActiveMembership",
                "You already have a membership that hasn't ended yet. You can pay for a new plan after it ends.");

        public static readonly Error AlreadyReviewed =
            Error.Conflict("PaymentRequest.AlreadyReviewed", "This request was already approved, rejected or cancelled.");

        public static readonly Error NotPendingReview =
            Error.Conflict("PaymentRequest.NotPendingReview", "Only requests waiting for review can be approved or rejected.");

        public static readonly Error CannotCancel =
            Error.Conflict("PaymentRequest.CannotCancel", "Only a request that hasn't been reviewed yet can be cancelled.");

        public static readonly Error NoProof =
            Error.NotFound("PaymentRequest.NoProof", "This request has no screenshot.");

        public static readonly Error GatewayFailed =
            Error.Failure("PaymentRequest.GatewayFailed", "The online payment page could not be opened. Please try again later or choose another method.");
    }
}
