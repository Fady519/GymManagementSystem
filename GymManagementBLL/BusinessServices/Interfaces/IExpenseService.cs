using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Expenses;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <summary>Who is asking: the gym owner sees and changes every expense, staff only their own (see <see cref="IExpenseService"/>).</summary>
    public sealed record ExpenseActor(int UserId, bool IsOwner);

    /// <summary>
    /// Money the gym spent. The owner sees everything (list, totals, export) and can change or delete any expense.
    /// Staff can enter expenses and see only the ones they entered; they can fix or delete one only on the day
    /// they entered it (after that it is the owner's).
    /// </summary>
    public interface IExpenseService
    {
        Task<PagedResult<ExpenseResponse>> GetAllAsync(ExpenseQuery query, ExpenseActor actor, CancellationToken ct = default);
        Task<ExpenseSummaryResponse> GetSummaryAsync(ExpenseQuery query, CancellationToken ct = default);
        Task<Result<IReadOnlyList<ExpenseResponse>>> GetForExportAsync(ExpenseQuery query, int maxRows, CancellationToken ct = default);
        Task<Result<ExpenseResponse>> GetByIdAsync(int id, ExpenseActor actor, CancellationToken ct = default);
        Task<Result<ExpenseResponse>> CreateAsync(SaveExpenseRequest request, ExpenseActor actor, CancellationToken ct = default);
        Task<Result<ExpenseResponse>> UpdateAsync(int id, SaveExpenseRequest request, ExpenseActor actor, CancellationToken ct = default);
        Task<Result> DeleteAsync(int id, ExpenseActor actor, CancellationToken ct = default);
    }
}
