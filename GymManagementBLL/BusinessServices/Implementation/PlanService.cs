using GymManagementBLL.Abstractions;
using GymManagementBLL.Auditing;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Plans;
using GymManagementBLL.Errors;
using GymManagementBLL.Mapping;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class PlanService : IPlanService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IClock _clock;
        private readonly IAuditTrail _audit;

        public PlanService(IUnitOfWork unitOfWork, IClock clock, IAuditTrail audit)
        {
            _unitOfWork = unitOfWork;
            _clock = clock;
            _audit = audit;
        }

        public async Task<IReadOnlyList<PlanResponse>> GetAllAsync(bool? isActive = null, CancellationToken ct = default)
        {
            var plans = isActive is null
                ? await _unitOfWork.GetRepository<Plan>().ListAsync(ct: ct)
                : await _unitOfWork.GetRepository<Plan>().ListAsync(p => p.IsActive == isActive.Value, ct);

            return plans.OrderBy(p => p.Price).ThenBy(p => p.Id).Select(p => p.ToResponse()).ToList();
        }

        public async Task<Result<PlanResponse>> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var plan = await _unitOfWork.GetRepository<Plan>().GetByIdAsync(id, ct);

            if (plan is null)
                return PlanErrors.NotFound(id);

            return plan.ToResponse();
        }

        public async Task<Result<PlanResponse>> CreateAsync(CreatePlanRequest request, CancellationToken ct = default)
        {
            var repo = _unitOfWork.GetRepository<Plan>();
            var name = request.Name.Trim();

            if (await repo.AnyAsync(p => p.Name == name, ct))
                return PlanErrors.NameTaken(name);

            var plan = new Plan
            {
                Name = name,
                Description = request.Description.Trim(),
                NameAr = Clean(request.NameAr),
                DescriptionAr = Clean(request.DescriptionAr),
                DurationDays = request.DurationDays,
                Price = request.Price,
                IsActive = true,
                Features = request.Features.ToEntities(),
            };

            repo.Add(plan);
            await _unitOfWork.SaveChangesAsync(ct);

            // The id exists only after the insert, so this row is saved right after it.
            await _audit.RecordAsync(new AuditEntry(AuditActions.PlanCreated, AuditEntities.Plan, plan.Id.ToString(),
                $"Plan \"{plan.Name}\" created ({plan.Price:0.00}, {plan.DurationDays} days)",
                AuditDiff.Compare(new Dictionary<string, string?>(), Snapshot(plan))), ct);

            return plan.ToResponse();
        }

        public async Task<Result<PlanResponse>> UpdateAsync(int id, UpdatePlanRequest request, CancellationToken ct = default)
        {
            var repo = _unitOfWork.GetRepository<Plan>();
            var plan = await repo.GetByIdAsync(id, ct);

            if (plan is null)
                return PlanErrors.NotFound(id);

            var name = request.Name.Trim();

            if (await repo.AnyAsync(p => p.Id != id && p.Name == name, ct))
                return PlanErrors.NameTaken(name);

            var before = Snapshot(plan);
            var oldPrice = plan.Price;

            // Editing is always allowed: existing memberships keep their own copy
            // (snapshot) of the plan's name, price and duration.
            plan.Name = name;
            plan.Description = request.Description.Trim();
            plan.NameAr = Clean(request.NameAr);
            plan.DescriptionAr = Clean(request.DescriptionAr);
            plan.DurationDays = request.DurationDays;
            plan.Price = request.Price;
            plan.Features = request.Features.ToEntities();

            var changes = AuditDiff.Compare(before, Snapshot(plan));
            if (changes.Count > 0)
            {
                var priceChanged = oldPrice != plan.Price;
                _audit.Record(new AuditEntry(
                    priceChanged ? AuditActions.PlanPriceChanged : AuditActions.PlanUpdated, AuditEntities.Plan, plan.Id.ToString(),
                    priceChanged
                        ? $"Plan \"{plan.Name}\": price {oldPrice:0.00} → {plan.Price:0.00}"
                        : $"Plan \"{plan.Name}\" edited",
                    changes));
            }

            await _unitOfWork.SaveChangesAsync(ct);

            return plan.ToResponse();
        }

        public async Task<Result<PlanResponse>> SetStatusAsync(int id, bool isActive, CancellationToken ct = default)
        {
            var plan = await _unitOfWork.GetRepository<Plan>().GetByIdAsync(id, ct);

            if (plan is null)
                return PlanErrors.NotFound(id);

            // Deactivating only hides the plan from new subscriptions;
            // existing memberships keep running, so it is always allowed.
            if (plan.IsActive != isActive)
            {
                plan.IsActive = isActive;
                _audit.Record(new AuditEntry(isActive ? AuditActions.PlanActivated : AuditActions.PlanDeactivated,
                    AuditEntities.Plan, plan.Id.ToString(),
                    $"Plan \"{plan.Name}\" {(isActive ? "activated" : "deactivated")}",
                    [AuditDiff.Field(nameof(Plan.IsActive), !isActive, isActive)]));
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return plan.ToResponse();
        }

        public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
        {
            var repo = _unitOfWork.GetRepository<Plan>();
            var plan = await repo.GetByIdAsync(id, ct);

            if (plan is null)
                return PlanErrors.NotFound(id);

            if (await HasActiveMembershipsAsync(id, ct))
                return PlanErrors.HasActiveMemberships;

            // Soft delete: the row stays in the database (IsDeleted = true),
            // so old memberships and revenue reports still work.
            repo.Remove(plan);
            _audit.Record(new AuditEntry(AuditActions.PlanDeleted, AuditEntities.Plan, plan.Id.ToString(),
                $"Plan \"{plan.Name}\" deleted",
                AuditDiff.Compare(Snapshot(plan), new Dictionary<string, string?>())));
            await _unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
        }

        #region Helper Methods

        /// <summary>The plan's values for the audit log (the features as one line of text).</summary>
        private static Dictionary<string, string?> Snapshot(Plan plan)
        {
            var values = AuditDiff.Snapshot(plan, nameof(Plan.IsDeleted));
            values[nameof(Plan.Features)] = plan.Features.Count == 0 ? null
                : string.Join(" | ", plan.Features.Select(f => string.Join(" / ", new[] { f.TextEn, f.TextAr }.Where(t => !string.IsNullOrWhiteSpace(t)))));
            return values;
        }

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        /// <summary>Active = not cancelled and not expired yet (frozen memberships count as active).</summary>
        private Task<bool> HasActiveMembershipsAsync(int planId, CancellationToken ct)
        {
            var now = _clock.UtcNow;
            return _unitOfWork.GetRepository<Membership>()
                .AnyAsync(m => m.PlanId == planId
                               && m.Status != MembershipStatus.Cancelled
                               && m.EndDate > now, ct);
        }

        #endregion
    }
}
