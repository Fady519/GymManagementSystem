using GymManagementBLL.Common;

namespace GymManagementBLL.Abstractions
{
    /// <summary>What we ask the gateway for: one payment of an exact amount, identified by our own reference.</summary>
    /// <param name="Reference">Our unique random reference; the gateway sends it back in the webhook.</param>
    /// <param name="AmountCents">Computed by the server from the plan price (piasters for EGP). Never sent by the browser.</param>
    /// <param name="Language">"en" or "ar": the language of the checkout page when the gateway supports it.</param>
    public sealed record GatewayCheckoutRequest(
        string Reference,
        long AmountCents,
        string Currency,
        string Description,
        string CustomerName,
        string? CustomerEmail,
        string CustomerPhone,
        string Language);

    /// <param name="CheckoutUrl">The page the member is sent to (the gateway's hosted page, or our sandbox page).</param>
    public sealed record GatewayCheckout(string CheckoutUrl);

    /// <summary>The raw webhook request, exactly as received (the signature is computed over it).</summary>
    public sealed record GatewayCallback(
        string Body,
        IReadOnlyDictionary<string, string> Query,
        IReadOnlyDictionary<string, string> Headers);

    /// <summary>A verified payment result from the gateway.</summary>
    public sealed record GatewayPaymentEvent(string Reference, string TransactionId, bool Success, long AmountCents, string Currency);

    /// <summary>
    /// An online payment provider (Paymob, or the Fake one for demos). The rest of the app only knows this interface:
    /// switching providers is a configuration change ("Payments:Gateway:Provider").
    /// </summary>
    public interface IPaymentGateway
    {
        /// <summary>"None", "Fake", "Paymob"...</summary>
        string Name { get; }

        /// <summary>False when no provider is configured: members don't see "Pay online".</summary>
        bool IsEnabled { get; }

        Task<Result<GatewayCheckout>> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default);

        /// <summary>
        /// Checks the webhook's signature (HMAC) and reads the result. Returns null when the signature is wrong
        /// or the body can't be read: such a request must be ignored.
        /// </summary>
        GatewayPaymentEvent? VerifyCallback(GatewayCallback callback);
    }
}
