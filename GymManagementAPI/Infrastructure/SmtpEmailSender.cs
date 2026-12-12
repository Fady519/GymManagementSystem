using GymManagementBLL.Abstractions;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using System.ComponentModel.DataAnnotations;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// Mail server settings ("Smtp" section). Development uses smtp4dev (a fake mail server on
    /// localhost:25 with a web inbox), so no real email is ever sent while testing.
    /// Username / Password go in user-secrets or environment variables, never in appsettings.
    /// Gmail: Host = smtp.gmail.com, Port = 587, UseSsl = true (STARTTLS), Username = the Gmail address,
    /// Password = a Google "App password" (needs 2-Step Verification), FromEmail = the same Gmail address.
    /// </summary>
    public sealed class SmtpOptions
    {
        public const string SectionName = "Smtp";

        /// <summary>
        /// false = there is no mail server yet: nothing is sent and every invite returns the
        /// "set your password" link to the admin instead (copy / WhatsApp). Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        [Required]
        public string Host { get; set; } = "localhost";

        [Range(1, 65535)]
        public int Port { get; set; } = 25;

        /// <summary>
        /// true for real providers (Gmail, SendGrid...): port 465 = TLS from the first byte (SslOnConnect),
        /// any other port (e.g. 587) = STARTTLS, required (never falls back to plain text). false for smtp4dev.
        /// </summary>
        public bool UseSsl { get; set; }

        public string? Username { get; set; }
        public string? Password { get; set; }

        [Required, EmailAddress]
        public string FromEmail { get; set; } = "no-reply@gym.local";

        [Required]
        public string FromName { get; set; } = "Gym Management";

        [Range(1, 120)]
        public int TimeoutSeconds { get; set; } = 10;
    }

    /// <summary>
    /// Sends emails with MailKit (the library Microsoft recommends instead of the old SmtpClient).
    /// It never throws: if the mail server is down, it logs the problem and returns false,
    /// so a broken mail server can't break "create trainer" or "cancel session".
    /// </summary>
    public sealed class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpOptions _options;
        private readonly ILogger<SmtpEmailSender> _logger;

        public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("Email \"{Subject}\" to {To} not sent: Smtp:Enabled is false", message.Subject, message.ToEmail);
                return false;
            }

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(_options.FromName, _options.FromEmail));
            mime.To.Add(new MailboxAddress(message.ToName, message.ToEmail));
            mime.Subject = message.Subject;
            mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody }.ToMessageBody();

            try
            {
                using var client = new SmtpClient { Timeout = _options.TimeoutSeconds * 1000 };

                var security = !_options.UseSsl ? SecureSocketOptions.None
                    : _options.Port == 465 ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls;
                await client.ConnectAsync(_options.Host, _options.Port, security, ct);

                if (!string.IsNullOrEmpty(_options.Username))
                    await client.AuthenticateAsync(_options.Username, _options.Password ?? "", ct);

                await client.SendAsync(mime, ct);
                await client.DisconnectAsync(quit: true, ct);

                // Never log the body: it contains one-time links (reset / invite tokens).
                _logger.LogInformation("Email \"{Subject}\" sent to {To}", message.Subject, message.ToEmail);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not send email \"{Subject}\" to {To} via {Host}:{Port}",
                    message.Subject, message.ToEmail, _options.Host, _options.Port);
                return false;
            }
        }
    }
}
