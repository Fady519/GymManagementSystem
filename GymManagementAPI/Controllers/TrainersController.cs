using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Trainers;
using GymManagementBLL.DTOs.Users;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>Gym trainers (admins only).</summary>
    [Route("api/trainers")]
    [Authorize(Policy = AppPolicies.AdminAccess)]
    [EvictsPublicCache]
    public sealed class TrainersController(ITrainerService trainerService) : ApiControllerBase
    {
        /// <summary>Lists trainers by name. Search by name/email/phone and filter by category.</summary>
        [HttpGet]
        [ProducesResponseType<PagedResult<TrainerResponse>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<PagedResult<TrainerResponse>>> GetAll([FromQuery] TrainerQuery query, CancellationToken ct)
            => Ok(await trainerService.GetAllAsync(query, ct));

        /// <summary>Gets one trainer.</summary>
        [HttpGet("{id:int}")]
        [ProducesResponseType<TrainerResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<TrainerResponse>> GetById(int id, CancellationToken ct)
        {
            var result = await trainerService.GetByIdAsync(id, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// Creates a trainer and their login account, and emails them an invite to choose their password.
        /// inviteSent = false means the email couldn't be sent: inviteLink then holds the one-time link to share.
        /// With temporaryPassword set, no email is sent: the trainer signs in with it and must change it at once.
        /// </summary>
        [HttpPost]
        [ProducesResponseType<TrainerWithAccountResponse>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<TrainerWithAccountResponse>> Create(SaveTrainerRequest request, CancellationToken ct)
        {
            var result = await trainerService.CreateAsync(request, ct);

            return result.IsSuccess
                ? CreatedAtAction(nameof(GetById), new { id = result.Value.Trainer.Id }, result.Value)
                : Problem(result.Error);
        }

        /// <summary>Updates a trainer. If they have an account, its email/name are updated too.</summary>
        [HttpPut("{id:int}")]
        [ProducesResponseType<TrainerResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<TrainerResponse>> Update(int id, SaveTrainerRequest request, CancellationToken ct)
        {
            var result = await trainerService.UpdateAsync(id, request, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Soft-deletes a trainer and disables their account. Blocked (409) while they have upcoming sessions.</summary>
        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var result = await trainerService.DeleteAsync(id, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }

        /// <summary>
        /// Gives an existing trainer a login account and emails the invite.
        /// Call it again to resend the invite while it's still pending (409 once the password is set).
        /// </summary>
        [HttpPost("{id:int}/account")]
        [ProducesResponseType<TrainerWithAccountResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<TrainerWithAccountResponse>> CreateAccount(int id, CancellationToken ct)
        {
            var result = await trainerService.CreateAccountAsync(id, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// Sets a temporary password for the trainer's account (created now if missing): no email needed.
        /// The trainer must choose their own password at the next login. Also works to reset a forgotten password.
        /// </summary>
        [HttpPost("{id:int}/account/temporary-password")]
        [ProducesResponseType<TrainerWithAccountResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<TrainerWithAccountResponse>> SetTemporaryPassword(int id, TemporaryPasswordRequest request, CancellationToken ct)
        {
            var result = await trainerService.SetTemporaryPasswordAsync(id, request.Password, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Uploads / replaces the trainer's photo (JPG, PNG or WEBP, max 2 MB). It is shown on the website's coach cards.</summary>
        /// <remarks>The real type is checked from the file's bytes, not its name.</remarks>
        [HttpPut("{id:int}/photo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(3 * 1024 * 1024)] // a bit more than 2 MB for the multipart overhead
        [ProducesResponseType<TrainerResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<TrainerResponse>> SetPhoto(int id, IFormFile? photo, CancellationToken ct)
        {
            if (photo is null)
                return Problem(FileErrors.Empty);

            await using var stream = photo.OpenReadStream();
            var result = await trainerService.SetPhotoAsync(id, stream, photo.Length, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Removes the trainer's photo (the website shows their initials again).</summary>
        [HttpDelete("{id:int}/photo")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<IActionResult> DeletePhoto(int id, CancellationToken ct)
        {
            var result = await trainerService.DeletePhotoAsync(id, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }
    }
}
