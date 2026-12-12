namespace GymManagementDAL.Entities
{
    public class Plan : BaseEntity, ISoftDeletable
    {
        /// <summary>The English name (required). NameAr is the optional Arabic name; the website falls back to the other language.</summary>
        public string Name { get; set; } = null!;
        public string? NameAr { get; set; }
        public string Description { get; set; } = null!;
        public string? DescriptionAr { get; set; }
        public int DurationDays { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; }

        /// <summary>
        /// What the plan includes, shown as bullet points on the public plan cards (e.g. "Unlimited classes").
        /// Stored as one JSON column: a short ordered list that is always read and saved with the plan.
        /// </summary>
        public List<PlanFeature> Features { get; set; } = [];

        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ICollection<Membership> Memberships { get; set; } = new List<Membership>();
    }

    /// <summary>One feature line of a plan, one copy per language (the website falls back to the other language).</summary>
    public sealed class PlanFeature
    {
        public string? TextEn { get; set; }
        public string? TextAr { get; set; }
    }
}
