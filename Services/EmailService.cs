using System.Net;
using System.Net.Mail;
using LMS.Data;
using LMS.Helpers;
using LMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace LMS.Services
{
    public interface IEmailService
    {
        Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default);
        Task<bool> SendWelcomeEmailAsync(string toEmail, string displayName, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// SMTP email sender driven by the admin Email settings. Missing/invalid
    /// configuration is logged and treated as a no-op so registration flow is
    /// never broken by email delivery failures.
    /// </summary>
    public sealed class EmailService : IEmailService
    {
        private readonly ApplicationDbContext _db;
        private readonly ISecretProtector _secrets;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            ApplicationDbContext db,
            ISecretProtector secrets,
            ILogger<EmailService> logger)
        {
            _db = db;
            _secrets = secrets;
            _logger = logger;
        }

        public async Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(toEmail) || string.IsNullOrWhiteSpace(subject))
                return false;

            var settings = await _db.EmailSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            if (settings == null || string.IsNullOrWhiteSpace(settings.SmtpHost) ||
                string.IsNullOrWhiteSpace(settings.SmtpEmail))
            {
                _logger.LogWarning("Email skipped: SMTP is not configured");
                return false;
            }

            try
            {
                using var client = new SmtpClient(settings.SmtpHost, settings.SmtpPort)
                {
                    EnableSsl = settings.UseSsl,
                    Timeout = 10000
                };

                if (!settings.UseDefaultCredentials)
                {
                    var password = _secrets.Unprotect(settings.SmtpPassword);
                    if (!string.IsNullOrEmpty(password))
                        client.Credentials = new NetworkCredential(settings.SmtpEmail, password);
                }

                using var message = new MailMessage
                {
                    From = new MailAddress(settings.SmtpEmail),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                message.To.Add(toEmail);

                await client.SendMailAsync(message, cancellationToken);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Email}", toEmail);
                return false;
            }
        }

        public Task<bool> SendWelcomeEmailAsync(string toEmail, string displayName, CancellationToken cancellationToken = default)
        {
            return SendAsync(
                toEmail,
                "مرحباً بك في منصة التعلّم",
                $"<p>مرحباً {WebUtility.HtmlEncode(displayName)}،</p><p>تم إنشاء حسابك بنجاح.</p>",
                cancellationToken);
        }
    }
}
