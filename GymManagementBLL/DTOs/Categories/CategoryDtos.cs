namespace GymManagementBLL.DTOs.Categories
{
    /// <summary>A program (category). Name is English; NameAr and the descriptions are optional.</summary>
    public sealed record CategoryResponse(
        int Id,
        string Name,
        string? NameAr,
        string? Description,
        string? DescriptionAr,
        int TrainersCount,
        DateTime CreatedAt);

    /// <param name="Name">English name (required, 2-50).</param>
    /// <param name="NameAr">Arabic name (optional, 2-50).</param>
    /// <param name="Description">English description (optional, max 300).</param>
    /// <param name="DescriptionAr">Arabic description (optional, max 300).</param>
    public sealed record SaveCategoryRequest(
        string Name,
        string? NameAr = null,
        string? Description = null,
        string? DescriptionAr = null);
}
