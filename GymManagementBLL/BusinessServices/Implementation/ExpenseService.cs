using System.Globalization;
using System.Linq.Expressions;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Expenses;
using GymManagementBLL.Errors;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class ExpenseService(IUnitOfWork unitOfWork, IClock clock, GymTimeZone gymTime, IAuditTrail audit, IMemoryCache cache)
        : IExpenseService
    {
        public async Task<PagedResult<ExpenseResponse>> GetAllAsync(ExpenseQuery query, ExpenseActor actor, CancellationToken ct = default)
        {
            var expenses = Filtered(query);
            // Staff see only what they entered themselves: no totals of the gym's spending.
            if (!actor.IsOwner)
                expenses = expenses.Where(e => e.CreatedByUserId == actor.UserId);

            return await Sorted(expenses).Select(ToResponse(actor)).ToPagedResultAsync(query.Page, query.PageSize, ct);
        }

        public async Task<ExpenseSummaryResponse> GetSummaryAsync(ExpenseQuery query, CancellationToken ct = default)
        {
            // One small row per category, summed in SQL.
            var byCategory = await Filtered(query)
                .GroupBy(e => e.Category)
                .Select(g => new ExpenseCategoryTotal(g.Key, g.Sum(e => e.Amount), g.Count()))
                .ToListAsync(ct);

            var ordered = byCategory.OrderByDescending(c => c.Total).ThenBy(c => c.Category).ToList();
            return new ExpenseSummaryResponse(ordered.Sum(c => c.Count), ordered.Sum(c => c.Total), ordered);
        }

        public async Task<Result<IReadOnlyList<ExpenseResponse>>> GetForExportAsync(ExpenseQuery query, int maxRows, CancellationToken ct = default)
            => await Sorted(Filtered(query)).Select(ToResponse(new ExpenseActor(0, IsOwner: true))).ToExportListAsync(maxRows, ct);

        public async Task<Result<ExpenseResponse>> GetByIdAsync(int id, ExpenseActor actor, CancellationToken ct = default)
        {
            var expenses = unitOfWork.GetRepository<Expense>().Query().Where(e => e.Id == id);
            if (!actor.IsOwner)
                expenses = expenses.Where(e => e.CreatedByUserId == actor.UserId);

            var expense = await expenses.Select(ToResponse(actor)).FirstOrDefaultAsync(ct);
            return expense is null ? ExpenseErrors.NotFound(id) : expense;
        }

        public async Task<Result<ExpenseResponse>> CreateAsync(SaveExpenseRequest request, ExpenseActor actor, CancellationToken ct = default)
        {
            var expense = new Expense { CreatedByUserId = actor.UserId };
            Apply(expense, request);
            unitOfWork.GetRepository<Expense>().Add(expense);
            await unitOfWork.SaveChangesAsync(ct);

            await audit.RecordAsync(new AuditEntry(AuditActions.ExpenseCreated, AuditEntities.Expense, expense.Id.ToString(CultureInfo.InvariantCulture),
                $"Expense added: {expense.Category} {expense.Amount:0.00} on {expense.SpentOn:yyyy-MM-dd}",
                AuditDiff.Compare(new Dictionary<string, string?>(), Snapshot(expense))), ct);

            ForgetDashboardNumbers();
            return await GetByIdAsync(expense.Id, actor, ct);
        }

        public async Task<Result<ExpenseResponse>> UpdateAsync(int id, SaveExpenseRequest request, ExpenseActor actor, CancellationToken ct = default)
        {
            var expense = await unitOfWork.GetRepository<Expense>().GetByIdAsync(id, ct);
            var check = CheckAccess(expense, id, actor);
            if (check.IsFailure)
                return check.Error;

            var before = Snapshot(expense!);
            Apply(expense!, request);
            var changes = AuditDiff.Compare(before, Snapshot(expense!));

            if (changes.Count > 0)
            {
                audit.Record(new AuditEntry(AuditActions.ExpenseUpdated, AuditEntities.Expense, id.ToString(CultureInfo.InvariantCulture),
                    $"Expense edited: {expense!.Category} {expense.Amount:0.00} on {expense.SpentOn:yyyy-MM-dd}", changes));
                await unitOfWork.SaveChangesAsync(ct);
                ForgetDashboardNumbers();
            }

            return await GetByIdAsync(id, actor, ct);
        }

        public async Task<Result> DeleteAsync(int id, ExpenseActor actor, CancellationToken ct = default)
        {
            var repo = unitOfWork.GetRepository<Expense>();
            var expense = await repo.GetByIdAsync(id, ct);
            var check = CheckAccess(expense, id, actor);
            if (check.IsFailure)
                return check.Error;

            // Soft delete: the audit log keeps what it was.
            audit.Record(new AuditEntry(AuditActions.ExpenseDeleted, AuditEntities.Expense, id.ToString(CultureInfo.InvariantCulture),
                $"Expense deleted: {expense!.Category} {expense.Amount:0.00} on {expense.SpentOn:yyyy-MM-dd}",
                AuditDiff.Compare(Snapshot(expense!), new Dictionary<string, string?>())));
            repo.Remove(expense!);
            await unitOfWork.SaveChangesAsync(ct);

            ForgetDashboardNumbers();
            return Result.Success();
        }

        /// <summary>
        /// Owner: any expense. Staff: only their own, and only on the gym-local day they entered it, so a typo can be
        /// fixed but the history can't be rewritten. Someone else's expense is "not found" for staff (they can't see it).
        /// </summary>
        private Result CheckAccess(Expense? expense, int id, ExpenseActor actor)
        {
            if (expense is null || (!actor.IsOwner && expense.CreatedByUserId != actor.UserId))
                return ExpenseErrors.NotFound(id);

            if (!actor.IsOwner && gymTime.LocalDate(expense.CreatedAt) != gymTime.LocalDate(clock.UtcNow))
                return ExpenseErrors.EditNotAllowed;

            return Result.Success();
        }

        private static void Apply(Expense expense, SaveExpenseRequest request)
        {
            expense.Category = request.Category;
            expense.Amount = request.Amount;
            expense.SpentOn = request.SpentOn;
            expense.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        }

        private static Dictionary<string, string?> Snapshot(Expense expense)
            => AuditDiff.Snapshot(expense, nameof(Expense.IsDeleted), nameof(Expense.DeletedAt), nameof(Expense.CreatedByUserId));

        /// <summary>The dashboard numbers are cached for a few seconds; a new expense should show at once.</summary>
        private void ForgetDashboardNumbers() => cache.Remove(AnalyticsService.SummaryCacheKey);

        private IQueryable<Expense> Filtered(ExpenseQuery query)
        {
            var expenses = unitOfWork.GetRepository<Expense>().Query();

            if (query.From is not null)
                expenses = expenses.Where(e => e.SpentOn >= query.From);
            if (query.To is not null)
                expenses = expenses.Where(e => e.SpentOn <= query.To);
            if (query.Category is not null)
                expenses = expenses.Where(e => e.Category == query.Category);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                expenses = expenses.Where(e => e.Description != null && e.Description.Contains(search));
            }

            return expenses;
        }

        private static IQueryable<Expense> Sorted(IQueryable<Expense> expenses)
            => expenses.OrderByDescending(e => e.SpentOn).ThenByDescending(e => e.Id);

        /// <summary>
        /// The projection SQL runs. CanEdit uses the same rule as <see cref="CheckAccess"/>: for staff, "entered today"
        /// is CreatedAt within today's gym-local day, as a UTC range so it translates to SQL.
        /// </summary>
        private Expression<Func<Expense, ExpenseResponse>> ToResponse(ExpenseActor actor)
        {
            var todayStartUtc = gymTime.StartOfDayUtc(gymTime.LocalDate(clock.UtcNow));
            var isOwner = actor.IsOwner;
            var userId = actor.UserId;

            return e => new ExpenseResponse(
                e.Id,
                e.Category,
                e.Amount,
                e.SpentOn,
                e.Description,
                e.CreatedByUser != null ? e.CreatedByUser.FullName : null,
                e.CreatedAt,
                isOwner || (e.CreatedByUserId == userId && e.CreatedAt >= todayStartUtc));
        }
    }
}
