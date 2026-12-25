using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>One data row of the file: its row number as Excel shows it, and the text of each known column.</summary>
    public sealed record ImportRow(int RowNumber, IReadOnlyDictionary<ImportColumn, string?> Values)
    {
        public string? this[ImportColumn column] => Values.GetValueOrDefault(column);
    }

    /// <summary>What was read: the rows, the columns found, and the headers that were ignored.</summary>
    public sealed record ImportSheet(IReadOnlyList<ImportRow> Rows, IReadOnlyList<ImportColumn> Columns, IReadOnlyList<string> IgnoredHeaders);

    /// <summary>
    /// Reads the first sheet of an .xlsx file, or a .csv file (comma, semicolon or tab; UTF-8, or the Arabic
    /// Windows encoding older Excel versions save). The first row is the header row; empty rows are skipped.
    /// </summary>
    public static class ImportSheetReader
    {
        public static ImportSheet Read(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            var table = extension switch
            {
                ".xlsx" or ".xlsm" => ReadXlsx(path),
                ".csv" or ".txt" => ReadCsv(path),
                _ => throw new InvalidOperationException($"Use an .xlsx or .csv file (got \"{extension}\"). In Excel: File > Save As > Excel Workbook."),
            };

            if (table.Count == 0)
                throw new InvalidOperationException("The file is empty.");

            var headers = table[0].Cells;
            var columns = new Dictionary<int, ImportColumn>();
            var ignored = new List<string>();
            for (var i = 0; i < headers.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(headers[i]))
                    continue;
                if (ImportColumns.Find(headers[i]) is { } column && !columns.ContainsValue(column))
                    columns[i] = column;
                else
                    ignored.Add(headers[i].Trim());
            }

            var rows = new List<ImportRow>();
            for (var r = 1; r < table.Count; r++)
            {
                var (number, cells) = table[r];
                if (cells.All(string.IsNullOrWhiteSpace))
                    continue;

                var values = columns.ToDictionary(c => c.Value, c => c.Key < cells.Length ? NullIfBlank(cells[c.Key]) : null);
                rows.Add(new ImportRow(number, values));
            }

            return new ImportSheet(rows, columns.Values.ToList(), ignored);
        }

        private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        #region xlsx

        /// <summary>The rows with the row number the user sees in Excel.</summary>
        private static List<(int Number, string[] Cells)> ReadXlsx(string path)
        {
            using var workbook = new XLWorkbook(path);
            var sheet = workbook.Worksheets.First();
            var used = sheet.RangeUsed();
            if (used is null)
                return [];

            var lastColumn = used.LastColumn().ColumnNumber();
            var rows = new List<(int, string[])>();
            foreach (var row in sheet.Rows(used.FirstRow().RowNumber(), used.LastRow().RowNumber()))
            {
                var cells = new string[lastColumn];
                for (var c = 1; c <= lastColumn; c++)
                    cells[c - 1] = CellText(row.Cell(c));
                rows.Add((row.RowNumber(), cells));
            }
            return rows;
        }

        /// <summary>Dates as yyyy-MM-dd, whole numbers without ".0" (a phone saved as a number), text as is.</summary>
        private static string CellText(IXLCell cell)
        {
            var value = cell.Value;
            if (value.IsDateTime)
                return value.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (value.IsNumber)
            {
                var number = value.GetNumber();
                return number == Math.Floor(number) && Math.Abs(number) < 1e15
                    ? ((long)number).ToString(CultureInfo.InvariantCulture)
                    : number.ToString(CultureInfo.InvariantCulture);
            }
            return value.IsBlank ? "" : cell.GetFormattedString();
        }

        #endregion

        #region csv

        private static List<(int Number, string[] Cells)> ReadCsv(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var text = Decode(bytes);
            var firstLine = text.Split('\n', 2)[0];
            var delimiter = new[] { ',', ';', '\t' }.MaxBy(d => firstLine.Count(c => c == d));

            var rows = new List<(int, string[])>();
            var row = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == delimiter) { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n')
                {
                    row.Add(cell.ToString().TrimEnd('\r'));
                    cell.Clear();
                    rows.Add((rows.Count + 1, [.. row]));
                    row.Clear();
                }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0)
            {
                row.Add(cell.ToString().TrimEnd('\r'));
                rows.Add((rows.Count + 1, [.. row]));
            }
            return rows;
        }

        /// <summary>UTF-8 (with or without BOM) / UTF-16, or Windows-1256 (Arabic) when the bytes aren't valid UTF-8.</summary>
        private static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 2 && (bytes[0] == 0xFF && bytes[1] == 0xFE || bytes[0] == 0xFE && bytes[1] == 0xFF))
                return Encoding.Unicode.GetString(bytes).TrimStart('\uFEFF');
            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1256).GetString(bytes);
            }
        }

        #endregion
    }
}
