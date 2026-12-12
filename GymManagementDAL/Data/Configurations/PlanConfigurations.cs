using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;

namespace GymManagementDAL.Data.Configurations
{
    internal class PlanConfigurations : IEntityTypeConfiguration<Plan>
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public void Configure(EntityTypeBuilder<Plan> builder)
        {
            builder.Property(x => x.Name).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.Description).HasMaxLength(200).IsUnicode();
            builder.Property(x => x.NameAr).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.DescriptionAr).HasMaxLength(200).IsUnicode();
            builder.Property(x => x.Price).HasPrecision(10, 2);

            // Feature lines as a JSON array in one nvarchar column ([{"textEn":"...","textAr":"..."}]).
            // The comparer compares the JSON text, so editing one line marks the column as changed.
            builder.Property(x => x.Features)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, Json),
                    v => string.IsNullOrEmpty(v) ? new List<PlanFeature>() : JsonSerializer.Deserialize<List<PlanFeature>>(v, Json) ?? new List<PlanFeature>(),
                    new ValueComparer<List<PlanFeature>>(
                        (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                        v => JsonSerializer.Serialize(v, Json).GetHashCode(),
                        v => JsonSerializer.Deserialize<List<PlanFeature>>(JsonSerializer.Serialize(v, Json), Json)!))
                .HasMaxLength(4000)
                .IsUnicode();

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Plans_DurationDays", "DurationDays BETWEEN 1 AND 365");
                t.HasCheckConstraint("CK_Plans_Price", "Price > 0");
            });

            builder.HasIndex(x => x.Name).IsUnique().HasFilter("[IsDeleted] = 0");

            builder.HasQueryFilter(x => !x.IsDeleted);
        }
    }
}
