namespace GymManagementBLL.DTOs.Account
{
    /// <summary>
    /// The signed-in user's own profile for the /account page (every role).
    /// Members and trainers share their name and photo with their gym profile (what reception and the website show).
    /// </summary>
    /// <param name="BioEn">Trainers only: the short public bio in English (null for other roles).</param>
    /// <param name="BioAr">Trainers only: the short public bio in Arabic (null for other roles).</param>
    public sealed record AccountProfileResponse(
        int Id,
        string Email,
        string FullName,
        IReadOnlyList<string> Roles,
        string? PhotoUrl,
        int? MemberId,
        int? TrainerId,
        string? BioEn,
        string? BioAr,
        bool MustChangePassword,
        string PreferredLanguage);

    /// <summary>
    /// What anyone can change about their own account. The email is the login and stays with the gym.
    /// BioEn / BioAr are only used for trainers (ignored for other roles).
    /// </summary>
    /// <param name="PreferredLanguage">Optional "en" or "ar": the language of the emails. Null keeps the current one.</param>
    public sealed record UpdateAccountProfileRequest(
        string FullName,
        string? BioEn = null,
        string? BioAr = null,
        string? PreferredLanguage = null);
}
