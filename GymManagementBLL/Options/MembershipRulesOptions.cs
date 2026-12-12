using System.ComponentModel.DataAnnotations;

namespace GymManagementBLL.Options
{
    /// <summary>
    /// Membership settings read from the "MembershipRules" config section.
    /// The freeze limits moved to the gym settings in the database (admins edit them in the dashboard);
    /// only the default "expiring soon" window of the API stays here.
    /// </summary>
    public sealed class MembershipRulesOptions
    {
        public const string SectionName = "MembershipRules";

        /// <summary>"Expiring soon" = ends within this many days (default of GET /api/memberships/expiring-soon).</summary>
        [Range(1, 60)]
        public int ExpiringSoonDays { get; set; } = 7;
    }
}
