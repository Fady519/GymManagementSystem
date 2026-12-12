namespace GymManagementBLL.Common
{
    /// <summary>
    /// What happened to an invite: was the email sent? When it was NOT sent (no mail server, SMTP down),
    /// Link holds the one-time "set your password" link so an admin can share it another way
    /// (copy / WhatsApp). When the email was sent, Link is null: the link only lives in the person's inbox.
    /// </summary>
    public sealed record InviteDelivery(bool Sent, string? Link)
    {
        public static InviteDelivery From(bool sent, string link) => new(sent, sent ? null : link);
    }
}
