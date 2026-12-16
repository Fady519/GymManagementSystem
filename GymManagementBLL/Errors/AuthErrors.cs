using GymManagementBLL.Common;
using Microsoft.AspNetCore.Identity;

namespace GymManagementBLL.Errors
{
    public static class AuthErrors
    {
        // Same message for "no such email" and "wrong password", so attackers can't
        // find out which emails have accounts.
        public static readonly Error InvalidCredentials =
            Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");

        public static readonly Error LockedOut =
            Error.Unauthorized("Auth.LockedOut", "Too many failed attempts. The account is locked for 15 minutes.");

        public static readonly Error AccountDisabled =
            Error.Forbidden("Auth.AccountDisabled", "This account is disabled. Please contact the gym.");

        public static readonly Error InvalidRefreshToken =
            Error.Unauthorized("Auth.InvalidRefreshToken", "Your session has expired. Please log in again.");

        public static readonly Error RefreshTokenReused =
            Error.Unauthorized("Auth.RefreshTokenReused", "This session was already used. All sessions were signed out for safety. Please log in again.");

        /// <summary>Another account signed in in this browser since this tab loaded: the tab must reload (not an error to show).</summary>
        public static readonly Error SessionChanged =
            Error.Conflict("Auth.SessionChanged", "Another account signed in in this browser. Reload the page to continue.");

        public static readonly Error UserNotFound =
            Error.Unauthorized("Auth.UserNotFound", "The account no longer exists.");

        public static readonly Error EmailTaken =
            Error.Conflict("Auth.EmailTaken", "An account with this email already exists. Try logging in.");

        public static readonly Error MemberAlreadyExists =
            Error.Conflict("Auth.MemberAlreadyExists", "This email is already registered at the gym. Please contact reception to activate your online account.");

        public static readonly Error PhoneTaken =
            Error.Conflict("Auth.PhoneTaken", "This phone number is already registered at the gym.");

        public static readonly Error WrongCurrentPassword =
            Error.Validation("Auth.WrongCurrentPassword", "The current password is incorrect.");

        // One message for "unknown email", "wrong token" and "expired token": the attacker learns nothing.
        public static readonly Error InvalidResetToken =
            Error.Validation("Auth.InvalidResetToken", "This reset link is invalid or has expired. Please request a new one.");

        public static readonly Error InvalidInviteToken =
            Error.Validation("Auth.InvalidInviteToken", "This invite link is invalid, expired or already used. Ask the gym to send a new one.");

        /// <summary>The account has a temporary password: only changing it is allowed until then.</summary>
        public static readonly Error PasswordChangeRequired =
            Error.Forbidden("Auth.PasswordChangeRequired", "Please choose your own password before continuing.");

        /// <summary>The token has the Member role but isn't linked to a member profile.</summary>
        public static readonly Error NotAMember =
            Error.Forbidden("Auth.NotAMember", "This account is not linked to a member profile.");

        /// <summary>The token has the Trainer role but isn't linked to a trainer profile.</summary>
        public static readonly Error NotATrainer =
            Error.Forbidden("Auth.NotATrainer", "This account is not linked to a trainer profile.");

        /// <summary>Identity refused the operation (e.g. password rules). Rare, because our validators check first.</summary>
        public static Error IdentityFailed(IEnumerable<IdentityError> errors) =>
            Error.Validation("Auth.IdentityFailed", string.Join(" ", errors.Select(e => e.Description)));
    }

    public static class UserErrors
    {
        public static Error NotFound(int id) =>
            Error.NotFound("User.NotFound", $"User with id {id} was not found.");

        public static readonly Error EmailTaken =
            Error.Conflict("User.EmailTaken", "An account with this email already exists.");

        public static readonly Error CannotDisableSuperAdmin =
            Error.Forbidden("User.CannotDisableSuperAdmin", "A SuperAdmin account cannot be disabled.");

        public static readonly Error AlreadyActivated =
            Error.Conflict("User.AlreadyActivated", "This account is already activated (the password was set). Use 'Forgot password' instead.");

        public static readonly Error CannotChangeSuperAdminPassword =
            Error.Forbidden("User.CannotChangeSuperAdminPassword", "A SuperAdmin's password can only be changed by its owner.");

        public static Error UnknownRole(string role) =>
            Error.Validation("User.UnknownRole", $"Role '{role}' does not exist.");
    }
}
