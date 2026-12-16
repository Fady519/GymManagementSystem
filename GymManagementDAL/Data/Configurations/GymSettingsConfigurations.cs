using GymManagementDAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymManagementDAL.Data.Configurations
{
    internal class GymSettingsConfigurations : IEntityTypeConfiguration<GymSettings>
    {
        public void Configure(EntityTypeBuilder<GymSettings> builder)
        {
            builder.ToTable("GymSettings", t =>
            {
                // Only one row may ever exist.
                t.HasCheckConstraint("CK_GymSettings_SingleRow", "Id = 1");
                t.HasCheckConstraint("CK_GymSettings_Email", "Email LIKE '_%@_%._%'");

                // The validator gives friendly messages; these are the safety net.
                t.HasCheckConstraint("CK_GymSettings_SessionCapacity", "MaxSessionCapacity BETWEEN 1 AND 25");
                t.HasCheckConstraint("CK_GymSettings_SessionMinutes", "MinSessionMinutes >= 5 AND MaxSessionMinutes >= MinSessionMinutes");
                t.HasCheckConstraint("CK_GymSettings_CancellationHours", "CancellationDeadlineHours BETWEEN 0 AND 72");
                t.HasCheckConstraint("CK_GymSettings_ExpiryReminderDays", "ExpiryReminderDays BETWEEN 0 AND 30");
                t.HasCheckConstraint("CK_GymSettings_MaxStartDelayDays", "MaxStartDelayDays BETWEEN 0 AND 365");
                t.HasCheckConstraint("CK_GymSettings_FreezeDays",
                    "MinFreezeDays >= 1 AND MaxFreezeDays >= MinFreezeDays AND MaxTotalFreezeDays >= MaxFreezeDays");
                t.HasCheckConstraint("CK_GymSettings_BrandColor",
                    "BrandColor IS NULL OR (LEN(BrandColor) = 7 AND BrandColor LIKE '#%' AND BrandColor NOT LIKE '#%[^0-9A-Fa-f]%')");
            });

            // We always use Id = 1, so SQL Server must not generate it.
            builder.Property(x => x.Id).ValueGeneratedNever();

            // nvarchar = Unicode, so Arabic text is stored correctly. URLs too: a pasted Google Maps
            // link can contain Arabic words. Phones and emails are always ASCII, so varchar is enough.
            builder.Property(x => x.GymName).HasMaxLength(100).IsUnicode();
            builder.Property(x => x.Phone).HasMaxLength(20).IsUnicode(false);
            builder.Property(x => x.WhatsApp).HasMaxLength(20).IsUnicode(false);
            builder.Property(x => x.Email).HasMaxLength(100).IsUnicode(false);
            builder.Property(x => x.Address).HasMaxLength(200).IsUnicode();
            builder.Property(x => x.MapUrl).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.FacebookUrl).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.InstagramUrl).HasMaxLength(300).IsUnicode();

            builder.Property(x => x.TaglineEn).HasMaxLength(120).IsUnicode();
            builder.Property(x => x.TaglineAr).HasMaxLength(120).IsUnicode();
            builder.Property(x => x.HeroTitleEn).HasMaxLength(120).IsUnicode();
            builder.Property(x => x.HeroTitleAr).HasMaxLength(120).IsUnicode();
            builder.Property(x => x.HeroSubtitleEn).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.HeroSubtitleAr).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.AboutEn).HasMaxLength(1000).IsUnicode();
            builder.Property(x => x.AboutAr).HasMaxLength(1000).IsUnicode();
            builder.Property(x => x.BrandColor).HasMaxLength(7).IsUnicode(false);
            builder.Property(x => x.LogoFile).HasMaxLength(200);
            builder.Property(x => x.HeroImageFile).HasMaxLength(200);
            builder.Property(x => x.MapEmbedUrl).HasMaxLength(1000).IsUnicode(false);
            builder.Property(x => x.ExpiryReminderDays).HasDefaultValue(3);
            builder.Property(x => x.MaxStartDelayDays).HasDefaultValue(30);

            // Self-service payment instructions (all methods off until the admin fills them in).
            builder.Property(x => x.InstaPayEnabled).HasDefaultValue(false);
            builder.Property(x => x.InstaPayAddress).HasMaxLength(100).IsUnicode();
            builder.Property(x => x.WalletEnabled).HasDefaultValue(false);
            builder.Property(x => x.WalletNumbers).HasMaxLength(300).IsUnicode();
            builder.Property(x => x.BankTransferEnabled).HasDefaultValue(false);
            builder.Property(x => x.BankDetailsEn).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.BankDetailsAr).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.PaymentNotesEn).HasMaxLength(500).IsUnicode();
            builder.Property(x => x.PaymentNotesAr).HasMaxLength(500).IsUnicode();

            // Defaults = the old appsettings values (SessionRules / MembershipRules), so an existing
            // database gets exactly the rules it had before.
            builder.Property(x => x.MaxSessionCapacity).HasDefaultValue(25);
            builder.Property(x => x.MinSessionMinutes).HasDefaultValue(30);
            builder.Property(x => x.MaxSessionMinutes).HasDefaultValue(240);
            builder.Property(x => x.CancellationDeadlineHours).HasDefaultValue(2);
            builder.Property(x => x.MinFreezeDays).HasDefaultValue(3);
            builder.Property(x => x.MaxFreezeDays).HasDefaultValue(30);
            builder.Property(x => x.MaxTotalFreezeDays).HasDefaultValue(30);

            // The single row is created by the migration, so it exists in every environment
            // (dev, tests, production). CreatedAt is a fixed value so the model snapshot never changes.
            builder.HasData(new GymSettings
            {
                Id = GymSettings.SingletonId,
                GymName = "Power Fitness",
                Phone = "+20 100 555 0199",
                WhatsApp = "+20 100 555 0199",
                Email = "hello@powerfitness.eg",
                Address = "12 Abbas El Akkad St, Nasr City, Cairo",
                MapUrl = "https://maps.google.com/?q=Abbas+El+Akkad+Nasr+City+Cairo",
                FacebookUrl = null,
                InstagramUrl = null,
                MaxSessionCapacity = 25,
                MinSessionMinutes = 30,
                MaxSessionMinutes = 240,
                CancellationDeadlineHours = 2,
                MinFreezeDays = 3,
                MaxFreezeDays = 30,
                MaxTotalFreezeDays = 30,
                ExpiryReminderDays = 3,
                MaxStartDelayDays = 30,
                CreatedAt = new DateTime(2026, 10, 8, 0, 0, 0, DateTimeKind.Utc),
            });
        }
    }

    internal class OpeningHoursConfigurations : IEntityTypeConfiguration<OpeningHours>
    {
        public void Configure(EntityTypeBuilder<OpeningHours> builder)
        {
            builder.ToTable("OpeningHours", t =>
            {
                // Closed (both empty), or open with closing after opening (same day).
                t.HasCheckConstraint("CK_OpeningHours_Times",
                    "(OpensAt IS NULL AND ClosesAt IS NULL) OR (ClosesAt > OpensAt)");
            });

            // Stored as text ("Saturday") like every other enum column.
            builder.Property(x => x.Day).HasConversion<string>().HasMaxLength(10);
            builder.HasIndex(x => x.Day).IsUnique();
        }
    }

    internal class SpecialHoursConfigurations : IEntityTypeConfiguration<SpecialHours>
    {
        public void Configure(EntityTypeBuilder<SpecialHours> builder)
        {
            builder.ToTable("SpecialHours", t =>
            {
                t.HasCheckConstraint("CK_SpecialHours_Dates", "EndDate >= StartDate");
                t.HasCheckConstraint("CK_SpecialHours_Times",
                    "(OpensAt IS NULL AND ClosesAt IS NULL) OR (ClosesAt > OpensAt)");
            });

            builder.Property(x => x.LabelEn).HasMaxLength(60).IsUnicode();
            builder.Property(x => x.LabelAr).HasMaxLength(60).IsUnicode();
            builder.HasIndex(x => x.StartDate);
        }
    }
}
