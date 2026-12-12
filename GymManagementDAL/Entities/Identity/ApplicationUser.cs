using Microsoft.AspNetCore.Identity;

namespace GymManagementDAL.Entities.Identity
{
    /// <summary>
    /// A login account (ASP.NET Core Identity). Identity already gives us Email, PasswordHash,
    /// lockout fields, etc. We only add what the gym needs.
    /// The person's gym data (phone, birth date...) stays in Members / Trainers, linked by UserId.
    /// </summary>
    public class ApplicationUser : IdentityUser<int>
    {
        /// <summary>Name shown in the app header. Copied from the member/trainer, or typed for admins.</summary>
        public string FullName { get; set; } = null!;

        /// <summary>Disabled users can't log in or refresh their token.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>True when staff set a temporary password: the user must choose their own at the next login.</summary>
        public bool MustChangePassword { get; set; }

        /// <summary>
        /// Profile photo file name (uploads/users) for staff accounts (admins). Members and trainers keep
        /// their photo on their Members / Trainers row, so reception and the website see the same picture.
        /// </summary>
        public string? Photo { get; set; }

        public DateTime CreatedAt { get; set; }

        /// <summary>"en" or "ar": the language of the emails this user receives (taken from the website language they use).</summary>
        public string PreferredLanguage { get; set; } = "en";

        /// <summary>The user's role links (AspNetUserRoles). Lets us load users + roles in one query.</summary>
        public ICollection<IdentityUserRole<int>> UserRoles { get; set; } = new List<IdentityUserRole<int>>();
    }
}
