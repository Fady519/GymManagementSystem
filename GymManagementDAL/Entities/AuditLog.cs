namespace GymManagementDAL.Entities
{
    /// <summary>
    /// One sensitive staff action (refund, cancellation, price change, settings change, account disabled, temporary
    /// password, payment request approved...): who did it, when, from which IP, on what, and the old → new values.
    /// Rows are only ever added (never edited or deleted by the app). Only the SuperAdmin can read them.
    /// CreatedAt (UTC, from <see cref="BaseEntity"/>) is the time of the action.
    /// </summary>
    public class AuditLog : BaseEntity
    {
        /// <summary>The staff account that did it; null for the system (e.g. a background job).</summary>
        public int? ActorUserId { get; set; }

        /// <summary>Name and email at the time of the action (kept even if the account is renamed or removed later).</summary>
        public string ActorName { get; set; } = null!;
        public string? ActorEmail { get; set; }

        /// <summary>The client IP the request came from (the real one when the API runs behind a trusted proxy).</summary>
        public string? ActorIp { get; set; }

        /// <summary>What happened, e.g. "Membership.Refunded" or "Plan.PriceChanged" (see AuditActions in the BLL).</summary>
        public string Action { get; set; } = null!;

        /// <summary>The kind of record it is about, e.g. "Membership", "Plan", "GymSettings", "User".</summary>
        public string EntityType { get; set; } = null!;

        /// <summary>The record's id as text (null when there is a single row, e.g. the gym settings).</summary>
        public string? EntityId { get; set; }

        /// <summary>A short English sentence for lists and exports, e.g. "Gold plan: price 500.00 → 550.00".</summary>
        public string Summary { get; set; } = null!;

        /// <summary>JSON array of {field, old, new}: only the fields that changed; secrets are always masked.</summary>
        public string? Changes { get; set; }
    }
}
