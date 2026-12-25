using GymManagementAPI.Infrastructure.Import;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using Microsoft.EntityFrameworkCore;

namespace GymManagementAPI.Extensions
{
    /// <summary>The member import commands (see <see cref="ImportCommand"/>). Run inside the API container on the server.</summary>
    public static class ImportExtensions
    {
        public static async Task<int> RunImportCommandAsync(this WebApplication app, ImportCommand command)
        {
            var logger = app.Logger;
            try
            {
                // Bring the database up to date first (a fresh server: tables, roles, the owner's account).
                await app.MigrateAndSeedAsync();

                await using var scope = app.Services.CreateAsyncScope();
                var services = scope.ServiceProvider;
                var db = services.GetRequiredService<GymDbContext>();

                if (command.Name == ImportCommand.Template)
                {
                    var plans = await db.Plans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Price).ToListAsync();
                    MemberImportTemplate.Write(command.Path, plans);
                    logger.LogInformation("Import template written: {Path}", command.Path);
                    return 0;
                }

                var sheet = ImportSheetReader.Read(command.Path);
                var importer = new MemberImporter(db, services.GetRequiredService<GymTimeZone>(), services.GetRequiredService<IClock>());
                var summary = await importer.RunAsync(sheet, command.Commit, command.SkipErrors);

                var reportPath = Path.Combine(Path.GetDirectoryName(command.Path) ?? ".",
                    Path.GetFileNameWithoutExtension(command.Path) + "-report.csv");
                await File.WriteAllTextAsync(reportPath, MemberImporter.ReportCsv(summary), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

                var text = MemberImporter.Describe(summary);
                Console.WriteLine();
                Console.WriteLine(command.Commit ? "==== MEMBER IMPORT ====" : "==== MEMBER IMPORT: CHECK ONLY (nothing was saved) ====");
                Console.WriteLine(text);
                Console.WriteLine($"Report: {reportPath}");
                Console.WriteLine();
                logger.LogInformation("Member import ({Mode}): {Summary}", command.Commit ? "commit" : "dry run", text.ReplaceLineEndings(" "));

                // 0 = saved, or a dry run without problems; 2 = there are rows to fix; 3 = asked to save but nothing was.
                if (command.Commit && !summary.Committed && summary.NewMembers > 0)
                    return 3;
                return summary.HasErrors && !(command.Commit && summary.Committed) ? 2 : 0;
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
            {
                Console.WriteLine($"Import failed: {ex.Message}");
                logger.LogError(ex, "Member import failed");
                return 1;
            }
        }
    }
}
