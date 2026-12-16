using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using GymManagementBLL.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GymManagementBLL.Common
{
    /// <summary>The settings that many services need on almost every request (gym name, brand colour, rules).</summary>
    /// <param name="LogoFile">Uploaded logo file name (uploads/branding), or null.</param>
    public sealed record GymSnapshot(string GymName, string? BrandColor, BusinessRulesDto Rules, string? LogoFile = null,
        string? Address = null, string? Phone = null, string? Email = null);

    /// <summary>
    /// Keeps the gym's name and business rules in memory, so validators and services don't read the
    /// GymSettings row on every request. GymSettingsService calls <see cref="Invalidate"/> after every
    /// change, and the copy also expires after Caching:SettingsSeconds (default 60 s): the safety net if the row
    /// is edited by hand, and the longest a second API instance without Redis keeps showing the old settings.
    /// With Redis, Invalidate also tells every other instance to drop its copy (see IGymSettingsChangeBroadcaster).
    /// </summary>
    public interface IGymSettingsCache
    {
        /// <summary>Synchronous read for FluentValidation constructors (loads from the database on a miss).</summary>
        GymSnapshot Get();

        Task<GymSnapshot> GetAsync(CancellationToken ct = default);

        /// <summary>The settings changed: drops this instance's copy and tells the other instances (if any).</summary>
        void Invalidate();

        /// <summary>Drops this instance's copy only (another instance announced a change).</summary>
        void InvalidateLocal();
    }

    /// <summary>
    /// Tells the other API instances that the gym settings changed (e.g. Redis pub/sub). Optional: with one
    /// instance nothing is registered. Must not throw or block: a failed broadcast only means the other
    /// instances refresh when their copy expires.
    /// </summary>
    public interface IGymSettingsChangeBroadcaster
    {
        void SettingsChanged();
    }

    public sealed class GymSettingsCache(
        IServiceScopeFactory scopeFactory,
        IOptions<CachingOptions>? options = null,
        IEnumerable<IGymSettingsChangeBroadcaster>? broadcasters = null,
        ILogger<GymSettingsCache>? logger = null) : IGymSettingsCache
    {
        private readonly TimeSpan _lifetime = TimeSpan.FromSeconds((options?.Value ?? new CachingOptions()).SettingsSeconds);
        private readonly IGymSettingsChangeBroadcaster[] _broadcasters = broadcasters?.ToArray() ?? [];
        private readonly ILogger _logger = (ILogger?)logger ?? NullLogger.Instance;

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

        public void Invalidate()
        {
            InvalidateLocal();

            foreach (var broadcaster in _broadcasters)
            {
                try
                {
                    broadcaster.SettingsChanged();
                }
                catch (Exception ex)
                {
                    // The save already succeeded; the other instances catch up when their copy expires.
                    _logger.LogWarning(ex, "Could not tell the other instances that the gym settings changed");
                }
            }
        }

        public void InvalidateLocal() => _entry = null;

        private GymSnapshot Store(GymSnapshot value)
        {
            _entry = new Entry(value, DateTime.UtcNow.Add(_lifetime));
            return value;
        }

        private static IQueryable<GymSnapshot> Project(IQueryable<GymSettings> settings)
            => settings.Select(s => new GymSnapshot(s.GymName, s.BrandColor, new BusinessRulesDto(
                s.MaxSessionCapacity, s.MinSessionMinutes, s.MaxSessionMinutes, s.CancellationDeadlineHours,
                s.MinFreezeDays, s.MaxFreezeDays, s.MaxTotalFreezeDays, s.ExpiryReminderDays, s.MaxStartDelayDays),
                s.LogoFile, s.Address, s.Phone, s.Email));

        private static InvalidOperationException MissingRow()
            => new("The GymSettings row (Id = 1) is missing. Run the database migrations (AddGymSettings creates it).");
    }
}
