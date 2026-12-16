namespace GymManagementDAL.Entities
{
    /// <summary>
    /// The gym's own details shown on the public website (name, contact, address, marketing texts)
    /// and the business rules the API enforces (session limits, cancellation deadline, freeze limits).
    /// There is always exactly ONE row (Id = 1): it is created by the AddGymSettings migration
    /// and admins can only edit it, never add or delete rows.
    /// Opening hours live in their own tables (OpeningHours, SpecialHours).
    /// </summary>
    public class GymSettings : BaseEntity
    {
        /// <summary>The Id of the only row.</summary>
        public const int SingletonId = 1;

        public string GymName { get; set; } = null!;

        public string Phone { get; set; } = null!;
        public string? WhatsApp { get; set; }
        public string Email { get; set; } = null!;

        // Stored once, exactly as the admin typed it (any language). Switching the website
        // language only changes the UI labels, never this value.
        public string Address { get; set; } = null!;

        public string? MapUrl { get; set; }
        public string? FacebookUrl { get; set; }
        public string? InstagramUrl { get; set; }

        // ---- Marketing texts (optional, one copy per language; the website falls back to neutral defaults) ----

        public string? TaglineEn { get; set; }
        public string? TaglineAr { get; set; }
        public string? HeroTitleEn { get; set; }
        public string? HeroTitleAr { get; set; }
        public string? HeroSubtitleEn { get; set; }
        public string? HeroSubtitleAr { get; set; }
        public string? AboutEn { get; set; }
        public string? AboutAr { get; set; }

        /// <summary>Optional brand colour (#RRGGBB) used as the website's primary colour. Null = the default theme.</summary>
        public string? BrandColor { get; set; }

        /// <summary>Uploaded logo file name (uploads/branding). Null = the built-in logo.</summary>
        public string? LogoFile { get; set; }

        /// <summary>Uploaded hero image file name (uploads/branding). Null = the built-in hero image.</summary>
        public string? HeroImageFile { get; set; }

        /// <summary>Optional Google Maps embed link (https://www.google.com/maps/embed?pb=...) for the contact section.</summary>
        public string? MapEmbedUrl { get; set; }

        /// <summary>Members get an expiry reminder email this many days before their membership ends.</summary>
        public int ExpiryReminderDays { get; set; } = 3;

        /// <summary>A new membership may start up to this many days after today (0 = it always starts today).</summary>
        public int MaxStartDelayDays { get; set; } = 30;

        // ---- Self-service payments: where members send money (each method can be switched off) ----

        public bool InstaPayEnabled { get; set; }

        /// <summary>The InstaPay address (IPA, e.g. powerfitness@instapay) or the phone number linked to it.</summary>
        public string? InstaPayAddress { get; set; }

        public bool WalletEnabled { get; set; }

        /// <summary>Mobile wallet number(s), e.g. "Vodafone Cash 010 1234 5678". Free text, one per line.</summary>
        public string? WalletNumbers { get; set; }

        public bool BankTransferEnabled { get; set; }

        /// <summary>Bank name, account name, account number / IBAN, in each language.</summary>
        public string? BankDetailsEn { get; set; }
        public string? BankDetailsAr { get; set; }

        /// <summary>Extra instructions shown with every method (e.g. "write your phone number in the transfer note").</summary>
        public string? PaymentNotesEn { get; set; }
        public string? PaymentNotesAr { get; set; }

        // ---- Business rules (were the SessionRules / MembershipRules appsettings sections) ----

        /// <summary>Max people in one session. The Sessions table also allows at most 25.</summary>
        public int MaxSessionCapacity { get; set; } = 25;
        public int MinSessionMinutes { get; set; } = 30;
        public int MaxSessionMinutes { get; set; } = 240;

        /// <summary>A member can cancel a booking until this many hours before the session starts.</summary>
        public int CancellationDeadlineHours { get; set; } = 2;

        public int MinFreezeDays { get; set; } = 3;
        public int MaxFreezeDays { get; set; } = 30;

        /// <summary>All freezes of one membership together can't be longer than this.</summary>
        public int MaxTotalFreezeDays { get; set; } = 30;
    }
}
