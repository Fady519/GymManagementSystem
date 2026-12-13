using System.Globalization;
using System.Net;

namespace GymManagementBLL.Emails
{
    /// <summary>The gym's name, colour and (optional) logo in the email header and button.</summary>
    /// <param name="LogoUrl">Absolute URL of the logo image, or null (then only the name is shown).</param>
    public sealed record EmailBrand(string GymName, string Color, string? LogoUrl = null)
    {
        /// <summary>The royal blue of the website theme (globals.css --primary, #1E1EB4).</summary>
        public const string DefaultColor = "#1E1EB4";
    }

    /// <summary>
    /// The HTML of every email the app sends, in English or Arabic (right to left), chosen from the
    /// person's preferred language. Plain C# strings (no template engine) so it is easy to read.
    /// Everything that comes from users (names, descriptions) is HTML-encoded to prevent HTML injection.
    /// </summary>
    public static class EmailTemplates
    {
        public const string English = "en";
        public const string Arabic = "ar";

        /// <summary>"ar..." = Arabic, anything else = English.</summary>
        public static string NormalizeLanguage(string? language)
            => language is not null && language.StartsWith(Arabic, StringComparison.OrdinalIgnoreCase) ? Arabic : English;

        /// <summary>Dates in emails: English or Arabic month/day names, always with Western digits.</summary>
        public static string FormatDateTime(DateTime local, string language)
            => IsArabic(language)
                ? local.ToString("dddd d MMMM yyyy، h:mm tt", ArabicCulture)
                : local.ToString("dddd d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);

        public static string FormatDate(DateTime local, string language)
            => IsArabic(language)
                ? local.ToString("dddd d MMMM yyyy", ArabicCulture)
                : local.ToString("dddd d MMM yyyy", CultureInfo.InvariantCulture);

        /// <summary>"EGP 1,200" / "1,200 ج.م" (Western digits, no decimals when the amount is whole).</summary>
        public static string FormatMoney(decimal amount, string language)
        {
            var number = amount.ToString(amount == decimal.Truncate(amount) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture);
            return IsArabic(language) ? number + " ج.م" : "EGP " + number;
        }

        public static (string Subject, string Html) Invite(EmailBrand brand, string language, string name, string role, string link, int days)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("تم إنشاء حساب لك في <b>" + E(brand.GymName) + "</b> بصفة <b>" + E(RoleAr(role)) + "</b>.") +
                    P("اضغط على الزر لاختيار كلمة المرور:") +
                    Button(brand, "اختيار كلمة المرور", link, "أو انسخ هذا الرابط:") +
                    Muted("يعمل هذا الرابط مرة واحدة فقط لمدة " + DaysAr(days) + ".");

                return ("دعوة للانضمام إلى " + brand.GymName, Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("An account was created for you at <b>" + E(brand.GymName) + "</b> with the role <b>" + E(role) + "</b>.") +
                P("Click the button to choose your password:") +
                Button(brand, "Set my password", link, "Or copy this link:") +
                Muted("This link works for " + days + " day(s) and only once.");

            return ("You're invited to " + brand.GymName, Layout(brand, body, English));
        }

        public static (string Subject, string Html) ResetPassword(EmailBrand brand, string language, string name, string link, int minutes)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("وصلنا طلب لإعادة تعيين كلمة المرور الخاصة بك.") +
                    Button(brand, "إعادة تعيين كلمة المرور", link, "أو انسخ هذا الرابط:") +
                    Muted("يعمل هذا الرابط مرة واحدة فقط لمدة " + minutes + " دقيقة. إذا لم تطلب ذلك فتجاهل هذه الرسالة، ولن تتغير كلمة المرور.");

                return ("إعادة تعيين كلمة المرور في " + brand.GymName, Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("We received a request to reset your password.") +
                Button(brand, "Reset my password", link, "Or copy this link:") +
                Muted("This link works for " + minutes + " minutes and only once. " +
                      "If you didn't ask for this, ignore this email: your password stays the same.");

            return ("Reset your " + brand.GymName + " password", Layout(brand, body, English));
        }

        public static (string Subject, string Html) SessionCancelled(EmailBrand brand, string language, string name, string session,
            string localStart, string reason)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("نعتذر، تم إلغاء حصة <b>" + E(session) + "</b> يوم <b>" + E(localStart) + "</b>.") +
                    P("<b>السبب:</b> " + E(reason)) +
                    P("تم إلغاء حجزك أيضًا. يمكنك حجز حصة أخرى من حسابك.");

                return ("تم إلغاء الحصة: " + session, Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("Sorry, the session <b>" + E(session) + "</b> on <b>" + E(localStart) + "</b> was cancelled.") +
                P("<b>Reason:</b> " + E(reason)) +
                P("Your booking was cancelled too. You can book another session from your account.");

            return ("Session cancelled: " + session, Layout(brand, body, English));
        }

        public static (string Subject, string Html) Welcome(EmailBrand brand, string language, string name, string accountLink)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("أهلًا بك في <b>" + E(brand.GymName) + "</b>! حسابك جاهز الآن.") +
                    P("من حسابك يمكنك عرض اشتراكك، وحجز الحصص، وإظهار رمز QR عند الاستقبال لتسجيل دخولك.") +
                    Button(brand, "فتح حسابي", accountLink, "أو افتح هذا الرابط:");

                return ("أهلًا بك في " + brand.GymName, Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("Welcome to <b>" + E(brand.GymName) + "</b>! Your account is ready.") +
                P("In your account you can see your membership, book classes and show your QR code at the reception to check in.") +
                Button(brand, "Open my account", accountLink, "Or open this link:");

            return ("Welcome to " + brand.GymName, Layout(brand, body, English));
        }

        public static (string Subject, string Html) BookingConfirmed(EmailBrand brand, string language, string name, string session,
            string trainer, string localStart, int cancellationHours, string bookingsLink)
        {
            if (IsArabic(language))
            {
                var cancelAr = cancellationHours > 0
                    ? "يمكنك إلغاء الحجز من حسابك حتى " + HoursAr(cancellationHours) + " قبل موعد الحصة."
                    : "يمكنك إلغاء الحجز من حسابك حتى بدء الحصة.";
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("تم تأكيد حجزك:") +
                    Details(brand, Arabic, ("الحصة", session), ("المدرب", trainer), ("الموعد", localStart)) +
                    P(cancelAr) +
                    Button(brand, "حجوزاتي", bookingsLink, "أو افتح هذا الرابط:");

                return ("تأكيد الحجز: " + session, Layout(brand, bodyAr, Arabic));
            }

            var cancel = cancellationHours > 0
                ? "You can cancel from your account until " + cancellationHours + " hour(s) before the class starts."
                : "You can cancel from your account until the class starts.";
            var body =
                P("Hi " + E(name) + ",") +
                P("Your booking is confirmed:") +
                Details(brand, English, ("Class", session), ("Coach", trainer), ("When", localStart)) +
                P(cancel) +
                Button(brand, "My bookings", bookingsLink, "Or open this link:");

            return ("Booking confirmed: " + session, Layout(brand, body, English));
        }

        public static (string Subject, string Html) ExpiryReminder(EmailBrand brand, string language, string name, string plan,
            string localEnd, int daysLeft, string phone)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("ينتهي اشتراكك <b>" + E(plan) + "</b> خلال " + DaysAr(daysLeft) + "، يوم <b>" + E(localEnd) + "</b>.") +
                    P("جدّد اشتراكك عند الاستقبال لتستمر في التمرين وحجز الحصص بدون انقطاع.") +
                    Muted("للاستفسار: " + E(phone));

                return ("اشتراكك في " + brand.GymName + " ينتهي قريبًا", Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("Your <b>" + E(plan) + "</b> membership ends in " + daysLeft + " day(s), on <b>" + E(localEnd) + "</b>.") +
                P("Renew at the reception to keep training and booking classes without a break.") +
                Muted("Questions? Call us on " + E(phone) + ".");

            return ("Your " + brand.GymName + " membership ends soon", Layout(brand, body, English));
        }

        public static (string Subject, string Html) PaymentApproved(EmailBrand brand, string language, string name, string plan,
            string amount, string localStart, string localEnd, string accountLink)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("استلمنا دفعتك وتم تفعيل اشتراكك. شكرًا لك!") +
                    Details(brand, Arabic, ("الباقة", plan), ("المبلغ", amount), ("يبدأ في", localStart), ("ينتهي في", localEnd)) +
                    Button(brand, "حسابي", accountLink, "أو افتح هذا الرابط:");

                return ("تم تأكيد الدفع: " + plan, Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("We received your payment and your membership is confirmed. Thank you!") +
                Details(brand, English, ("Plan", plan), ("Amount", amount), ("Starts", localStart), ("Ends", localEnd)) +
                Button(brand, "Open my account", accountLink, "Or open this link:");

            return ("Payment confirmed: " + plan, Layout(brand, body, English));
        }

        public static (string Subject, string Html) PaymentRejected(EmailBrand brand, string language, string name, string plan,
            string amount, string reason, string phone, string payLink)
        {
            if (IsArabic(language))
            {
                var bodyAr =
                    P("مرحبًا " + E(name) + "،") +
                    P("لم نتمكن من تأكيد طلب الدفع الخاص بك:") +
                    Details(brand, Arabic, ("الباقة", plan), ("المبلغ", amount), ("السبب", reason)) +
                    P("يمكنك إرسال طلب جديد بعد التأكد من بيانات التحويل، أو التواصل معنا.") +
                    Button(brand, "إرسال طلب جديد", payLink, "أو افتح هذا الرابط:") +
                    Muted("للاستفسار: " + E(phone));

                return ("لم يتم تأكيد طلب الدفع", Layout(brand, bodyAr, Arabic));
            }

            var body =
                P("Hi " + E(name) + ",") +
                P("We couldn't confirm your payment request:") +
                Details(brand, English, ("Plan", plan), ("Amount", amount), ("Reason", reason)) +
                P("You can send a new request after checking the transfer details, or contact us.") +
                Button(brand, "Send a new request", payLink, "Or open this link:") +
                Muted("Questions? Call us on " + E(phone) + ".");

            return ("Your payment request was not confirmed", Layout(brand, body, English));
        }

        #region Helpers

        private static readonly CultureInfo ArabicCulture = CreateArabicCulture();

        /// <summary>Arabic month and day names with the Gregorian calendar and Western digits.</summary>
        private static CultureInfo CreateArabicCulture()
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("ar-EG").Clone();
            culture.DateTimeFormat.Calendar = new GregorianCalendar(GregorianCalendarTypes.Localized);
            return culture;
        }

