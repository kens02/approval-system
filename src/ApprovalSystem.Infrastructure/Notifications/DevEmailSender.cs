using ApprovalSystem.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace ApprovalSystem.Infrastructure.Notifications;

// Mail.Host が未設定の開発環境用の sender。実送信せず、ロガー出力で代替する。
public class DevEmailSender : IEmailSender
{
    private readonly ILogger<DevEmailSender> _logger;

    public DevEmailSender(ILogger<DevEmailSender> logger)
    {
        _logger = logger;
    }

    public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[DevEmailSender] To={To} Event={Event} Subject={Subject}\n{Body}",
            message.ToEmail, message.EventType, message.Subject, message.Body);
        return Task.FromResult(EmailSendResult.Ok());
    }
}
