using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Auth
{
    /// <summary>Self sign-up for a new gym member.</summary>
    /// <param name="PreferredLanguage">"en" or "ar" (the website language): the language of the emails. Default "en".</param>
    public sealed record RegisterRequest(
        string Name,
        string Email,
        string Phone,
        string Password,
        DateOnly DateOfBirth,
        Gender Gender,
        string? PreferredLanguage = null);

    /// <param name="PreferredLanguage">Optional "en" or "ar": the website language. When sent, the account's email language is updated.</param>
    public sealed record LoginRequest(string Email, string Password, string? PreferredLanguage = null);

    public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

    public sealed record ForgotPasswordRequest(string Email);

    /// <summary>Email + token come from the link in the reset email.</summary>
    public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);

    /// <summary>Email + token come from the link in the invite email; the person chooses their first password.</summary>
    public sealed record AcceptInviteRequest(string Email, string Token, string Password);

    /// <summary>A simple message for the user (e.g. "check your email").</summary>
    public sealed record MessageResponse(string Message);

    /// <summary>Who is logged in. The frontend uses this to choose the menu and the home page.</summary>
    /// <param name="MustChangePassword">true after staff set a temporary password: the app sends the user to /account until they choose their own.</param>
    /// <param name="PhotoUrl">The profile photo for the header avatar, or null.</param>
    public sealed record CurrentUserResponse(
        int Id,
        string Email,
        string FullName,
        IReadOnlyList<string> Roles,
        int? MemberId,
        int? TrainerId,
        bool MustChangePassword,
        string? PhotoUrl = null,
        string PreferredLanguage = "en");

    /// <summary>Returned by register / login / refresh. The refresh token is NOT here: it is sent as an httpOnly cookie.</summary>
    public sealed record AuthResponse(
        string AccessToken,
        DateTime AccessTokenExpiresAt,
        CurrentUserResponse User);

    /// <summary>
    /// What the service gives the controller: the JSON response + the raw refresh token,
    /// which the controller puts in the cookie (it never goes into the JSON body).
    /// </summary>
    public sealed record AuthResult(
        AuthResponse Response,
        string RefreshToken,
        DateTime RefreshTokenExpiresAt);
}
