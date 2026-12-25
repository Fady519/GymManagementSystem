using GymManagementBLL.DTOs.Common;
using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.DTOs.Members
{
    /// <summary>
    /// The member's subscription state, calculated (not stored):
    /// Active / Frozen = has a running membership; Expired = had one, it ended; None = never subscribed.
    /// </summary>
    public enum MemberMembershipState
    {
        None = 0,
        Active = 1,
        Frozen = 2,
        Expired = 3,

        /// <summary>Nothing running now, but a membership that starts on a later date (see UpcomingStartsAt).</summary>
        Upcoming = 4
    }

    /// <summary>One row of the members table (light: no address / health data).</summary>
    public sealed record MemberListItem(
        int Id,
        string Name,
        string? Email,
        string Phone,
        Gender? Gender,
        string? PhotoUrl,
        MemberMembershipState MembershipState,
        DateTime CreatedAt,
        // When the next membership starts (UTC), if one starts later; null otherwise.
        DateTime? UpcomingStartsAt = null,
        // What the member still owes (memberships sold with a part payment, not cancelled).
        decimal AmountDue = 0);

    public sealed record MemberResponse(
        int Id,
        string Name,
        string? Email,
        string Phone,
        DateOnly? DateOfBirth,
        Gender? Gender,
        AddressDto? Address,
        string? PhotoUrl,
        HealthRecordDto? HealthRecord,
        MemberMembershipState MembershipState,
        bool HasAccount,
        DateTime CreatedAt,
        DateTime? UpdatedAt,
        // The login account can be used (a password was chosen or set): no invite needed anymore.
        bool AccountActivated = false,
        // When the next membership starts (UTC), if one starts later; null otherwise.
        DateTime? UpcomingStartsAt = null);

    /// <summary>Email, birth date and gender are optional (the email is needed only for a login account).</summary>
    public sealed record CreateMemberRequest(
        string Name,
        string? Email,
        string Phone,
        DateOnly? DateOfBirth,
        Gender? Gender,
        AddressDto? Address,
        HealthRecordDto? HealthRecord);

    /// <summary>Health data is changed with its own endpoint (PUT /members/{id}/health-record).</summary>
    public sealed record UpdateMemberRequest(
        string Name,
        string? Email,
        string Phone,
        DateOnly? DateOfBirth,
        Gender? Gender,
        AddressDto? Address);

    /// <summary>
    /// InviteSent = false means no email went out (call the endpoint again to resend). Then InviteLink holds the one-time
    /// "set your password" link for the admin to share (copy / WhatsApp); it is null when the email was sent or a
    /// temporary password was set.
    /// </summary>
    public sealed record MemberWithAccountResponse(MemberResponse Member, bool InviteSent, string? InviteLink);

    /// <summary>
    /// What a member may change about themselves (PUT /api/me). Name, email and date of birth
    /// are identity data: only reception changes them, so a member can't pretend to be someone else.
    /// </summary>
    public sealed record UpdateMyProfileRequest(
        string Phone,
        AddressDto? Address);

    public enum MemberSortBy
    {
        CreatedAt = 0,
        Name = 1
    }

    /// <summary>Filters, sorting and paging for the members list ([FromQuery]).</summary>
    public sealed class MemberQuery
    {
        /// <summary>Part of the name, email or phone.</summary>
        public string? Search { get; set; }

        public Gender? Gender { get; set; }

        public MemberMembershipState? MembershipState { get; set; }

        /// <summary>true = only members who still owe money for a membership.</summary>
        public bool? HasDue { get; set; }

        public MemberSortBy SortBy { get; set; } = MemberSortBy.CreatedAt;

        /// <summary>Default: newest first.</summary>
        public bool Descending { get; set; } = true;

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
