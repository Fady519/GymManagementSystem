using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.Errors;
using GymManagementBLL.Options;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GymManagementAPI.Infrastructure.Payments
{
    /// <summary>"Payments:Gateway" settings.</summary>
    public sealed class PaymentGatewayOptions
    {
        public const string SectionName = "Payments:Gateway";

        /// <summary>None (default: online payment off), Fake (demo / local) or Paymob.</summary>
        public string Provider { get; set; } = "None";

        /// <summary>Production refuses the Fake provider unless this is true (public demo only).</summary>
        public bool AllowFakeInProduction { get; set; }
    }

    /// <summary>No gateway configured: "Pay online" is hidden and the endpoints answer "not available".</summary>
    public sealed class DisabledPaymentGateway : IPaymentGateway
    {
        public string Name => "None";
        public bool IsEnabled => false;

        public Task<Result<GatewayCheckout>> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default)
            => Task.FromResult<Result<GatewayCheckout>>(PaymentRequestErrors.OnlineNotAvailable);

        public GatewayPaymentEvent? VerifyCallback(GatewayCallback callback) => null;
    }

    /// <summary>
    /// A pretend gateway for demos and local development: the "checkout page" is our own sandbox page
    /// (/me/pay/sandbox) with "Pay" and "Fail" buttons. The result goes through exactly the same webhook code
    /// as a real provider: a JSON body signed with HMAC-SHA256, verified, then processed idempotently.
    /// No money moves, so Production refuses it (see ProductionSafetyChecks) unless explicitly allowed.
    /// </summary>
    public sealed class FakePaymentGateway(IOptions<EmailOptions> email) : IPaymentGateway
    {
        public const string SignatureHeader = "X-Fake-Signature";

        /// <summary>A new random secret per process: only this API instance can sign fake results.</summary>
        private static readonly byte[] Secret = RandomNumberGenerator.GetBytes(32);

        public string Name => "Fake";
        public bool IsEnabled => true;

        public Task<Result<GatewayCheckout>> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default)
        {
            var site = email.Value.FrontendBaseUrl.TrimEnd('/');
            var locale = request.Language == "ar" ? "/ar" : "/en";
            var url = $"{site}{locale}/me/pay/sandbox?ref={Uri.EscapeDataString(request.Reference)}";
            return Task.FromResult<Result<GatewayCheckout>>(new GatewayCheckout(url));
        }

        /// <summary>What the sandbox page's buttons send (built on the server, never by the browser).</summary>
        public static GatewayCallback Simulate(string reference, string transactionId, bool success, long amountCents, string currency)
        {
            var body = JsonSerializer.Serialize(new FakeBody(reference, transactionId, success, amountCents, currency));
            return new GatewayCallback(body, new Dictionary<string, string>(),
                new Dictionary<string, string> { [SignatureHeader] = Sign(body) });
        }

        public GatewayPaymentEvent? VerifyCallback(GatewayCallback callback)
        {
            if (!callback.Headers.TryGetValue(SignatureHeader, out var signature) ||
                !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(callback.Body)), Encoding.ASCII.GetBytes(signature)))
                return null;

            try
            {
                var body = JsonSerializer.Deserialize<FakeBody>(callback.Body);
                return body is null ? null : new GatewayPaymentEvent(body.Reference, body.TransactionId, body.Success, body.AmountCents, body.Currency);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Sign(string body) => Convert.ToHexString(HMACSHA256.HashData(Secret, Encoding.UTF8.GetBytes(body)));

        private sealed record FakeBody(string Reference, string TransactionId, bool Success, long AmountCents, string Currency);
    }
}
