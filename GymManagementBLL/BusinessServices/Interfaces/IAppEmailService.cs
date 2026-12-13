using GymManagementBLL.Common;
using GymManagementDAL.Entities.Identity;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <param name="Language">"en" or "ar": the language of the email (the person's preferred language).</param>
    public sealed record EmailRecipient(string Name, string Email, string Language = "en");

    /// <summary>
    /// The emails the gym sends (invite, password reset, welcome, booking confirmation, session cancelled, expiry reminder):
    /// builds the link + the HTML in the person's language and hands it to IEmailSender. Every method returns whether the
    /// email was sent; none of them throws because of the mail server. The gym name, colour and logo come from the settings.
    /// </summary>
    public interface IAppEmailService
    {
        /// <summary>Sends the invite. When it can't be sent, the result carries the link so an admin can share it.</summary>
        Task<InviteDelivery> SendInviteAsync(ApplicationUser user, string role, CancellationToken ct = default);

        Task<bool> SendPasswordResetAsync(ApplicationUser user, CancellationToken ct = default);

        /// <summary>"Welcome, your account is ready" (members, after registering or accepting the invite).</summary>
        Task<bool> SendWelcomeAsync(ApplicationUser user, CancellationToken ct = default);

        /// <param name="recipient">The member.</param>
        /// <param name="session">The class in English (program - description).</param>
        /// <param name="sessionAr">The class in Arabic, or null to use the English text.</param>
        /// <param name="trainer">The coach's name.</param>
        /// <param name="startUtc">When the class starts.</param>
        /// <param name="ct">Cancellation token.</param>
        Task<bool> SendBookingConfirmedAsync(EmailRecipient recipient, string session, string? sessionAr, string trainer,
            DateTime startUtc, CancellationToken ct = default);

        /// <returns>How many emails were sent.</returns>
        Task<int> SendSessionCancelledAsync(IReadOnlyList<EmailRecipient> recipients, string session, string? sessionAr, DateTime startUtc,
            string reason, CancellationToken ct = default);

        /// <summary>"Your membership ends in N days".</summary>
        Task<bool> SendExpiryReminderAsync(EmailRecipient recipient, string plan, string? planAr, DateTime endUtc, int daysLeft,
            CancellationToken ct = default);

        /// <summary>"We received your payment": a self-service payment request was approved (or paid online).</summary>
        Task<bool> SendPaymentApprovedAsync(EmailRecipient recipient, string plan, string? planAr, decimal amount,
            DateTime startUtc, DateTime endUtc, CancellationToken ct = default);

        /// <summary>"We couldn't confirm your payment", with the reason staff typed.</summary>
        Task<bool> SendPaymentRejectedAsync(EmailRecipient recipient, string plan, string? planAr, decimal amount,
            string reason, CancellationToken ct = default);
    }
}
