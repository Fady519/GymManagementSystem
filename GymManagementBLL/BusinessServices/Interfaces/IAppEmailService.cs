using GymManagementBLL.Common;
using GymManagementDAL.Entities.Identity;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    public sealed record EmailRecipient(string Name, string Email);

    /// <summary>
    /// The emails the gym sends (invite, password reset, session cancelled): builds the link + the HTML
    /// and hands it to IEmailSender. Every method returns whether the email was sent; none of them throws.
    /// The gym name and colour in the emails come from the gym settings (EmailOptions.GymName is the fallback).
    /// </summary>
    public interface IAppEmailService
    {
        /// <summary>Sends the invite. When it can't be sent, the result carries the link so an admin can share it.</summary>
        Task<InviteDelivery> SendInviteAsync(ApplicationUser user, string role, CancellationToken ct = default);

        Task<bool> SendPasswordResetAsync(ApplicationUser user, CancellationToken ct = default);

        /// <returns>How many emails were sent.</returns>
        Task<int> SendSessionCancelledAsync(IReadOnlyList<EmailRecipient> recipients, string session, DateTime startUtc,
            string reason, CancellationToken ct = default);
    }
}
