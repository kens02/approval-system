namespace ApprovalSystem.Application.Notifications;

public interface IEmailQueue
{
    ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct = default);
    IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken ct);
}
