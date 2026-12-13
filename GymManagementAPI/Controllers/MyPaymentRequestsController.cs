using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// Self-service payments for the logged-in member: pay by InstaPay / mobile wallet / bank transfer and send the
    /// reference (+ a screenshot), or pay online. The member id always comes from the token, never from the URL.
    /// </summary>
    [Route("api/me")]
    [Authorize(Policy = AppPolicies.MemberAccess)]
    public sealed class MyPaymentRequestsController(IPaymentRequestService paymentRequests) : ApiControllerBase
    {
        /// <summary>The plans, the enabled payment methods with the gym's details, and my open request (if any).</summary>
        [HttpGet("payment-options")]
        [ProducesResponseType<PaymentOptionsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        public async Task<ActionResult<PaymentOptionsResponse>> GetOptions(CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var result = await paymentRequests.GetOptionsAsync(memberId, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>My payment requests, newest first (last 50).</summary>
        [HttpGet("payment-requests")]
        [ProducesResponseType<IReadOnlyList<PaymentRequestResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        public async Task<ActionResult<IReadOnlyList<PaymentRequestResponse>>> GetMine(CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            return Ok(await paymentRequests.GetMineAsync(memberId, ct));
        }

        /// <summary>One of my payment requests (someone else's answers 404).</summary>
        [HttpGet("payment-requests/{id:int}")]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> GetMineById(int id, CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var result = await paymentRequests.GetMineByIdAsync(memberId, id, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>
        /// "I transferred the money": InstaPay, mobile wallet or bank transfer, with the transfer number and an
        /// optional screenshot (JPG, PNG or WEBP, max 5 MB; checked and stripped of metadata, never public).
        /// The amount is the plan's price, decided by the server. Staff review it in the payment requests inbox.
        /// </summary>
        [HttpPost("payment-requests")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> Create([FromForm] CreatePaymentRequestRequest request,
            IFormFile? proof, CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            await using var stream = proof?.OpenReadStream();
            var result = await paymentRequests.CreateAsync(memberId, request, stream, proof?.Length ?? 0, ct);
            return result.IsSuccess
                ? Created($"/api/me/payment-requests/{result.Value.Id}", result.Value)
                : Problem(result.Error);
        }

        /// <summary>
        /// Starts an online payment (card / wallet through the gateway) and returns the checkout page URL.
        /// The membership is created only when the gateway's signed webhook confirms the payment.
        /// </summary>
        [HttpPost("payment-requests/online")]
        [ProducesResponseType<OnlineCheckoutResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<OnlineCheckoutResponse>> StartOnline(StartOnlinePaymentRequest request,
            [FromQuery] string? lang, CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var result = await paymentRequests.StartOnlineAsync(memberId, request, lang == "ar" ? "ar" : "en", ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Withdraws my request before it is reviewed.</summary>
        [HttpPost("payment-requests/{id:int}/cancel")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<IActionResult> Cancel(int id, CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var result = await paymentRequests.CancelMineAsync(memberId, id, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }

        /// <summary>The screenshot I sent with my request.</summary>
        [HttpGet("payment-requests/{id:int}/proof")]
        [ProducesResponseType<FileResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<IActionResult> GetProof(int id, CancellationToken ct)
        {
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var result = await paymentRequests.GetProofAsync(id, memberId, ct);
            return result.IsSuccess ? PrivateImage(result.Value) : Problem(result.Error);
        }

        /// <summary>A private image: never cached by browsers or proxies.</summary>
        internal FileStreamResult PrivateImage((Stream Content, string ContentType) file)
        {
            Response.Headers.CacheControl = "private, no-store";
            return File(file.Content, file.ContentType);
        }
    }
}
