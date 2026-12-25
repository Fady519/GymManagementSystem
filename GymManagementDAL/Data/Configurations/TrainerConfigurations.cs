using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class TrainerConfigurations : GymUserConfigurations<Trainer>
    {
        protected override string TableName => "Trainers";

        public override void Configure(EntityTypeBuilder<Trainer> builder)
        {
            base.Configure(builder);

            // Optional for members only (see GymUser): a trainer always has them.
            builder.Property(x => x.Email).IsRequired();
            builder.Property(x => x.DateOfBirth).IsRequired();
            builder.Property(x => x.Gender).IsRequired();

            builder.Property(x => x.Photo).HasMaxLength(200);
            builder.Property(x => x.BioEn).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.BioAr).HasMaxLength(300).IsUnicode();

            // Restrict: a category that trainers use can't be hard-deleted.
            builder.HasOne(x => x.Category)
                .WithMany(c => c.Trainers)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // One login account per trainer (created by an admin in B4).
            builder.HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
            builder.HasOne<ApplicationUser>()
                .WithOne()
                .HasForeignKey<Trainer>(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
