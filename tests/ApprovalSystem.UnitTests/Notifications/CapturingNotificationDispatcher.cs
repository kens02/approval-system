using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.UnitTests.Notifications;

// 既存テストで Notifier 引数を埋めるための No-op 実装。
// 通知発火を観測したい場合は Captured を確認する。
public class CapturingNotificationDispatcher : INotificationDispatcher
{
    public List<(EventType EventType, Guid ApplicationId, string? Comment)> Captured { get; } = new();

    public Task DispatchAsync(EventType eventType, Guid applicationId, string? comment = null, CancellationToken ct = default)
    {
        Captured.Add((eventType, applicationId, comment));
        return Task.CompletedTask;
    }
}
