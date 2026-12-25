namespace GymManagement.Tests.Infrastructure
{
    /// <summary>
    /// The SQL Server the tests use. By default the local instance with Windows login (Server=.).
    /// Set GYM_TEST_SQL to another server's connection string without a database, e.g.
    /// "Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=true", to run the tests against
    /// SQL Server in Docker (on Linux or a PC without SQL Server installed).
    /// </summary>
    internal static class TestSql
    {
        public static string ConnectionString(string database)
            => Environment.GetEnvironmentVariable("GYM_TEST_SQL") is { Length: > 0 } server
                ? $"{server.TrimEnd(';')};Database={database}"
                : $"Server=.;Database={database};Trusted_Connection=true;TrustServerCertificate=true";
    }
}
