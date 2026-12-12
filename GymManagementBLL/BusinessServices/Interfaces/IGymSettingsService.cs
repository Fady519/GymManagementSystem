using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Settings;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <summary>The gym's details (one row) and opening hours: read by the public website, edited by admins.</summary>
    public interface IGymSettingsService
    {
        /// <param name="publicView">true = the website's copy (special hours that already ended are left out).</param>
        /// <param name="ct">Cancellation token.</param>
        Task<GymSettingsResponse> GetAsync(bool publicView = false, CancellationToken ct = default);

        /// <summary>The business rules (from the in-memory cache).</summary>
        Task<BusinessRulesDto> GetRulesAsync(CancellationToken ct = default);

        Task<Result<GymSettingsResponse>> UpdateAsync(UpdateGymSettingsRequest request, CancellationToken ct = default);
        Task<Result<GymSettingsResponse>> UpdateHoursAsync(UpdateOpeningHoursRequest request, CancellationToken ct = default);
        Task<Result<GymSettingsResponse>> UpdateRulesAsync(BusinessRulesDto request, CancellationToken ct = default);
    }
}
