namespace GymManagementBLL.DTOs.Settings
{
    /// <summary>
    /// The gym's details for the public website and the admin "Gym settings" page.
    /// Times are gym local time ("HH:mm:ss"), dates are gym local dates ("yyyy-MM-dd").
    /// </summary>
    /// <param name="TimeZoneId">The gym's time zone (IANA id, e.g. "Africa/Cairo"): every time above is in this zone.</param>
    /// <param name="OpeningHours">Always 7 rows, Saturday first. Both times null = closed that day.</param>
    /// <param name="SpecialHours">Date ranges with different hours (e.g. Ramadan); they win over OpeningHours. Oldest first.</param>
    /// <param name="Rules">The business rules the API enforces (the website shows them, e.g. the cancellation deadline).</param>
    public sealed record GymSettingsResponse(
        string GymName,
        string Phone,
        string? WhatsApp,
        string Email,
        string Address,
        string? MapUrl,
        string? FacebookUrl,
        string? InstagramUrl,
        string? TaglineEn,
        string? TaglineAr,
        string? HeroTitleEn,
        string? HeroTitleAr,
        string? HeroSubtitleEn,
        string? HeroSubtitleAr,
        string? AboutEn,
        string? AboutAr,
        string? BrandColor,
        string? LogoUrl,
        string? HeroImageUrl,
        string? MapEmbedUrl,
        string TimeZoneId,
        IReadOnlyList<OpeningHoursDto> OpeningHours,
        IReadOnlyList<SpecialHoursDto> SpecialHours,
        BusinessRulesDto Rules,
        DateTime? UpdatedAt);

    /// <summary>
    /// Replaces the gym's identity, contact and marketing texts. Texts are trimmed; an empty optional
    /// text (WhatsApp, URLs, marketing texts, brand colour) is saved as null.
    /// </summary>
    /// <param name="BrandColor">Optional "#RRGGBB". Null = the default theme colour.</param>
    /// <param name="MapEmbedUrl">Optional Google Maps embed link (https://www.google.com/maps/embed?pb=...), shown as a map on the website.</param>
    public sealed record UpdateGymSettingsRequest(
        string GymName,
        string Phone,
        string? WhatsApp,
        string Email,
        string Address,
        string? MapUrl,
        string? FacebookUrl,
        string? InstagramUrl,
        string? TaglineEn = null,
        string? TaglineAr = null,
        string? HeroTitleEn = null,
        string? HeroTitleAr = null,
        string? HeroSubtitleEn = null,
        string? HeroSubtitleAr = null,
        string? AboutEn = null,
        string? AboutAr = null,
        string? BrandColor = null,
        string? MapEmbedUrl = null);

    /// <summary>
    /// Where members send money for the self-service "pay for a plan" page. A method is offered only when it is
    /// switched on AND its details are filled in. Texts are trimmed; empty = null.
    /// </summary>
    /// <param name="InstaPayAddress">The InstaPay address (IPA, e.g. gym@instapay) or the linked phone number.</param>
    /// <param name="WalletNumbers">Mobile wallet number(s), one per line (e.g. "Vodafone Cash: 010 1234 5678").</param>
    /// <param name="BankDetailsEn">Bank, account name, account number / IBAN (English).</param>
    /// <param name="PaymentNotesEn">Extra instructions shown with every method (English).</param>
    public sealed record PaymentSettingsDto(
        bool InstaPayEnabled,
        string? InstaPayAddress,
        bool WalletEnabled,
        string? WalletNumbers,
        bool BankTransferEnabled,
        string? BankDetailsEn,
        string? BankDetailsAr,
        string? PaymentNotesEn,
        string? PaymentNotesAr);

    /// <summary>The regular hours of one day. Both times null = closed that day.</summary>
    public sealed record OpeningHoursDto(DayOfWeek Day, TimeOnly? OpensAt, TimeOnly? ClosesAt);

    /// <summary>Different hours from StartDate to EndDate (inclusive). Both times null = closed on those dates.</summary>
    public sealed record SpecialHoursDto(
        DateOnly StartDate,
        DateOnly EndDate,
        string? LabelEn,
        string? LabelAr,
        TimeOnly? OpensAt,
        TimeOnly? ClosesAt);

    /// <summary>
    /// Replaces the opening hours: exactly one row per day of the week, plus the special-hours list
    /// (send an empty list to remove them all). Special ranges can't overlap.
    /// </summary>
    public sealed record UpdateOpeningHoursRequest(
        IReadOnlyList<OpeningHoursDto> OpeningHours,
        IReadOnlyList<SpecialHoursDto> SpecialHours);

    /// <summary>
    /// The business rules (stored in the database, editable by admins).
    /// Sessions: capacity and length limits. Bookings: members can cancel until CancellationDeadlineHours
    /// before the start. Memberships: one freeze lasts MinFreezeDays..MaxFreezeDays, all freezes together
    /// at most MaxTotalFreezeDays. Emails: members get a reminder ExpiryReminderDays before their membership ends (0 = off).
    /// New memberships may start today or up to MaxStartDelayDays later (0 = always today).
    /// </summary>
    public sealed record BusinessRulesDto(
        int MaxSessionCapacity,
        int MinSessionMinutes,
        int MaxSessionMinutes,
        int CancellationDeadlineHours,
        int MinFreezeDays,
        int MaxFreezeDays,
        int MaxTotalFreezeDays,
        int ExpiryReminderDays = 3,
        int MaxStartDelayDays = 30);
}
