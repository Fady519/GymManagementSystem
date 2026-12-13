using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.Errors;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GymManagementAPI.Infrastructure.Payments
{
    /// <summary>"Payments:Paymob" settings (the keys come from the Paymob dashboard; set them as environment variables).</summary>
    public sealed class PaymobOptions
    {
        public const string SectionName = "Payments:Paymob";

        public string BaseUrl { get; set; } = "https://accept.paymob.com";

        /// <summary>Secret key (Dashboard > Settings > Account info). Server-side only.</summary>
        public string? SecretKey { get; set; }

        /// <summary>Public key, used in the checkout page URL.</summary>
        public string? PublicKey { get; set; }

        /// <summary>HMAC secret used to sign the transaction callbacks (webhooks).</summary>
        public string? HmacSecret { get; set; }

        /// <summary>Payment integration ids to offer (e.g. one for cards, one for mobile wallets).</summary>
        public int[] IntegrationIds { get; set; } = [];

        /// <summary>Public URL of POST /api/payments/gateway/webhook (Paymob calls it after each transaction).</summary>
        public string? NotificationUrl { get; set; }

        /// <summary>Where Paymob sends the member after paying, e.g. https://gym.example/me/pay/result.</summary>
        public string? RedirectionUrl { get; set; }
    }

    /// <summary>
    /// Paymob (Accept) "Intention" API: cards and mobile wallets, the most common gateway in Egypt.
    /// This is a ready skeleton, off by default and not tested against live keys:
    /// - CreateCheckout creates a payment intention for an exact amount (from the server) and returns the
    ///   unified checkout URL;
    /// - VerifyCallback checks the "transaction processed" callback HMAC (SHA-512 over the documented fields,
    ///   in order) before anything is trusted.
    /// To enable: Payments__Gateway__Provider=Paymob plus the Payments__Paymob__* keys (see SECURITY.md).
    /// </summary>
    public sealed class PaymobPaymentGateway(HttpClient http, IOptions<PaymobOptions> options, ILogger<PaymobPaymentGateway> logger)
        : IPaymentGateway
    {
        /// <summary>The fields of the transaction object that Paymob signs, in this exact order.</summary>
        internal static readonly string[] HmacFields =
        [
            "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction", "id", "integration_id",
            "is_3d_secure", "is_auth", "is_capture", "is_refunded", "is_standalone_payment", "is_voided", "order.id", "owner",
            "pending", "source_data.pan", "source_data.sub_type", "source_data.type", "success",
        ];

        private PaymobOptions Options => options.Value;

        public string Name => "Paymob";

        public bool IsEnabled => !string.IsNullOrWhiteSpace(Options.SecretKey) && !string.IsNullOrWhiteSpace(Options.PublicKey)
                                 && !string.IsNullOrWhiteSpace(Options.HmacSecret) && Options.IntegrationIds.Length > 0;

        public async Task<Result<GatewayCheckout>> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default)
        {
            if (!IsEnabled)
                return PaymentRequestErrors.OnlineNotAvailable;

            var (first, last) = SplitName(request.CustomerName);
            var body = new
            {
                amount = request.AmountCents,
                currency = request.Currency,
                payment_methods = Options.IntegrationIds,
                items = new[] { new { name = Truncate(request.Description, 50), amount = request.AmountCents, quantity = 1 } },
                billing_data = new
                {
                    first_name = first,
                    last_name = last,
                    email = string.IsNullOrWhiteSpace(request.CustomerEmail) ? "na@example.com" : request.CustomerEmail,
                    phone_number = request.CustomerPhone,
                    // Paymob requires these keys; "NA" is the documented placeholder.
                    apartment = "NA", floor = "NA", street = "NA", building = "NA", city = "NA", country = "EG", state = "NA",
                },
                special_reference = request.Reference,
                notification_url = Options.NotificationUrl,
                redirection_url = Options.RedirectionUrl,
            };

            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, Options.BaseUrl.TrimEnd('/') + "/v1/intention/")
                {
                    Content = JsonContent.Create(body),
                };
                message.Headers.Authorization = new AuthenticationHeaderValue("Token", Options.SecretKey);

                using var response = await http.SendAsync(message, ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Paymob intention failed with HTTP {Status}", (int)response.StatusCode);
                    return PaymentRequestErrors.GatewayFailed;
                }

                var json = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
                var clientSecret = json?["client_secret"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(clientSecret))
                    return PaymentRequestErrors.GatewayFailed;

                var url = $"{Options.BaseUrl.TrimEnd('/')}/unifiedcheckout/?publicKey={Uri.EscapeDataString(Options.PublicKey!)}" +
                          $"&clientSecret={Uri.EscapeDataString(clientSecret)}";
                return new GatewayCheckout(url);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogWarning(ex, "Paymob intention failed");
                return PaymentRequestErrors.GatewayFailed;
            }
        }

        public GatewayPaymentEvent? VerifyCallback(GatewayCallback callback)
        {
            if (string.IsNullOrWhiteSpace(Options.HmacSecret) || !callback.Query.TryGetValue("hmac", out var received))
                return null;

            JsonNode? transaction;
            try
            {
                transaction = JsonNode.Parse(callback.Body)?["obj"];
            }
            catch (JsonException)
            {
                return null;
            }
            if (transaction is null)
                return null;

            var expected = ComputeHmac(transaction, Options.HmacSecret);
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(received.ToLowerInvariant())))
                return null;

            var reference = transaction["order"]?["merchant_order_id"]?.ToString();
            if (string.IsNullOrWhiteSpace(reference))
                return null;

            var success = Value(transaction, "success") == "true" && Value(transaction, "pending") == "false";
            return new GatewayPaymentEvent(
                reference,
                Value(transaction, "id"),
                success,
                long.TryParse(Value(transaction, "amount_cents"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cents) ? cents : -1,
                Value(transaction, "currency"));
        }

        /// <summary>HMAC-SHA512 (hex, lower case) of the concatenated field values, as documented by Paymob.</summary>
        internal static string ComputeHmac(JsonNode transaction, string secret)
        {
            var data = string.Concat(HmacFields.Select(f => Value(transaction, f)));
            return Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
        }

        /// <summary>A (possibly nested, "a.b") value as Paymob writes it: booleans as "true"/"false", null as "".</summary>
        private static string Value(JsonNode node, string path)
        {
            JsonNode? current = node;
            foreach (var part in path.Split('.'))
                current = current?[part];

            return current switch
            {
                null => "",
                JsonValue v when v.TryGetValue<bool>(out var b) => b ? "true" : "false",
                JsonValue v when v.TryGetValue<string>(out var s) => s,
                _ => current.ToJsonString(),
            };
        }

        private static (string First, string Last) SplitName(string name)
        {
            var parts = name.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return (parts.ElementAtOrDefault(0) ?? "Member", parts.ElementAtOrDefault(1) ?? "NA");
        }

        private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
    }
}
