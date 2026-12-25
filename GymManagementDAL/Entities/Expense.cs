using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;

namespace GymManagementDAL.Entities
{
    /// <summary>
    /// Money the gym spent (a repair, the electricity bill, rent...). Reports subtract expenses from the revenue
    /// to give the profit. Bills are entered by hand when they arrive (the amount changes every month).
    /// </summary>
    public class Expense : BaseEntity, ISoftDeletable
    {
        public ExpenseCategory Category { get; set; }

        /// <summary>Always positive.</summary>
        public decimal Amount { get; set; }

        /// <summary>The gym-local day the money was spent (reports count it on that day).</summary>
        public DateOnly SpentOn { get; set; }

        /// <summary>What it was for, e.g. "Treadmill motor repair" or "Electricity, March".</summary>
        public string? Description { get; set; }

        /// <summary>The staff account that entered it.</summary>
        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedByUser { get; set; }

        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
