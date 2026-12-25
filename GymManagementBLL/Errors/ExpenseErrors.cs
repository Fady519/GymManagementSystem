using GymManagementBLL.Common;

namespace GymManagementBLL.Errors
{
    public static class ExpenseErrors
    {
        public static Error NotFound(int id) =>
            Error.NotFound("Expense.NotFound", $"Expense with id {id} was not found.");

        /// <summary>Staff may fix only the expenses they entered themselves, on the same day.</summary>
        public static readonly Error EditNotAllowed =
            Error.Forbidden("Expense.EditNotAllowed",
                "You can only change an expense you entered yourself, on the same day. Ask the gym owner to change it.");
    }
}
