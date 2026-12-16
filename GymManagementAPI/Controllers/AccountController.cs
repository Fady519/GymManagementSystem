using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.DTOs.Account;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// "My account" for every role (SuperAdmin, Admin, Trainer, Member): name, profile photo and, for trainers,
    /// the short public bio. The user always comes from the access token (no id in the URL).
    /// The password is changed with POST /api/auth/change-password.
    /// </summary>
    /// <remarks>No policy on purpose: the fallback policy requires a login, and these endpoints only touch the caller's own account.</remarks>
    [Route("api/account")]
    [EvictsPublicCache]
    public sealed class AccountController(IAccountService accountService) : ApiControllerBase
    {
        /// <summary>My profile (name, email, roles, photo, trainer bio).</summary>
        [HttpGet]
        [ProducesResponseType<AccountProfileResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<ActionResult<AccountProfileResponse>> Get(CancellationToken ct)
        {
            var result = await accountService.GetAsync(CurrentUserId, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// Updates my full name (also on my member / trainer profile) and, for trainers, my short public bio
        /// in English and Arabic. The email is the login and is changed by the gym.
        /// </summary>
        [HttpPut]
        [ProducesResponseType<AccountProfileResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<ActionResult<AccountProfileResponse>> Update(UpdateAccountProfileRequest request, CancellationToken ct)
        {
            var result = await accountService.UpdateAsync(CurrentUserId, request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Uploads / replaces my profile photo (JPG, PNG or WEBP, max 2 MB).</summary>
        /// <remarks>The real type is checked from the file's bytes, not its name.</remarks>
        [HttpPut("photo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(3 * 1024 * 1024)] // a bit more than 2 MB for the multipart overhead
        [ProducesResponseType<AccountProfileResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<ActionResult<AccountProfileResponse>> SetPhoto(IFormFile? photo, CancellationToken ct)
        {
            if (photo is null)
                return Problem(FileErrors.Empty);

            await using var stream = photo.OpenReadStream();
            var result = await accountService.SetPhotoAsync(CurrentUserId, stream, photo.Length, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Removes my profile photo.</summary>
        [HttpDelete("photo")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<IActionResult> DeletePhoto(CancellationToken ct)
        {
            var result = await accountService.DeletePhotoAsync(CurrentUserId, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }
    }
}
