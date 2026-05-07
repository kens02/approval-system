using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Notifications;

public interface IEmailRenderer
{
    // 1 件分の宛先について EmailMessage を組み立てる。
    // テンプレート選定・変数構築・Scriban レンダリングを内部で行う。
    // 申請が見つからない場合は null を返す。
    Task<EmailMessage?> BuildAsync(
        Guid tenantId,
        Guid? applicationId,
        EventType eventType,
        string toEmail,
        string? comment,
        CancellationToken ct = default);
}
