using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.DTOs.Settings;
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
    }
}
