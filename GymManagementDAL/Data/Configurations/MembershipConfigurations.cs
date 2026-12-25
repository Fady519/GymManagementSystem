using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class MembershipConfigurations : IEntityTypeConfiguration<Membership>
    {
        public void Configure(EntityTypeBuilder<Membership> builder)
        {
            // Own Id as primary key (BaseEntity.Id). The old key (MemberId, PlanId)
            // made it impossible to renew the same plan twice.

            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

            builder.Property(x => x.PlanName).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.PlanNameAr).HasMaxLength(50).IsUnicode();
            builder.Property(x => x.PricePaid).HasPrecision(10, 2);
            builder.Property(x => x.AmountDue).HasPrecision(10, 2).HasDefaultValue(0m);
            builder.Property(x => x.CancellationReason).HasMaxLength(200).IsUnicode();
            builder.Property(x => x.TotalFrozenDays).HasDefaultValue(0);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Memberships_EndDate", "EndDate > StartDate");
                t.HasCheckConstraint("CK_Memberships_PricePaid", "PricePaid >= 0");
                t.HasCheckConstraint("CK_Memberships_AmountDue", "AmountDue >= 0 AND AmountDue <= PricePaid");
                t.HasCheckConstraint("CK_Memberships_DurationDays", "DurationDays BETWEEN 1 AND 365");
                t.HasCheckConstraint("CK_Memberships_TotalFrozenDays", "TotalFrozenDays >= 0");

                // A frozen membership must know until when it is frozen.
                t.HasCheckConstraint("CK_Memberships_FrozenUntil", "Status <> 'Frozen' OR FrozenUntil IS NOT NULL");
            });

            builder.HasOne(x => x.Member)
                .WithMany(m => m.Memberships)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Plan)
                .WithMany(p => p.Memberships)
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);

            // "Does this member have an active membership?" is the most common query.
            // Phase 7 load test: the "running membership" check (status, start, frozen) is answered from the index
            // alone (INCLUDE), without a lookup per row; it runs for every member row of the members list and dashboard.
            builder.HasIndex(x => new { x.MemberId, x.EndDate })
                .IncludeProperties(x => new { x.Status, x.StartDate, x.FrozenUntil, x.PlanId });

            // B9 performance review: "expiring soon" and the dashboard filter by EndDate for ALL members
            // (EndDate is the 2nd column above, so that index can't help), and the list sorts by CreatedAt.
            builder.HasIndex(x => x.EndDate)
                .IncludeProperties(x => new { x.MemberId, x.Status, x.StartDate, x.FrozenUntil, x.PlanId });
            builder.HasIndex(x => x.CreatedAt);

            // "Who owes money" (list filter, owner's total): only the few rows with something due.
            builder.HasIndex(x => x.MemberId).HasFilter("[AmountDue] > 0").HasDatabaseName("IX_Memberships_Due")
                .IncludeProperties(x => new { x.AmountDue, x.Status });
        }
    }
}
