using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Notifications;

public interface INotificationDispatcher
{
    // ワークフローの各イベント時に呼び出す。受信者解決・テンプレート選定・レンダリング・キュー投入を行う。
    // メール送信失敗はキャッチして EmailLogs に記録するため、呼び出し元には例外を伝播しない設計。
    Task DispatchAsync(
        EventType eventType,
        Guid applicationId,
        string? comment = null,
        CancellationToken ct = default);
}
