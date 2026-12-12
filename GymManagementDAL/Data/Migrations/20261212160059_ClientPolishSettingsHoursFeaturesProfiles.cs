using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClientPolishSettingsHoursFeaturesProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BioAr",
                table: "Trainers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BioEn",
                table: "Trainers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Photo",
                table: "Trainers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Features",
                table: "Plans",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "AboutAr",
                table: "GymSettings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AboutEn",
                table: "GymSettings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BrandColor",
                table: "GymSettings",
                type: "varchar(7)",
                unicode: false,
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CancellationDeadlineHours",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "HeroSubtitleAr",
                table: "GymSettings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeroSubtitleEn",
                table: "GymSettings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeroTitleAr",
                table: "GymSettings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeroTitleEn",
                table: "GymSettings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxFreezeDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "MaxSessionCapacity",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "MaxSessionMinutes",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 240);

            migrationBuilder.AddColumn<int>(
                name: "MaxTotalFreezeDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "MinFreezeDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "MinSessionMinutes",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<string>(
                name: "TaglineAr",
                table: "GymSettings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaglineEn",
                table: "GymSettings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Photo",
                table: "AspNetUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OpeningHours",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Day = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OpensAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    ClosesAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningHours", x => x.Id);
                    table.CheckConstraint("CK_OpeningHours_Times", "(OpensAt IS NULL AND ClosesAt IS NULL) OR (ClosesAt > OpensAt)");
                });

            migrationBuilder.CreateTable(
                name: "SpecialHours",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    LabelAr = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    OpensAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    ClosesAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialHours", x => x.Id);
                    table.CheckConstraint("CK_SpecialHours_Dates", "EndDate >= StartDate");
                    table.CheckConstraint("CK_SpecialHours_Times", "(OpensAt IS NULL AND ClosesAt IS NULL) OR (ClosesAt > OpensAt)");
                });

            migrationBuilder.UpdateData(
                table: "GymSettings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "AboutAr", "AboutEn", "BrandColor", "CancellationDeadlineHours", "HeroSubtitleAr", "HeroSubtitleEn", "HeroTitleAr", "HeroTitleEn", "MaxFreezeDays", "MaxSessionCapacity", "MaxSessionMinutes", "MaxTotalFreezeDays", "MinFreezeDays", "MinSessionMinutes", "TaglineAr", "TaglineEn" },
                values: new object[] { null, null, null, 2, null, null, null, null, 30, 25, 240, 30, 3, 30, null, null });

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_BrandColor",
                table: "GymSettings",
                sql: "BrandColor IS NULL OR (LEN(BrandColor) = 7 AND BrandColor LIKE '#%' AND BrandColor NOT LIKE '#%[^0-9A-Fa-f]%')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_CancellationHours",
                table: "GymSettings",
                sql: "CancellationDeadlineHours BETWEEN 0 AND 72");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_FreezeDays",
                table: "GymSettings",
                sql: "MinFreezeDays >= 1 AND MaxFreezeDays >= MinFreezeDays AND MaxTotalFreezeDays >= MaxFreezeDays");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_SessionCapacity",
                table: "GymSettings",
                sql: "MaxSessionCapacity BETWEEN 1 AND 25");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_SessionMinutes",
                table: "GymSettings",
                sql: "MinSessionMinutes >= 5 AND MaxSessionMinutes >= MinSessionMinutes");

            migrationBuilder.CreateIndex(
                name: "IX_OpeningHours_Day",
                table: "OpeningHours",
                column: "Day",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpecialHours_StartDate",
                table: "SpecialHours",
                column: "StartDate");

            // ---- Data: copy the old "Saturday-Thursday + Friday" hours into one row per day ----
            // (runs before the old columns are dropped; Friday keeps its own hours or stays closed).
            migrationBuilder.SqlDeferred(@"
INSERT INTO OpeningHours (Day, OpensAt, ClosesAt, CreatedAt)
SELECT d.Day,
       CASE WHEN d.Day = 'Friday' THEN s.FridayOpensAt ELSE s.WeekdayOpensAt END,
       CASE WHEN d.Day = 'Friday' THEN s.FridayClosesAt ELSE s.WeekdayClosesAt END,
       SYSUTCDATETIME()
FROM GymSettings s
CROSS JOIN (VALUES ('Saturday'), ('Sunday'), ('Monday'), ('Tuesday'), ('Wednesday'), ('Thursday'), ('Friday')) AS d(Day)
WHERE s.Id = 1
  AND NOT EXISTS (SELECT 1 FROM OpeningHours o WHERE o.Day = d.Day);");

            // ---- The old hours columns are no longer needed ----
            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_FridayHours",
                table: "GymSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_WeekdayHours",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "FridayClosesAt",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "FridayOpensAt",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "WeekdayClosesAt",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "WeekdayOpensAt",
                table: "GymSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "FridayClosesAt",
                table: "GymSettings",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "FridayOpensAt",
                table: "GymSettings",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "WeekdayClosesAt",
                table: "GymSettings",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "WeekdayOpensAt",
                table: "GymSettings",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.UpdateData(
                table: "GymSettings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "FridayClosesAt", "FridayOpensAt", "WeekdayClosesAt", "WeekdayOpensAt" },
                values: new object[] { new TimeOnly(22, 0, 0), new TimeOnly(14, 0, 0), new TimeOnly(23, 0, 0), new TimeOnly(6, 0, 0) });

            // Saturday's hours become the "weekday" hours again; Friday keeps its own (or closed).
            migrationBuilder.SqlDeferred(@"
UPDATE s SET
    WeekdayOpensAt  = COALESCE(sat.OpensAt, '06:00'),
    WeekdayClosesAt = COALESCE(sat.ClosesAt, '23:00'),
    FridayOpensAt   = fri.OpensAt,
    FridayClosesAt  = fri.ClosesAt
FROM GymSettings s
LEFT JOIN OpeningHours sat ON sat.Day = 'Saturday'
LEFT JOIN OpeningHours fri ON fri.Day = 'Friday'
WHERE s.Id = 1;");

            migrationBuilder.DropTable(
                name: "OpeningHours");

            migrationBuilder.DropTable(
                name: "SpecialHours");


            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_BrandColor",
                table: "GymSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_CancellationHours",
                table: "GymSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_FreezeDays",
                table: "GymSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_SessionCapacity",
                table: "GymSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_SessionMinutes",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "BioAr",
                table: "Trainers");

            migrationBuilder.DropColumn(
                name: "BioEn",
                table: "Trainers");

            migrationBuilder.DropColumn(
                name: "Photo",
                table: "Trainers");

            migrationBuilder.DropColumn(
                name: "Features",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "AboutAr",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "AboutEn",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "BrandColor",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "CancellationDeadlineHours",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "HeroSubtitleAr",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "HeroSubtitleEn",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "HeroTitleAr",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "HeroTitleEn",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MaxFreezeDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MaxSessionCapacity",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MaxSessionMinutes",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MaxTotalFreezeDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MinFreezeDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "MinSessionMinutes",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "TaglineAr",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "TaglineEn",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "Photo",
                table: "AspNetUsers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_FridayHours",
                table: "GymSettings",
                sql: "(FridayOpensAt IS NULL AND FridayClosesAt IS NULL) OR (FridayClosesAt > FridayOpensAt)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_WeekdayHours",
                table: "GymSettings",
                sql: "WeekdayClosesAt > WeekdayOpensAt");
        }
    }
}
