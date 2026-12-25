using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagementDAL.Data.Migrations
{
    /// <inheritdoc />
    public partial class AmountDue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AmountDue",
                table: "Memberships",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_Due",
                table: "Memberships",
                column: "MemberId",
                filter: "[AmountDue] > 0")
                .Annotation("SqlServer:Include", new[] { "AmountDue", "Status" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Memberships_AmountDue",
                table: "Memberships",
                sql: "AmountDue >= 0 AND AmountDue <= PricePaid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Memberships_Due",
                table: "Memberships");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Memberships_AmountDue",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "AmountDue",
                table: "Memberships");
        }
    }
}
