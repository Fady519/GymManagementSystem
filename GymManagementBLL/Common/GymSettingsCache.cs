using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagementBLL.Common
{
    /// <summary>The settings that many services need on almost every request (gym name, brand colour, rules).</summary>
    /// <param name="LogoFile">Uploaded logo file name (uploads/branding), or null.</param>
    public sealed record GymSnapshot(string GymName, string? BrandColor, BusinessRulesDto Rules, string? LogoFile = null,
        string? Address = null, string? Phone = null, string? Email = null);

    /// <summary>
    /// Keeps the gym's name and business rules in memory, so validators and services don't read the
    /// GymSettings row on every request. GymSettingsService calls <see cref="Invalidate"/> after every
    /// change, and the copy also expires after a few minutes (safety net if the row is edited by hand).
    /// </summary>
    public interface IGymSettingsCache
    {
        /// <summary>Synchronous read for FluentValidation constructors (loads from the database on a miss).</summary>
        GymSnapshot Get();

        Task<GymSnapshot> GetAsync(CancellationToken ct = default);

        void Invalidate();
    }

    public sealed class GymSettingsCache(IServiceScopeFactory scopeFactory) : IGymSettingsCache
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

        private sealed record Entry(GymSnapshot Value, DateTime ExpiresAtUtc);

        private volatile Entry? _entry;

        public GymSnapshot Get()
        {
            var entry = _entry;
            if (entry is not null && entry.ExpiresAtUtc > DateTime.UtcNow)
                return entry.Value;

            using var scope = scopeFactory.CreateScope();
            var value = Project(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .GetRepository<GymSettings>().Query()
                .Where(s => s.Id == GymSettings.SingletonId))
                .FirstOrDefault() ?? throw MissingRow();

            return Store(value);
        }

        public async Task<GymSnapshot> GetAsync(CancellationToken ct = default)
        {
            var entry = _entry;
            if (entry is not null && entry.ExpiresAtUtc > DateTime.UtcNow)
                return entry.Value;

            await using var scope = scopeFactory.CreateAsyncScope();
            var query = Project(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .GetRepository<GymSettings>().Query()
                .Where(s => s.Id == GymSettings.SingletonId));

            var value = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
                .FirstOrDefaultAsync(query, ct) ?? throw MissingRow();

            return Store(value);
        }

        public void Invalidate() => _entry = null;

        private GymSnapshot Store(GymSnapshot value)
        {
            _entry = new Entry(value, DateTime.UtcNow.Add(Lifetime));
            return value;
        }

        private static IQueryable<GymSnapshot> Project(IQueryable<GymSettings> settings)
            => settings.Select(s => new GymSnapshot(s.GymName, s.BrandColor, new BusinessRulesDto(
                s.MaxSessionCapacity, s.MinSessionMinutes, s.MaxSessionMinutes, s.CancellationDeadlineHours,
                s.MinFreezeDays, s.MaxFreezeDays, s.MaxTotalFreezeDays, s.ExpiryReminderDays),
                s.LogoFile, s.Address, s.Phone, s.Email));

        private static InvalidOperationException MissingRow()
            => new("The GymSettings row (Id = 1) is missing. Run the database migrations (AddGymSettings creates it).");
    }
}
