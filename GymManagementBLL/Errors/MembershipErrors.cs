using GymManagementBLL.Common;

namespace GymManagementBLL.Errors
{
    public static class MembershipErrors
    {
        public static Error NotFound(int id) =>
            Error.NotFound("Membership.NotFound", $"Membership with id {id} was not found.");

        public static Error MemberNotFound(int memberId) =>
            Error.Validation("Membership.MemberNotFound", $"Member with id {memberId} does not exist.");

        public static Error PlanNotFound(int planId) =>
            Error.Validation("Membership.PlanNotFound", $"Plan with id {planId} does not exist.");

        public static readonly Error PlanInactive =
            Error.Conflict("Membership.PlanInactive", "This plan is not offered anymore. Choose an active plan.");

        public static readonly Error AlreadyHasMembership =
            Error.Conflict("Membership.AlreadyHasMembership", "The member already has a membership that hasn't ended yet (active, frozen or upcoming). A member can have only one membership at a time.");

        /// <summary>One membership at a time: a renewal can only be sold after the current membership has ended.</summary>
        public static readonly Error StillRunning =
            Error.Conflict("Membership.StillRunning",
                "This membership hasn't ended yet. A member can have only one membership at a time: renew it after it ends.");

        public static readonly Error HasQueuedRenewal =
            Error.Conflict("Membership.HasQueuedRenewal", "This membership has a renewal waiting after it. Cancel the renewal first.");

        public static readonly Error Cancelled =
            Error.Conflict("Membership.Cancelled", "This membership is cancelled.");

        public static readonly Error Expired =
            Error.Conflict("Membership.Expired", "This membership has already ended.");

        public static readonly Error NotActive =
            Error.Conflict("Membership.NotActive", "Only a running membership that is not frozen can be frozen.");

        public static readonly Error StartDateInPast =
            Error.Validation("Membership.StartDateInPast", "A membership can't start in the past. Choose today or a later date.");

        public static Error StartDateTooLate(int maxDays) =>
            Error.Validation("Membership.StartDateTooLate",
                $"A membership can start at most {maxDays} days from today.");

        public static readonly Error NotFrozen =
            Error.Conflict("Membership.NotFrozen", "This membership is not frozen.");

        public static Error FreezeLimitReached(int usedDays, int maxDays) =>
            Error.Conflict("Membership.FreezeLimitReached",
                $"A membership can be frozen for {maxDays} days in total. {usedDays} days are already used.");

        public static Error RefundTooHigh(decimal paid) =>
            Error.Validation("Membership.RefundTooHigh", $"The refund can't be more than the amount paid ({paid:0.00}).");

        public static Error AmountPaidTooHigh(decimal price) =>
            Error.Validation("Membership.AmountPaidTooHigh", $"The amount paid can't be more than the price ({price:0.00}).");

        public static readonly Error NothingDue =
            Error.Conflict("Membership.NothingDue", "This membership is paid in full.");

        public static Error CollectTooHigh(decimal due) =>
            Error.Validation("Membership.CollectTooHigh", $"The amount can't be more than what is still due ({due:0.00}).");
    }

    public static class PaymentErrors
    {
        public static Error NotFound(int id) =>
            Error.NotFound("Payment.NotFound", $"Payment with id {id} was not found.");
    }
}
