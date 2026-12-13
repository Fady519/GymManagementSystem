using GymManagementAPI.Infrastructure;
using GymManagementAPI.Infrastructure.Payments;
using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagementAPI.Controllers
{
    /// <summary>The online payment gateway's webhook, and the Fake provider's sandbox (demos / local development).</summary>
    [Route("api/payments/gateway")]
    public sealed class PaymentGatewayController(IPaymentGateway gateway, IPaymentRequestService paymentRequests,
        ILogger<PaymentGatewayController> logger) : ApiControllerBase
    {
        /// <summary>
        /// Called by the gateway after each transaction. The signature (HMAC) is checked first: an unsigned or
        /// tampered call is ignored (400). Processing is idempotent and compares the paid amount with the plan price
        /// the server asked for; only then is the membership created.
        /// </summary>
        [HttpPost("webhook")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.RefreshRateLimit)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<IActionResult> Webhook(CancellationToken ct)
        {
            if (!gateway.IsEnabled)
                return NotFound();

            using var reader = new StreamReader(Request.Body);
            var body = await reader.ReadToEndAsync(ct);
            var callback = new GatewayCallback(
                body,
                Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString()),
                Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase));

            var paymentEvent = gateway.VerifyCallback(callback);
            if (paymentEvent is null)
            {
                logger.LogWarning("Rejected a gateway webhook with a missing or invalid signature");
                return Problem(new GymManagementBLL.Common.Error("Payment.InvalidSignature", "Invalid signature.",
                    GymManagementBLL.Common.ErrorType.Validation));
            }

            // Always 200 for a valid signature (even "unknown reference"), so the gateway doesn't retry forever.
            await paymentRequests.HandleGatewayEventAsync(paymentEvent, ct);
            return Ok();
        }

        /// <summary>
        /// Fake provider only: the sandbox page's "Pay" / "Fail" buttons. The result is signed on the server and goes
        /// through the same verification and processing as a real webhook. Only for the member's own request.
        /// </summary>
        [HttpPost("fake/complete")]
        [Authorize(Policy = AppPolicies.MemberAccess)]
        [ProducesResponseType<PaymentRequestResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<PaymentRequestResponse>> CompleteFake(FakeGatewayPaymentRequest request, CancellationToken ct)
        {
            if (gateway is not FakePaymentGateway)
                return NotFound();
            if (CurrentUser.MemberId is not int memberId)
                return Problem(AuthErrors.NotAMember);

            var mine = await paymentRequests.GetMineByReferenceAsync(memberId, request.Reference, ct);
            if (mine.IsFailure)
                return Problem(mine.Error);

            var callback = FakePaymentGateway.Simulate(request.Reference, "FAKE-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                request.Success, PaymentRequestService.ToCents(mine.Value.Amount), PaymentRequestService.Currency);

            var paymentEvent = gateway.VerifyCallback(callback);
            if (paymentEvent is not null)
                await paymentRequests.HandleGatewayEventAsync(paymentEvent, ct);

            var updated = await paymentRequests.GetMineByIdAsync(memberId, mine.Value.Id, ct);
            return updated.IsSuccess ? Ok(updated.Value) : Problem(updated.Error);
        }
    }
}
