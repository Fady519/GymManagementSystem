namespace GymManagementBLL.DTOs.Plans
{
    /// <param name="Features">What the plan includes (bullet points on the public plan cards), in display order.</param>
    public sealed record PlanResponse(
        int Id,
        string Name,
        string Description,
        int DurationDays,
        decimal Price,
        bool IsActive,
        IReadOnlyList<PlanFeatureDto> Features,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    /// <summary>One feature line in English and Arabic (at least one of them; the website falls back to the other).</summary>
    public sealed record PlanFeatureDto(string? TextEn, string? TextAr);

    /// <param name="Features">Optional feature lines (max 8). Null or empty = no feature list.</param>
    public sealed record CreatePlanRequest(
        string Name,
        string Description,
        int DurationDays,
        decimal Price,
        IReadOnlyList<PlanFeatureDto>? Features = null);

    /// <param name="Features">Replaces the feature lines (max 8). Null or empty = no feature list.</param>
    public sealed record UpdatePlanRequest(
        string Name,
        string Description,
        int DurationDays,
        decimal Price,
        IReadOnlyList<PlanFeatureDto>? Features = null);

    public sealed record SetPlanStatusRequest(bool IsActive);
}
