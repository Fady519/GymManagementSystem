using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.CheckIns;
using GymManagementBLL.DTOs.Expenses;
using GymManagementBLL.DTOs.Members;
using GymManagementBLL.DTOs.Memberships;
using GymManagementBLL.DTOs.Payments;
using GymManagementBLL.DTOs.Reports;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementDAL.Entities.Enums;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace GymManagementAPI.Infrastructure.Exports
{
    /// <summary>"Exports" config section.</summary>
    public sealed class ExportOptions
    {
        public const string SectionName = "Exports";

        /// <summary>Bigger exports are refused (Export.TooManyRows) so one click can't load the whole database into memory.</summary>
        [Range(1, 100_000)]
        public int MaxRows { get; set; } = 10_000;
    }

    /// <summary>
    /// Excel / CSV downloads. The rows come from the same service methods (same filters) as the list pages;
    /// this class only decides the columns and the file format. Times are written in the gym's local time,
    /// because people read these files, not programs.
    /// </summary>
    public sealed class ExportService(
        IMemberService memberService,
        IMembershipService membershipService,
        IPaymentService paymentService,
        IExpenseService expenseService,
        ICheckInService checkInService,
        IReportService reportService,
        IAuditLogService auditLogService,
        GymTimeZone gymTime,
        IClock clock,
        IOptions<ExportOptions> options)
    {
        private int MaxRows => options.Value.MaxRows;

        public async Task<Result<ExportFile>> MembersAsync(MemberQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await memberService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Members", format, rows.Value,
            [
                new("Id", m => m.Id),
                new("Name", m => m.Name),
                new("Email", m => m.Email),
                new("Phone", m => m.Phone),
                new("Gender", m => m.Gender?.ToString()),
                new("Membership", m => m.MembershipState.ToString()),
                new("Joined", m => gymTime.ToLocal(m.CreatedAt)),
            ]);
        }

        public async Task<Result<ExportFile>> MembershipsAsync(MembershipQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await membershipService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Memberships", format, rows.Value,
            [
                new("Id", m => m.Id),
                new("Member Id", m => m.MemberId),
                new("Member", m => m.MemberName),
                new("Plan", m => m.PlanName),
                new("Plan (Arabic)", m => m.PlanNameAr),
                new("Price", m => m.PricePaid),
                new("Amount Due", m => m.AmountDue),
                new("Start", m => gymTime.ToLocal(m.StartDate)),
                new("End", m => gymTime.ToLocal(m.EndDate)),
                new("State", m => m.State.ToString()),
                new("Frozen Days", m => m.TotalFrozenDays),
                new("Cancelled At", m => m.CancelledAt is DateTime c ? gymTime.ToLocal(c) : null),
                new("Cancellation Reason", m => m.CancellationReason),
            ]);
        }

        public async Task<Result<ExportFile>> PaymentsAsync(PaymentQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await paymentService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Payments", format, rows.Value,
            [
                new("Id", p => p.Id),
                new("Paid At", p => gymTime.ToLocal(p.PaidAt)),
                new("Member Id", p => p.MemberId),
                new("Member", p => p.MemberName),
                new("Plan", p => p.PlanName),
                new("Plan (Arabic)", p => p.PlanNameAr),
                new("Type", p => p.Type.ToString()),
                new("Method", p => p.Method.ToString()),
                new("Reference", p => p.Reference),
                // Refunds are negative here, so a SUM in Excel gives the net revenue directly.
                new("Amount", p => p.Type == PaymentType.Refund ? -p.Amount : p.Amount),
                new("Received By", p => p.ReceivedBy),
                new("Notes", p => p.Notes),
            ]);
        }

        /// <summary>Every expense that matches the filters (gym owner only; the controller enforces it).</summary>
        public async Task<Result<ExportFile>> ExpensesAsync(ExpenseQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await expenseService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Expenses", format, rows.Value,
            [
                new("Id", e => e.Id),
                new("Day", e => e.SpentOn),
                new("Category", e => e.Category.ToString()),
                new("Amount", e => e.Amount),
                new("Description", e => e.Description),
                new("Entered By", e => e.CreatedBy),
                new("Entered At", e => gymTime.ToLocal(e.CreatedAt)),
            ]);
        }

        public async Task<Result<ExportFile>> CheckInsAsync(CheckInQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await checkInService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Check-ins", format, rows.Value,
            [
                new("Id", c => c.Id),
                new("Time", c => gymTime.ToLocal(c.CheckedInAt)),
                new("Day", c => c.Day),
                new("Member Id", c => c.MemberId),
                new("Member", c => c.MemberName),
                new("Result", c => c.Result.ToString()),
                new("Reason", c => c.DenyReason?.ToString()),
                new("Checked By", c => c.CheckedBy),
            ]);
        }

        /// <summary>The reports page as an Excel workbook: a summary sheet plus one sheet per table.</summary>
        public async Task<Result<ExportFile>> ReportAsync(ReportQuery query, CancellationToken ct)
        {
            var report = await reportService.GetAsync(query, ct);

            var summary = new List<(string Metric, object Value)>
            {
                ("From", report.From),
                ("To", report.To),
                ("Income", report.Revenue.Income),
                ("Refunds", report.Revenue.Refunds),
                ("Net revenue", report.Revenue.Net),
                ("Payments", report.Revenue.Payments),
                ("Expenses", report.Revenue.Expenses),
                ("Profit", report.Revenue.Profit),
                ("New members", report.Memberships.NewMembers),
                ("Memberships sold", report.Memberships.Sold),
                ("Renewals", report.Memberships.Renewed),
                ("Freezes", report.Memberships.Frozen),
                ("Cancellations", report.Memberships.Cancelled),
                ("Check-ins", report.Attendance.CheckIns),
                ("Refused check-ins", report.Attendance.DeniedCheckIns),
                ("Unique visitors", report.Attendance.UniqueVisitors),
                ("Classes held", report.Attendance.ClassesHeld),
                ("Class bookings", report.Attendance.Bookings),
                ("Attended", report.Attendance.Attended),
                ("No-shows", report.Attendance.NoShows),
                ("Attendance rate %", (object?)report.Attendance.AttendanceRate ?? "-"),
            };

            var content = TableExporter.ToXlsx(workbook =>
            {
                TableExporter.AddSheet(workbook, "Summary", summary,
                [
                    new("Metric", r => r.Metric),
                    new("Value", r => r.Value),
                ]);
                TableExporter.AddSheet(workbook, "Revenue by day", report.RevenueByDay,
                [
                    new("Day", r => r.Day),
                    new("Income", r => r.Income),
                    new("Refunds", r => r.Refunds),
                    new("Net", r => r.Net),
                    new("Expenses", r => r.Expenses),
                    new("Profit", r => r.Profit),
                ]);
                TableExporter.AddSheet(workbook, "Expenses by category", report.ExpensesByCategory,
                [
                    new("Category", r => r.Category.ToString()),
                    new("Count", r => r.Count),
                    new("Amount", r => r.Amount),
                ]);
                TableExporter.AddSheet(workbook, "Revenue by plan", report.RevenueByPlan,
                [
                    new("Plan", r => r.PlanName),
                    new("Plan (Arabic)", r => r.PlanNameAr),
                    new("Sold", r => r.Sold),
                    new("Income", r => r.Income),
                    new("Refunds", r => r.Refunds),
                    new("Net", r => r.Net),
                ]);
                TableExporter.AddSheet(workbook, "Revenue by method", report.RevenueByMethod,
                [
                    new("Method", r => r.Method.ToString()),
                    new("Payments", r => r.Payments),
                    new("Income", r => r.Income),
                    new("Refunds", r => r.Refunds),
                    new("Net", r => r.Net),
                ]);
                TableExporter.AddSheet(workbook, "Trainers", report.Trainers,
                [
                    new("Trainer", r => r.TrainerName),
                    new("Classes taught", r => r.ClassesTaught),
                    new("Bookings", r => r.Bookings),
                    new("Attended", r => r.Attended),
                    new("No-shows", r => r.NoShows),
                    new("Attendance rate %", r => r.AttendanceRate),
                ]);
            });

            var fileName = "report-" + query.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                + "-to-" + query.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".xlsx";
            return new ExportFile(content, TableExporter.XlsxContentType, fileName);
        }

        /// <summary>The audit log (SuperAdmin only; the controller enforces it). Text cells are protected against formulas like every export.</summary>
        public async Task<Result<ExportFile>> AuditLogAsync(GymManagementBLL.DTOs.AuditLogs.AuditLogQuery query, ExportFormat format, CancellationToken ct)
        {
            var rows = await auditLogService.GetForExportAsync(query, MaxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Build("Audit-log", format, rows.Value,
            [
                new("Id", a => a.Id),
                new("Time", a => gymTime.ToLocal(a.CreatedAt)),
                new("Actor", a => a.ActorName),
                new("Actor Email", a => a.ActorEmail),
                new("IP", a => a.ActorIp),
                new("Action", a => a.Action),
                new("Record", a => a.EntityType),
                new("Record Id", a => a.EntityId),
                new("Summary", a => a.Summary),
                new("Changes", a => string.Join("; ", a.Changes.Select(c => $"{c.Field}: {c.Old ?? "-"} → {c.New ?? "-"}"))),
            ]);
        }

        /// <summary>File name like "payments-2026-10-07.xlsx" (the gym's local date).</summary>
        private ExportFile Build<T>(string title, ExportFormat format, IReadOnlyList<T> rows, IReadOnlyList<ExportColumn<T>> columns)
        {
            var fileName = title.ToLowerInvariant() + "-"
                + gymTime.LocalDate(clock.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                + (format == ExportFormat.Csv ? ".csv" : ".xlsx");

            return format == ExportFormat.Csv
                ? new ExportFile(TableExporter.ToCsv(rows, columns), TableExporter.CsvContentType, fileName)
                : new ExportFile(TableExporter.ToXlsx(title, rows, columns), TableExporter.XlsxContentType, fileName);
        }
    }
}
