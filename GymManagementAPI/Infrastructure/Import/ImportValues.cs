using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GymManagementDAL.Entities.Enums;

namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>
    /// Turns the text of one cell into a clean value, the way people type it in Egypt: Arabic digits, "+20"
    /// phones, day-first dates, "ذكر" / "أنثى"... Each method returns null when the text can't be understood.
    /// </summary>
    public static partial class ImportValues
    {
        /// <summary>Arabic-Indic (٠١٢) and Persian (۰۱۲) digits → 0-9; trims; empty → null.</summary>
        public static string? Clean(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var sb = new StringBuilder(text.Length);
            foreach (var c in text.Trim())
            {
                sb.Append(c switch
                {
                    >= '\u0660' and <= '\u0669' => (char)('0' + (c - '\u0660')),
                    >= '\u06F0' and <= '\u06F9' => (char)('0' + (c - '\u06F0')),
                    '\u00A0' => ' ',
                    _ => c,
                });
            }
            return sb.ToString();
        }

        /// <summary>
        /// An Egyptian mobile as 11 digits (01XXXXXXXXX): drops spaces, dashes and brackets, a +20 / 0020 / 20
        /// country code, and puts back the leading 0 Excel removes from numbers (1012345678).
        /// </summary>
        public static string? Phone(string? text)
        {
            var clean = Clean(text);
            if (clean is null)
                return null;

            var digits = new string(clean.Where(char.IsAsciiDigit).ToArray());
            if (digits.StartsWith("0020", StringComparison.Ordinal))
                digits = digits[4..];
            if (digits.Length == 12 && digits.StartsWith("201", StringComparison.Ordinal))
                digits = digits[2..];
            if (digits.Length == 10 && digits[0] == '1')
                digits = "0" + digits;

            return EgyptianMobile().IsMatch(digits) ? digits : null;
        }

        [GeneratedRegex("^01[0125][0-9]{8}$")]
        private static partial Regex EgyptianMobile();

        /// <summary>Spaces squeezed to one.</summary>
        public static string? Name(string? text)
            => Clean(text) is { } clean ? string.Join(' ', clean.Split(' ', StringSplitOptions.RemoveEmptyEntries)) : null;

        public static string? Email(string? text) => Clean(text)?.ToLowerInvariant();

        private static readonly string[] DateFormats =
        [
            "d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d", "yyyy/M/d", "yyyy.M.d",
            "d/M/yy", "d-M-yy",
            "d/M/yyyy H:mm", "d/M/yyyy H:mm:ss", "yyyy-M-d H:mm:ss", "yyyy-M-dTH:mm:ss",
        ];

        /// <summary>
        /// A day, read DAY FIRST (31/12/2026, as written in Egypt), or year first (2026-12-31), or an Excel
        /// day number (46387). The xlsx reader passes real date cells as yyyy-MM-dd already.
        /// </summary>
        public static DateOnly? Date(string? text)
        {
            var clean = Clean(text);
            if (clean is null)
                return null;

            if (DateTime.TryParseExact(clean, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
                return DateOnly.FromDateTime(parsed);

            // An Excel serial day (a date cell exported as a number): 1950-2100.
            if (double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 18264 and < 73051)
                return DateOnly.FromDateTime(DateTime.FromOADate(Math.Floor(serial)));

            return null;
        }

        public static Gender? Gender(string? text) => ImportColumns.Key(Clean(text) ?? "") switch
        {
            "male" or "m" or "ذكر" or "رجل" or "ولد" or "شاب" => GymManagementDAL.Entities.Enums.Gender.Male,
            "female" or "f" or "انثي" or "انثى" or "بنت" or "سيده" or "ست" or "فتاه" => GymManagementDAL.Entities.Enums.Gender.Female,
            _ => null,
        };

        /// <summary>Empty means cash (the usual at the desk).</summary>
        public static PaymentMethod? Method(string? text) => ImportColumns.Key(Clean(text) ?? "cash") switch
        {
            "cash" or "نقدي" or "نقدا" or "كاش" or "نقد" => PaymentMethod.Cash,
            "card" or "visa" or "mastercard" or "pos" or "فيزا" or "كارت" or "بطاقه" => PaymentMethod.Card,
            "instapay" or "انستاباي" or "انستا" => PaymentMethod.InstaPay,
            "wallet" or "mobilewallet" or "vodafonecash" or "محفظه" or "فودافونكاش" or "اتصالاتكاش" or "اورنجكاش" => PaymentMethod.MobileWallet,
            "bank" or "banktransfer" or "transfer" or "تحويل" or "تحويلبنكي" => PaymentMethod.BankTransfer,
            "online" or "اونلاين" => PaymentMethod.Online,
            _ => null,
        };

        /// <summary>A money amount: "1,500", "1500 ج", "EGP 1500.50", Arabic digits.</summary>
        public static decimal? Amount(string? text)
        {
            var clean = Clean(text);
            if (clean is null)
                return null;

            var number = new string(clean.Where(c => char.IsAsciiDigit(c) || c is '.' or '-' or '٫').ToArray()).Replace('٫', '.');
            return decimal.TryParse(number, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount)
                ? amount
                : null;
        }
    }
}
