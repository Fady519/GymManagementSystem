namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>
    /// The import commands on the API's command line (they don't start the web server):
    /// <code>
    ///   --import-template members-template.xlsx               the Excel file to fill in
    ///   --import-members members.xlsx                         check only (dry run): writes members-report.csv
    ///   --import-members members.xlsx --commit                import (refused when a row has a problem)
    ///   --import-members members.xlsx --commit --skip-errors  import the members without problems only
    /// </code>
    /// They and their file path are taken out of the arguments before the configuration reads them.
    /// </summary>
    public sealed record ImportCommand(string Name, string Path, bool Commit, bool SkipErrors)
    {
        public const string Template = "--import-template";
        public const string Members = "--import-members";

        public static (ImportCommand? Command, string[] OtherArgs) Parse(string[] args)
        {
            var index = Array.FindIndex(args, a => a is Template or Members);
            if (index < 0)
                return (null, args);
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"{args[index]} needs a file path after it.");

            var rest = args.Where((_, i) => i != index && i != index + 1).ToList();
            var commit = rest.Remove("--commit");
            var skipErrors = rest.Remove("--skip-errors");
            return (new ImportCommand(args[index], args[index + 1], commit, skipErrors), rest.ToArray());
        }
    }
}
