using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ApprovalSystem.Infrastructure.Notifications;

public class EmailQueueProcessor : BackgroundService
{
    private readonly IEmailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailQueueProcessor> _logger;

    public EmailQueueProcessor(
        IEmailQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<EmailQueueProcessor> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("EmailQueueProcessor started.");
        try
        {
            await foreach (var message in _queue.ReadAllAsync(stoppingToken))
            {
                await ProcessSingleAsync(message, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
        finally
        {
            _logger.LogInformation("EmailQueueProcessor stopped.");
        }
    }

    private async Task ProcessSingleAsync(EmailMessage message, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var db = scope.ServiceProvider.GetRequiredService<ApprovalDbContext>();

        EmailSendResult result;
        try
        {
            result = await sender.SendAsync(message, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Email send threw: {Subject}", message.Subject);
            result = EmailSendResult.Failed(ex.Message);
        }

        try
        {
            db.EmailLogs.Add(new EmailLog
            {
                TenantId = message.TenantId,
                ApplicationId = message.ApplicationId,
                EventType = message.EventType,
                ToEmail = message.ToEmail,
                Subject = message.Subject,
                SentAt = DateTime.UtcNow,
                Status = result.Success ? EmailSendStatus.Success : EmailSendStatus.Failed,
                ErrorMessage = result.Error,
            });
            // EmailLog の書込はシャットダウンに巻き込まれないよう CT は渡さない
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write EmailLog for {Subject}", message.Subject);
        }
    }
}
