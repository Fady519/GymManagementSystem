using FluentValidation;
using GymManagementBLL.DTOs.Settings;
using GymManagementBLL.Validators.Common;
using System.Text.RegularExpressions;

namespace GymManagementBLL.Validators.Settings
{
    /// <summary>Limits and helpers for the gym settings (same lengths as the database columns).</summary>
    internal static class GymSettingsRules
    {
        public const int GymNameMax = 100;
        public const int AddressMax = 200;
        public const int MapUrlMax = 500;
        public const int SocialUrlMax = 300;
        public const int TaglineMax = 120;
        public const int HeroTitleMax = 120;
        public const int HeroSubtitleMax = 300;
        public const int AboutMax = 1000;
        public const int SpecialLabelMax = 60;
        public const int MaxSpecialHours = 30;
        public const int MaxSpecialRangeDays = 62;
        public const int MapEmbedUrlMax = 1000;

        /// <summary>
        /// A Google Maps embed link: https, host google.com / www.google.com / maps.google.com and either the
        /// /maps/embed path (Share > Embed a map) or the classic "output=embed" form. Nothing else may go into the iframe.
        /// </summary>
        public static bool IsGoogleMapsEmbed(string value)
        {
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;

            // No "user:password@" part and no custom port: only the real Google address.
            if (uri.UserInfo.Length > 0 || !uri.IsDefaultPort)
                return false;

            var host = uri.Host.ToLowerInvariant();
            if (host is not ("www.google.com" or "google.com" or "maps.google.com"))
                return false;

            return uri.AbsolutePath.StartsWith("/maps/embed", StringComparison.Ordinal)
                   || (uri.AbsolutePath.StartsWith("/maps", StringComparison.Ordinal) && uri.Query.Contains("output=embed", StringComparison.Ordinal));
        }

        /// <summary>
        /// A gym phone can be a landline or written in international format (e.g. +20 100 555 0199),
        /// so it can't use the members' "Egyptian mobile" rule: digits, spaces, + and -, 7–20 characters.
        /// </summary>
        public const string PhonePattern = @"^[0-9+\- ]{7,20}$";

        /// <summary>A CSS hex colour: # and 6 hex digits.</summary>
        public const string HexColorPattern = "^#[0-9A-Fa-f]{6}$";

        /// <summary>Trims the text; an empty text becomes null. The service saves the cleaned value.</summary>
        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        // The rules below check the TRIMMED text, because that is what the service saves.

        public static bool FitsIn(string value, int maxLength) => value.Trim().Length <= maxLength;

        public static bool IsPhone(string value) => Regex.IsMatch(value.Trim(), PhonePattern);

        public static bool IsHexColor(string value) => Regex.IsMatch(value.Trim(), HexColorPattern);

        /// <summary>Only absolute https links (no http, no "javascript:", no relative paths).</summary>
        public static bool IsHttpsUrl(string value)
            => Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        /// <summary>Closed (both empty) or open with closing later the same day.</summary>
        public static bool ValidTimes(TimeOnly? opensAt, TimeOnly? closesAt)
            => (opensAt is null && closesAt is null) || (opensAt is not null && closesAt is not null && closesAt > opensAt);

        /// <summary>Optional text with a max length (checked after trimming).</summary>
        public static IRuleBuilderOptionsConditions<T, string?> OptionalText<T>(this IRuleBuilder<T, string?> rule, int max)
            => rule.Custom((value, context) =>
            {
                if (!string.IsNullOrWhiteSpace(value) && value.Trim().Length > max)
                    context.AddFailure($"Must be at most {max} characters.");
            });
    }

    public sealed class UpdateGymSettingsRequestValidator : AbstractValidator<UpdateGymSettingsRequest>
    {
        private const string PhoneMessage = "Use only digits, spaces, + and - (7–20 characters).";
        private const string HttpsMessage = "Must be a full https:// link.";

