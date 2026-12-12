using System.Net;

namespace GymManagementBLL.Emails
{
    /// <summary>The gym's name and colour in the email header and button.</summary>
    public sealed record EmailBrand(string GymName, string Color)
    {
        /// <summary>The royal blue of the website theme (globals.css --primary, #1E1EB4).</summary>
        public const string DefaultColor = "#1E1EB4";
    }

    /// <summary>
    /// The HTML of every email the app sends. Plain C# strings (no template engine) so it is easy to read.
    /// Everything that comes from users (names, descriptions) is HTML-encoded to prevent HTML injection.
    /// </summary>
    public static class EmailTemplates
    {
        public static (string Subject, string Html) Invite(EmailBrand brand, string name, string role, string link, int days)
        {
            var body =
                "<p>Hi " + E(name) + ",</p>" +
                "<p>An account was created for you at <b>" + E(brand.GymName) + "</b> with the role <b>" + E(role) + "</b>.</p>" +
                "<p>Click the button to choose your password:</p>" +
                Button(brand, "Set my password", link) +
                "<p style=\"color:#6b7280\">This link works for " + days + " day(s) and only once.</p>";

            return ("You're invited to " + brand.GymName, Layout(brand, body));
        }

        public static (string Subject, string Html) ResetPassword(EmailBrand brand, string name, string link, int minutes)
        {
            var body =
                "<p>Hi " + E(name) + ",</p>" +
                "<p>We received a request to reset your password.</p>" +
                Button(brand, "Reset my password", link) +
                "<p style=\"color:#6b7280\">This link works for " + minutes + " minutes and only once. " +
                "If you didn't ask for this, ignore this email: your password stays the same.</p>";

            return ("Reset your " + brand.GymName + " password", Layout(brand, body));
        }

        public static (string Subject, string Html) SessionCancelled(EmailBrand brand, string name, string session, string localStart,
            string reason)
        {
            var body =
                "<p>Hi " + E(name) + ",</p>" +
                "<p>Sorry, the session <b>" + E(session) + "</b> on <b>" + E(localStart) + "</b> was cancelled.</p>" +
                "<p><b>Reason:</b> " + E(reason) + "</p>" +
                "<p>Your booking was cancelled too. You can book another session from your account.</p>";

            return ("Session cancelled: " + session, Layout(brand, body));
        }

        #region Helpers

        private static string E(string text) => WebUtility.HtmlEncode(text);

        /// <summary>The colour was validated as #RRGGBB when saved; anything else falls back to the default.</summary>
        private static string Color(EmailBrand brand)
            => brand.Color.Length == 7 && brand.Color[0] == '#' && brand.Color.Skip(1).All(Uri.IsHexDigit)
                ? brand.Color
                : EmailBrand.DefaultColor;

        /// <summary>White text on dark colours, near-black text on light ones (WCAG contrast of at least 4.5:1 when possible).</summary>
        private static string TextOn(string hex)
        {
            static double Channel(string h, int i)
            {
                var c = Convert.ToInt32(h.Substring(i, 2), 16) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }

            var luminance = 0.2126 * Channel(hex, 1) + 0.7152 * Channel(hex, 3) + 0.0722 * Channel(hex, 5);
            var contrastWithWhite = 1.05 / (luminance + 0.05);
            return contrastWithWhite >= 4.5 ? "#ffffff" : "#111827";
        }

        private static string Button(EmailBrand brand, string text, string link)
            => "<p><a href=\"" + E(link) + "\" style=\"display:inline-block;background:" + Color(brand) +
               ";color:" + TextOn(Color(brand)) + ";padding:12px 20px;border-radius:6px;text-decoration:none;font-weight:bold\">" +
               E(text) + "</a></p>" +
               "<p style=\"color:#6b7280;font-size:12px\">Or copy this link: " + E(link) + "</p>";

        private static string Layout(EmailBrand brand, string body)
            => "<div style=\"font-family:Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #e5e7eb;border-radius:8px\">" +
               "<div style=\"background:" + Color(brand) + ";color:" + TextOn(Color(brand)) + ";padding:16px 24px;font-size:20px;font-weight:bold\">" +
               E(brand.GymName) + "</div>" +
               "<div style=\"padding:24px;color:#111827;line-height:1.5\">" + body + "</div></div>";

        #endregion
    }
}
