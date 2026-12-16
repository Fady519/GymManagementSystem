using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.Emails;
using GymManagementBLL.Options;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class AppEmailService : IAppEmailService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _sender;
        private readonly EmailOptions _options;
        private readonly GymTimeZone _gymTime;
        private readonly IGymSettingsCache _settings;
        private readonly IFileStorage _fileStorage;
        private readonly ILogger<AppEmailService> _logger;

        public AppEmailService(UserManager<ApplicationUser> userManager, IEmailSender sender, IOptions<EmailOptions> options,
            GymTimeZone gymTime, IGymSettingsCache settings, IFileStorage fileStorage, ILogger<AppEmailService> logger)
        {
            _userManager = userManager;
            _sender = sender;
            _options = options.Value;
            _gymTime = gymTime;
            _settings = settings;
            _fileStorage = fileStorage;
            _logger = logger;
        }

        public async Task<InviteDelivery> SendInviteAsync(ApplicationUser user, string role, CancellationToken ct = default)
        {
            // A one-time token from our "Invite" provider (valid InviteLinkDays). It stops working
            // as soon as a password is set, because setting a password changes the user's security stamp.
            // A new invite (resend) also changes the stamp first, so only the NEWEST link works.
            if (!await _userManager.HasPasswordAsync(user))
                await _userManager.UpdateSecurityStampAsync(user);

            var token = await _userManager.GenerateUserTokenAsync(user, AccountTokens.InviteProvider, AccountTokens.InvitePurpose);
            var language = EmailTemplates.NormalizeLanguage(user.PreferredLanguage);
            var link = BuildTokenLink(language, "set-password", user.Email!, token);

            var (subject, html) = EmailTemplates.Invite(await BrandAsync(ct), language, user.FullName, role, link, _options.InviteLinkDays);
            var sent = await _sender.SendAsync(new EmailMessage(user.Email!, user.FullName, subject, html), ct);

            // Not sent: the caller (an admin endpoint) returns the link so the admin can share it another way.
            return InviteDelivery.From(sent, link);
        }

        public async Task<bool> SendPasswordResetAsync(ApplicationUser user, CancellationToken ct = default)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var language = EmailTemplates.NormalizeLanguage(user.PreferredLanguage);
            var link = BuildTokenLink(language, "reset-password", user.Email!, token);

            var (subject, html) = EmailTemplates.ResetPassword(await BrandAsync(ct), language, user.FullName, link, _options.ResetPasswordLinkMinutes);
            return await _sender.SendAsync(new EmailMessage(user.Email!, user.FullName, subject, html), ct);
        }

        public async Task<bool> SendWelcomeAsync(ApplicationUser user, CancellationToken ct = default)
        {
            var language = EmailTemplates.NormalizeLanguage(user.PreferredLanguage);
            var (subject, html) = EmailTemplates.Welcome(await BrandAsync(ct), language, user.FullName, PageLink(language, "/me"));
            return await _sender.SendAsync(new EmailMessage(user.Email!, user.FullName, subject, html), ct);
        }

        public async Task<bool> SendBookingConfirmedAsync(EmailRecipient recipient, string session, string? sessionAr, string trainer,
            DateTime startUtc, CancellationToken ct = default)
        {
            var language = EmailTemplates.NormalizeLanguage(recipient.Language);
            var gym = await SnapshotAsync(ct);
            var (subject, html) = EmailTemplates.BookingConfirmed(Brand(gym), language, recipient.Name,
                Pick(language, session, sessionAr), trainer,
                EmailTemplates.FormatDateTime(_gymTime.ToLocal(startUtc), language),
                gym?.Rules.CancellationDeadlineHours ?? 0, PageLink(language, "/me/bookings"));
            return await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct);
        }

        public async Task<int> SendSessionCancelledAsync(IReadOnlyList<EmailRecipient> recipients, string session, string? sessionAr,
            DateTime startUtc, string reason, CancellationToken ct = default)
        {
            var brand = await BrandAsync(ct);
            var sent = 0;

            foreach (var recipient in recipients)
            {
                var language = EmailTemplates.NormalizeLanguage(recipient.Language);
                var localStart = EmailTemplates.FormatDateTime(_gymTime.ToLocal(startUtc), language);
                var (subject, html) = EmailTemplates.SessionCancelled(brand, language, recipient.Name, Pick(language, session, sessionAr),
                    localStart, reason);
                if (await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct))
                    sent++;
            }

            return sent;
        }

        public async Task<bool> SendExpiryReminderAsync(EmailRecipient recipient, string plan, string? planAr, DateTime endUtc, int daysLeft,
            CancellationToken ct = default)
        {
            var language = EmailTemplates.NormalizeLanguage(recipient.Language);
            var gym = await SnapshotAsync(ct);
            var (subject, html) = EmailTemplates.ExpiryReminder(Brand(gym), language, recipient.Name, Pick(language, plan, planAr),
                EmailTemplates.FormatDate(_gymTime.ToLocal(endUtc), language), daysLeft, gym?.Phone ?? "");
            return await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct);
        }

        public async Task<bool> SendPaymentApprovedAsync(EmailRecipient recipient, string plan, string? planAr, decimal amount,
            DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
        {
            var language = EmailTemplates.NormalizeLanguage(recipient.Language);
            var (subject, html) = EmailTemplates.PaymentApproved(await BrandAsync(ct), language, recipient.Name,
                Pick(language, plan, planAr), EmailTemplates.FormatMoney(amount, language),
                EmailTemplates.FormatDate(_gymTime.ToLocal(startUtc), language),
                EmailTemplates.FormatDate(_gymTime.ToLocal(endUtc), language), PageLink(language, "/me"));
            return await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct);
        }

        public async Task<bool> SendPaymentRejectedAsync(EmailRecipient recipient, string plan, string? planAr, decimal amount,
            string reason, CancellationToken ct = default)
        {
            var language = EmailTemplates.NormalizeLanguage(recipient.Language);
            var gym = await SnapshotAsync(ct);
            var (subject, html) = EmailTemplates.PaymentRejected(Brand(gym), language, recipient.Name,
                Pick(language, plan, planAr), EmailTemplates.FormatMoney(amount, language), reason, gym?.Phone ?? "",
                PageLink(language, "/me/pay"));
            return await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct);
        }

        #region Helper Methods

        private static string Pick(string language, string english, string? arabic)
            => language == EmailTemplates.Arabic && !string.IsNullOrWhiteSpace(arabic) ? arabic : english;

        /// <summary>
        /// The gym settings (name, colour, logo, phone) as typed in the dashboard. If they can't be read,
        /// null is returned and EmailOptions.GymName + the default colour are used, so an email never fails because of it.
        /// </summary>
        private async Task<GymSnapshot?> SnapshotAsync(CancellationToken ct)
        {
            try
            {
                return await _settings.GetAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not read the gym settings for an email; using Email:GymName.");
                return null;
            }
        }

        private async Task<EmailBrand> BrandAsync(CancellationToken ct) => Brand(await SnapshotAsync(ct));

        private EmailBrand Brand(GymSnapshot? gym)
        {
            var name = string.IsNullOrWhiteSpace(gym?.GymName) ? _options.GymName : gym.GymName;

            // Emails need an absolute address: uploads and the built-in logo are served by the website (it proxies /uploads).
            var logoPath = gym?.LogoFile is { } file
                ? _fileStorage.GetPublicUrl(GymSettingsService.BrandingFolder, file)
                : "/images/logo.jpg";

            return new EmailBrand(name, gym?.BrandColor ?? EmailBrand.DefaultColor, Base + logoPath);
        }

        private string Base => _options.FrontendBaseUrl.TrimEnd('/');

        /// <summary>A website page in the person's language (Arabic pages start with /ar).</summary>
        private string PageLink(string language, string path)
            => Base + (language == EmailTemplates.Arabic ? "/ar" : "/en") + path; // always explicit: "/set-password" would follow the browser's language

        private string BuildTokenLink(string language, string page, string email, string token)
            => PageLink(language, "/" + page)
               + "?email=" + Uri.EscapeDataString(email)
               + "&token=" + AccountTokens.Encode(token);

        #endregion
    }
}
