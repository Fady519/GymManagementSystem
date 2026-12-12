using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;

namespace GymManagementDAL.Data.Migrations
{
    internal static class MigrationBuilderExtensions
    {
        /// <summary>
        /// Like migrationBuilder.Sql, but the statement runs through EXEC(N'...').
        /// Why: production is updated with an idempotent script (dotnet ef migrations script --idempotent), where every
        /// migration sits inside "IF NOT EXISTS (...) BEGIN ... END". SQL Server compiles the whole batch first, so a plain
        /// UPDATE that names a column a LATER migration dropped (e.g. Members.JoinDate) fails to compile on an up-to-date
        /// database even though it would never run. Inside EXEC the text is only compiled when it really runs.
        /// On a normal "database update" the result is exactly the same as Sql().
        /// </summary>
        public static OperationBuilder<SqlOperation> SqlDeferred(this MigrationBuilder migrationBuilder, string sql)
            => migrationBuilder.Sql("EXEC(N'" + sql.Replace("'", "''") + "');");
    }
}
