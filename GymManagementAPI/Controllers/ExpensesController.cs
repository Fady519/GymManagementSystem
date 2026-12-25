using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Expenses;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// Money the gym spent (repairs, bills, rent...), subtracted from the revenue in the reports.
    /// Staff can enter expenses and see only their own; the gym owner sees and changes all of them.
    /// Each action has its own policy (policies on the class and the action would BOTH have to pass).
    /// </summary>
    [Route("api/expenses")]
    public sealed class ExpensesController(IExpenseService expenseService) : ApiControllerBase
    {
        private ExpenseActor Actor => new(CurrentUserId, IsOwner: User.IsInRole(AppRoles.SuperAdmin));

        /// <summary>Expenses, newest day first. The owner gets every expense; staff only the ones they entered.</summary>
        [HttpGet]
        [Authorize(Policy = AppPolicies.AdminAccess)]
        [ProducesResponseType<PagedResult<ExpenseResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<PagedResult<ExpenseResponse>>> GetAll([FromQuery] ExpenseQuery query, CancellationToken ct)
            => Ok(await expenseService.GetAllAsync(query, Actor, ct));

        /// <summary>Total spent and the total per category, for the same filters as the list (gym owner only).</summary>
        [HttpGet("summary")]
        [Authorize(Policy = AppPolicies.FinanceAccess)]
        [ProducesResponseType<ExpenseSummaryResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<ExpenseSummaryResponse>> GetSummary([FromQuery] ExpenseQuery query, CancellationToken ct)
            => Ok(await expenseService.GetSummaryAsync(query, ct));

        /// <summary>One expense (staff: only one they entered).</summary>
        [HttpGet("{id:int}")]
        [Authorize(Policy = AppPolicies.AdminAccess)]
        [ProducesResponseType<ExpenseResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<ExpenseResponse>> GetById(int id, CancellationToken ct)
        {
            var result = await expenseService.GetByIdAsync(id, Actor, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Adds an expense (a repair, this month's electricity bill...).</summary>
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminAccess)]
        [ProducesResponseType<ExpenseResponse>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<ExpenseResponse>> Create(SaveExpenseRequest request, CancellationToken ct)
        {
            var result = await expenseService.CreateAsync(request, Actor, ct);
            return result.IsSuccess
                ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
                : Problem(result.Error);
        }

        /// <summary>Changes an expense. Staff: only their own, on the day they entered it (403 after that).</summary>
        [HttpPut("{id:int}")]
        [Authorize(Policy = AppPolicies.AdminAccess)]
        [ProducesResponseType<ExpenseResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<ExpenseResponse>> Update(int id, SaveExpenseRequest request, CancellationToken ct)
        {
            var result = await expenseService.UpdateAsync(id, request, Actor, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Deletes an expense (soft delete; the audit log keeps it). Same rule as editing.</summary>
        [HttpDelete("{id:int}")]
        [Authorize(Policy = AppPolicies.AdminAccess)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var result = await expenseService.DeleteAsync(id, Actor, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }
    }
}
