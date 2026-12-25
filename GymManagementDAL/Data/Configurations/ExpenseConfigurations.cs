using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class ExpenseConfigurations : IEntityTypeConfiguration<Expense>
    {
        public void Configure(EntityTypeBuilder<Expense> builder)
        {
            builder.Property(x => x.Amount).HasPrecision(10, 2);
            builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.Description).HasMaxLength(300).IsUnicode();

            builder.ToTable(t => t.HasCheckConstraint("CK_Expenses_Amount", "Amount > 0"));

            builder.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Reports and the expenses page filter by day; the sums read only these columns.
            builder.HasIndex(x => x.SpentOn)
                .IncludeProperties(x => new { x.Amount, x.Category, x.IsDeleted });

            builder.HasQueryFilter(x => !x.IsDeleted);
        }
    }
}
