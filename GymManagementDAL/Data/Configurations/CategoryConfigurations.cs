using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class CategoryConfigurations : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.Property(x => x.Name).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.NameAr).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.Description).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.DescriptionAr).HasMaxLength(300).IsUnicode();

            builder.HasIndex(x => x.Name).IsUnique().HasFilter("[IsDeleted] = 0");

            builder.HasQueryFilter(x => !x.IsDeleted);
        }
    }
}
