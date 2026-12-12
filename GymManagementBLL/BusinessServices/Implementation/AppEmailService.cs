using GymManagementBLL.Abstractions;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.Common;
using GymManagementBLL.Emails;
using GymManagementBLL.Options;
using GymManagementDAL.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace GymManagementBLL.BusinessServices.Implementation
{
    public class AppEmailService : IAppEmailService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _sender;
        private readonly EmailOptions _options;
        private readonly GymTimeZone _gymTime;
        private readonly IGymSettingsCache _settings;
        private readonly ILogger<AppEmailService> _logger;

        public AppEmailService(UserManager<ApplicationUser> userManager, IEmailSender sender, IOptions<EmailOptions> options,
            GymTimeZone gymTime, IGymSettingsCache settings, ILogger<AppEmailService> logger)
        {
            _userManager = userManager;
            _sender = sender;
            _options = options.Value;
            _gymTime = gymTime;
            _settings = settings;
            _logger = logger;
        }

        public async Task<InviteDelivery> SendInviteAsync(ApplicationUser user, string role, CancellationToken ct = default)
        {
            // A one-time token from our "Invite" provider (valid InviteLinkDays). It stops working
            // as soon as a password is set, because setting a password changes the user's security stamp.
            var token = await _userManager.GenerateUserTokenAsync(user, AccountTokens.InviteProvider, AccountTokens.InvitePurpose);
            var link = BuildLink("set-password", user.Email!, token);

            var (subject, html) = EmailTemplates.Invite(await BrandAsync(ct), user.FullName, role, link, _options.InviteLinkDays);
            var sent = await _sender.SendAsync(new EmailMessage(user.Email!, user.FullName, subject, html), ct);

            // Not sent: the caller (an admin endpoint) returns the link so the admin can share it another way.
            return InviteDelivery.From(sent, link);
        }

        public async Task<bool> SendPasswordResetAsync(ApplicationUser user, CancellationToken ct = default)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = BuildLink("reset-password", user.Email!, token);

            var (subject, html) = EmailTemplates.ResetPassword(await BrandAsync(ct), user.FullName, link, _options.ResetPasswordLinkMinutes);
            return await _sender.SendAsync(new EmailMessage(user.Email!, user.FullName, subject, html), ct);
        }

        public async Task<int> SendSessionCancelledAsync(IReadOnlyList<EmailRecipient> recipients, string session, DateTime startUtc,
            string reason, CancellationToken ct = default)
        {
            var localStart = ToGymTime(startUtc).ToString("dddd d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);
            var brand = await BrandAsync(ct);
            var sent = 0;

            foreach (var recipient in recipients)
            {
                var (subject, html) = EmailTemplates.SessionCancelled(brand, recipient.Name, session, localStart, reason);
                if (await _sender.SendAsync(new EmailMessage(recipient.Email, recipient.Name, subject, html), ct))
                    sent++;
            }

            return sent;
        }

        #region Helper Methods

        /// <summary>
        /// The gym name and colour from the gym settings (what the admin typed in the dashboard).
        /// If the settings can't be read, EmailOptions.GymName and the default colour are used, so an email never fails because of it.
        /// </summary>
        private async Task<EmailBrand> BrandAsync(CancellationToken ct)
        {
            try
            {
                var gym = await _settings.GetAsync(ct);
                var name = string.IsNullOrWhiteSpace(gym.GymName) ? _options.GymName : gym.GymName;
                return new EmailBrand(name, gym.BrandColor ?? EmailBrand.DefaultColor);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not read the gym settings for an email; using Email:GymName.");
                return new EmailBrand(_options.GymName, EmailBrand.DefaultColor);
            }
        }

        private string BuildLink(string page, string email, string token)
            => _options.FrontendBaseUrl.TrimEnd('/') + "/" + page
               + "?email=" + Uri.EscapeDataString(email)
               + "&token=" + AccountTokens.Encode(token);

        /// <summary>Emails show the gym's local time (the database keeps UTC).</summary>
        private DateTime ToGymTime(DateTime utc) => _gymTime.ToLocal(utc);

        #endregion
    }
}
