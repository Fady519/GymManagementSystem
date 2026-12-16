using GymManagementBLL.Auditing;

namespace GymManagementBLL.DTOs.AuditLogs
{
    /// <param name="ActorUserId">Null = the system.</param>
    /// <param name="ActorName">Name at the time of the action.</param>
    /// <param name="Changes">Old → new values of the fields that changed (secrets masked as ***).</param>
    public sealed record AuditLogResponse(
        int Id,
        DateTime CreatedAt,
        int? ActorUserId,
        string ActorName,
        string? ActorEmail,
        string? ActorIp,
        string Action,
        string EntityType,
        string? EntityId,
        string Summary,
        IReadOnlyList<AuditChange> Changes);

    /// <summary>The values the filters offer.</summary>
    public sealed record AuditLogFiltersResponse(IReadOnlyList<string> Actions, IReadOnlyList<string> EntityTypes);

    /// <summary>Filters for the audit log. From/To are UTC; To is exclusive.</summary>
    public sealed class AuditLogQuery
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        /// <summary>One staff account (exact id).</summary>
        public int? ActorUserId { get; set; }

        /// <summary>Part of the actor's name or email.</summary>
        public string? Actor { get; set; }

        /// <summary>One of the audited actions (see GET /api/audit-logs/actions).</summary>
        public string? Action { get; set; }

        public string? EntityType { get; set; }
        public string? EntityId { get; set; }

        /// <summary>Free text in the summary (e.g. a member's or plan's name).</summary>
        public string? Search { get; set; }

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 25;
    }
}
