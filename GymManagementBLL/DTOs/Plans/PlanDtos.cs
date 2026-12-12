namespace GymManagementBLL.DTOs.Plans
{
    /// <param name="Features">What the plan includes (bullet points on the public plan cards), in display order.</param>
    public sealed record PlanResponse(
        int Id,
        string Name,
        string? NameAr,
        string Description,
        string? DescriptionAr,
        int DurationDays,
        decimal Price,
        bool IsActive,
        IReadOnlyList<PlanFeatureDto> Features,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    /// <summary>One feature line in English and Arabic (at least one of them; the website falls back to the other).</summary>
    public sealed record PlanFeatureDto(string? TextEn, string? TextAr);

    /// <param name="Features">Optional feature lines (max 8). Null or empty = no feature list.</param>
    /// <param name="NameAr">Optional Arabic name (the website falls back to Name).</param>
    /// <param name="DescriptionAr">Optional Arabic description.</param>
    public sealed record CreatePlanRequest(
        string Name,
        string Description,
        int DurationDays,
        decimal Price,
        IReadOnlyList<PlanFeatureDto>? Features = null,
        string? NameAr = null,
        string? DescriptionAr = null);

    /// <param name="Features">Replaces the feature lines (max 8). Null or empty = no feature list.</param>
    /// <param name="NameAr">Optional Arabic name (the website falls back to Name).</param>
    /// <param name="DescriptionAr">Optional Arabic description.</param>
    public sealed record UpdatePlanRequest(
        string Name,
        string Description,
        int DurationDays,
        decimal Price,
        IReadOnlyList<PlanFeatureDto>? Features = null,
        string? NameAr = null,
        string? DescriptionAr = null);

    public sealed record SetPlanStatusRequest(bool IsActive);
}
