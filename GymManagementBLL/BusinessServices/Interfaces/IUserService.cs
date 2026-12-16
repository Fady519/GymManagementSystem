using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Users;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <summary>Account management for the SuperAdmin + small helpers other services reuse.</summary>
    public interface IUserService
    {
        Task<Result<PagedResult<UserResponse>>> GetAllAsync(string? search, string? role, int page, int pageSize, CancellationToken ct = default);

        Task<Result<UserResponse>> GetByIdAsync(int id, CancellationToken ct = default);

        Task<Result<CreatedUserResponse>> CreateAdminAsync(CreateAdminRequest request, CancellationToken ct = default);

        Task<Result<UserResponse>> SetStatusAsync(int id, bool isActive, CancellationToken ct = default);

        /// <summary>
        /// Creates a login account WITHOUT a password (the owner sets it from the invite email) and gives it the role.
        /// Returns the new user id. Does NOT start a transaction and does NOT send the email:
        /// the caller commits first, then calls <see cref="SendInviteAsync"/>.
        /// </summary>
        Task<Result<int>> CreateAccountAsync(string email, string fullName, string role, CancellationToken ct = default);

        /// <summary>
        /// (Re)sends the "set your password" email. Fails with User.AlreadyActivated when the password is already set.
        /// Sent = false when the email server could not be reached (the account is still fine); then Link holds the
        /// one-time link so an admin can share it another way.
        /// </summary>
        Task<Result<InviteDelivery>> SendInviteAsync(int userId, CancellationToken ct = default);

        /// <summary>
        /// Sets a password chosen by staff (works without email). The account gets MustChangePassword = true, so the
        /// owner has to choose their own password at the first login. Pending invite links stop working and every
        /// session is signed out. A SuperAdmin's password can't be set this way.
        /// </summary>
        Task<Result> SetTemporaryPasswordAsync(int userId, string password, CancellationToken ct = default);

        /// <summary><see cref="SetTemporaryPasswordAsync"/> + the updated account (for the SuperAdmin's accounts page).</summary>
        Task<Result<UserResponse>> SetTemporaryPasswordAndGetAsync(int userId, string password, CancellationToken ct = default);

        /// <summary>Keeps the account's email/name in sync when a member/trainer profile is edited.</summary>
        Task<Result> UpdateAccountProfileAsync(int userId, string email, string fullName, CancellationToken ct = default);

        /// <summary>Disables the account and signs it out everywhere (used when a member/trainer is deleted).</summary>
        Task DeactivateAccountAsync(int userId, CancellationToken ct = default);

        /// <summary>Which of these accounts can already log in (they have a password, chosen or temporary).</summary>
        Task<IReadOnlySet<int>> GetActivatedAsync(IEnumerable<int> userIds, CancellationToken ct = default);
    }
}
