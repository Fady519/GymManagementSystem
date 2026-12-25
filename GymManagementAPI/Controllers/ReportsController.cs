using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.DTOs.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>The reports page: money in and out, members, attendance (gym owner only). Excel: GET /api/exports/report with the same dates.</summary>
    [Route("api/reports")]
    [Authorize(Policy = AppPolicies.FinanceAccess)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(AppPolicies.ExpensiveRateLimit)]
    public sealed class ReportsController(IReportService reportService) : ApiControllerBase
    {
        /// <summary>
        /// Revenue (income, refunds, net by day / plan / method), new members, memberships sold / renewed / frozen /
        /// cancelled, attendance (check-ins, class attendance rate) and a per-trainer report for a period.
        /// from and to are gym-local dates (yyyy-MM-dd), both inclusive, at most 366 days.
        /// </summary>
        [HttpGet]
        [ProducesResponseType<ReportResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<ReportResponse>> Get([FromQuery] ReportQuery query, CancellationToken ct)
            => Ok(await reportService.GetAsync(query, ct));
    }
}
