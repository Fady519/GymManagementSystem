using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Account;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Identity;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>
    /// "My account" for every role. Where the name and photo live depends on who you are:
    /// members and trainers keep them on their Members / Trainers row (so reception, the trainer form and the
    /// public coach cards show the same thing), admins on their login account (AspNetUsers).
    /// </summary>
    public class AccountService : IAccountService
    {
        /// <summary>Sub-folder of the uploads folder for staff (admin) photos.</summary>
        public const string UserPhotoFolder = "users";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorage _fileStorage;

        public AccountService(UserManager<ApplicationUser> userManager, IUnitOfWork unitOfWork, IFileStorage fileStorage)
        {
            _userManager = userManager;
            _unitOfWork = unitOfWork;
            _fileStorage = fileStorage;
        }

        public async Task<Result<AccountProfileResponse>> GetAsync(int userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return AuthErrors.UserNotFound;

            return await BuildAsync(user, ct);
        }

        public async Task<Result<AccountProfileResponse>> UpdateAsync(int userId, UpdateAccountProfileRequest request, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return AuthErrors.UserNotFound;

            var name = request.FullName.Trim();
            var (member, trainer) = await LoadProfilesAsync(user.Id, asTracking: true, ct);

            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            // The name is shown in the header (account) and on the gym profile: keep both the same.
            user.FullName = name;
            if (request.PreferredLanguage is not null)
                user.PreferredLanguage = Emails.EmailTemplates.NormalizeLanguage(request.PreferredLanguage);
            var updated = await _userManager.UpdateAsync(user);
            if (!updated.Succeeded)
                return AuthErrors.IdentityFailed(updated.Errors);

            if (member is not null)
                member.Name = name;

            if (trainer is not null)
            {
                trainer.Name = name;
                trainer.BioEn = Clean(request.BioEn);
                trainer.BioAr = Clean(request.BioAr);
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return await BuildAsync(user, ct);
        }

        public async Task<Result<AccountProfileResponse>> SetPhotoAsync(int userId, Stream content, long length, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return AuthErrors.UserNotFound;

            var (member, trainer) = await LoadProfilesAsync(user.Id, asTracking: true, ct);
            var folder = member is not null ? MemberService.PhotoFolder
                : trainer is not null ? TrainerService.PhotoFolder
                : UserPhotoFolder;

            var saved = await PhotoUpload.SaveAsync(_fileStorage, content, length, folder, ct);
            if (saved.IsFailure)
                return saved.Error;

            string? oldPhoto;
            if (member is not null)
            {
                oldPhoto = member.Photo;
                member.Photo = saved.Value;
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else if (trainer is not null)
            {
                oldPhoto = trainer.Photo;
                trainer.Photo = saved.Value;
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else
            {
                oldPhoto = user.Photo;
                user.Photo = saved.Value;
                await _userManager.UpdateAsync(user);
            }

            // Delete the old file only after the database points to the new one.
            if (oldPhoto is not null)
                await _fileStorage.DeleteAsync(folder, oldPhoto, ct);

            return await BuildAsync(user, ct);
        }

        public async Task<Result> DeletePhotoAsync(int userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return AuthErrors.UserNotFound;

            var (member, trainer) = await LoadProfilesAsync(user.Id, asTracking: true, ct);

            if (member?.Photo is { } memberPhoto)
            {
                member.Photo = null;
                await _unitOfWork.SaveChangesAsync(ct);
                await _fileStorage.DeleteAsync(MemberService.PhotoFolder, memberPhoto, ct);
            }
            else if (trainer?.Photo is { } trainerPhoto)
            {
                trainer.Photo = null;
                await _unitOfWork.SaveChangesAsync(ct);
                await _fileStorage.DeleteAsync(TrainerService.PhotoFolder, trainerPhoto, ct);
            }
            else if (member is null && trainer is null && user.Photo is { } userPhoto)
            {
                user.Photo = null;
                await _userManager.UpdateAsync(user);
                await _fileStorage.DeleteAsync(UserPhotoFolder, userPhoto, ct);
            }

            return Result.Success();
        }

        #region Helper Methods

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private async Task<(Member? Member, Trainer? Trainer)> LoadProfilesAsync(int userId, bool asTracking, CancellationToken ct)
        {
            var member = await _unitOfWork.GetRepository<Member>().Query(asTracking).FirstOrDefaultAsync(m => m.UserId == userId, ct);
            var trainer = member is null
                ? await _unitOfWork.GetRepository<Trainer>().Query(asTracking).FirstOrDefaultAsync(t => t.UserId == userId, ct)
                : null;
            return (member, trainer);
        }

        private async Task<AccountProfileResponse> BuildAsync(ApplicationUser user, CancellationToken ct)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var (member, trainer) = await LoadProfilesAsync(user.Id, asTracking: false, ct);

            var photoUrl = member is not null ? Url(MemberService.PhotoFolder, member.Photo)
                : trainer is not null ? Url(TrainerService.PhotoFolder, trainer.Photo)
                : Url(UserPhotoFolder, user.Photo);

            return new AccountProfileResponse(
                user.Id,
                user.Email!,
                user.FullName,
                roles.ToList(),
                photoUrl,
                member?.Id,
                trainer?.Id,
                trainer?.BioEn,
                trainer?.BioAr,
                user.MustChangePassword,
                user.PreferredLanguage);
        }

        private string? Url(string folder, string? fileName)
            => fileName is null ? null : _fileStorage.GetPublicUrl(folder, fileName);

        #endregion
    }
}
