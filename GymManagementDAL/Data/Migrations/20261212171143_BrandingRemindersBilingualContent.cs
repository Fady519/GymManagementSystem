using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Data.Migrations
{
    /// <inheritdoc />
    public partial class BrandingRemindersBilingualContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DescriptionAr",
                table: "Sessions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionAr",
                table: "Plans",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameAr",
                table: "Plans",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiryReminderSentAt",
                table: "Memberships",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanNameAr",
                table: "Memberships",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExpiryReminderDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<string>(
                name: "HeroImageFile",
                table: "GymSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LogoFile",
                table: "GymSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MapEmbedUrl",
                table: "GymSettings",
                type: "varchar(1000)",
                unicode: false,
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Categories",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionAr",
                table: "Categories",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameAr",
                table: "Categories",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredLanguage",
                table: "AspNetUsers",
                type: "varchar(5)",
                unicode: false,
                maxLength: 5,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.UpdateData(
                table: "GymSettings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ExpiryReminderDays", "HeroImageFile", "LogoFile", "MapEmbedUrl" },
                values: new object[] { 3, null, null, null });

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_ExpiryReminderDays",
                table: "GymSettings",
                sql: "ExpiryReminderDays BETWEEN 0 AND 30");

            // ---- Data: Arabic names for the plans and programs the app seeds (only where none is set yet).
            // Anything the gym added itself keeps NameAr = NULL and the website shows the English name.
            migrationBuilder.SqlDeferred(@"
UPDATE p SET p.NameAr = v.NameAr, p.DescriptionAr = COALESCE(p.DescriptionAr, v.DescriptionAr)
FROM Plans p
JOIN (VALUES
    (N'Basic Plan',    N'الباقة الأساسية',  N'استخدام أجهزة الصالة خلال ساعات العمل'),
    (N'Standard Plan', N'الباقة القياسية', N'أجهزة الصالة وحصتان جماعيتان أسبوعيًا'),
    (N'Premium Plan',  N'الباقة المميزة',  N'استخدام غير محدود للأجهزة والحصص والساونا'),
    (N'Annual Plan',   N'الباقة السنوية',  N'اشتراك عام كامل مع جلسات مدرب شخصي')
) AS v(Name, NameAr, DescriptionAr) ON v.Name = p.Name
WHERE p.NameAr IS NULL;

UPDATE c SET c.NameAr = v.NameAr
FROM Categories c
JOIN (VALUES
    (N'General Fitness', N'لياقة عامة'),
    (N'Yoga',            N'يوجا'),
    (N'Boxing',          N'ملاكمة'),
    (N'CrossFit',        N'كروس فت')
) AS v(Name, NameAr) ON v.Name = c.Name
WHERE c.NameAr IS NULL;

-- Memberships keep a snapshot of the plan name: copy the Arabic name too (when the snapshot still matches).
UPDATE m SET m.PlanNameAr = p.NameAr
FROM Memberships m
JOIN Plans p ON p.Id = m.PlanId
WHERE m.PlanNameAr IS NULL AND p.NameAr IS NOT NULL AND m.PlanName = p.Name;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_ExpiryReminderDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "DescriptionAr",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "DescriptionAr",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "NameAr",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "ExpiryReminderSentAt",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "PlanNameAr",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "ExpiryReminderDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "HeroImageFile",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "LogoFile",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MapEmbedUrl",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "DescriptionAr",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "NameAr",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "PreferredLanguage",
                table: "AspNetUsers");
        }
    }
}
