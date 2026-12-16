using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class AuditLogConfigurations : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            builder.Property(x => x.ActorName).HasMaxLength(150).IsUnicode();
            builder.Property(x => x.ActorEmail).HasMaxLength(256);
            builder.Property(x => x.ActorIp).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.Action).HasMaxLength(60).IsUnicode(false);
            builder.Property(x => x.EntityType).HasMaxLength(40).IsUnicode(false);
            builder.Property(x => x.EntityId).HasMaxLength(64).IsUnicode(false);
            builder.Property(x => x.Summary).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.Changes).IsUnicode(); // nvarchar(max): a settings page can change many long texts

            // No foreign key to AspNetUsers on purpose: the log must survive any change to the account
            // (the name / email snapshot says who it was).

            // The page lists the newest first and filters by actor, action or record.
            builder.HasIndex(x => x.CreatedAt);
            builder.HasIndex(x => new { x.EntityType, x.EntityId });
            builder.HasIndex(x => x.ActorUserId);
            builder.HasIndex(x => x.Action);
        }
    }
}
