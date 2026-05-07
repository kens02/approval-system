using ApprovalSystem.Application.Notifications;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ApprovalSystem.Infrastructure.Notifications;

public class SmtpEmailSender : IEmailSender
{
    private readonly MailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<MailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        try
        {
            var mime = new MimeMessage();
            mime.From.Add(MailboxAddress.Parse(string.IsNullOrEmpty(_options.From) ? "noreply@example.com" : _options.From));
            mime.To.Add(MailboxAddress.Parse(message.ToEmail));
            mime.Subject = message.Subject;

            var builder = new BodyBuilder();
            if (message.IsHtml) builder.HtmlBody = message.Body;
            else builder.TextBody = message.Body;
            mime.Body = builder.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(
                _options.Host,
                _options.Port,
                _options.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None,
                ct);

            if (!string.IsNullOrEmpty(_options.User) && !string.IsNullOrEmpty(_options.Password))
            {
                await client.AuthenticateAsync(_options.User, _options.Password, ct);
            }

            await client.SendAsync(mime, ct);
            await client.DisconnectAsync(true, ct);

            return EmailSendResult.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMTP send failed: {Subject} -> {To}", message.Subject, message.ToEmail);
            return EmailSendResult.Failed(ex.Message);
        }
    }
}
