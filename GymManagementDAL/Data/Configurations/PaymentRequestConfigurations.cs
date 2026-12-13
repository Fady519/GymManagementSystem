using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class PaymentRequestConfigurations : IEntityTypeConfiguration<PaymentRequest>
    {
        public void Configure(EntityTypeBuilder<PaymentRequest> builder)
        {
            builder.ToTable(t => t.HasCheckConstraint("CK_PaymentRequests_Amount", "Amount > 0"));

            builder.Property(x => x.PlanName).HasMaxLength(100).IsUnicode();
            builder.Property(x => x.PlanNameAr).HasMaxLength(100).IsUnicode();
            builder.Property(x => x.Amount).HasPrecision(10, 2);
            builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.Reference).HasMaxLength(100).IsUnicode();
            builder.Property(x => x.MemberNote).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.ProofFile).HasMaxLength(200);
            builder.Property(x => x.RejectionReason).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.ReviewNote).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.GatewayProvider).HasMaxLength(20).IsUnicode(false);
            builder.Property(x => x.GatewayReference).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.GatewayTransactionId).HasMaxLength(100).IsUnicode(false);
            builder.Property(x => x.RowVersion).IsRowVersion();

            builder.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);

            // The admin inbox lists by status, newest first; the member sees their own requests.
            builder.HasIndex(x => new { x.Status, x.CreatedAt });
            builder.HasIndex(x => x.MemberId);

            // A webhook finds its request by our reference; a transaction is processed only once.
            builder.HasIndex(x => x.GatewayReference).IsUnique().HasFilter("[GatewayReference] IS NOT NULL");
            builder.HasIndex(x => x.GatewayTransactionId).IsUnique().HasFilter("[GatewayTransactionId] IS NOT NULL");
            builder.HasIndex(x => x.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
        }
    }
}
