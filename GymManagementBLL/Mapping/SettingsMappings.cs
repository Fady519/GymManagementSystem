using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities;

namespace GymManagementBLL.Mapping
{
    /// <summary>Explicit entity → DTO mapping for the gym settings.</summary>
    public static class SettingsMappings
    {
        /// <summary>Saturday first: the Egyptian week (also the order of the admin form).</summary>
        public static readonly DayOfWeek[] WeekOrder =
        [
            DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday,
            DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
        ];

        public static BusinessRulesDto ToRules(this GymSettings s) => new(
            s.MaxSessionCapacity,
            s.MinSessionMinutes,
            s.MaxSessionMinutes,
            s.CancellationDeadlineHours,
            s.MinFreezeDays,
            s.MaxFreezeDays,
            s.MaxTotalFreezeDays,
            s.ExpiryReminderDays,
            s.MaxStartDelayDays);

        public static GymSettingsResponse ToResponse(this GymSettings settings, string timeZoneId,
            IEnumerable<OpeningHours> days, IEnumerable<SpecialHours> special, Func<string, string> brandingUrl)
        {
            var byDay = days.ToDictionary(d => d.Day);

            // Always 7 rows; a missing row (not migrated yet) shows as closed.
            var week = WeekOrder
                .Select(day => byDay.TryGetValue(day, out var row)
                    ? new OpeningHoursDto(day, row.OpensAt, row.ClosesAt)
                    : new OpeningHoursDto(day, null, null))
                .ToList();

            var specialHours = special
                .Select(s => new SpecialHoursDto(s.StartDate, s.EndDate, s.LabelEn, s.LabelAr, s.OpensAt, s.ClosesAt))
                .ToList();

            return new GymSettingsResponse(
                settings.GymName,
                settings.Phone,
                settings.WhatsApp,
                settings.Email,
                settings.Address,
                settings.MapUrl,
                settings.FacebookUrl,
                settings.InstagramUrl,
                settings.TaglineEn,
                settings.TaglineAr,
                settings.HeroTitleEn,
                settings.HeroTitleAr,
                settings.HeroSubtitleEn,
                settings.HeroSubtitleAr,
                settings.AboutEn,
                settings.AboutAr,
                settings.BrandColor,
                settings.LogoFile is null ? null : brandingUrl(settings.LogoFile),
                settings.HeroImageFile is null ? null : brandingUrl(settings.HeroImageFile),
                settings.MapEmbedUrl,
                timeZoneId,
                week,
                specialHours,
                settings.ToRules(),
                settings.UpdatedAt);
        }
    }
}
