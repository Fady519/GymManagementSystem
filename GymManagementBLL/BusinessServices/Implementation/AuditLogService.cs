using GymManagementBLL.Auditing;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.AuditLogs;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public interface IAuditLogService
    {
        Task<PagedResult<AuditLogResponse>> GetAllAsync(AuditLogQuery query, CancellationToken ct = default);

        /// <summary>Every row that matches the filters (newest first), for the Excel / CSV export.</summary>
        Task<Result<IReadOnlyList<AuditLogResponse>>> GetForExportAsync(AuditLogQuery query, int maxRows, CancellationToken ct = default);

        AuditLogFiltersResponse GetFilters();
    }

    /// <summary>Reads the audit log (SuperAdmin only, enforced by the controller's policy). Rows are never edited here.</summary>
    public sealed class AuditLogService(IUnitOfWork unitOfWork) : IAuditLogService
    {
        public async Task<PagedResult<AuditLogResponse>> GetAllAsync(AuditLogQuery query, CancellationToken ct = default)
        {
            var page = await Filtered(query).ToPagedResultAsync(query.Page, query.PageSize, ct);
            return new PagedResult<AuditLogResponse>(page.Items.Select(ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount);
        }

        public async Task<Result<IReadOnlyList<AuditLogResponse>>> GetForExportAsync(AuditLogQuery query, int maxRows, CancellationToken ct = default)
        {
            var rows = await Filtered(query).ToExportListAsync(maxRows, ct);
            if (rows.IsFailure)
                return rows.Error;

            return Result.Success<IReadOnlyList<AuditLogResponse>>(rows.Value.Select(ToResponse).ToList());
        }

        public AuditLogFiltersResponse GetFilters() => new(AuditActions.All, AuditEntities.All);

        private IQueryable<AuditLog> Filtered(AuditLogQuery query)
        {
            var logs = unitOfWork.GetRepository<AuditLog>().Query();

            if (query.From is not null)
                logs = logs.Where(l => l.CreatedAt >= query.From);
            if (query.To is not null)
                logs = logs.Where(l => l.CreatedAt < query.To);
            if (query.ActorUserId is not null)
                logs = logs.Where(l => l.ActorUserId == query.ActorUserId);
            if (!string.IsNullOrWhiteSpace(query.Actor))
            {
                var actor = query.Actor.Trim();
                logs = logs.Where(l => l.ActorName.Contains(actor) || (l.ActorEmail != null && l.ActorEmail.Contains(actor)));
            }
            if (!string.IsNullOrWhiteSpace(query.Action))
                logs = logs.Where(l => l.Action == query.Action.Trim());
            if (!string.IsNullOrWhiteSpace(query.EntityType))
                logs = logs.Where(l => l.EntityType == query.EntityType.Trim());
            if (!string.IsNullOrWhiteSpace(query.EntityId))
                logs = logs.Where(l => l.EntityId == query.EntityId.Trim());
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                logs = logs.Where(l => l.Summary.Contains(search));
            }

            return logs.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id);
        }

        private static AuditLogResponse ToResponse(AuditLog l) => new(
            l.Id, l.CreatedAt, l.ActorUserId, l.ActorName, l.ActorEmail, l.ActorIp,
            l.Action, l.EntityType, l.EntityId, l.Summary, ParseChanges(l.Changes));

        private static IReadOnlyList<AuditChange> ParseChanges(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return [];

            try
            {
                return JsonSerializer.Deserialize<List<AuditChange>>(json, AuditTrail.JsonOptions) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }
}
