using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.PaymentRequests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// The staff inbox of self-service payment requests: check the transfer (reference + screenshot), then approve
    /// (membership + payment are created in one transaction, the member is emailed) or reject with a reason.
    /// </summary>
    [Route("api/payment-requests")]
    [Authorize(Policy = AppPolicies.AdminAccess)]
    public sealed class PaymentRequestsController(IPaymentRequestService paymentRequests) : ApiControllerBase
    {
        /// <summary>Requests, newest first, filtered by status and member name / phone / reference.</summary>
        [HttpGet]
        [ProducesResponseType<PagedResult<PaymentRequestResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<PagedResult<PaymentRequestResponse>>> GetAll([FromQuery] PaymentRequestQuery query, CancellationToken ct)
            => Ok(await paymentRequests.GetAllAsync(query, ct));

        /// <summary>How many requests wait for review (sidebar badge) or for an online payment.</summary>
        [HttpGet("counts")]
        [ProducesResponseType<PaymentRequestCountsResponse>(StatusCodes.Status200OK)]
        public async Task<ActionResult<PaymentRequestCountsResponse>> GetCounts(CancellationToken ct)
            => Ok(await paymentRequests.GetCountsAsync(ct));

        [HttpGet("{id:int}")]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> GetById(int id, CancellationToken ct)
        {
            var result = await paymentRequests.GetByIdAsync(id, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>The screenshot the member sent (private file, streamed only to staff and its owner).</summary>
        [HttpGet("{id:int}/proof")]
        [ProducesResponseType<FileResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<IActionResult> GetProof(int id, CancellationToken ct)
        {
            var result = await paymentRequests.GetProofAsync(id, memberId: null, ct);
            if (result.IsFailure)
                return Problem(result.Error);

            Response.Headers.CacheControl = "private, no-store";
            return File(result.Value.Content, result.Value.ContentType);
        }

        /// <summary>
        /// Approves: creates the membership (starting now) and the payment with the method and reference, in one transaction.
        /// Approving twice (or at the same time) is refused with 409, and so is a member who meanwhile has a running
        /// membership (one membership at a time).
        /// </summary>
        [HttpPost("{id:int}/approve")]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> Approve(int id, ApprovePaymentRequestRequest request, CancellationToken ct)
        {
            var result = await paymentRequests.ApproveAsync(id, request, CurrentUserId, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Rejects with a reason (emailed to the member). Nothing is created.</summary>
        [HttpPost("{id:int}/reject")]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> Reject(int id, RejectPaymentRequestRequest request, CancellationToken ct)
        {
            var result = await paymentRequests.RejectAsync(id, request, CurrentUserId, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }
    }
}