        private static bool IsArabic(string language) => NormalizeLanguage(language) == Arabic;

        private static string E(string text) => WebUtility.HtmlEncode(text);

        private static string P(string html) => "<p>" + html + "</p>";

        private static string Muted(string html) => "<p style=\"color:#6b7280\">" + html + "</p>";

        private static string RoleAr(string role) => role switch
        {
            "SuperAdmin" => "مدير النظام",
            "Admin" => "مسؤول",
            "Trainer" => "مدرب",
            "Member" => "عضو",
            _ => role,
        };

        private static string DaysAr(int days) => days switch
        {
            1 => "يوم واحد",
            2 => "يومين",
            >= 3 and <= 10 => days + " أيام",
            _ => days + " يومًا",
        };

        private static string HoursAr(int hours) => hours switch
        {
            1 => "ساعة واحدة",
            2 => "ساعتين",
            >= 3 and <= 10 => hours + " ساعات",
            _ => hours + " ساعة",
        };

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

        private static string Button(EmailBrand brand, string text, string link, string copyHint)
            => "<p><a href=\"" + E(link) + "\" style=\"display:inline-block;background:" + Color(brand) +
               ";color:" + TextOn(Color(brand)) + ";padding:12px 20px;border-radius:6px;text-decoration:none;font-weight:bold\">" +
               E(text) + "</a></p>" +
               "<p style=\"color:#6b7280;font-size:12px\">" + E(copyHint) + " <span dir=\"ltr\">" + E(link) + "</span></p>";

