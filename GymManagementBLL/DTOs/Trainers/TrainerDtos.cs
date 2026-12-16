using GymManagementBLL.DTOs.Common;
using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Trainers
{
    /// <param name="CategoryNameAr">The program's Arabic name, or null.</param>
    /// <param name="PhotoUrl">Public URL of the photo (also shown on the website's coach cards), or null.</param>
    /// <param name="BioEn">Short public bio in English (optional).</param>
    /// <param name="BioAr">Short public bio in Arabic (optional).</param>
    public sealed record TrainerResponse(
        int Id,
        string Name,
        string Email,
        string Phone,
        DateOnly DateOfBirth,
        Gender Gender,
        AddressDto? Address,
        int CategoryId,
        string CategoryName,
        string? CategoryNameAr,
        string? PhotoUrl,
        string? BioEn,
        string? BioAr,
        bool HasAccount,
        DateTime CreatedAt,
        DateTime? UpdatedAt,
        // The login account can be used (a password was chosen or set): no invite needed anymore.
        bool AccountActivated = false);

    /// <summary>Used for create and update.</summary>
    /// <param name="BioEn">Optional short public bio in English (max 300 characters).</param>
    /// <param name="BioAr">Optional short public bio in Arabic (max 300 characters).</param>
    /// <param name="TemporaryPassword">
    /// Create only (ignored on update). Optional: set it to skip the invite email; the trainer logs in with it
    /// and must change it at once. Empty = send the invite email (the normal way).
    /// </param>
    public sealed record SaveTrainerRequest(
        string Name,
        string Email,
        string Phone,
        DateOnly DateOfBirth,
        Gender Gender,
        int CategoryId,
        AddressDto? Address,
        string? BioEn = null,
        string? BioAr = null,
        string? TemporaryPassword = null);

    /// <summary>
    /// Returned when a login account is created (or the invite is sent again, or a temporary password is set) for a trainer.
    /// InviteSent = false means no email went out; then InviteLink is the one-time "set your password" link for the admin
    /// to share (copy / WhatsApp). InviteLink is null when the email was sent or a temporary password was set.
    /// </summary>
    public sealed record TrainerWithAccountResponse(TrainerResponse Trainer, bool InviteSent, string? InviteLink);

    /// <summary>Filters for the trainers list ([FromQuery]).</summary>
    public sealed class TrainerQuery
    {
        /// <summary>Part of the name, email or phone.</summary>
        public string? Search { get; set; }

        public int? CategoryId { get; set; }

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
