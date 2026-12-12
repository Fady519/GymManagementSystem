namespace GymManagementBLL.DTOs.Users
{
    /// <param name="InvitePending">The account was created but the person hasn't set a password yet.</param>
    public sealed record UserResponse(
        int Id,
        string Email,
        string FullName,
        IReadOnlyList<string> Roles,
        bool IsActive,
        bool MustChangePassword,
        bool IsLockedOut,
        bool InvitePending,
        DateTime CreatedAt);

    /// <param name="FullName">The admin's name.</param>
    /// <param name="Email">Their login email.</param>
    /// <param name="TemporaryPassword">
    /// Optional. Set it to skip the invite email: the admin logs in with this password and must change it at once.
    /// Leave it empty to send the invite email (the normal way).
    /// </param>
    public sealed record CreateAdminRequest(string FullName, string Email, string? TemporaryPassword = null);

    /// <summary>
    /// Nobody (not even the SuperAdmin) knows the new admin's password: they get an invite email
    /// and choose it themselves. InviteSent = false means the email could not be sent; then InviteLink
    /// holds the one-time link to share another way (it is null when the email was sent or a temporary password was set).
    /// </summary>
    public sealed record CreatedUserResponse(UserResponse User, bool InviteSent, string? InviteLink);

    public sealed record SetUserStatusRequest(bool IsActive);

    /// <summary>
    /// Result of (re)sending an invite email. When InviteSent is false, InviteLink is the one-time
    /// "set your password" link so the admin can share it (copy, WhatsApp).
    /// </summary>
    public sealed record InviteResponse(bool InviteSent, string? InviteLink);

    /// <summary>A password typed by staff. The owner must change it at the first login (MustChangePassword).</summary>
    public sealed record TemporaryPasswordRequest(string Password);
}
