using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Settings;
using GymManagementBLL.Mapping;
using GymManagementBLL.Options;
using GymManagementBLL.Validators.Settings;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>
    /// Reads and edits the single GymSettings row (Id = 1) and the opening hours. The row is created by the
    /// AddGymSettings migration and the 7 opening-hours rows by PerDayOpeningHours, so they always exist;
    /// a missing row means the database is not migrated.
    /// </summary>
    public class GymSettingsService : IGymSettingsService
    {
        /// <summary>Sub-folder of the uploads folder for the gym's logo and hero image.</summary>
        public const string BrandingFolder = "branding";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorage _fileStorage;
        private readonly IGymSettingsCache _cache;
        private readonly GymTimeZone _gymTime;
        private readonly IClock _clock;
        private readonly string _timeZoneId;
        private readonly IAuditTrail _audit;

        public GymSettingsService(IUnitOfWork unitOfWork, IGymSettingsCache cache, GymTimeZone gymTime, IClock clock,
            IOptions<GymOptions> gymOptions, IFileStorage fileStorage, IAuditTrail audit)
        {
            _audit = audit;
            _unitOfWork = unitOfWork;
            _fileStorage = fileStorage;
            _cache = cache;
            _gymTime = gymTime;
            _clock = clock;
            _timeZoneId = gymOptions.Value.TimeZoneId;
        }

        public async Task<GymSettingsResponse> GetAsync(bool publicView = false, CancellationToken ct = default)
        {
            // Query() = read-only (no tracking).
            var settings = await _unitOfWork.GetRepository<GymSettings>().Query()
                .FirstOrDefaultAsync(s => s.Id == GymSettings.SingletonId, ct)
                ?? throw MissingRow();

            return await BuildResponseAsync(settings, publicView, ct);
        }

        public async Task<BusinessRulesDto> GetRulesAsync(CancellationToken ct = default)
            => (await _cache.GetAsync(ct)).Rules;

        public async Task<Result<GymSettingsResponse>> UpdateAsync(UpdateGymSettingsRequest request, CancellationToken ct = default)
        {
            // The validator already checked the request (400 if invalid). Here we only clean and save.
            var settings = await LoadForUpdateAsync(ct);
            var before = AuditDiff.Snapshot(settings);

            // Required texts are trimmed; optional ones become null when empty
            // (e.g. no Instagram link = the website hides the Instagram icon).
            settings.GymName = request.GymName.Trim();
            settings.Phone = request.Phone.Trim();
            settings.WhatsApp = GymSettingsRules.Clean(request.WhatsApp);
            settings.Email = request.Email.Trim();
            settings.Address = request.Address.Trim();
            settings.MapUrl = GymSettingsRules.Clean(request.MapUrl);
            settings.FacebookUrl = GymSettingsRules.Clean(request.FacebookUrl);
            settings.InstagramUrl = GymSettingsRules.Clean(request.InstagramUrl);

            settings.TaglineEn = GymSettingsRules.Clean(request.TaglineEn);
            settings.TaglineAr = GymSettingsRules.Clean(request.TaglineAr);
            settings.HeroTitleEn = GymSettingsRules.Clean(request.HeroTitleEn);
            settings.HeroTitleAr = GymSettingsRules.Clean(request.HeroTitleAr);
            settings.HeroSubtitleEn = GymSettingsRules.Clean(request.HeroSubtitleEn);
            settings.HeroSubtitleAr = GymSettingsRules.Clean(request.HeroSubtitleAr);
            settings.AboutEn = GymSettingsRules.Clean(request.AboutEn);
            settings.AboutAr = GymSettingsRules.Clean(request.AboutAr);
            settings.BrandColor = GymSettingsRules.Clean(request.BrandColor)?.ToUpperInvariant();
            settings.MapEmbedUrl = GymSettingsRules.Clean(request.MapEmbedUrl);

            RecordSettings(AuditActions.SettingsGymUpdated, "Gym details and website texts updated", before, AuditDiff.Snapshot(settings));
            return await SaveAsync(settings, ct);
        }

        public async Task<Result<GymSettingsResponse>> UpdateHoursAsync(UpdateOpeningHoursRequest request, CancellationToken ct = default)
        {
            var settings = await LoadForUpdateAsync(ct);

            // The 7 rows always exist: update them in place (one per day).
            var days = await _unitOfWork.GetRepository<OpeningHours>().Query(asTracking: true).ToListAsync(ct);
            var specialRepo = _unitOfWork.GetRepository<SpecialHours>();
            var oldSpecial = await specialRepo.Query(asTracking: true).ToListAsync(ct);
            var before = HoursSnapshot(days, oldSpecial);

            foreach (var dto in request.OpeningHours)
            {
                var row = days.FirstOrDefault(d => d.Day == dto.Day);
                if (row is null)
                {
                    row = new OpeningHours { Day = dto.Day };
                    _unitOfWork.GetRepository<OpeningHours>().Add(row);
                }

                row.OpensAt = dto.OpensAt;
                row.ClosesAt = dto.ClosesAt;
            }

            // Special hours: the list replaces the old one (a small list, so delete + insert is simplest).
            foreach (var old in oldSpecial)
                specialRepo.Remove(old);

            var newSpecial = new List<SpecialHours>();
            foreach (var dto in request.SpecialHours.OrderBy(s => s.StartDate))
            {
                var special = new SpecialHours
                {
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate,
                    LabelEn = GymSettingsRules.Clean(dto.LabelEn),
                    LabelAr = GymSettingsRules.Clean(dto.LabelAr),
                    OpensAt = dto.OpensAt,
                    ClosesAt = dto.ClosesAt,
                };
                specialRepo.Add(special);
                newSpecial.Add(special);
            }

            RecordSettings(AuditActions.SettingsHoursUpdated, "Opening hours updated", before, HoursSnapshot(days, newSpecial));

            // Touch the settings row so UpdatedAt shows when anything on the page changed.
            settings.UpdatedAt = _clock.UtcNow;

            return await SaveAsync(settings, ct);
        }

        public async Task<Result<GymSettingsResponse>> UpdateRulesAsync(BusinessRulesDto request, CancellationToken ct = default)
        {
            var settings = await LoadForUpdateAsync(ct);
            var before = AuditDiff.Snapshot(settings);

            settings.MaxSessionCapacity = request.MaxSessionCapacity;
            settings.MinSessionMinutes = request.MinSessionMinutes;
            settings.MaxSessionMinutes = request.MaxSessionMinutes;
            settings.CancellationDeadlineHours = request.CancellationDeadlineHours;
            settings.MinFreezeDays = request.MinFreezeDays;
            settings.MaxFreezeDays = request.MaxFreezeDays;
            settings.MaxTotalFreezeDays = request.MaxTotalFreezeDays;
            settings.ExpiryReminderDays = request.ExpiryReminderDays;
            settings.MaxStartDelayDays = request.MaxStartDelayDays;

            RecordSettings(AuditActions.SettingsRulesUpdated, "Business rules updated", before, AuditDiff.Snapshot(settings));
            return await SaveAsync(settings, ct);
        }

        public Task<Result<GymSettingsResponse>> SetLogoAsync(Stream content, long length, CancellationToken ct = default)
            => SetImageAsync(content, length, s => s.LogoFile, (s, f) => s.LogoFile = f, ct);

        public Task<Result<GymSettingsResponse>> DeleteLogoAsync(CancellationToken ct = default)
            => DeleteImageAsync(s => s.LogoFile, (s, f) => s.LogoFile = f, ct);

        public Task<Result<GymSettingsResponse>> SetHeroImageAsync(Stream content, long length, CancellationToken ct = default)
            => SetImageAsync(content, length, s => s.HeroImageFile, (s, f) => s.HeroImageFile = f, ct);

        public Task<Result<GymSettingsResponse>> DeleteHeroImageAsync(CancellationToken ct = default)
            => DeleteImageAsync(s => s.HeroImageFile, (s, f) => s.HeroImageFile = f, ct);

        public async Task<PaymentSettingsDto> GetPaymentSettingsAsync(CancellationToken ct = default)
            => ToPaymentDto(await LoadForUpdateAsync(ct));

        public async Task<Result<PaymentSettingsDto>> UpdatePaymentSettingsAsync(PaymentSettingsDto request, CancellationToken ct = default)
        {
            var settings = await LoadForUpdateAsync(ct);
            var before = AuditDiff.Snapshot(settings);

            static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            settings.InstaPayEnabled = request.InstaPayEnabled;
            settings.InstaPayAddress = Clean(request.InstaPayAddress);
            settings.WalletEnabled = request.WalletEnabled;
            settings.WalletNumbers = Clean(request.WalletNumbers);
            settings.BankTransferEnabled = request.BankTransferEnabled;
            settings.BankDetailsEn = Clean(request.BankDetailsEn);
            settings.BankDetailsAr = Clean(request.BankDetailsAr);
            settings.PaymentNotesEn = Clean(request.PaymentNotesEn);
            settings.PaymentNotesAr = Clean(request.PaymentNotesAr);

            RecordSettings(AuditActions.SettingsPaymentsUpdated, "Payment methods updated", before, AuditDiff.Snapshot(settings));
            await _unitOfWork.SaveChangesAsync(ct);
            _cache.Invalidate();
            return ToPaymentDto(settings);
        }

        private static PaymentSettingsDto ToPaymentDto(GymSettings s) => new(
            s.InstaPayEnabled, s.InstaPayAddress, s.WalletEnabled, s.WalletNumbers, s.BankTransferEnabled,
            s.BankDetailsEn, s.BankDetailsAr, s.PaymentNotesEn, s.PaymentNotesAr);

        #region Helper Methods

        /// <summary>Adds the audit row (saved with the settings by the next SaveChanges); nothing when nothing changed.</summary>
        private void RecordSettings(string action, string summary, Dictionary<string, string?> before, Dictionary<string, string?> after)
        {
            var changes = AuditDiff.Compare(before, after);
            if (changes.Count > 0)
                _audit.Record(new AuditEntry(action, AuditEntities.GymSettings, null, summary, changes));
        }

        /// <summary>One line per weekday ("06:00-23:00" or "closed") and the special periods as one line.</summary>
        private static Dictionary<string, string?> HoursSnapshot(IEnumerable<OpeningHours> days, IEnumerable<SpecialHours> special)
        {
            static string Times(TimeOnly? opens, TimeOnly? closes)
                => opens is null || closes is null ? "closed" : $"{AuditDiff.Format(opens)}-{AuditDiff.Format(closes)}";

            var values = days.OrderBy(d => d.Day).ToDictionary(d => d.Day.ToString(), d => (string?)Times(d.OpensAt, d.ClosesAt));
            var periods = special.OrderBy(s => s.StartDate)
                .Select(s => $"{AuditDiff.Format(s.StartDate)}..{AuditDiff.Format(s.EndDate)} {Times(s.OpensAt, s.ClosesAt)}"
                             + ((s.LabelEn ?? s.LabelAr) is { } label ? $" ({label})" : ""))
                .ToList();
            values["SpecialHours"] = periods.Count == 0 ? null : string.Join("; ", periods);
            return values;
        }

        /// <summary>Same checks as profile photos (JPG / PNG / WEBP from the real bytes, max 2 MB); the old file is deleted after the save.</summary>
        private async Task<Result<GymSettingsResponse>> SetImageAsync(Stream content, long length,
            Func<GymSettings, string?> get, Action<GymSettings, string?> set, CancellationToken ct)
        {
            var saved = await PhotoUpload.SaveAsync(_fileStorage, content, length, BrandingFolder, ct);
            if (saved.IsFailure)
                return saved.Error;

            var settings = await LoadForUpdateAsync(ct);
            var old = get(settings);
            var before = AuditDiff.Snapshot(settings);
            set(settings, saved.Value);
            RecordSettings(AuditActions.SettingsBrandingUpdated, "Website image changed", before, AuditDiff.Snapshot(settings));
            var response = await SaveAsync(settings, ct);

            if (old is not null)
                await _fileStorage.DeleteAsync(BrandingFolder, old, ct);

            return response;
        }

        private async Task<Result<GymSettingsResponse>> DeleteImageAsync(
            Func<GymSettings, string?> get, Action<GymSettings, string?> set, CancellationToken ct)
        {
            var settings = await LoadForUpdateAsync(ct);
            var old = get(settings);
            if (old is null)
                return await BuildResponseAsync(settings, publicView: false, ct);

            var before = AuditDiff.Snapshot(settings);
            set(settings, null);
            RecordSettings(AuditActions.SettingsBrandingUpdated, "Website image removed", before, AuditDiff.Snapshot(settings));
            var response = await SaveAsync(settings, ct);
            await _fileStorage.DeleteAsync(BrandingFolder, old, ct);
            return response;
        }

        private async Task<GymSettings> LoadForUpdateAsync(CancellationToken ct)
            => await _unitOfWork.GetRepository<GymSettings>().GetByIdAsync(GymSettings.SingletonId, ct)
               ?? throw MissingRow();

        private async Task<GymSettingsResponse> SaveAsync(GymSettings settings, CancellationToken ct)
        {
            // SaveChanges fills UpdatedAt (only when something really changed).
            await _unitOfWork.SaveChangesAsync(ct);

            // Validators and services read the rules / gym name from the cache: refresh it now.
            _cache.Invalidate();

            return await BuildResponseAsync(settings, publicView: false, ct);
        }

        private async Task<GymSettingsResponse> BuildResponseAsync(GymSettings settings, bool publicView, CancellationToken ct)
        {
            var days = await _unitOfWork.GetRepository<OpeningHours>().ListAsync(ct: ct);

            var special = _unitOfWork.GetRepository<SpecialHours>().Query();
            if (publicView)
            {
                // The website only needs periods that haven't ended yet (in the gym's calendar).
                var today = _gymTime.LocalDate(_clock.UtcNow);
                special = special.Where(s => s.EndDate >= today);
            }

            var specialList = await special.OrderBy(s => s.StartDate).ToListAsync(ct);

            return settings.ToResponse(_timeZoneId, days, specialList, file => _fileStorage.GetPublicUrl(BrandingFolder, file));
        }

        private static InvalidOperationException MissingRow()
            => new("The GymSettings row (Id = 1) is missing. Run the database migrations (AddGymSettings creates it).");

        #endregion
    }
}
