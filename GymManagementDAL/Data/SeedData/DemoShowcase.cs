using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GymManagementDAL.Data.SeedData
{
    /// <summary>
    /// The public demo (the live demo of this project): what DemoDataSeeding doesn't cover, and keeping it current.
    /// Only for the demo server (DemoMode:Maintain); a gym's own server never runs it.
    ///
    /// - EnsureAsync: a demo OWNER login (owner@demo.gym, sees the money), 3 months of expenses, a few memberships
    ///   sold with a part payment (one paid off in installments), and a few members with only a name and a phone.
    ///   Each part is added once (checked separately), so it is safe on a demo seeded before these features.
    /// - KeepCurrentAsync: the demo is read-only, so its data only gets older (memberships end, charts empty out).
    ///   Every date in the gym's activity tables moves forward by the days since the last check-in, so "today" in
    ///   the demo is always today. Accounts, tokens, plans, opening hours and birth dates are not moved.
    /// - ResetAsync: removes every person and all the activity (and every account except the site's own owner), so
    ///   the demo can be seeded again from scratch. Plans, categories, gym settings and opening hours stay.
    /// </summary>
    public static class DemoShowcase
    {
        public const string OwnerEmail = "owner@demo.gym";

        public static bool IsDemoEmail(string? email)
            => email is not null && email.EndsWith("@" + DemoDataSeeding.EmailDomain, StringComparison.OrdinalIgnoreCase);

        public static async Task<string> EnsureAsync(
            GymDbContext db,
            UserManager<ApplicationUser> userManager,
            string? password,
            TimeZoneInfo gymZone,
            DateTime utcNow,
            CancellationToken ct = default)
        {
            if (await userManager.FindByEmailAsync(DemoDataSeeding.AdminEmail) is null)
                return "Demo showcase skipped: no demo data (run --seed-demo first).";

            var done = new List<string>();
            var owner = await userManager.FindByEmailAsync(OwnerEmail);
            if (owner is null)
            {
                if (string.IsNullOrWhiteSpace(password))
                    return "Demo showcase skipped: set DemoData:Password (the public demo password).";
                owner = new ApplicationUser
                {
                    UserName = OwnerEmail,
                    Email = OwnerEmail,
                    EmailConfirmed = true,
                    FullName = "Demo Owner",
                    IsActive = true,
                    CreatedAt = utcNow.AddDays(-DemoDataSeeding.HistoryDays - 30),
                };
                var created = await userManager.CreateAsync(owner, password);
                if (!created.Succeeded)
                    throw new InvalidOperationException("Could not create the demo owner: "
                        + string.Join(" ", created.Errors.Select(e => e.Description)));
                await userManager.AddToRoleAsync(owner, AppRoles.SuperAdmin);
                done.Add("owner login");
            }

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, gymZone));
            var random = new Random(2026); // the same shape every time

            if (!await db.Expenses.IgnoreQueryFilters().AnyAsync(ct))
            {
                var income = await MonthlyIncomeAsync(db, today, gymZone, ct);
                db.Expenses.AddRange(DemoExpenses(today, owner.Id, random, gymZone, utcNow, income));
                done.Add("expenses");
            }

            if (!await db.Memberships.AnyAsync(m => m.AmountDue > 0, ct))
            {
                var count = await AddPartPaymentsAsync(db, utcNow, random, ct);
                if (count > 0)
                    done.Add($"{count} part-paid memberships");
            }

            if (!await db.Members.IgnoreQueryFilters().AnyAsync(m => m.Email == null, ct))
            {
                // Like a gym that only kept a name and a phone number (not the ones with a login).
                var plain = await db.Members.Where(m => m.UserId == null && m.Email != null)
                    .OrderByDescending(m => m.Id).Take(3).ToListAsync(ct);
                foreach (var member in plain)
                    (member.Email, member.DateOfBirth, member.Gender) = (null, null, null);
                if (plain.Count > 0)
                    done.Add($"{plain.Count} members with a name and phone only");
            }

            await db.SaveChangesAsync(ct);
            return done.Count == 0 ? "Demo showcase already complete." : "Demo showcase added: " + string.Join(", ", done) + ".";
        }

        /// <summary>The first day of the month three months back: the expenses start there.</summary>
        private static DateOnly FirstExpenseMonth(DateOnly today) => new DateOnly(today.Year, today.Month, 1).AddMonths(-3);

        /// <summary>Money in minus refunds, per calendar month (gym time), from the first expense month on.</summary>
        private static async Task<Dictionary<DateOnly, decimal>> MonthlyIncomeAsync(GymDbContext db, DateOnly today, TimeZoneInfo gymZone, CancellationToken ct)
        {
            var since = TimeZoneInfo.ConvertTimeToUtc(FirstExpenseMonth(today).ToDateTime(TimeOnly.MinValue), gymZone);
            var payments = await db.Payments.Where(p => p.PaidAt >= since)
                .Select(p => new { p.PaidAt, p.Amount, p.Type })
                .ToListAsync(ct);
            return payments
                .GroupBy(p =>
                {
                    var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(p.PaidAt, DateTimeKind.Utc), gymZone);
                    return new DateOnly(local.Year, local.Month, 1);
                })
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Type == PaymentType.Refund ? -p.Amount : p.Amount));
        }

        /// <summary>
        /// Three months of a small gym's bills, entered on the day they were paid. Rent and salaries follow what the
        /// demo gym took in that month, so it always makes a profit (about 40% of its income).
        /// </summary>
        private static IEnumerable<Expense> DemoExpenses(
            DateOnly today, int ownerId, Random random, TimeZoneInfo gymZone, DateTime utcNow, IReadOnlyDictionary<DateOnly, decimal> income)
        {
            var firstMonth = FirstExpenseMonth(today);
            var fullMonths = income.Where(i => i.Key > firstMonth && i.Key.AddMonths(1) <= today).Select(i => i.Value).ToList();
            var averageFullMonth = fullMonths.Count > 0 ? fullMonths.Average() : income.Values.DefaultIfEmpty(0).Max();
            static decimal Hundreds(decimal amount) => Math.Max(100, Math.Round(amount / 100, 0) * 100);
            for (var month = firstMonth; month <= today; month = month.AddMonths(1))
            {
                // The first month is only partly in the demo's history and the current one is still running: they
                // count as an average full month (or more, if they already took in more).
                var partial = month == firstMonth || month.AddMonths(1) > today;
                var monthIncome = partial ? Math.Max(income.GetValueOrDefault(month), averageFullMonth) : income.GetValueOrDefault(month);
                var label = month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
                Expense Bill(ExpenseCategory category, int day, decimal amount, string text)
                {
                    var spentOn = month.AddDays(day - 1);
                    // Entered that morning (gym time), never later than now.
                    var entered = TimeZoneInfo.ConvertTimeToUtc(spentOn.ToDateTime(new TimeOnly(10, 0)), gymZone);
                    return new()
                    {
                        Category = category, SpentOn = spentOn, Amount = amount, Description = text, CreatedByUserId = ownerId,
                        CreatedAt = entered < utcNow ? entered : utcNow,
                    };
                }

                var bills = new List<Expense>
                {
                    Bill(ExpenseCategory.Rent, 1, Hundreds(monthIncome * 0.18m), $"Rent, {label}"),
                    Bill(ExpenseCategory.Salaries, 28, Hundreds(monthIncome * 0.22m), $"Staff salaries, {label}"),
                    Bill(ExpenseCategory.Electricity, 10, Hundreds(monthIncome * 0.05m) + random.Next(0, 200), $"Electricity, {label}"),
                    Bill(ExpenseCategory.Water, 12, 150 + random.Next(0, 100), $"Water, {label}"),
                    Bill(ExpenseCategory.Internet, 5, 450, $"Internet, {label}"),
                    Bill(ExpenseCategory.Cleaning, 15, 400, $"Cleaning supplies, {label}"),
                };
                if (random.Next(0, 2) == 0)
                    bills.Add(Bill(ExpenseCategory.Maintenance, 8 + random.Next(0, 15), 300 + random.Next(0, 500), "Treadmill belt and motor service"));
                if (month == firstMonth.AddMonths(1))
                    bills.Add(Bill(ExpenseCategory.Equipment, 20, Hundreds(monthIncome * 0.08m), "New dumbbell set (2-30 kg)"));

                foreach (var bill in bills.Where(b => b.SpentOn <= today))
                    yield return bill;
            }
        }

        /// <summary>
        /// Some running memberships become "sold with a part payment": their purchase payment is lowered and the
        /// rest is due. One of them was later paid off in part with an installment.
        /// </summary>
        private static async Task<int> AddPartPaymentsAsync(GymDbContext db, DateTime utcNow, Random random, CancellationToken ct)
        {
            var running = await db.Memberships
                .Include(m => m.Payments)
                .Where(m => m.Status == MembershipStatus.Active && m.StartDate <= utcNow && m.EndDate > utcNow
                            && m.PricePaid >= 300 && m.Payments.Count == 1)
                .OrderBy(m => m.Id)
                .Take(5)
                .ToListAsync(ct);

            foreach (var (membership, i) in running.Select((m, i) => (m, i)))
            {
                var payment = membership.Payments.Single();
                var due = Math.Round(membership.PricePaid * (i % 2 == 0 ? 0.4m : 0.25m), 0);
                payment.Amount = membership.PricePaid - due;
                membership.AmountDue = due;

                if (i == 0)
                {
                    var part = Math.Round(due / 2, 0);
                    membership.Payments.Add(new Payment
                    {
                        Amount = part,
                        Method = PaymentMethod.InstaPay,
                        Type = PaymentType.Installment,
                        PaidAt = utcNow.AddDays(-random.Next(1, 4)),
                        ReceivedByUserId = payment.ReceivedByUserId,
                        Notes = "Second part",
                    });
                    membership.AmountDue = due - part;
                }
            }
            return running.Count;
        }

        // ---------- Keeping the demo current ----------

        /// <summary>The activity the demo shows; their dates move with the calendar.</summary>
        private static readonly Type[] MovingTables =
        [
            typeof(Member), typeof(HealthRecord), typeof(Trainer), typeof(Session), typeof(Membership), typeof(Booking),
            typeof(Payment), typeof(Expense), typeof(PaymentRequest), typeof(Notification), typeof(NotificationRead),
            typeof(MembershipFreeze), typeof(CheckIn), typeof(AuditLog),
        ];

        /// <summary>Dates that stay: a person's birthday doesn't move with the demo's calendar.</summary>
        private static readonly HashSet<string> FixedDates = ["DateOfBirth"];

        /// <summary>
        /// Moves the demo forward so its last check-in day is today (gym time). Nothing to do when it already is
        /// (or there are no check-ins). Returns the days moved.
        /// </summary>
        public static async Task<int> KeepCurrentAsync(GymDbContext db, TimeZoneInfo gymZone, DateTime utcNow, CancellationToken ct = default)
        {
            var lastDay = await db.CheckIns.MaxAsync(c => (DateOnly?)c.Day, ct);
            if (lastDay is null)
                return 0;

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, gymZone));
            var days = today.DayNumber - lastDay.Value.DayNumber;
            if (days <= 0)
                return 0;

            await ShiftAsync(db, days, ct);
            return days;
        }

        /// <summary>One UPDATE per table, all in one transaction (all dates move, or none).</summary>
        public static async Task ShiftAsync(GymDbContext db, int days, CancellationToken ct = default)
        {
            var statements = ShiftStatements(db.Model, days);
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                var ownTransaction = db.Database.CurrentTransaction is null;
                await using var transaction = ownTransaction ? await db.Database.BeginTransactionAsync(ct) : null;
                foreach (var sql in statements)
                    await db.Database.ExecuteSqlRawAsync(sql, ct);
                if (transaction is not null)
                    await transaction.CommitAsync(ct);
            });
        }

        // ---------- Starting the demo again ----------

        /// <summary>
        /// Deletes every person and all the activity: members, trainers, memberships, payments, expenses, classes,
        /// check-ins, notifications, the audit log and sign-in tokens, then every account except the site's own owner
        /// (SuperAdmins that are not demo logins). Plans, categories, gym settings and opening hours stay. All of it
        /// in one transaction. Afterwards the demo data can be seeded again (DemoDataSeeding, extras, EnsureAsync).
        /// Photos and screenshots on disk are not removed (their random names are no longer linked anywhere).
        /// </summary>
        public static async Task<string> ResetAsync(GymDbContext db, UserManager<ApplicationUser> userManager, CancellationToken ct = default)
        {
            var wipe = MovingTables.Append(typeof(RefreshToken)).ToHashSet();
            var tables = db.Model.GetEntityTypes()
                .Where(e => wipe.Contains(e.ClrType) && e.GetTableName() is not null)
                .ToList();

            // Rows that point at another table go first (dependents before the rows they point to).
            var ordered = new List<IEntityType>();
            var left = tables.ToList();
            while (left.Count > 0)
            {
                var next = left
                    .Where(e => !left.Any(other => other != e && other.GetForeignKeys().Any(fk => fk.PrincipalEntityType == e)))
                    .ToList();
                if (next.Count == 0)
                    throw new InvalidOperationException("The demo tables point at each other in a circle; cannot delete them in order.");
                ordered.AddRange(next);
                left.RemoveAll(next.Contains);
            }

            var deletedAccounts = 0;
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                foreach (var entity in ordered)
                {
                    var name = entity.GetSchema() is { } schema ? $"[{schema}].[{entity.GetTableName()}]" : $"[{entity.GetTableName()}]";
                    // Table names come from the EF model, never from input.
                    var sql = "DELETE FROM " + name;
                    await db.Database.ExecuteSqlRawAsync(sql, ct);
                }
                db.ChangeTracker.Clear();

                var keep = (await userManager.GetUsersInRoleAsync(AppRoles.SuperAdmin))
                    .Where(u => !IsDemoEmail(u.Email))
                    .Select(u => u.Id)
                    .ToHashSet();
                var accounts = await db.Users.Where(u => !keep.Contains(u.Id)).ToListAsync(ct);
                foreach (var account in accounts)
                {
                    var result = await userManager.DeleteAsync(account);
                    if (!result.Succeeded)
                        throw new InvalidOperationException($"Could not delete account {account.Id}: "
                            + string.Join(" ", result.Errors.Select(e => e.Description)));
                }
                deletedAccounts = accounts.Count;

                await transaction.CommitAsync(ct);
            });

            return $"Demo reset: {ordered.Count} tables emptied, {deletedAccounts} accounts removed.";
        }

        /// <summary>UPDATE [table] SET [col] = DATEADD(day, n, [col]), ... for every date column of the moving tables.</summary>
        public static IReadOnlyList<string> ShiftStatements(IModel model, int days)
        {
            var columnsByTable = new Dictionary<string, SortedSet<string>>();
            foreach (var entity in model.GetEntityTypes().Where(e => MovingTables.Contains(e.ClrType)))
            {
                var table = entity.GetTableName();
                if (table is null)
                    continue;
                var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
                var name = entity.GetSchema() is { } schema ? $"[{schema}].[{table}]" : $"[{table}]";

                foreach (var property in entity.GetProperties())
                {
                    var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                    if (type != typeof(DateTime) && type != typeof(DateOnly) && type != typeof(DateTimeOffset))
                        continue;
                    if (FixedDates.Contains(property.Name) || property.GetComputedColumnSql() is not null)
                        continue;
                    var column = property.GetColumnName(store);
                    if (column is null)
                        continue;
                    if (!columnsByTable.TryGetValue(name, out var columns))
                        columnsByTable[name] = columns = [];
                    columns.Add(column);
                }
            }

            return columnsByTable
                .OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => $"UPDATE {t.Key} SET " + string.Join(", ", t.Value.Select(c => $"[{c}] = DATEADD(day, {days}, [{c}])")))
                .ToList();
        }
    }
}
