using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.Validators.Common;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>What happens to a row: imported (or would be, in a dry run), already in the system, or a problem.</summary>
    public enum ImportRowStatus { Ready, Imported, AlreadyExists, Error }

    public sealed record ImportRowResult(int RowNumber, string? Name, string? Phone, ImportRowStatus Status, IReadOnlyList<string> Problems,
        IReadOnlyList<string> Notes);

    public sealed record ImportSummary(
        int Rows,
        int NewMembers,
        int NewMemberships,
        int NewPayments,
        decimal PaymentsTotal,
        int AlreadyExisting,
        decimal AmountDueTotal,
        int MembersWithDue,
        int RowsWithErrors,
        bool Committed,
        IReadOnlyList<ImportColumn> Columns,
        IReadOnlyList<string> IgnoredHeaders,
        IReadOnlyList<ImportRowResult> Results)
    {
        public bool HasErrors => RowsWithErrors > 0;
    }

    /// <summary>
    /// Imports the gym's existing members from an Excel / CSV export: one row per member, or several rows for
    /// the same phone (the member's past and current memberships). Every row is checked with the same rules as
    /// the app (name, Egyptian mobile, the email and age when given, the plan); nothing is written unless asked to
    /// (<c>commit</c>), and then only when no row has a problem (or <c>skipErrors</c>, which leaves out the
    /// members with a problem). Members already in the system (same phone) are left as they are, so running
    /// the import again adds only the new rows.
    /// <para>
    /// Dates are gym-local days. A membership runs from 00:00 of its start day until the end of its END day
    /// (the last day the member may come in); without an end date it lasts the plan's number of days.
    /// The amount paid creates a payment dated on the start day (so it counts in that month's revenue); a
    /// remaining amount stays due on the membership and the reception collects it later. Without either,
    /// the membership is recorded with the plan's price and no payment. Email, birth date and gender are
    /// optional, like for a member added at the reception.
    /// </para>
    /// </summary>
    public sealed class MemberImporter(GymDbContext db, GymTimeZone gymTime, IClock clock)
    {
        private const string ImportNote = "Imported from the previous system";
        private const int BatchSize = 500;

        public async Task<ImportSummary> RunAsync(ImportSheet sheet, bool commit, bool skipErrors, CancellationToken ct = default)
        {
            var today = gymTime.LocalDate(clock.UtcNow);

            var plans = await db.Plans.AsNoTracking().ToListAsync(ct);
            var existingPhones = (await db.Members.IgnoreQueryFilters().Where(m => !m.IsDeleted).Select(m => m.Phone).ToListAsync(ct))
                .ToHashSet(StringComparer.Ordinal);
            // A member's email is unique among the members (unique index).
            var existingEmails = (await db.Members.IgnoreQueryFilters().Where(m => !m.IsDeleted && m.Email != null).Select(m => m.Email!).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var parsed = sheet.Rows.Select(row => Parse(row, plans, today)).ToList();

            // One member per phone; the rows of a phone are that member's memberships.
            var emailsInFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // email -> phone
            var groups = new List<MemberGroup>();
            foreach (var byPhone in parsed.Where(p => p.Phone is not null).GroupBy(p => p.Phone!))
            {
                var rows = byPhone.ToList();
                var group = new MemberGroup(byPhone.Key, rows);
                groups.Add(group);

                if (existingPhones.Contains(byPhone.Key))
                {
                    group.Exists = true;
                    continue;
                }

                var first = rows[0];
                foreach (var other in rows.Skip(1))
                {
                    if (!SameText(other.Name, first.Name))
                        other.Notes.Add($"Another name than row {first.Row.RowNumber} for the same phone: the first row's name is used.");
                }

                if (first.Email is { } email)
                {
                    if (existingEmails.Contains(email))
                        first.Problems.Add($"Email {email} already belongs to another member in the system.");
                    else if (emailsInFile.TryGetValue(email, out var otherPhone))
                        first.Problems.Add($"Email {email} is also used by phone {otherPhone} in this file.");
                    else
                        emailsInFile[email] = byPhone.Key;
                }

                CheckOverlaps(rows);
            }

            var groupOf = groups.ToDictionary(g => g.Phone, StringComparer.Ordinal);
            var results = new List<ImportRowResult>();
            foreach (var row in parsed)
            {
                var group = row.Phone is null ? null : groupOf[row.Phone];
                var status = group?.Exists == true ? ImportRowStatus.AlreadyExists
                    : row.Problems.Count > 0 || group?.HasProblems == true ? ImportRowStatus.Error
                    : ImportRowStatus.Ready;
                var problems = row.Problems.ToList();
                if (status == ImportRowStatus.Error && problems.Count == 0)
                    problems.Add("Another row of this member has a problem (a member is imported with all their rows, or not at all).");
                results.Add(new ImportRowResult(row.Row.RowNumber, row.Name ?? row.Row[ImportColumn.Name], row.Phone ?? row.Row[ImportColumn.Phone],
                    status, problems, row.Notes));
            }

            var toImport = groups.Where(g => !g.Exists && !g.HasProblems).ToList();
            var rowsWithErrors = results.Count(r => r.Status == ImportRowStatus.Error);
            var write = commit && (rowsWithErrors == 0 || skipErrors) && toImport.Count > 0;

            if (write)
            {
                await WriteAsync(toImport, ct);
                results = results.Select(r => r.Status == ImportRowStatus.Ready ? r with { Status = ImportRowStatus.Imported } : r).ToList();
            }

            var memberships = toImport.SelectMany(g => g.Rows).Where(r => r.Plan is not null).ToList();
            return new ImportSummary(
                Rows: sheet.Rows.Count,
                NewMembers: toImport.Count,
                NewMemberships: memberships.Count,
                NewPayments: memberships.Count(r => r.Paid > 0),
                PaymentsTotal: memberships.Sum(r => r.Paid),
                AlreadyExisting: groups.Count(g => g.Exists),
                AmountDueTotal: memberships.Sum(r => r.Due),
                MembersWithDue: toImport.Count(g => g.Rows.Any(r => r.Plan is not null && r.Due > 0)),
                RowsWithErrors: rowsWithErrors,
                Committed: write,
                Columns: sheet.Columns,
                IgnoredHeaders: sheet.IgnoredHeaders,
                Results: results);
        }

        #region Checking one row

        private sealed class ParsedRow(ImportRow row)
        {
            public ImportRow Row { get; } = row;
            public string? Name { get; set; }
            public string? Phone { get; set; }
            public string? Email { get; set; }
            public DateOnly? BirthDate { get; set; }
            public Gender? Gender { get; set; }
            public Plan? Plan { get; set; }
            public DateOnly? Start { get; set; }
            public DateOnly? EndInclusive { get; set; }
            public decimal? Amount { get; set; }
            public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

            /// <summary>The membership's price, what was paid of it and what is still due (Price = Paid + Due).</summary>
            public decimal Price { get; set; }
            public decimal Paid { get; set; }
            public decimal Due { get; set; }
            public List<string> Problems { get; } = [];
            public List<string> Notes { get; } = [];
        }

        private sealed class MemberGroup(string phone, List<ParsedRow> rows)
        {
            public string Phone { get; } = phone;
            public List<ParsedRow> Rows { get; } = rows;
            public bool Exists { get; set; }
            public bool HasProblems => Rows.Any(r => r.Problems.Count > 0);
        }

        private static ParsedRow Parse(ImportRow row, List<Plan> plans, DateOnly today)
        {
            var p = new ParsedRow(row);

            // ---- The member (same rules as CreateMemberRequestValidator) ----
            p.Name = ImportValues.Name(row[ImportColumn.Name]);
            if (p.Name is null)
                p.Problems.Add("Name is empty.");
            else if (p.Name.Length is < CommonRules.NameMin or > CommonRules.NameMax)
                p.Problems.Add($"Name must be {CommonRules.NameMin}-{CommonRules.NameMax} characters.");
            else if (!Regex.IsMatch(p.Name, CommonRules.NamePattern))
                p.Problems.Add("Name can only contain letters, spaces, dots, apostrophes and dashes.");

            var rawPhone = row[ImportColumn.Phone];
            p.Phone = ImportValues.Phone(rawPhone);
            if (rawPhone is null)
                p.Problems.Add("Phone is empty.");
            else if (p.Phone is null)
                p.Problems.Add($"\"{rawPhone}\" is not an Egyptian mobile number (01XXXXXXXXX).");
            else if (p.Phone != rawPhone.Trim())
                p.Notes.Add($"Phone written as {p.Phone}.");

            // Email, birth date and gender are optional for members; when given they must be valid.
            var rawEmail = row[ImportColumn.Email];
            p.Email = ImportValues.Email(rawEmail);
            if (p.Email is not null && (p.Email.Length > CommonRules.EmailMax || !IsEmail(p.Email)))
                p.Problems.Add($"\"{rawEmail}\" is not a valid email (leave it empty if there is none).");

            var rawBirth = row[ImportColumn.BirthDate];
            p.BirthDate = ImportValues.Date(rawBirth);
            if (rawBirth is not null && p.BirthDate is null)
                p.Problems.Add($"\"{rawBirth}\" is not a date (use day/month/year, e.g. 31/12/1995).");
            else if (p.BirthDate > today.AddYears(-12) || p.BirthDate < today.AddYears(-100))
                p.Problems.Add($"Birth date {p.BirthDate:yyyy-MM-dd} gives an age outside 12-100 years.");

            // "النوع" is read as the plan type; when its values are genders (ذكر / أنثى) it is the gender.
            var rawGender = row[ImportColumn.Gender];
            var rawType = row[ImportColumn.PlanType];
            if (rawGender is null && ImportValues.Gender(rawType) is not null)
                (rawGender, rawType) = (rawType, null);
            p.Gender = ImportValues.Gender(rawGender);
            if (rawGender is not null && p.Gender is null)
                p.Problems.Add($"\"{rawGender}\" is not a gender (Male / Female, ذكر / أنثى).");

            // ---- The membership (optional) ----
            var rawPlan = row[ImportColumn.Plan];
            var rawStart = row[ImportColumn.StartDate];
            var rawEnd = row[ImportColumn.EndDate];
            var rawAmount = row[ImportColumn.Amount];
            var rawRemaining = row[ImportColumn.Remaining];
            var rawPrice = row[ImportColumn.Price];
            if (rawPlan is null && rawType is not null)
                (rawPlan, rawType) = (rawType, null); // only a type column ("Gym" / "Fitness"): it names the plan
            if (rawPlan is null)
            {
                if (rawStart is not null || rawEnd is not null || rawAmount is not null || rawRemaining is not null)
                    p.Problems.Add("The plan is empty but the row has membership dates or an amount.");
                return p;
            }

            p.Plan = FindPlan(plans, rawPlan, rawType);
            if (p.Plan is null)
                p.Problems.Add($"No plan named \"{(rawType is null ? rawPlan : rawType + " " + rawPlan)}\". Plans in the system: {string.Join(", ", plans.Select(x => x.Name))}.");
            else if (!p.Plan.IsActive)
                p.Notes.Add($"Plan \"{p.Plan.Name}\" is no longer sold (fine for an old membership).");

            p.Start = ImportValues.Date(rawStart);
            if (rawStart is null)
                p.Problems.Add("Start date is empty.");
            else if (p.Start is null)
                p.Problems.Add($"\"{rawStart}\" is not a date (use day/month/year, e.g. 1/3/2026).");
            else if (p.Start > today.AddDays(60))
                p.Problems.Add($"Start date {p.Start:yyyy-MM-dd} is more than 60 days ahead.");

            if (rawEnd is not null)
            {
                p.EndInclusive = ImportValues.Date(rawEnd);
                if (p.EndInclusive is null)
                    p.Problems.Add($"\"{rawEnd}\" is not a date (use day/month/year, e.g. 31/3/2026).");
            }
            else if (p.Plan is not null && p.Start is not null)
            {
                p.EndInclusive = p.Start.Value.AddDays(p.Plan.DurationDays - 1);
            }

            if (p.Start is not null && p.EndInclusive is not null)
            {
                var days = p.EndInclusive.Value.DayNumber - p.Start.Value.DayNumber + 1;
                if (days < 1)
                    p.Problems.Add("The end date is before the start date.");
                else if (days > 365)
                    p.Problems.Add($"The membership is {days} days long (365 at most).");
                else if (p.Plan is not null && rawEnd is not null && days != p.Plan.DurationDays)
                    p.Notes.Add($"{days} days, the plan has {p.Plan.DurationDays} (the dates in the file are kept).");
            }

            p.Amount = ReadAmount(p, rawAmount, "paid");
            var remaining = ReadAmount(p, rawRemaining, "remaining");
            var price = ReadAmount(p, rawPrice, "price");
            if (p.Plan is not null && p.Problems.Count == 0)
                SplitPrice(p, price, p.Amount, remaining);

            var rawMethod = row[ImportColumn.PaymentMethod];
            if (ImportValues.Method(rawMethod) is { } method)
                p.Method = method;
            else
                p.Problems.Add($"\"{rawMethod}\" is not a payment method (Cash, Card, InstaPay, Wallet, Bank transfer).");

            return p;
        }

        /// <summary>
        /// The plan of a row. With a type column ("Fitness") the plan is "Fitness Monthly" / "Monthly Fitness";
        /// without one, the plan's English or Arabic name.
        /// </summary>
        private static Plan? FindPlan(List<Plan> plans, string rawPlan, string? rawType)
        {
            Plan? Named(string text)
            {
                var key = ImportColumns.Key(text);
                return plans.FirstOrDefault(x => ImportColumns.Key(x.Name) == key || (x.NameAr is not null && ImportColumns.Key(x.NameAr) == key));
            }

            if (rawType is null)
                return Named(rawPlan);
            return Named(rawType + " " + rawPlan) ?? Named(rawPlan + " " + rawType) ?? Named(rawPlan);
        }

        private static decimal? ReadAmount(ParsedRow p, string? raw, string what)
        {
            if (raw is null)
                return null;
            var value = ImportValues.Amount(raw);
            if (value is null or < 0)
                p.Problems.Add($"\"{raw}\" is not an amount ({what}).");
            else if (value > 1_000_000)
                p.Problems.Add($"{value} is too large ({what}).");
            return value is null or < 0 or > 1_000_000 ? null : value;
        }

        /// <summary>
        /// Price = paid + still due. Any two of the three give the third; one alone: paid alone = paid in full,
        /// remaining alone = the plan's price minus it, price alone = that price. None: the plan's price, and no
        /// payment is recorded (it was paid in the old system).
        /// </summary>
        private static void SplitPrice(ParsedRow p, decimal? price, decimal? paid, decimal? due)
        {
            var plan = p.Plan!;
            (p.Price, p.Paid, p.Due) = (paid, due, price) switch
            {
                ({ } a, { } r, var pr) => (a + r, a, r),
                ({ } a, null, { } pr) => (pr, a, pr - a),
                (null, { } r, { } pr) => (pr, pr - r, r),
                ({ } a, null, null) => (a, a, 0m),
                (null, { } r, null) => (plan.Price, plan.Price - r, r),
                (null, null, { } pr) => (pr, 0m, 0m),
                _ => (plan.Price, 0m, 0m),
            };

            if (paid is not null && due is not null && price is not null && price != paid + due)
                p.Notes.Add($"Price {price} isn't paid {paid} + remaining {due}: {paid + due} is used.");
            if (p.Paid < 0 || p.Due < 0)
                p.Problems.Add($"The amounts don't add up (price {p.Price}, paid {p.Paid}, remaining {p.Due}).");
            if (p.Due > 0)
                p.Notes.Add($"{p.Due} still due.");
        }

        /// <summary>A member has one membership at a time: two rows of the same phone can't share days.</summary>
        private static void CheckOverlaps(List<ParsedRow> rows)
        {
            var periods = rows.Where(r => r.Start is not null && r.EndInclusive is not null && r.EndInclusive >= r.Start)
                .OrderBy(r => r.Start).ToList();
            for (var i = 1; i < periods.Count; i++)
            {
                if (periods[i].Start <= periods[i - 1].EndInclusive)
                    periods[i].Problems.Add($"Its dates overlap the membership in row {periods[i - 1].Row.RowNumber} (one membership at a time).");
            }
        }

        private static bool SameText(string? a, string? b)
            => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Something@something.something, as the database's check constraint wants (CK_Members_Email).</summary>
        private static bool IsEmail(string email) => Regex.IsMatch(email, "^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$");

        #endregion

        #region Writing

        /// <summary>All the members in ONE transaction (all or nothing), saved in batches to keep memory low.</summary>
        private async Task WriteAsync(List<MemberGroup> groups, CancellationToken ct)
        {
            var now = clock.UtcNow;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            foreach (var batch in groups.Chunk(BatchSize))
            {
                foreach (var group in batch)
                {
                    var first = group.Rows[0];
                    var member = new Member
                    {
                        Name = first.Name!,
                        Email = first.Email,
                        Phone = group.Phone,
                        DateOfBirth = first.BirthDate,
                        Gender = first.Gender,
                    };

                    foreach (var row in group.Rows.Where(r => r.Plan is not null))
                    {
                        var start = gymTime.StartOfDayUtc(row.Start!.Value);
                        var end = gymTime.StartOfDayUtc(row.EndInclusive!.Value.AddDays(1));
                        var membership = new Membership
                        {
                            PlanId = row.Plan!.Id,
                            StartDate = start,
                            EndDate = end,
                            Status = MembershipStatus.Active, // ended memberships show as expired from the dates
                            PlanName = row.Plan.Name,
                            PlanNameAr = row.Plan.NameAr,
                            PricePaid = row.Price,
                            AmountDue = row.Due,
                            DurationDays = row.EndInclusive.Value.DayNumber - row.Start.Value.DayNumber + 1,
                        };
                        if (row.Paid > 0)
                        {
                            membership.Payments.Add(new Payment
                            {
                                Amount = row.Paid,
                                Method = row.Method,
                                Type = PaymentType.Purchase,
                                PaidAt = start < now ? start : now,
                                Notes = ImportNote,
                            });
                        }
                        member.Memberships.Add(membership);
                    }

                    db.Members.Add(member);
                }

                db.ChangeTracker.DetectChanges();
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
            }

            await transaction.CommitAsync(ct);
            db.ChangeTracker.AutoDetectChangesEnabled = true;
        }

        #endregion

        #region Report

        /// <summary>The report as CSV (UTF-8 with BOM so Excel shows Arabic): one line per row of the file.</summary>
        public static string ReportCsv(ImportSummary summary)
        {
            static string Cell(string? value)
                => value is null ? "" : value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

            var csv = new StringBuilder();
            csv.Append("Row,Name,Phone,Status,Problems,Notes\r\n");
            foreach (var r in summary.Results.OrderBy(r => r.Status == ImportRowStatus.Error ? 0 : 1).ThenBy(r => r.RowNumber))
            {
                csv.AppendJoin(',',
                    r.RowNumber.ToString(CultureInfo.InvariantCulture),
                    Cell(r.Name),
                    Cell(r.Phone is null ? null : "\t" + r.Phone), // a tab keeps Excel from dropping the leading 0
                    r.Status.ToString(),
                    Cell(string.Join(" | ", r.Problems)),
                    Cell(string.Join(" | ", r.Notes)));
                csv.Append("\r\n");
            }
            return csv.ToString();
        }

        /// <summary>A few lines for the console / log.</summary>
        public static string Describe(ImportSummary s)
        {
            var text = new StringBuilder();
            text.AppendLine(CultureInfo.InvariantCulture, $"Rows read: {s.Rows}. Columns found: {string.Join(", ", s.Columns)}.");
            if (s.IgnoredHeaders.Count > 0)
                text.AppendLine(CultureInfo.InvariantCulture, $"Ignored columns: {string.Join(", ", s.IgnoredHeaders)}.");
            text.AppendLine(CultureInfo.InvariantCulture,
                $"{(s.Committed ? "Imported" : "Ready to import")}: {s.NewMembers} members, {s.NewMemberships} memberships, {s.NewPayments} payments ({s.PaymentsTotal:0.00} EGP).");
            if (s.AmountDueTotal > 0)
                text.AppendLine(CultureInfo.InvariantCulture, $"Still owed: {s.AmountDueTotal:0.00} EGP by {s.MembersWithDue} members.");
            text.AppendLine(CultureInfo.InvariantCulture, $"Already in the system (same phone, left as they are): {s.AlreadyExisting} members.");
            text.Append(CultureInfo.InvariantCulture, $"Rows with problems: {s.RowsWithErrors}.");
            if (!s.Committed && s.HasErrors)
                text.Append(" Fix them (see the report), or import the others only with --skip-errors.");
            return text.ToString();
        }

        #endregion
    }
}
