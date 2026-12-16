using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Data.Migrations
{
    /// <inheritdoc />
    public partial class MembershipStartDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "RequestedStartDate",
                table: "PaymentRequests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxStartDelayDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.UpdateData(
                table: "GymSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "MaxStartDelayDays",
                value: 30);

            migrationBuilder.AddCheckConstraint(
                name: "CK_GymSettings_MaxStartDelayDays",
                table: "GymSettings",
                sql: "MaxStartDelayDays BETWEEN 0 AND 365");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_GymSettings_MaxStartDelayDays",
                table: "GymSettings");

            migrationBuilder.DropColumn(
                name: "RequestedStartDate",
                table: "PaymentRequests");

            migrationBuilder.DropColumn(
                name: "MaxStartDelayDays",
                table: "GymSettings");
        }
    }
}
