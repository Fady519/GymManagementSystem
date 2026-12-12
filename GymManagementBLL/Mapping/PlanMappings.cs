using GymManagementBLL.DTOs.Plans;
using GymManagementDAL.Entities;

namespace GymManagementBLL.Mapping
{
    /// <summary>
    /// Explicit entity → DTO mapping for plans (no reflection, compile-time checked).
    /// </summary>
    public static class PlanMappings
    {
        public static PlanResponse ToResponse(this Plan plan) => new(
            plan.Id,
            plan.Name,
            plan.NameAr,
            plan.Description,
            plan.DescriptionAr,
            plan.DurationDays,
            plan.Price,
            plan.IsActive,
            plan.Features.Select(f => new PlanFeatureDto(f.TextEn, f.TextAr)).ToList(),
            plan.CreatedAt,
            plan.UpdatedAt);

        /// <summary>Trims the texts (empty = null) and drops lines that are empty in both languages.</summary>
        public static List<PlanFeature> ToEntities(this IReadOnlyList<PlanFeatureDto>? features)
            => (features ?? [])
                .Select(f => new PlanFeature
                {
                    TextEn = string.IsNullOrWhiteSpace(f.TextEn) ? null : f.TextEn.Trim(),
                    TextAr = string.IsNullOrWhiteSpace(f.TextAr) ? null : f.TextAr.Trim(),
                })
                .Where(f => f.TextEn is not null || f.TextAr is not null)
                .ToList();
    }
}
