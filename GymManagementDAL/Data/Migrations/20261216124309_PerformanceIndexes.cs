using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Data.Migrations
{
    /// <inheritdoc />
    public partial class PerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_PaidAt",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Memberships_EndDate",
                table: "Memberships");

            migrationBuilder.DropIndex(
                name: "IX_Memberships_MemberId_EndDate",
                table: "Memberships");

            migrationBuilder.DropIndex(
                name: "IX_CheckIns_Day",
                table: "CheckIns");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PaidAt",
                table: "Payments",
                column: "PaidAt")
                .Annotation("SqlServer:Include", new[] { "Amount", "Type", "Method", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_EndDate",
                table: "Memberships",
                column: "EndDate")
                .Annotation("SqlServer:Include", new[] { "MemberId", "Status", "StartDate", "FrozenUntil", "PlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_MemberId_EndDate",
                table: "Memberships",
                columns: new[] { "MemberId", "EndDate" })
                .Annotation("SqlServer:Include", new[] { "Status", "StartDate", "FrozenUntil", "PlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_Members_CreatedAt",
                table: "Members",
                column: "CreatedAt",
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Members_Name",
                table: "Members",
                column: "Name",
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_Day_Result",
                table: "CheckIns",
                columns: new[] { "Day", "Result" })
                .Annotation("SqlServer:Include", new[] { "MemberId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_PaidAt",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Memberships_EndDate",
                table: "Memberships");

            migrationBuilder.DropIndex(
                name: "IX_Memberships_MemberId_EndDate",
                table: "Memberships");

            migrationBuilder.DropIndex(
                name: "IX_Members_CreatedAt",
                table: "Members");

            migrationBuilder.DropIndex(
                name: "IX_Members_Name",
                table: "Members");

            migrationBuilder.DropIndex(
                name: "IX_CheckIns_Day_Result",
                table: "CheckIns");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PaidAt",
                table: "Payments",
                column: "PaidAt");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_EndDate",
                table: "Memberships",
                column: "EndDate");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_MemberId_EndDate",
                table: "Memberships",
                columns: new[] { "MemberId", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_Day",
                table: "CheckIns",
                column: "Day");
        }
    }
}
