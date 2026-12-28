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
                db.Expenses.AddRange(DemoExpenses(today, owner.Id, random));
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

        private static IEnumerable<Expense> DemoExpenses(DateOnly today, int ownerId, Random random)
        {
            var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-3);
            for (var month = firstMonth; month <= today; month = month.AddMonths(1))
            {
                var label = month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
                Expense Bill(ExpenseCategory category, int day, decimal amount, string text)
                    => new() { Category = category, SpentOn = month.AddDays(day - 1), Amount = amount, Description = text, CreatedByUserId = ownerId };

                var bills = new List<Expense>
                {
                    Bill(ExpenseCategory.Rent, 1, 15000, $"Rent, {label}"),
                    Bill(ExpenseCategory.Salaries, 28, 24000, $"Staff salaries, {label}"),
                    Bill(ExpenseCategory.Electricity, 10, 2600 + random.Next(0, 900), $"Electricity, {label}"),
                    Bill(ExpenseCategory.Water, 12, 350 + random.Next(0, 150), $"Water, {label}"),
                    Bill(ExpenseCategory.Internet, 5, 650, $"Internet, {label}"),
                    Bill(ExpenseCategory.Cleaning, 15, 1200, $"Cleaning supplies, {label}"),
                };
                if (random.Next(0, 2) == 0)
                    bills.Add(Bill(ExpenseCategory.Maintenance, 8 + random.Next(0, 15), 400 + random.Next(0, 1600), "Treadmill belt and motor service"));
                if (month == firstMonth.AddMonths(1))
                    bills.Add(Bill(ExpenseCategory.Equipment, 20, 9500, "New dumbbell set (2-30 kg)"));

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
