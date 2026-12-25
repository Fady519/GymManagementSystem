using System.Diagnostics;
using System.Text;
using ClosedXML.Excel;
using GymManagement.Tests.Infrastructure;
using GymManagementAPI.Infrastructure.Import;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagement.Tests.Import
{
    /// <summary>How the cells of a gym's export are read: Egyptian phones, day-first dates, Arabic words and digits.</summary>
    public sealed class ImportValuesTests
    {
        [Theory]
        [InlineData("01012345678")]
        [InlineData("+20 101 234 5678")]
        [InlineData("00201012345678")]
        [InlineData("201012345678")]
        [InlineData("1012345678")]        // Excel dropped the leading 0
        [InlineData("٠١٠١٢٣٤٥٦٧٨")]       // Arabic digits
        [InlineData("010-1234-5678")]
        [InlineData(" (010) 1234 5678 ")]
        public void Phone_IsWrittenAs11Digits(string text) => Assert.Equal("01012345678", ImportValues.Phone(text));

        [Theory]
        [InlineData("0101234567")]   // 10 digits
        [InlineData("01312345678")]  // not a mobile prefix
        [InlineData("abc")]
        [InlineData("")]
        public void Phone_NotAMobile_IsNull(string text) => Assert.Null(ImportValues.Phone(text));

        [Theory]
        [InlineData("31/12/2026", 2026, 12, 31)]
        [InlineData("1/3/2026", 2026, 3, 1)]     // day first, as written in Egypt
        [InlineData("01-03-2026", 2026, 3, 1)]
        [InlineData("2026-03-01", 2026, 3, 1)]
        [InlineData("٣١/١٢/٢٠٢٦", 2026, 12, 31)]
        [InlineData("46387", 2026, 12, 31)]      // an Excel day number
        public void Date_IsReadDayFirst(string text, int year, int month, int day)
            => Assert.Equal(new DateOnly(year, month, day), ImportValues.Date(text));

        [Theory]
        [InlineData("13/13/2026")]
        [InlineData("tomorrow")]
        public void Date_Unreadable_IsNull(string text) => Assert.Null(ImportValues.Date(text));

        [Theory]
        [InlineData("ذكر", Gender.Male)]
        [InlineData("Male", Gender.Male)]
        [InlineData("m", Gender.Male)]
        [InlineData("أنثى", Gender.Female)]
        [InlineData("انثى", Gender.Female)]
        [InlineData("F", Gender.Female)]
        public void Gender_EnglishOrArabic(string text, Gender expected) => Assert.Equal(expected, ImportValues.Gender(text));

        [Theory]
        [InlineData(null, PaymentMethod.Cash)]
        [InlineData("كاش", PaymentMethod.Cash)]
        [InlineData("فودافون كاش", PaymentMethod.MobileWallet)]
        [InlineData("InstaPay", PaymentMethod.InstaPay)]
        [InlineData("Visa", PaymentMethod.Card)]
        [InlineData("تحويل بنكي", PaymentMethod.BankTransfer)]
        public void Method_EmptyIsCash(string? text, PaymentMethod expected) => Assert.Equal(expected, ImportValues.Method(text));

        [Fact]
        public void Method_Unknown_IsNull() => Assert.Null(ImportValues.Method("cheque"));

        [Theory]
        [InlineData("1,500 ج", 1500)]
        [InlineData("EGP 99.5", 99.5)]
        [InlineData("٤٥٠", 450)]
        public void Amount_IgnoresCurrencyAndCommas(string text, double expected) => Assert.Equal((decimal)expected, ImportValues.Amount(text));

        [Theory]
        [InlineData("الاسم / Name", ImportColumn.Name)]
        [InlineData("Full Name", ImportColumn.Name)]
        [InlineData("رقم الموبايل", ImportColumn.Phone)]
        [InlineData("Mobile", ImportColumn.Phone)]
        [InlineData("Start Date", ImportColumn.StartDate)]
        [InlineData("تاريخ الانتهاء", ImportColumn.EndDate)]
        [InlineData("الباقة", ImportColumn.Plan)]
        [InlineData("نوع الاشتراك", ImportColumn.Plan)]
        public void Header_IsRecognized(string header, ImportColumn expected) => Assert.Equal(expected, ImportColumns.Find(header));

        [Theory]
        [InlineData("الباقي", ImportColumn.Remaining)]
        [InlineData("المتبقي عليه", ImportColumn.Remaining)]
        [InlineData("السعر", ImportColumn.Price)]
        [InlineData("النوع", ImportColumn.PlanType)]
        [InlineData("الجنس", ImportColumn.Gender)]
        [InlineData("المدفوع", ImportColumn.Amount)]
        public void Header_GymSheetWords(string header, ImportColumn expected) => Assert.Equal(expected, ImportColumns.Find(header));

        [Fact]
        public void Header_Unknown_IsIgnored() => Assert.Null(ImportColumns.Find("Locker number"));

        [Fact]
        public void Template_IsReadBackByTheImport()
        {
            var path = Path.Combine(Path.GetTempPath(), $"template-{Guid.NewGuid():N}.xlsx");
            MemberImportTemplate.Write(path, [new Plan { Name = "Monthly", DurationDays = 30, Price = 500 }]);
            try
            {
                var sheet = ImportSheetReader.Read(path);

                Assert.Equal(ImportColumns.TemplateHeaders.Count, sheet.Columns.Count);
                Assert.Empty(sheet.IgnoredHeaders);
                Assert.Equal(2, sheet.Rows.Count); // the two example rows
                Assert.Equal("01012345678", ImportValues.Phone(sheet.Rows[0][ImportColumn.Phone]));
                Assert.Equal("200", sheet.Rows[0][ImportColumn.Remaining]);
                Assert.Equal(new DateOnly(2000, 7, 2), ImportValues.Date(sheet.Rows[1][ImportColumn.BirthDate]));
                Assert.Equal("Monthly", sheet.Rows[1][ImportColumn.Plan]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void Csv_SemicolonsQuotesAndArabic()
        {
            var path = Path.Combine(Path.GetTempPath(), $"import-{Guid.NewGuid():N}.csv");
            File.WriteAllText(path, "الاسم;الموبايل;Notes\r\n\"علي; حسن\";01012345678;x\r\n;;\r\nMona;1123456789;\"say \"\"hi\"\"\"\r\n",
                new UTF8Encoding(true));
            try
            {
                var sheet = ImportSheetReader.Read(path);

                Assert.Equal([ImportColumn.Name, ImportColumn.Phone], sheet.Columns);
                Assert.Equal(["Notes"], sheet.IgnoredHeaders);
                Assert.Equal(2, sheet.Rows.Count); // the empty line is skipped
                Assert.Equal("علي; حسن", sheet.Rows[0][ImportColumn.Name]);
                Assert.Equal("1123456789", sheet.Rows[1][ImportColumn.Phone]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void Xlsx_NumbersAndDateCells()
        {
            var path = Path.Combine(Path.GetTempPath(), $"import-{Guid.NewGuid():N}.xlsx");
            using (var workbook = new XLWorkbook())
            {
                var sheet = workbook.AddWorksheet("x");
                sheet.Cell(1, 1).Value = "Name";
                sheet.Cell(1, 2).Value = "Phone";
                sheet.Cell(1, 3).Value = "Start";
                sheet.Cell(3, 1).Value = "Omar";          // row 2 left empty
                sheet.Cell(3, 2).Value = 1012345678;     // a phone saved as a number
                sheet.Cell(3, 3).Value = new DateTime(2026, 12, 31);
                workbook.SaveAs(path);
            }
            try
            {
                var row = Assert.Single(ImportSheetReader.Read(path).Rows);

                Assert.Equal(3, row.RowNumber); // the number the user sees in Excel
                Assert.Equal("1012345678", row[ImportColumn.Phone]);
                Assert.Equal("2026-12-31", row[ImportColumn.StartDate]);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>The import against the database: checking, saving, re-running, and 5,000 members.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class MemberImporterTests(ApiFactory factory)
    {
        private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

        [Fact]
        public async Task DryRun_ReportsEveryProblem_AndSavesNothing()
        {
            var plan = await PlanAsync();
            var (a, b, c) = (NewPhone(), NewPhone(), NewPhone());
            var sheet = Sheet(
                Row(2, "Ali Hassan", a, Email(), "1/1/1990", "ذكر", plan.Name, "1/1/2025", "31/1/2025", "300"),
                Row(3, "Ali Hassan", a, Email(), "1/1/1990", "ذكر", plan.Name, "1/2/2025", null, "300"),        // his 2nd membership
                Row(4, "Mona", "12345", Email(), "1/1/1990", "أنثى", null, null, null, null),                    // bad phone
                Row(5, "Sara", b, null, null, null, null, null, null, null),                                      // name + phone only: fine
                Row(6, "Omar", c, Email(), "1/1/1990", "Male", "Platinum forever", "1/1/2025", null, null));     // no such plan
            var before = await CountAsync();

            var summary = await RunAsync(sheet, commit: false);

            Assert.False(summary.Committed);
            Assert.Equal(2, summary.NewMembers);
            Assert.Equal(2, summary.NewMemberships);
            Assert.Equal(2, summary.RowsWithErrors);
            Assert.Contains(summary.Results.Single(r => r.RowNumber == 4).Problems, p => p.Contains("not an Egyptian mobile"));
            Assert.Equal(ImportRowStatus.Ready, summary.Results.Single(r => r.RowNumber == 5).Status);
            Assert.Contains(summary.Results.Single(r => r.RowNumber == 6).Problems, p => p.Contains("No plan named"));
            Assert.Equal(before, await CountAsync());
        }

        [Fact]
        public async Task Commit_IsRefusedWithProblems_SkipErrorsSavesTheGoodOnes_AndARerunAddsNothing()
        {
            var plan = await PlanAsync();
            var (good, bad) = (NewPhone(), NewPhone());
            var email = Email();
            var sheet = Sheet(
                Row(2, "Youssef  Adel", "+2" + good, email, "15/6/1998", "ذكر", plan.Name, "1/3/2025", "31/3/2025", "1,200 ج", "InstaPay"),
                Row(3, "Bad Row", bad, Email(), "1/1/2020", "ذكر", null, null, null, null)); // 6 years old
            var before = await CountAsync();

            var refused = await RunAsync(sheet, commit: true);
            Assert.False(refused.Committed);
            Assert.Equal(before, await CountAsync());

            var saved = await RunAsync(sheet, commit: true, skipErrors: true);
            Assert.True(saved.Committed);
            Assert.Equal(ImportRowStatus.Imported, saved.Results.Single(r => r.RowNumber == 2).Status);
            Assert.Equal(ImportRowStatus.Error, saved.Results.Single(r => r.RowNumber == 3).Status);

            await factory.WithDbAsync(async db =>
            {
                var member = await db.Members.Include(m => m.Memberships).ThenInclude(m => m.Payments).SingleAsync(m => m.Phone == good);
                Assert.Equal("Youssef Adel", member.Name);
                Assert.Equal(email, member.Email);
                Assert.Equal(new DateOnly(1998, 6, 15), member.DateOfBirth);
                Assert.False(string.IsNullOrEmpty(member.CheckInToken));

                var membership = Assert.Single(member.Memberships);
                // From 00:00 on 1 March to the end of 31 March, Cairo time.
                Assert.Equal(CairoMidnightUtc(2025, 3, 1), membership.StartDate);
                Assert.Equal(CairoMidnightUtc(2025, 4, 1), membership.EndDate);
                Assert.Equal(31, membership.DurationDays);
                Assert.Equal(1200m, membership.PricePaid);

                var payment = Assert.Single(membership.Payments);
                Assert.Equal(1200m, payment.Amount);
                Assert.Equal(PaymentMethod.InstaPay, payment.Method);
                Assert.Equal(membership.StartDate, payment.PaidAt);

                Assert.False(await db.Members.AnyAsync(m => m.Phone == bad));
            });

            var again = await RunAsync(sheet, commit: true, skipErrors: true);
            Assert.Equal(ImportRowStatus.AlreadyExists, again.Results.Single(r => r.RowNumber == 2).Status);
            Assert.Equal(0, again.NewMembers);
            Assert.Equal(before.Members + 1, (await CountAsync()).Members);
        }

        [Fact]
        public async Task PaidAndRemaining_GiveThePrice_TheTypeNamesThePlan_AndTheRestStaysDue()
        {
            var name = "Fitness Test" + Random.Shared.Next(1000, 9999);
            Plan plan = null!;
            await factory.WithDbAsync(async db =>
            {
                plan = await TestData.AddPlanAsync(db, price: 600, durationDays: 30);
                var tracked = await db.Plans.SingleAsync(p => p.Id == plan.Id);
                tracked.Name = name; // "<type> <plan>" in the file: "Fitness" + "Test1234"
                await db.SaveChangesAsync();
            });
            var parts = name.Split(' ');
            var (a, b, c) = (NewPhone(), NewPhone(), NewPhone());
            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5).ToString("d/M/yyyy");
            var sheet = Sheet(
                Row(2, "Nour", a, null, null, null, parts[1], start, null, "250", type: parts[0], remaining: "350"),
                Row(3, "Mai", b, null, null, null, parts[1], start, null, null, type: parts[0], remaining: "100"),     // plan price - 100 paid
                Row(4, "Hoda", c, null, null, null, parts[1], start, null, "700", type: parts[0], price: "600"));     // paid more than the price

            var summary = await RunAsync(sheet, commit: true, skipErrors: true);

            Assert.True(summary.Committed, MemberImporter.Describe(summary));
            Assert.Equal(450m, summary.AmountDueTotal);
            Assert.Contains(summary.Results.Single(r => r.RowNumber == 4).Problems, p => p.Contains("don't add up"));
            await factory.WithDbAsync(async db =>
            {
                var nour = await db.Memberships.Include(m => m.Payments).SingleAsync(m => m.Member.Phone == a);
                Assert.Equal(plan.Id, nour.PlanId);
                Assert.Equal(600m, nour.PricePaid);
                Assert.Equal(350m, nour.AmountDue);
                Assert.Equal(250m, Assert.Single(nour.Payments).Amount);

                var mai = await db.Memberships.Include(m => m.Payments).SingleAsync(m => m.Member.Phone == b);
                Assert.Equal(600m, mai.PricePaid);
                Assert.Equal(100m, mai.AmountDue);
                Assert.Equal(500m, Assert.Single(mai.Payments).Amount);

                var member = await db.Members.SingleAsync(m => m.Phone == a);
                Assert.Null(member.Email);
                Assert.Null(member.DateOfBirth);
                Assert.Null(member.Gender);
            });
        }

        [Fact]
        public async Task OverlappingMemberships_AndAnEmailUsedTwice_AreProblems()
        {
            var plan = await PlanAsync();
            var (a, b) = (NewPhone(), NewPhone());
            var shared = Email();
            var sheet = Sheet(
                Row(2, "Hana", a, Email(), "1/1/1990", "أنثى", plan.Name, "1/1/2025", "31/1/2025", null),
                Row(3, "Hana", a, Email(), "1/1/1990", "أنثى", plan.Name, "15/1/2025", "14/2/2025", null),
                Row(4, "Karim", b, shared, "1/1/1990", "ذكر", null, null, null, null),
                Row(5, "Karim Two", NewPhone(), shared, "1/1/1990", "ذكر", null, null, null, null));

            var summary = await RunAsync(sheet, commit: false);

            Assert.Contains(summary.Results.Single(r => r.RowNumber == 3).Problems, p => p.Contains("overlap"));
            Assert.Equal(ImportRowStatus.Error, summary.Results.Single(r => r.RowNumber == 2).Status); // same member
            Assert.Contains(summary.Results.Single(r => r.RowNumber == 5).Problems, p => p.Contains("also used by phone"));
        }

        [Fact]
        public async Task FiveThousandMembers_AreImportedQuickly()
        {
            var plan = await PlanAsync();
            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10);
            var rows = Enumerable.Range(0, 5000).Select(i => Row(i + 2, "Member Test", NewPhone(), Email(), "1/1/1995",
                i % 2 == 0 ? "Male" : "Female", plan.Name, start.ToString("d/M/yyyy"), null, i % 3 == 0 ? null : "500")).ToArray();
            var before = await CountAsync();

            var watch = Stopwatch.StartNew();
            var summary = await RunAsync(Sheet(rows), commit: true);
            watch.Stop();

            Assert.True(summary.Committed, MemberImporter.Describe(summary));
            Assert.Equal(5000, summary.NewMembers);
            Assert.Equal(before.Members + 5000, (await CountAsync()).Members);
            Assert.True(watch.Elapsed < TimeSpan.FromMinutes(2), $"5000 members took {watch.Elapsed}.");
        }

        #region Helpers

        private async Task<ImportSummary> RunAsync(ImportSheet sheet, bool commit, bool skipErrors = false)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var importer = new MemberImporter(services.GetRequiredService<GymDbContext>(),
                services.GetRequiredService<GymTimeZone>(), services.GetRequiredService<IClock>());
            return await importer.RunAsync(sheet, commit, skipErrors);
        }

        private async Task<Plan> PlanAsync()
        {
            Plan plan = null!;
            await factory.WithDbAsync(async db => plan = await db.Plans.AsNoTracking().Where(p => p.IsActive && p.DurationDays <= 365).OrderBy(p => p.Id).FirstAsync());
            return plan;
        }

        private async Task<(int Members, int Memberships)> CountAsync()
        {
            var counts = (0, 0);
            await factory.WithDbAsync(async db => counts = (await db.Members.IgnoreQueryFilters().CountAsync(), await db.Memberships.CountAsync()));
            return counts;
        }

        private static ImportSheet Sheet(params ImportRow[] rows) => new(rows, Enum.GetValues<ImportColumn>(), []);

        private static ImportRow Row(int number, string name, string phone, string? email, string? birth, string? gender,
            string? plan, string? start, string? end, string? amount, string? method = null,
            string? type = null, string? remaining = null, string? price = null)
            => new(number, new Dictionary<ImportColumn, string?>
            {
                [ImportColumn.PlanType] = type,
                [ImportColumn.Remaining] = remaining,
                [ImportColumn.Price] = price,
                [ImportColumn.Name] = name,
                [ImportColumn.Phone] = phone,
                [ImportColumn.Email] = email,
                [ImportColumn.BirthDate] = birth,
                [ImportColumn.Gender] = gender,
                [ImportColumn.Plan] = plan,
                [ImportColumn.StartDate] = start,
                [ImportColumn.EndDate] = end,
                [ImportColumn.Amount] = amount,
                [ImportColumn.PaymentMethod] = method,
            });

        // 015 numbers (other tests use 010 / 011 / 012), counted up from a random start so no two are the same.
        private static int _nextPhone = Random.Shared.Next(0, 90_000_000);
        private static string NewPhone() => "015" + Interlocked.Increment(ref _nextPhone).ToString("D8");

        private static string Email() => $"import-{Guid.NewGuid():N}@example.com";

        private static DateTime CairoMidnightUtc(int year, int month, int day)
            => TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified), Cairo);

        #endregion
    }
}
