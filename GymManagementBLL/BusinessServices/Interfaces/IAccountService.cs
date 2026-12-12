using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Account;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <summary>The signed-in user's own profile (name, photo, trainer bio), for every role. The user id comes from the token.</summary>
    public interface IAccountService
    {
        Task<Result<AccountProfileResponse>> GetAsync(int userId, CancellationToken ct = default);

        Task<Result<AccountProfileResponse>> UpdateAsync(int userId, UpdateAccountProfileRequest request, CancellationToken ct = default);

        /// <summary>Validates the image (size + real type from its bytes), saves it and deletes the old one.</summary>
        Task<Result<AccountProfileResponse>> SetPhotoAsync(int userId, Stream content, long length, CancellationToken ct = default);

        Task<Result> DeletePhotoAsync(int userId, CancellationToken ct = default);
    }
}
