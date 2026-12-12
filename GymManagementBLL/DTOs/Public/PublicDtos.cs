namespace GymManagementBLL.DTOs.Public
{
    /// <summary>
    /// The numbers on the public landing page. ActiveMembers uses the same rule as the admin dashboard,
    /// so both always show the same number. FromMonthlyPrice = the cheapest active plan's price
    /// for 30 days ("from 300 EGP / month"), or null when there is no active plan.
    /// </summary>
    public sealed record PublicStatsResponse(
        int ActiveMembers,
        int Trainers,
        int Programs,
        int ClassesThisWeek,
        decimal? FromMonthlyPrice);

    /// <summary>
    /// A trainer card on the public website. On purpose it has NO email, phone, date of birth,
    /// address or account id: the website is open to everyone, so only public information is sent.
    /// </summary>
    /// <param name="PhotoUrl">The trainer's photo, or null (the website then shows their initials).</param>
    /// <param name="BioEn">Short bio in English (optional).</param>
    /// <param name="BioAr">Short bio in Arabic (optional).</param>
    public sealed record PublicTrainerResponse(
        int Id,
        string Name,
        string CategoryName,
        string? CategoryNameAr,
        string? PhotoUrl,
        string? BioEn,
        string? BioAr,
        int UpcomingClasses,
        DateTime JoinedAt);
}