        public UpdateGymSettingsRequestValidator()
        {
            // Stop at the first failure, so Must() never calls Trim() on a missing text.
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.GymName).NotEmpty()
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.GymNameMax))
                .WithMessage($"Gym name must be at most {GymSettingsRules.GymNameMax} characters.");

            RuleFor(x => x.Phone).NotEmpty()
                .Must(GymSettingsRules.IsPhone).WithMessage(PhoneMessage);

            // Optional: an empty WhatsApp is saved as null (no WhatsApp button on the website).
            RuleFor(x => x.WhatsApp!)
                .Must(GymSettingsRules.IsPhone).WithMessage(PhoneMessage)
                .When(x => !string.IsNullOrWhiteSpace(x.WhatsApp));

            RuleFor(x => x.Email).NotEmpty()
                .Must(v => GymSettingsRules.FitsIn(v, CommonRules.EmailMax))
                .WithMessage($"Email must be at most {CommonRules.EmailMax} characters.")
                .EmailAddress();

            // One address, saved exactly as typed (no separate English/Arabic copies).
            RuleFor(x => x.Address).NotEmpty()
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.AddressMax))
                .WithMessage($"Address must be at most {GymSettingsRules.AddressMax} characters.");

            // Optional links: empty is fine (saved as null); otherwise a full https URL.
            RuleFor(x => x.MapUrl!)
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.MapUrlMax))
                .WithMessage($"The link must be at most {GymSettingsRules.MapUrlMax} characters.")
                .Must(GymSettingsRules.IsHttpsUrl).WithMessage(HttpsMessage)
                .When(x => !string.IsNullOrWhiteSpace(x.MapUrl));

            RuleFor(x => x.FacebookUrl!)
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.SocialUrlMax))
                .WithMessage($"The link must be at most {GymSettingsRules.SocialUrlMax} characters.")
                .Must(GymSettingsRules.IsHttpsUrl).WithMessage(HttpsMessage)
                .When(x => !string.IsNullOrWhiteSpace(x.FacebookUrl));

            RuleFor(x => x.InstagramUrl!)
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.SocialUrlMax))
                .WithMessage($"The link must be at most {GymSettingsRules.SocialUrlMax} characters.")
                .Must(GymSettingsRules.IsHttpsUrl).WithMessage(HttpsMessage)
                .When(x => !string.IsNullOrWhiteSpace(x.InstagramUrl));

            // Marketing texts: optional, one copy per language.
            RuleFor(x => x.TaglineEn).OptionalText(GymSettingsRules.TaglineMax);
            RuleFor(x => x.TaglineAr).OptionalText(GymSettingsRules.TaglineMax);
            RuleFor(x => x.HeroTitleEn).OptionalText(GymSettingsRules.HeroTitleMax);
            RuleFor(x => x.HeroTitleAr).OptionalText(GymSettingsRules.HeroTitleMax);
            RuleFor(x => x.HeroSubtitleEn).OptionalText(GymSettingsRules.HeroSubtitleMax);
            RuleFor(x => x.HeroSubtitleAr).OptionalText(GymSettingsRules.HeroSubtitleMax);
            RuleFor(x => x.AboutEn).OptionalText(GymSettingsRules.AboutMax);
            RuleFor(x => x.AboutAr).OptionalText(GymSettingsRules.AboutMax);

            RuleFor(x => x.BrandColor!)
                .Must(GymSettingsRules.IsHexColor).WithMessage("Use a hex colour like #1E1EB4.")
                .When(x => !string.IsNullOrWhiteSpace(x.BrandColor));

            // Only Google Maps embed links: the website puts this URL in an <iframe>.
            RuleFor(x => x.MapEmbedUrl!)
                .Must(v => GymSettingsRules.FitsIn(v, GymSettingsRules.MapEmbedUrlMax))
                .WithMessage($"The link must be at most {GymSettingsRules.MapEmbedUrlMax} characters.")
                .Must(GymSettingsRules.IsGoogleMapsEmbed)
                .WithMessage("Paste the link from Google Maps > Share > Embed a map (it starts with https://www.google.com/maps/embed).")
                .When(x => !string.IsNullOrWhiteSpace(x.MapEmbedUrl));
        }
    }

    public sealed class UpdateOpeningHoursRequestValidator : AbstractValidator<UpdateOpeningHoursRequest>
    {
        public UpdateOpeningHoursRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            // Exactly one row per day of the week.
            RuleFor(x => x.OpeningHours).NotNull()
                .Must(h => h.Count == 7 && h.Select(d => d.Day).Distinct().Count() == 7 && h.All(d => Enum.IsDefined(d.Day)))
                .WithMessage("Send exactly one row for each of the 7 days of the week.");

            // Overnight hours (e.g. open until 02:00) are not supported: closing must be later the same day.
            RuleForEach(x => x.OpeningHours)
                .Must(d => GymSettingsRules.ValidTimes(d.OpensAt, d.ClosesAt))
                .WithMessage("Send both times with closing after opening, or neither (closed that day).")
                .When(x => x.OpeningHours is not null);

            RuleFor(x => x.SpecialHours).NotNull()
                .Must(s => s.Count <= GymSettingsRules.MaxSpecialHours)
                .WithMessage($"At most {GymSettingsRules.MaxSpecialHours} special-hours periods.");

            RuleForEach(x => x.SpecialHours).ChildRules(s =>
            {
                s.RuleLevelCascadeMode = CascadeMode.Stop;

                s.RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
                    .WithMessage("The last day must be on or after the first day.")
                    .Must((x, end) => end.DayNumber - x.StartDate.DayNumber < GymSettingsRules.MaxSpecialRangeDays)
                    .WithMessage($"A special-hours period lasts at most {GymSettingsRules.MaxSpecialRangeDays} days.");

                s.RuleFor(x => x.LabelEn).OptionalText(GymSettingsRules.SpecialLabelMax);
                s.RuleFor(x => x.LabelAr).OptionalText(GymSettingsRules.SpecialLabelMax);

                s.RuleFor(x => x)
                    .Must(x => GymSettingsRules.ValidTimes(x.OpensAt, x.ClosesAt))
                    .OverridePropertyName("ClosesAt")
                    .WithMessage("Send both times with closing after opening, or neither (closed on those dates).");
            }).When(x => x.SpecialHours is not null);

            // Two periods can't cover the same day (which one would win?).
            RuleFor(x => x.SpecialHours)
                .Must(NotOverlap).WithMessage("Special-hours periods can't overlap.")
                .When(x => x.SpecialHours is not null && x.SpecialHours.All(s => s.EndDate >= s.StartDate));
        }

        private static bool NotOverlap(IReadOnlyList<SpecialHoursDto> periods)
        {
            var ordered = periods.OrderBy(p => p.StartDate).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].StartDate <= ordered[i - 1].EndDate)
                    return false;
            }
            return true;
        }
    }

    public sealed class BusinessRulesDtoValidator : AbstractValidator<BusinessRulesDto>
    {
        public BusinessRulesDtoValidator()
        {
            // The Sessions table allows at most 25 people (CK_Sessions_Capacity).
            RuleFor(x => x.MaxSessionCapacity).InclusiveBetween(1, 25);

            RuleFor(x => x.MinSessionMinutes).InclusiveBetween(5, 240);
            RuleFor(x => x.MaxSessionMinutes).InclusiveBetween(30, 720)
                .GreaterThanOrEqualTo(x => x.MinSessionMinutes)
                .WithMessage("The longest session can't be shorter than the shortest one.");

            RuleFor(x => x.CancellationDeadlineHours).InclusiveBetween(0, 72);

            RuleFor(x => x.MinFreezeDays).InclusiveBetween(1, 30);
            RuleFor(x => x.MaxFreezeDays).InclusiveBetween(1, 90)
                .GreaterThanOrEqualTo(x => x.MinFreezeDays)
                .WithMessage("The longest freeze can't be shorter than the shortest one.");
            RuleFor(x => x.ExpiryReminderDays).InclusiveBetween(0, 30);
            RuleFor(x => x.MaxStartDelayDays).InclusiveBetween(0, 365);
            RuleFor(x => x.MaxTotalFreezeDays).InclusiveBetween(1, 180)
                .GreaterThanOrEqualTo(x => x.MaxFreezeDays)
                .WithMessage("The total freeze limit can't be smaller than one freeze.");
        }
    }

    public sealed class PaymentSettingsDtoValidator : AbstractValidator<PaymentSettingsDto>
    {
        public PaymentSettingsDtoValidator()
        {
            RuleFor(x => x.InstaPayAddress).MaximumLength(100);
            RuleFor(x => x.WalletNumbers).MaximumLength(300);
            RuleFor(x => x.BankDetailsEn).MaximumLength(500);
            RuleFor(x => x.BankDetailsAr).MaximumLength(500);
            RuleFor(x => x.PaymentNotesEn).MaximumLength(500);
            RuleFor(x => x.PaymentNotesAr).MaximumLength(500);

            // A method can only be switched on with the details members need to pay.
            RuleFor(x => x.InstaPayAddress).NotEmpty().When(x => x.InstaPayEnabled)
                .WithMessage("Type the InstaPay address (or phone number) to switch InstaPay on.");
            RuleFor(x => x.WalletNumbers).NotEmpty().When(x => x.WalletEnabled)
                .WithMessage("Type at least one wallet number to switch mobile wallets on.");
            RuleFor(x => x.BankDetailsEn).NotEmpty().When(x => x.BankTransferEnabled && string.IsNullOrWhiteSpace(x.BankDetailsAr))
                .WithMessage("Type the bank account details to switch bank transfers on.");
        }
    }
}