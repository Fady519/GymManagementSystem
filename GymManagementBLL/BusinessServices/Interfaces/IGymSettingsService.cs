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

        /// <summary>Uploads / replaces the logo (JPG, PNG or WEBP, max 2 MB).</summary>
        Task<Result<GymSettingsResponse>> SetLogoAsync(Stream content, long length, CancellationToken ct = default);
        Task<Result<GymSettingsResponse>> DeleteLogoAsync(CancellationToken ct = default);

        /// <summary>Uploads / replaces the landing page hero image (JPG, PNG or WEBP, max 2 MB).</summary>
        Task<Result<GymSettingsResponse>> SetHeroImageAsync(Stream content, long length, CancellationToken ct = default);
        Task<Result<GymSettingsResponse>> DeleteHeroImageAsync(CancellationToken ct = default);

        /// <summary>The self-service payment instructions (InstaPay, wallets, bank) and which methods are on.</summary>
        Task<PaymentSettingsDto> GetPaymentSettingsAsync(CancellationToken ct = default);

        Task<Result<PaymentSettingsDto>> UpdatePaymentSettingsAsync(PaymentSettingsDto request, CancellationToken ct = default);
    }
}
