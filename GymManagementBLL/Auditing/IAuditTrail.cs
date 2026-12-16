namespace GymManagementBLL.Auditing
{
    /// <summary>One changed field: the old and the new value as text (null = empty). Secrets are masked.</summary>
    public sealed record AuditChange(string Field, string? Old, string? New);

    /// <summary>One audited action, before the actor / time / IP are added by <see cref="IAuditTrail"/>.</summary>
    /// <param name="Action">One of <see cref="AuditActions"/>.</param>
    /// <param name="EntityType">One of <see cref="AuditEntities"/>.</param>
    /// <param name="EntityId">The record's id (null for single-row records like the gym settings).</param>
    /// <param name="Summary">A short English sentence (shown in exports and as a fallback).</param>
    /// <param name="Changes">Only the fields that changed (see <see cref="AuditDiff"/>).</param>
    public sealed record AuditEntry(
        string Action,
        string EntityType,
        string? EntityId,
        string Summary,
        IReadOnlyList<AuditChange>? Changes = null);

    /// <summary>
    /// Writes the audit log of sensitive staff actions.
    /// <para>
    /// <see cref="Record"/> only ADDS the row to the current unit of work: it is saved by the service's own next
    /// SaveChangesAsync, in the same database transaction as the action itself (so an action can never be saved
    /// without its audit row, and a failed action leaves no row). Call it after all the checks passed, right
    /// before that save. <see cref="RecordAsync"/> adds and saves at once (for flows that already saved).
    /// </para>
    /// </summary>
    public interface IAuditTrail
    {
        void Record(AuditEntry entry);

        Task RecordAsync(AuditEntry entry, CancellationToken ct = default);
    }
}
