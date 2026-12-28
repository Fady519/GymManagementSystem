namespace GymManagementAPI.Infrastructure.Demo
{
    /// <summary>
    /// "DemoMode" section: only for the public demo (the live demo of this project). A gym's own server leaves it off.
    /// </summary>
    public sealed class DemoModeOptions
    {
        public const string SectionName = "DemoMode";

        /// <summary>
        /// Read-only demo: the demo logins (@demo.gym) can open every page but change nothing, and visitors can't
        /// register or ask for password emails. Other accounts (the site's real owner) work normally.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Keeps the demo complete and current: adds the demo owner, expenses and part payments once, and moves
        /// the demo's dates forward every day (see DemoShowcase). Off in the tests (they share one database).
        /// </summary>
        public bool Maintain { get; set; }
    }
}
