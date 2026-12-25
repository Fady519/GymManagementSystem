using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Trainers;
using GymManagementBLL.Errors;
using GymManagementBLL.Mapping;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class TrainerService : ITrainerService
    {
        /// <summary>Sub-folder of the uploads folder where trainer photos are stored.</summary>
        public const string PhotoFolder = "trainers";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IUserService _userService;
        private readonly IFileStorage _fileStorage;
        private readonly IClock _clock;
        private readonly IAuditTrail _audit;

        public TrainerService(IUnitOfWork unitOfWork, IUserService userService, IFileStorage fileStorage, IClock clock, IAuditTrail audit)
        {
            _audit = audit;
            _unitOfWork = unitOfWork;
            _userService = userService;
            _fileStorage = fileStorage;
            _clock = clock;
        }

        public async Task<PagedResult<TrainerResponse>> GetAllAsync(TrainerQuery query, CancellationToken ct = default)
        {
            var trainers = _unitOfWork.GetRepository<Trainer>().Query();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                trainers = trainers.Where(t => t.Name.Contains(term) || t.Email!.Contains(term) || t.Phone.Contains(term));
            }

            if (query.CategoryId is not null)
                trainers = trainers.Where(t => t.CategoryId == query.CategoryId);

            // Select runs in SQL (JOIN to Categories); only the needed columns are read.
            var page = await trainers
                .OrderBy(t => t.Name).ThenBy(t => t.Id) // Id: two trainers with the same name keep a stable page order
                .Select(t => new TrainerResponse(
                    t.Id, t.Name, t.Email!, t.Phone, t.DateOfBirth!.Value, t.Gender!.Value,
                    t.Address == null ? null : new DTOs.Common.AddressDto(t.Address.BuildingNumber, t.Address.Street, t.Address.City),
                    t.CategoryId, t.Category.Name, t.Category.NameAr,
                    t.Photo, // file name; turned into a URL below
                    t.BioEn, t.BioAr,
                    t.UserId != null, t.CreatedAt, t.UpdatedAt))
                .ToPagedResultAsync(query.Page, query.PageSize, ct);

            var userIds = await trainers.Where(t => t.UserId != null).Select(t => new { t.Id, UserId = t.UserId!.Value }).ToListAsync(ct);
            var activated = await _userService.GetActivatedAsync(userIds.Select(u => u.UserId), ct);
            var activatedTrainers = userIds.Where(u => activated.Contains(u.UserId)).Select(u => u.Id).ToHashSet();

            var items = page.Items.Select(i => i with
            {
                PhotoUrl = PhotoUrl(i.PhotoUrl),
                AccountActivated = activatedTrainers.Contains(i.Id),
            }).ToList();
            return page with { Items = items };
        }

        public async Task<Result<TrainerResponse>> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var trainer = await LoadAsync(id, ct);
            if (trainer is null)
                return TrainerErrors.NotFound(id);

            var activated = trainer.UserId is int userId && (await _userService.GetActivatedAsync([userId], ct)).Contains(userId);
            return ToResponse(trainer) with { AccountActivated = activated };
        }

        public async Task<Result<TrainerWithAccountResponse>> CreateAsync(SaveTrainerRequest request, CancellationToken ct = default)
        {
            var email = NormalizeEmail(request.Email);
            var phone = request.Phone.Trim();

            var check = await CheckUniqueAndCategoryAsync(null, email, phone, request.CategoryId, ct);
            if (check.IsFailure)
                return check.Error;

            // Trainer row + login account must be saved together (all or nothing).
            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            var account = await _userService.CreateAccountAsync(email, request.Name, AppRoles.Trainer, ct);
            if (account.IsFailure)
                return account.Error == UserErrors.EmailTaken ? TrainerErrors.EmailTaken : account.Error;

            var trainer = new Trainer
            {
                Name = request.Name.Trim(),
                Email = email,
                Phone = phone,
                DateOfBirth = request.DateOfBirth,
                Gender = request.Gender,
                CategoryId = request.CategoryId,
                Address = request.Address.ToEntity(),
                BioEn = Clean(request.BioEn),
                BioAr = Clean(request.BioAr),
                UserId = account.Value,
            };

            _unitOfWork.GetRepository<Trainer>().Add(trainer);
            await _unitOfWork.SaveChangesAsync(ct);

            // Optional temporary password instead of the invite email (works without a mail server).
            var useTemporaryPassword = !string.IsNullOrWhiteSpace(request.TemporaryPassword);
            if (useTemporaryPassword)
            {
                var set = await _userService.SetTemporaryPasswordAsync(account.Value, request.TemporaryPassword!, ct);
                if (set.IsFailure)
                    return set.Error;
            }

            await transaction.CommitAsync(ct);

            if (useTemporaryPassword)
                return new TrainerWithAccountResponse(ToResponse((await LoadAsync(trainer.Id, ct))!), InviteSent: false, InviteLink: null);

            // After the commit: a failed email never undoes the trainer (the admin gets the link to share instead).
            var invite = await _userService.SendInviteAsync(account.Value, ct);

            var created = (await LoadAsync(trainer.Id, ct))!;
            return new TrainerWithAccountResponse(ToResponse(created),
                invite.IsSuccess && invite.Value.Sent, invite.IsSuccess ? invite.Value.Link : null);
        }

        public async Task<Result<TrainerResponse>> UpdateAsync(int id, SaveTrainerRequest request, CancellationToken ct = default)
        {
            var trainer = await _unitOfWork.GetRepository<Trainer>().GetByIdAsync(id, ct);
            if (trainer is null)
                return TrainerErrors.NotFound(id);

            var email = NormalizeEmail(request.Email);
            var phone = request.Phone.Trim();

            var check = await CheckUniqueAndCategoryAsync(id, email, phone, request.CategoryId, ct);
            if (check.IsFailure)
                return check.Error;

            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            // Keep the login account (email = username) in sync with the profile.
            if (trainer.UserId is not null)
            {
                var synced = await _userService.UpdateAccountProfileAsync(trainer.UserId.Value, email, request.Name, ct);
                if (synced.IsFailure)
                    return synced.Error == UserErrors.EmailTaken ? TrainerErrors.EmailTaken : synced.Error;
            }

            trainer.Name = request.Name.Trim();
            trainer.Email = email;
            trainer.Phone = phone;
            trainer.DateOfBirth = request.DateOfBirth;
            trainer.Gender = request.Gender;
            trainer.CategoryId = request.CategoryId;
            trainer.Address = request.Address.ToEntity();
            trainer.BioEn = Clean(request.BioEn);
            trainer.BioAr = Clean(request.BioAr);

            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return ToResponse((await LoadAsync(id, ct))!);
        }

        public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
        {
            var repo = _unitOfWork.GetRepository<Trainer>();
            var trainer = await repo.GetByIdAsync(id, ct);

            if (trainer is null)
                return TrainerErrors.NotFound(id);

            var now = _clock.UtcNow;
            if (await _unitOfWork.GetRepository<Session>()
                    .AnyAsync(s => s.TrainerId == id && s.Status == SessionStatus.Scheduled && s.StartDate > now, ct))
                return TrainerErrors.HasUpcomingSessions;

            // Soft delete (past sessions keep their trainer), and the trainer can't log in anymore.
            repo.Remove(trainer);
            _audit.Record(new AuditEntry(AuditActions.TrainerDeleted, AuditEntities.Trainer, trainer.Id.ToString(),
                $"Trainer {trainer.Name} ({trainer.Email}) deleted",
                [AuditDiff.Field(nameof(Trainer.IsDeleted), false, true), AuditDiff.Field(nameof(Trainer.Name), trainer.Name, null),
                 AuditDiff.Field(nameof(Trainer.Email), trainer.Email, null), AuditDiff.Field(nameof(Trainer.Phone), trainer.Phone, null)]));
            await _unitOfWork.SaveChangesAsync(ct);

            if (trainer.UserId is not null)
                await _userService.DeactivateAccountAsync(trainer.UserId.Value, ct);

            return Result.Success();
        }

        public async Task<Result<TrainerWithAccountResponse>> CreateAccountAsync(int id, CancellationToken ct = default)
        {
            var account = await EnsureAccountAsync(id, ct);
            if (account.IsFailure)
                return account.Error;

            var invite = await _userService.SendInviteAsync(account.Value, ct);
            if (invite.IsFailure)
                return invite.Error == UserErrors.AlreadyActivated ? TrainerErrors.AlreadyHasAccount : invite.Error;

            var updated = (await LoadAsync(id, ct))!;
            return new TrainerWithAccountResponse(ToResponse(updated), invite.Value.Sent, invite.Value.Link);
        }

        public async Task<Result<TrainerWithAccountResponse>> SetTemporaryPasswordAsync(int id, string password, CancellationToken ct = default)
        {
            var account = await EnsureAccountAsync(id, ct);
            if (account.IsFailure)
                return account.Error;

            var set = await _userService.SetTemporaryPasswordAsync(account.Value, password, ct);
            if (set.IsFailure)
                return set.Error;

            var updated = (await LoadAsync(id, ct))!;
            return new TrainerWithAccountResponse(ToResponse(updated), InviteSent: false, InviteLink: null);
        }

        public async Task<Result<TrainerResponse>> SetPhotoAsync(int id, Stream content, long length, CancellationToken ct = default)
        {
            var trainer = await _unitOfWork.GetRepository<Trainer>().GetByIdAsync(id, ct);
            if (trainer is null)
                return TrainerErrors.NotFound(id);

            var saved = await PhotoUpload.SaveAsync(_fileStorage, content, length, PhotoFolder, ct);
            if (saved.IsFailure)
                return saved.Error;

            var oldPhoto = trainer.Photo;
            trainer.Photo = saved.Value;
            await _unitOfWork.SaveChangesAsync(ct);

            // Delete the old file only after the database points to the new one.
            if (oldPhoto is not null)
                await _fileStorage.DeleteAsync(PhotoFolder, oldPhoto, ct);

            return ToResponse((await LoadAsync(id, ct))!);
        }

        public async Task<Result> DeletePhotoAsync(int id, CancellationToken ct = default)
        {
            var trainer = await _unitOfWork.GetRepository<Trainer>().GetByIdAsync(id, ct);
            if (trainer is null)
                return TrainerErrors.NotFound(id);

            if (trainer.Photo is not null)
            {
                var oldPhoto = trainer.Photo;
                trainer.Photo = null;
                await _unitOfWork.SaveChangesAsync(ct);
                await _fileStorage.DeleteAsync(PhotoFolder, oldPhoto, ct);
            }

            return Result.Success();
        }

        #region Helper Methods

        private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private string? PhotoUrl(string? fileName)
            => fileName is null ? null : _fileStorage.GetPublicUrl(PhotoFolder, fileName);

        private TrainerResponse ToResponse(Trainer trainer) => trainer.ToResponse(PhotoUrl(trainer.Photo));

        /// <summary>The trainer's account id; creates the account (no password yet) for trainers added before accounts existed.</summary>
        private async Task<Result<int>> EnsureAccountAsync(int id, CancellationToken ct)
        {
            var trainer = await _unitOfWork.GetRepository<Trainer>().GetByIdAsync(id, ct);
            if (trainer is null)
                return TrainerErrors.NotFound(id);

            if (trainer.UserId is not null)
                return trainer.UserId.Value;

            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            var account = await _userService.CreateAccountAsync(trainer.Email!, trainer.Name, AppRoles.Trainer, ct);
            if (account.IsFailure)
                return account.Error == UserErrors.EmailTaken ? TrainerErrors.EmailTaken : account.Error;

            trainer.UserId = account.Value;
            await _unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return account.Value;
        }

        /// <summary>Trainer + its category, read-only.</summary>
        private Task<Trainer?> LoadAsync(int id, CancellationToken ct)
            => _unitOfWork.GetRepository<Trainer>().Query()
                .Include(t => t.Category)
                .FirstOrDefaultAsync(t => t.Id == id, ct);

        /// <param name="trainerId">null when creating; the trainer's own id when updating (so it doesn't conflict with itself).</param>
        private async Task<Result> CheckUniqueAndCategoryAsync(int? trainerId, string email, string phone, int categoryId, CancellationToken ct)
        {
            var trainers = _unitOfWork.GetRepository<Trainer>();

            if (await trainers.AnyAsync(t => t.Id != trainerId && t.Email == email, ct))
                return TrainerErrors.EmailTaken;

            if (await trainers.AnyAsync(t => t.Id != trainerId && t.Phone == phone, ct))
                return TrainerErrors.PhoneTaken;

            if (!await _unitOfWork.GetRepository<Category>().AnyAsync(c => c.Id == categoryId, ct))
                return TrainerErrors.CategoryNotFound(categoryId);

            return Result.Success();
        }

        #endregion
    }
}
