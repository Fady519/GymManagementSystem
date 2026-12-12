using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Trainers;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    public interface ITrainerService
    {
        Task<PagedResult<TrainerResponse>> GetAllAsync(TrainerQuery query, CancellationToken ct = default);
        Task<Result<TrainerResponse>> GetByIdAsync(int id, CancellationToken ct = default);

        /// <summary>
        /// Creates the trainer AND their login account, then emails them an invite to choose a password
        /// (or sets the optional temporary password instead, without any email).
        /// </summary>
        Task<Result<TrainerWithAccountResponse>> CreateAsync(SaveTrainerRequest request, CancellationToken ct = default);

        Task<Result<TrainerResponse>> UpdateAsync(int id, SaveTrainerRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(int id, CancellationToken ct = default);

        /// <summary>
        /// For trainers added before accounts existed: creates the account and sends the invite.
        /// If the account exists but the invite is still pending, it just resends the email.
        /// </summary>
        Task<Result<TrainerWithAccountResponse>> CreateAccountAsync(int id, CancellationToken ct = default);

        /// <summary>Sets a temporary password (creating the account if needed); the trainer must change it at the first login.</summary>
        Task<Result<TrainerWithAccountResponse>> SetTemporaryPasswordAsync(int id, string password, CancellationToken ct = default);

        /// <summary>Validates the image (size + real type from its bytes), saves it and deletes the old one.</summary>
        Task<Result<TrainerResponse>> SetPhotoAsync(int id, Stream content, long length, CancellationToken ct = default);

        Task<Result> DeletePhotoAsync(int id, CancellationToken ct = default);
    }
}
