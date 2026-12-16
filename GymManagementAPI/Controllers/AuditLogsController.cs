using GymManagementAPI.Infrastructure;
using GymManagementAPI.Infrastructure.Exports;
using GymManagementBLL.BusinessServices.Implementation;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.AuditLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// The audit log of sensitive staff actions (refunds, cancellations, price and settings changes, accounts
    /// disabled / enabled, temporary passwords, payment requests approved / rejected, deletes), newest first.
    /// SuperAdmin only: it is the owner's oversight of what staff (other admins included) did. Read-only: the
    /// API has no way to edit or delete audit rows.
    /// </summary>
    [Route("api/audit-logs")]
    [Authorize(Policy = AppPolicies.SuperAdminOnly)]
    public sealed class AuditLogsController(IAuditLogService auditLogs, ExportService exportService) : ApiControllerBase
    {
        [HttpGet]
        [ProducesResponseType<PagedResult<AuditLogResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<PagedResult<AuditLogResponse>>> GetAll([FromQuery] AuditLogQuery query, CancellationToken ct)
            => Ok(await auditLogs.GetAllAsync(query, ct));

        /// <summary>The audited action names and record types (for the filters).</summary>
        [HttpGet("actions")]
        [ProducesResponseType<AuditLogFiltersResponse>(StatusCodes.Status200OK)]
        public ActionResult<AuditLogFiltersResponse> GetActions() => Ok(auditLogs.GetFilters());

        /// <summary>The filtered log as Excel (default) or CSV (paging ignored).</summary>
        [HttpGet("export")]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(AppPolicies.ExpensiveRateLimit)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, TableExporter.XlsxContentType, "text/csv")]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<IActionResult> Export([FromQuery] AuditLogQuery query, CancellationToken ct, [FromQuery] ExportFormat format = ExportFormat.Xlsx)
        {
            var result = await exportService.AuditLogAsync(query, format, ct);
            return result.IsSuccess
                ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
                : Problem(result.Error);
        }
    }
}
