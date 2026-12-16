using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Users;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities.Identity;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole<int>> _roleManager;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuthService _authService;
        private readonly IAppEmailService _emails;
        private readonly IClock _clock;
        private readonly IRequestLanguage _requestLanguage;
        private readonly IAuditTrail _audit;

        public UserService(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole<int>> roleManager,
            IUnitOfWork unitOfWork,
            IAuthService authService,
            IAppEmailService emails,
            IClock clock,
            IRequestLanguage requestLanguage,
            IAuditTrail audit)
        {
            _audit = audit;
            _requestLanguage = requestLanguage;
            _userManager = userManager;
            _roleManager = roleManager;
            _unitOfWork = unitOfWork;
            _authService = authService;
            _emails = emails;
            _clock = clock;
        }

        public async Task<Result<PagedResult<UserResponse>>> GetAllAsync(
            string? search, string? role, int page, int pageSize, CancellationToken ct = default)
        {
            // Only 4 roles: load them once and translate RoleId -> name in memory.
            var roleNames = await _roleManager.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name!, ct);

            var query = _userManager.Users.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(role))
            {
                var roleId = roleNames.FirstOrDefault(r => string.Equals(r.Value, role.Trim(), StringComparison.OrdinalIgnoreCase)).Key;
                if (roleId == 0)
                    return UserErrors.UnknownRole(role);

                query = query.Where(u => u.UserRoles.Any(ur => ur.RoleId == roleId));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u => u.Email!.Contains(term) || u.FullName.Contains(term));
            }

            // One query for the page (users + their role ids), instead of one extra query per user (N+1).
            var rows = await query
                .OrderBy(u => u.Email).ThenBy(u => u.Id)
                .Select(u => new UserRow(u.Id, u.Email!, u.FullName, u.IsActive, u.MustChangePassword,
                    u.PasswordHash == null, u.LockoutEnd, u.CreatedAt, u.UserRoles.Select(ur => ur.RoleId).ToList()))
                .ToPagedResultAsync(page, pageSize, ct);

            var items = rows.Items
                .Select(r => new UserResponse(r.Id, r.Email, r.FullName,
                    r.RoleIds.Select(id => roleNames[id]).ToList(),
                    r.IsActive, r.MustChangePassword, IsLockedOut(r.LockoutEnd), r.InvitePending, r.CreatedAt))
                .ToList();

            return new PagedResult<UserResponse>(items, rows.Page, rows.PageSize, rows.TotalCount);
        }

        public async Task<Result<UserResponse>> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null)
                return UserErrors.NotFound(id);

            return ToResponse(user, await _userManager.GetRolesAsync(user));
        }

        public async Task<Result<CreatedUserResponse>> CreateAdminAsync(CreateAdminRequest request, CancellationToken ct = default)
        {
            // Create the user + give the role together: never leave an account without a role.
            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            var account = await CreateAccountAsync(request.Email, request.FullName, AppRoles.Admin, ct);
            if (account.IsFailure)
                return account.Error;

            // Audited inside the same transaction as the new account.
            await _audit.RecordAsync(new AuditEntry(AuditActions.UserCreated, AuditEntities.User, account.Value.ToString(),
                $"Admin account created for {request.FullName.Trim()} ({request.Email.Trim().ToLowerInvariant()})",
                [
                    AuditDiff.Field("Email", null, request.Email.Trim().ToLowerInvariant()),
                    AuditDiff.Field("FullName", null, request.FullName.Trim()),
                    AuditDiff.Field("Role", null, AppRoles.Admin),
                ]), ct);

            // Optional temporary password (no email needed): the admin must change it at the first login.
            if (!string.IsNullOrWhiteSpace(request.TemporaryPassword))
            {
                var set = await SetTemporaryPasswordAsync(account.Value, request.TemporaryPassword, ct);
                if (set.IsFailure)
                    return set.Error;

                await transaction.CommitAsync(ct);

                var withPassword = (await _userManager.FindByIdAsync(account.Value.ToString()))!;
                return new CreatedUserResponse(ToResponse(withPassword, [AppRoles.Admin]), InviteSent: false, InviteLink: null);
            }

            await transaction.CommitAsync(ct);

            // The email goes out AFTER the commit: we never email a link for an account that was rolled back.
            var invite = await SendInviteAsync(account.Value, ct);

            var user = (await _userManager.FindByIdAsync(account.Value.ToString()))!;
            return new CreatedUserResponse(ToResponse(user, [AppRoles.Admin]),
                invite.IsSuccess && invite.Value.Sent, invite.IsSuccess ? invite.Value.Link : null);
        }

        public async Task<Result<UserResponse>> SetStatusAsync(int id, bool isActive, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null)
                return UserErrors.NotFound(id);

            var roles = await _userManager.GetRolesAsync(user);

            // Protects against locking everyone out of the system.
            if (!isActive && roles.Contains(AppRoles.SuperAdmin))
                return UserErrors.CannotDisableSuperAdmin;

            if (user.IsActive != isActive)
            {
                user.IsActive = isActive;

                // UserManager saves through the same DbContext: the audit row goes in the same SaveChanges.
                _audit.Record(new AuditEntry(isActive ? AuditActions.UserEnabled : AuditActions.UserDisabled,
                    AuditEntities.User, user.Id.ToString(),
                    $"Account of {user.FullName} ({user.Email}) {(isActive ? "enabled" : "disabled")}",
                    [AuditDiff.Field(nameof(ApplicationUser.IsActive), !isActive, isActive)]));
                await _userManager.UpdateAsync(user);
            }

            // Disabled = can't refresh anymore. Their current access token still works
            // until it expires (max 15 minutes); that is the trade-off of short-lived JWTs.
            if (!isActive)
                await _authService.RevokeAllSessionsAsync(user.Id, ct);

            return ToResponse(user, roles);
        }

        public async Task<IReadOnlySet<int>> GetActivatedAsync(IEnumerable<int> userIds, CancellationToken ct = default)
        {
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0)
                return new HashSet<int>();

            return (await _userManager.Users.AsNoTracking()
                .Where(u => ids.Contains(u.Id) && u.PasswordHash != null)
                .Select(u => u.Id)
                .ToListAsync(ct)).ToHashSet();
        }

        public async Task<Result<int>> CreateAccountAsync(string email, string fullName, string role, CancellationToken ct = default)
        {
            email = email.Trim().ToLowerInvariant();

            if (await _userManager.FindByEmailAsync(email) is not null)
                return UserErrors.EmailTaken;

            // No password at all: nobody (not even the admin) knows it. The owner chooses it
            // from the invite link. Until then PasswordHash is NULL, so login is impossible.
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName.Trim(),
                MustChangePassword = false,
                CreatedAt = _clock.UtcNow,
                // The invitee has no language yet: their invite (and later emails) use the language of the
                // staff member's page. They can change it later (login / account settings).
                PreferredLanguage = _requestLanguage.Current ?? "en",
            };

            var created = await _userManager.CreateAsync(user);
            if (!created.Succeeded)
                return AuthErrors.IdentityFailed(created.Errors);

            await _userManager.AddToRoleAsync(user, role);

            return user.Id;
        }

        public async Task<Result<InviteDelivery>> SendInviteAsync(int userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return UserErrors.NotFound(userId);

            // Already chose a password: an invite makes no sense, "forgot password" is the right flow.
            if (await _userManager.HasPasswordAsync(user))
                return UserErrors.AlreadyActivated;

            if (!user.IsActive)
                return AuthErrors.AccountDisabled;

            // Never logged in yet, so no language of their own: follow the page the invite is sent from.
            if (_requestLanguage.Current is { } language && user.PreferredLanguage != language)
            {
                user.PreferredLanguage = language;
                await _userManager.UpdateAsync(user);
            }

            var roles = await _userManager.GetRolesAsync(user);
            return await _emails.SendInviteAsync(user, roles.FirstOrDefault() ?? "", ct);
        }

        public async Task<Result> SetTemporaryPasswordAsync(int userId, string password, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return UserErrors.NotFound(userId);

            if (!user.IsActive)
                return AuthErrors.AccountDisabled;

            // Only the SuperAdmin themself may change a SuperAdmin password (protects the owner account).
            if (await _userManager.IsInRoleAsync(user, AppRoles.SuperAdmin))
                return UserErrors.CannotChangeSuperAdminPassword;

            // A reset token works whether or not the account already has a password, and it runs the
            // Identity password rules. It also changes the security stamp, so any pending invite link dies.
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await _userManager.ResetPasswordAsync(user, token, password);
            if (!reset.Succeeded)
                return AuthErrors.IdentityFailed(reset.Errors);

            // The staff member typed this password, so the owner must replace it at the first login.
            var wasMustChange = user.MustChangePassword;
            user.MustChangePassword = true;
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;

            // Never the password itself: only the fact that a temporary one was set (saved with the user below).
            var roles = await _userManager.GetRolesAsync(user);
            _audit.Record(new AuditEntry(AuditActions.UserTemporaryPasswordSet, AuditEntities.User, user.Id.ToString(),
                $"Temporary password set for {user.FullName} ({user.Email}, {string.Join("/", roles)})",
                wasMustChange ? [] : [AuditDiff.Field(nameof(ApplicationUser.MustChangePassword), false, true)]));
            await _userManager.UpdateAsync(user);

            // Whoever was signed in with the old password is signed out.
            await _authService.RevokeAllSessionsAsync(user.Id, ct);

            return Result.Success();
        }

        public async Task<Result<UserResponse>> SetTemporaryPasswordAndGetAsync(int userId, string password, CancellationToken ct = default)
        {
            var set = await SetTemporaryPasswordAsync(userId, password, ct);
            return set.IsFailure ? set.Error : await GetByIdAsync(userId, ct);
        }

        public async Task<Result> UpdateAccountProfileAsync(int userId, string email, string fullName, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return Result.Success(); // nothing to sync

            email = email.Trim().ToLowerInvariant();

            var owner = await _userManager.FindByEmailAsync(email);
            if (owner is not null && owner.Id != userId)
                return UserErrors.EmailTaken;

            user.Email = email;
            user.UserName = email;
            user.FullName = fullName.Trim();

            var updated = await _userManager.UpdateAsync(user);
            return updated.Succeeded ? Result.Success() : AuthErrors.IdentityFailed(updated.Errors);
        }

        public async Task DeactivateAccountAsync(int userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return;

            if (user.IsActive)
            {
                user.IsActive = false;
                await _userManager.UpdateAsync(user);
            }

            await _authService.RevokeAllSessionsAsync(userId, ct);
        }

        #region Helper Methods

        private sealed record UserRow(int Id, string Email, string FullName, bool IsActive, bool MustChangePassword,
            bool InvitePending, DateTimeOffset? LockoutEnd, DateTime CreatedAt, List<int> RoleIds);

        private bool IsLockedOut(DateTimeOffset? lockoutEnd)
            => lockoutEnd is not null && lockoutEnd > new DateTimeOffset(_clock.UtcNow);

        private UserResponse ToResponse(ApplicationUser user, IEnumerable<string> roles)
            => new(user.Id, user.Email!, user.FullName, roles.ToList(), user.IsActive,
                user.MustChangePassword, IsLockedOut(user.LockoutEnd), user.PasswordHash is null, user.CreatedAt);

        #endregion
    }
}
