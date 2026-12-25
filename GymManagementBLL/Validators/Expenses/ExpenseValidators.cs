using FluentValidation;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Expenses;

namespace GymManagementBLL.Validators.Expenses
{
    public static class ExpenseLimits
    {
        /// <summary>The column is decimal(10,2).</summary>
        public const decimal MaxAmount = 10_000_000m;
        public const int DescriptionMax = 300;
        public const int SearchMax = 100;

        /// <summary>How far back an expense may be entered (old bills typed in late).</summary>
        public const int MaxYearsBack = 5;
    }

    public sealed class SaveExpenseRequestValidator : AbstractValidator<SaveExpenseRequest>
    {
        public SaveExpenseRequestValidator(IClock clock, GymTimeZone gymTime)
        {
            var today = gymTime.LocalDate(clock.UtcNow);

            RuleFor(x => x.Category).IsInEnum();
            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("The amount must be more than 0.")
                .LessThan(ExpenseLimits.MaxAmount).WithMessage("The amount is too large.")
                .PrecisionScale(10, 2, ignoreTrailingZeros: true).WithMessage("Use at most 2 decimal places.");
            RuleFor(x => x.SpentOn)
                .NotEmpty().WithMessage("Choose the day.")
                .LessThanOrEqualTo(today).WithMessage("The day can't be in the future.")
                .GreaterThan(today.AddYears(-ExpenseLimits.MaxYearsBack)).WithMessage("The day is too far in the past.");
            RuleFor(x => x.Description).MaximumLength(ExpenseLimits.DescriptionMax);
        }
    }

    public sealed class ExpenseQueryValidator : AbstractValidator<ExpenseQuery>
    {
        public ExpenseQueryValidator()
        {
            RuleFor(x => x.Category).IsInEnum();
            RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null)
                .WithMessage("To must be on or after From.");
            RuleFor(x => x.Search).MaximumLength(ExpenseLimits.SearchMax);
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationExtensions.MaxPageSize);
        }
    }
}
