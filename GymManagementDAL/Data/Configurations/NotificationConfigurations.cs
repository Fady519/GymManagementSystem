using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class NotificationConfigurations : IEntityTypeConfiguration<Notification>
    {
        public void Configure(EntityTypeBuilder<Notification> builder)
        {
            builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(40);
            builder.Property(x => x.Payload).HasMaxLength(2000).IsUnicode();
            builder.Property(x => x.Link).HasMaxLength(300).IsUnicode(false);

            // The bell lists the newest first.
            builder.HasIndex(x => x.CreatedAt);
        }
    }

    internal class NotificationReadConfigurations : IEntityTypeConfiguration<NotificationRead>
    {
        public void Configure(EntityTypeBuilder<NotificationRead> builder)
        {
            builder.HasKey(x => new { x.NotificationId, x.UserId });

            builder.HasOne(x => x.Notification).WithMany(n => n.Reads)
                .HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => x.UserId);
        }
    }
}
