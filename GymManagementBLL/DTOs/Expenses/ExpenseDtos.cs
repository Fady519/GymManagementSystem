using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Expenses
{
    /// <summary>One expense. <paramref name="CanEdit"/>: whether the caller may still change or delete it.</summary>
    public sealed record ExpenseResponse(
        int Id,
        ExpenseCategory Category,
        decimal Amount,
        DateOnly SpentOn,
        string? Description,
        string? CreatedBy,
        DateTime CreatedAt,
        bool CanEdit);

    /// <summary>Adds or changes an expense. SpentOn is the gym-local day (not in the future).</summary>
    public sealed class SaveExpenseRequest
    {
        public ExpenseCategory Category { get; set; }
        public decimal Amount { get; set; }
        public DateOnly SpentOn { get; set; }
        public string? Description { get; set; }
    }

    /// <summary>Filters of the expenses list. From / To are gym-local days (inclusive).</summary>
    public sealed class ExpenseQuery
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public ExpenseCategory? Category { get; set; }

        /// <summary>Text inside the description.</summary>
        public string? Search { get; set; }

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public sealed record ExpenseCategoryTotal(ExpenseCategory Category, decimal Total, int Count);

    /// <summary>Totals of the expenses that match the filters (owner only).</summary>
    public sealed record ExpenseSummaryResponse(int Count, decimal Total, IReadOnlyList<ExpenseCategoryTotal> ByCategory);
}