        private static string Details(EmailBrand brand, string language, params (string Label, string Value)[] rows)
        {
            var align = IsArabic(language) ? "right" : "left";
            var cells = string.Concat(rows.Select(r =>
                "<tr><td style=\"padding:6px 12px;color:#6b7280;text-align:" + align + "\">" + E(r.Label) + "</td>" +
                "<td style=\"padding:6px 12px;font-weight:bold;text-align:" + align + "\">" + E(r.Value) + "</td></tr>"));
            return "<table style=\"border-collapse:collapse;border:1px solid #e5e7eb;border-radius:6px;margin:8px 0;border-inline-start:4px solid " +
                   Color(brand) + "\">" + cells + "</table>";
        }

        private static string Layout(EmailBrand brand, string body, string language)
        {
            var dir = IsArabic(language) ? "rtl" : "ltr";
            var align = IsArabic(language) ? "right" : "left";
            var logo = brand.LogoUrl is null
                ? ""
                : "<img src=\"" + E(brand.LogoUrl) + "\" alt=\"\" width=\"36\" height=\"36\" " +
                  "style=\"vertical-align:middle;border-radius:6px;background:#ffffff;margin-inline-end:10px\"/>";

            return "<div dir=\"" + dir + "\" lang=\"" + language + "\" style=\"font-family:Arial,Tahoma,sans-serif;max-width:560px;margin:auto;" +
                   "border:1px solid #e5e7eb;border-radius:8px;text-align:" + align + "\">" +
                   "<div style=\"background:" + Color(brand) + ";color:" + TextOn(Color(brand)) +
                   ";padding:16px 24px;font-size:20px;font-weight:bold\">" + logo + E(brand.GymName) + "</div>" +
                   "<div style=\"padding:24px;color:#111827;line-height:1.6\">" + body + "</div></div>";
        }

        #endregion
    }
}
