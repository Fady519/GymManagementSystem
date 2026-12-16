using FluentValidation;
using GymManagementBLL.Auditing;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.AuditLogs;

namespace GymManagementBLL.Validators.AuditLogs
{
    public sealed class AuditLogQueryValidator : AbstractValidator<AuditLogQuery>
    {
        public const int TextMax = 100;

        public AuditLogQueryValidator()
        {
            RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null)
                .WithMessage("To must be after From.");
            RuleFor(x => x.ActorUserId).GreaterThan(0).When(x => x.ActorUserId is not null);
            RuleFor(x => x.Actor).MaximumLength(TextMax);
            RuleFor(x => x.Search).MaximumLength(TextMax);
            RuleFor(x => x.EntityId).MaximumLength(64);
            RuleFor(x => x.Action)
                .Must(a => AuditActions.All.Contains(a!)).When(x => !string.IsNullOrWhiteSpace(x.Action))
                .WithMessage("Unknown action (see GET /api/audit-logs/actions).");
            RuleFor(x => x.EntityType)
                .Must(t => AuditEntities.All.Contains(t!)).When(x => !string.IsNullOrWhiteSpace(x.EntityType))
                .WithMessage("Unknown record type (see GET /api/audit-logs/actions).");
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationExtensions.MaxPageSize);
        }
    }
}
