namespace GymManagementBLL.Abstractions
{
    /// <summary>Who is doing the current request (a snapshot for the audit log).</summary>
    /// <param name="UserId">The account id (null = the system, e.g. a background job or the payment gateway).</param>
    public sealed record AuditActor(int? UserId, string Name, string? Email, string? Ip)
    {
        public static readonly AuditActor System = new(null, "System", null, null);
    }

    /// <summary>
    /// The signed-in user and client IP of the current HTTP request (read from the access token and the
    /// connection, the real client IP when the API runs behind a trusted proxy). Null outside a request.
    /// </summary>
    public interface IAuditActorAccessor
    {
        AuditActor? Current { get; }
    }
}
