using GymManagementBLL.Abstractions;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>Reads the X-UI-Language header the web app adds to every API call ("en" or "ar"; anything else = null).</summary>
    public sealed class HttpRequestLanguage(IHttpContextAccessor accessor) : IRequestLanguage
    {
        public const string HeaderName = "X-UI-Language";

        public string? Current
        {
            get
            {
                var value = accessor.HttpContext?.Request.Headers[HeaderName].ToString();
                if (string.IsNullOrWhiteSpace(value))
                    return null;

                value = value.Trim().ToLowerInvariant();
                return value.StartsWith("ar", StringComparison.Ordinal) ? "ar"
                    : value.StartsWith("en", StringComparison.Ordinal) ? "en"
                    : null;
            }
        }
    }
}
