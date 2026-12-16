using System.ComponentModel.DataAnnotations;

namespace GymManagementBLL.Options
{
    /// <summary>"Caching" config section: lifetimes of the in-memory caches.</summary>
    public sealed class CachingOptions
    {
        public const string SectionName = "Caching";

        /// <summary>
        /// How long an instance keeps the gym settings (name, rules, brand colour) in memory, in seconds.
        /// Saving the settings clears the copy at once on the instance that saved them (and on every instance
        /// when Redis is configured). Without Redis, another API instance sees the change after at most this long,
        /// so it is kept short (default 60 s); one small query per minute per instance costs nothing.
        /// </summary>
        [Range(1, 86400)]
        public int SettingsSeconds { get; set; } = 60;
    }
}
