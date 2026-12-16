using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.DTOs.Settings;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// Gym settings (admins only): identity and contact, marketing texts, opening hours and business rules.
    /// The website reads them from GET /api/public/gym.
    /// </summary>
    [Route("api/settings")]
    [Authorize(Policy = AppPolicies.AdminAccess)]
    [EvictsPublicCache]
    public sealed class SettingsController(IGymSettingsService gymSettingsService) : ApiControllerBase
    {
        /// <summary>Gets everything for the "Gym settings" page (including past special hours).</summary>
        [HttpGet("gym")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        public async Task<ActionResult<GymSettingsResponse>> GetGym(CancellationToken ct)
            => Ok(await gymSettingsService.GetAsync(publicView: false, ct));

        /// <summary>
        /// Replaces the gym's name, contact details, links, marketing texts (English / Arabic) and brand colour.
        /// Texts are trimmed and empty optional texts are saved as null. Links must be https; the colour is #RRGGBB.
        /// </summary>
        [HttpPut("gym")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<GymSettingsResponse>> UpdateGym(UpdateGymSettingsRequest request, CancellationToken ct)
        {
            var result = await gymSettingsService.UpdateAsync(request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>The self-service payment details (InstaPay, mobile wallets, bank transfer) and which methods are on.</summary>
        [HttpGet("payments")]
        [ProducesResponseType<PaymentSettingsDto>(StatusCodes.Status200OK)]
        public async Task<ActionResult<PaymentSettingsDto>> GetPayments(CancellationToken ct)
            => Ok(await gymSettingsService.GetPaymentSettingsAsync(ct));

        /// <summary>
        /// Replaces the self-service payment details members see: InstaPay address, mobile wallet numbers, bank details
        /// and notes (English / Arabic), each method with an on/off switch. A method needs its details to be switched on.
        /// </summary>
        [HttpPut("payments")]
        [ProducesResponseType<PaymentSettingsDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<PaymentSettingsDto>> UpdatePayments(PaymentSettingsDto request, CancellationToken ct)
        {
            var result = await gymSettingsService.UpdatePaymentSettingsAsync(request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// Replaces the opening hours: one row per day of the week (both times empty = closed) and the
        /// special-hours periods (e.g. Ramadan), which win over the regular hours on their dates.
        /// </summary>
        [HttpPut("hours")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<GymSettingsResponse>> UpdateHours(UpdateOpeningHoursRequest request, CancellationToken ct)
        {
            var result = await gymSettingsService.UpdateHoursAsync(request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// Replaces the business rules: session capacity and length, the booking cancellation deadline and the
        /// freeze limits. They apply at once to new requests (existing sessions and freezes are not changed).
        /// </summary>
        [HttpPut("rules")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<GymSettingsResponse>> UpdateRules(BusinessRulesDto request, CancellationToken ct)
        {
            var result = await gymSettingsService.UpdateRulesAsync(request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Uploads / replaces the gym's logo (JPG, PNG or WEBP, max 2 MB). Used on the website, the app and the emails.</summary>
        /// <remarks>The real type is checked from the file's bytes, not its name.</remarks>
        [HttpPut("logo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(3 * 1024 * 1024)]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<GymSettingsResponse>> SetLogo(IFormFile? file, CancellationToken ct)
        {
            if (file is null)
                return Problem(FileErrors.Empty);

            await using var stream = file.OpenReadStream();
            var result = await gymSettingsService.SetLogoAsync(stream, file.Length, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Removes the uploaded logo (the built-in logo is used again).</summary>
        [HttpDelete("logo")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        public async Task<ActionResult<GymSettingsResponse>> DeleteLogo(CancellationToken ct)
        {
            var result = await gymSettingsService.DeleteLogoAsync(ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Uploads / replaces the landing page hero image (JPG, PNG or WEBP, max 2 MB).</summary>
        /// <remarks>The real type is checked from the file's bytes, not its name.</remarks>
        [HttpPut("hero-image")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(3 * 1024 * 1024)]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<GymSettingsResponse>> SetHeroImage(IFormFile? file, CancellationToken ct)
        {
            if (file is null)
                return Problem(FileErrors.Empty);

            await using var stream = file.OpenReadStream();
            var result = await gymSettingsService.SetHeroImageAsync(stream, file.Length, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Removes the uploaded hero image (the built-in image is used again).</summary>
        [HttpDelete("hero-image")]
        [ProducesResponseType<GymSettingsResponse>(StatusCodes.Status200OK)]
        public async Task<ActionResult<GymSettingsResponse>> DeleteHeroImage(CancellationToken ct)
        {
            var result = await gymSettingsService.DeleteHeroImageAsync(ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }
    }
}
