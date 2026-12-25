using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Reports
{
    /// <summary>The report period: gym-local dates, both inclusive (at most 366 days).</summary>
    public sealed class ReportQuery
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
    }

    /// <summary>
    /// The admin report for a period, all computed on the server. Money: Income = purchases + renewals, Net = Income - Refunds.
    /// Days/plans/methods are listed even when their income is only refunds. Attendance rate = attended / (attended + no-shows)
    /// for bookings of finished, not-cancelled classes (null when there were none).
    /// </summary>
    public sealed record ReportResponse(
        DateOnly From,
        DateOnly To,
        RevenueSummary Revenue,
        IReadOnlyList<RevenueByDay> RevenueByDay,
        IReadOnlyList<RevenueByPlan> RevenueByPlan,
        IReadOnlyList<RevenueByMethod> RevenueByMethod,
        IReadOnlyList<ExpenseByCategory> ExpensesByCategory,
        MembershipActivity Memberships,
        AttendanceSummary Attendance,
        IReadOnlyList<TrainerReportRow> Trainers);

    /// <param name="Net">Income minus refunds.</param>
    /// <param name="Expenses">Money the gym spent in the period (repairs, bills, rent...).</param>
    /// <param name="Profit">Net minus expenses.</param>
    public sealed record RevenueSummary(decimal Income, decimal Refunds, decimal Net, int Payments, decimal Expenses, decimal Profit);

    public sealed record RevenueByDay(DateOnly Day, decimal Income, decimal Refunds, decimal Net, decimal Expenses, decimal Profit);

    public sealed record ExpenseByCategory(ExpenseCategory Category, decimal Amount, int Count);

    public sealed record RevenueByPlan(string PlanName, string? PlanNameAr, decimal Income, decimal Refunds, decimal Net, int Sold);

    public sealed record RevenueByMethod(PaymentMethod Method, decimal Income, decimal Refunds, decimal Net, int Payments);

    /// <param name="NewMembers">Members added in the period.</param>
    /// <param name="Sold">New memberships (first purchase payments) in the period.</param>
    /// <param name="Renewed">Renewals in the period.</param>
    /// <param name="Frozen">Freezes started in the period.</param>
    /// <param name="Cancelled">Memberships cancelled in the period.</param>
    public sealed record MembershipActivity(int NewMembers, int Sold, int Renewed, int Frozen, int Cancelled);

    public sealed record AttendanceSummary(
        int CheckIns,
        int DeniedCheckIns,
        int UniqueVisitors,
        int ClassesHeld,
        int Bookings,
        int Attended,
        int NoShows,
        decimal? AttendanceRate);

    public sealed record TrainerReportRow(
        int TrainerId,
        string TrainerName,
        int ClassesTaught,
        int Bookings,
        int Attended,
        int NoShows,
        decimal? AttendanceRate);
}
