namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// Refuses to start a Production API that is configured unsafely, instead of running "fine" with
    /// a guessable signing key or a fake payment gateway. Every problem is listed in one error message.
    /// </summary>
    public static class ProductionSafetyChecks
    {
        /// <summary>Words that only appear in sample / placeholder keys, never in a random one.</summary>
        private static readonly string[] PlaceholderWords =
        [
            "changeme", "change-me", "change_me", "change-this", "secret", "development", "example",
            "placeholder", "replace", "your-", "your_", "test-signing", "dummy", "password",
        ];

        public static void Validate(IConfiguration configuration, IHostEnvironment environment)
        {
            if (!environment.IsProduction())
                return;

            var problems = Check(configuration);
            if (problems.Count > 0)
                throw new InvalidOperationException(
                    "Unsafe production configuration (see SECURITY.md):" + Environment.NewLine + " - " +
                    string.Join(Environment.NewLine + " - ", problems));
        }

        public static IReadOnlyList<string> Check(IConfiguration configuration)
        {
            var problems = new List<string>();

            var jwtKey = configuration["Jwt:Key"] ?? "";
            if (!IsStrongSecret(jwtKey, minLength: 32))
                problems.Add("Jwt:Key must be a random value of at least 32 characters (e.g. 48 random bytes in base64), not a sample value.");

            var provider = configuration["Payments:Gateway:Provider"] ?? "None";
            if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase) &&
                !configuration.GetValue<bool>("Payments:Gateway:AllowFakeInProduction"))
                problems.Add("Payments:Gateway:Provider = Fake lets anyone 'pay' without money. Use Paymob or None in production " +
                             "(or set Payments:Gateway:AllowFakeInProduction = true for a public demo only).");

            if (string.Equals(provider, "Paymob", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsStrongSecret(configuration["Payments:Paymob:HmacSecret"] ?? "", minLength: 16))
                    problems.Add("Payments:Paymob:HmacSecret is required when the Paymob gateway is on.");
                if (string.IsNullOrWhiteSpace(configuration["Payments:Paymob:SecretKey"]))
                    problems.Add("Payments:Paymob:SecretKey is required when the Paymob gateway is on.");
            }

            return problems;
        }

        /// <summary>Long enough, not a placeholder, and not a repeated pattern like "aaaa..." or "1234...".</summary>
        public static bool IsStrongSecret(string value, int minLength)
        {
            if (value.Length < minLength)
                return false;

            var lower = value.ToLowerInvariant();
            if (PlaceholderWords.Any(lower.Contains))
                return false;

            return value.Distinct().Count() >= Math.Min(12, minLength / 2);
        }
    }
}
