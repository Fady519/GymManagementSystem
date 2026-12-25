using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Reports;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>The owner's reports page: money in and out, members, memberships, attendance and trainers for a period.</summary>
    public interface IReportService
    {
        Task<ReportResponse> GetAsync(ReportQuery query, CancellationToken ct = default);
    }

    /// <summary>
    /// Every number is computed on the server. The period is a range of gym-local days (inclusive), turned into a
    /// UTC range [start of From, start of the day after To). Each table is filtered in SQL and only small projected
    /// rows are read; grouping by local day / plan / method happens in memory on those rows (a year of payments of
    /// one gym is a few thousand rows at most).
    /// </summary>
    public class ReportService(IUnitOfWork unitOfWork, GymTimeZone gymTime, IClock clock) : IReportService
    {
        public async Task<ReportResponse> GetAsync(ReportQuery query, CancellationToken ct = default)
        {
            var fromUtc = gymTime.StartOfDayUtc(query.From);
            var toUtc = gymTime.StartOfDayUtc(query.To.AddDays(1));
            var now = clock.UtcNow;

            // ---- Money ----
            var payments = await unitOfWork.GetRepository<Payment>().Query().IgnoreQueryFilters()
                .Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtc)
                .Select(p => new { p.PaidAt, p.Type, p.Method, p.Amount, p.Membership.PlanName, p.Membership.PlanNameAr })
                .ToListAsync(ct);

            static decimal Income<T>(IEnumerable<T> rows, Func<T, PaymentType> type, Func<T, decimal> amount)
                => rows.Where(r => type(r) != PaymentType.Refund).Sum(amount);
            static decimal Refunds<T>(IEnumerable<T> rows, Func<T, PaymentType> type, Func<T, decimal> amount)
                => rows.Where(r => type(r) == PaymentType.Refund).Sum(amount);

            // Expenses are kept by gym-local day, so the period filter is the same days (no time zone step).
            var expenses = await unitOfWork.GetRepository<Expense>().Query()
                .Where(e => e.SpentOn >= query.From && e.SpentOn <= query.To)
                .Select(e => new { e.SpentOn, e.Category, e.Amount })
                .ToListAsync(ct);

            var income = Income(payments, p => p.Type, p => p.Amount);
            var refunds = Refunds(payments, p => p.Type, p => p.Amount);
            var spent = expenses.Sum(e => e.Amount);
            var revenue = new RevenueSummary(income, refunds, income - refunds, payments.Count, spent, income - refunds - spent);

            // Every day of the period, also the ones without money (a continuous chart).
            var byDayLookup = payments.GroupBy(p => gymTime.LocalDate(p.PaidAt)).ToDictionary(g => g.Key);
            var spentByDay = expenses.GroupBy(e => e.SpentOn).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
            var byDay = new List<RevenueByDay>();
            for (var day = query.From; day <= query.To; day = day.AddDays(1))
            {
                var rows = byDayLookup.TryGetValue(day, out var g) ? g.ToList() : [];
                var i = Income(rows, p => p.Type, p => p.Amount);
                var r = Refunds(rows, p => p.Type, p => p.Amount);
                var s = spentByDay.GetValueOrDefault(day);
                byDay.Add(new RevenueByDay(day, i, r, i - r, s, i - r - s));
            }

            var byPlan = payments
                .GroupBy(p => p.PlanName)
                .Select(g =>
                {
                    var i = Income(g, p => p.Type, p => p.Amount);
                    var r = Refunds(g, p => p.Type, p => p.Amount);
                    return new RevenueByPlan(g.Key, g.Select(p => p.PlanNameAr).FirstOrDefault(n => n != null), i, r, i - r,
                        g.Count(p => p.Type != PaymentType.Refund));
                })
                .OrderByDescending(p => p.Net).ThenBy(p => p.PlanName)
                .ToList();

            var byMethod = payments
                .GroupBy(p => p.Method)
                .Select(g =>
                {
                    var i = Income(g, p => p.Type, p => p.Amount);
                    var r = Refunds(g, p => p.Type, p => p.Amount);
                    return new RevenueByMethod(g.Key, i, r, i - r, g.Count());
                })
                .OrderByDescending(m => m.Net)
                .ToList();

            var byCategory = expenses
                .GroupBy(e => e.Category)
                .Select(g => new ExpenseByCategory(g.Key, g.Sum(e => e.Amount), g.Count()))
                .OrderByDescending(c => c.Amount).ThenBy(c => c.Category)
                .ToList();

            // ---- Members and memberships ----
            var newMembers = await unitOfWork.GetRepository<Member>().Query().IgnoreQueryFilters()
                .CountAsync(m => m.CreatedAt >= fromUtc && m.CreatedAt < toUtc, ct);

            var activity = new MembershipActivity(
                newMembers,
                payments.Count(p => p.Type == PaymentType.Purchase),
                payments.Count(p => p.Type == PaymentType.Renewal),
                await unitOfWork.GetRepository<MembershipFreeze>().Query().IgnoreQueryFilters()
                    .CountAsync(f => f.StartDate >= fromUtc && f.StartDate < toUtc, ct),
                await unitOfWork.GetRepository<Membership>().Query().IgnoreQueryFilters()
                    .CountAsync(m => m.CancelledAt >= fromUtc && m.CancelledAt < toUtc, ct));

            // ---- Attendance ----
            var checkIns = unitOfWork.GetRepository<CheckIn>().Query().IgnoreQueryFilters()
                .Where(c => c.Day >= query.From && c.Day <= query.To);

            // One grouped query for both counts (served by the (Day, Result) index).
            var byResult = await checkIns
                .GroupBy(c => c.Result)
                .Select(g => new { Result = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var allowed = byResult.Where(r => r.Result == CheckInResult.Allowed).Sum(r => r.Count);
            var denied = byResult.Where(r => r.Result == CheckInResult.Denied).Sum(r => r.Count);
            var visitors = await checkIns.Where(c => c.Result == CheckInResult.Allowed).Select(c => c.MemberId).Distinct().CountAsync(ct);

            // Classes of the period that already ended and weren't cancelled: only for those, attendance is known.
            var sessions = await unitOfWork.GetRepository<Session>().Query().IgnoreQueryFilters()
                .Where(s => s.StartDate >= fromUtc && s.StartDate < toUtc && s.Status == SessionStatus.Scheduled && s.EndDate <= now)
                .Select(s => new
                {
                    s.TrainerId,
                    TrainerName = s.Trainer.Name,
                    Booked = s.Bookings.Count(b => b.Status != BookingStatus.Cancelled),
                    Attended = s.Bookings.Count(b => b.Status == BookingStatus.Attended),
                })
                .ToListAsync(ct);

            static decimal? Rate(int attended, int noShows)
                => attended + noShows == 0 ? null : Math.Round(attended * 100m / (attended + noShows), 1);

            var bookings = sessions.Sum(s => s.Booked);
            var attended = sessions.Sum(s => s.Attended);
            var attendance = new AttendanceSummary(allowed, denied, visitors, sessions.Count, bookings, attended,
                bookings - attended, Rate(attended, bookings - attended));

            var trainers = sessions
                .GroupBy(s => new { s.TrainerId, s.TrainerName })
                .Select(g =>
                {
                    var b = g.Sum(s => s.Booked);
                    var a = g.Sum(s => s.Attended);
                    return new TrainerReportRow(g.Key.TrainerId, g.Key.TrainerName, g.Count(), b, a, b - a, Rate(a, b - a));
                })
                .OrderByDescending(t => t.ClassesTaught).ThenBy(t => t.TrainerName)
                .ToList();

            return new ReportResponse(query.From, query.To, revenue, byDay, byPlan, byMethod, byCategory, activity, attendance, trainers);
        }
    }
}
