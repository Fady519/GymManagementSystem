namespace GymManagementDAL.Entities
{
    public class Category : BaseEntity, ISoftDeletable
    {
        /// <summary>The English name (required); NameAr and the descriptions are optional (the website falls back to the other language).</summary>
        public string Name { get; set; } = null!;
        public string? NameAr { get; set; }
        public string? Description { get; set; }
        public string? DescriptionAr { get; set; }

        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ICollection<Session> Sessions { get; set; } = new List<Session>();

        /// <summary>Trainers whose speciality is this category.</summary>
        public ICollection<Trainer> Trainers { get; set; } = new List<Trainer>();
    }
}
