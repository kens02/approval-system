using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Notifications;

public record EmailMessage(
    Guid TenantId,
    Guid? ApplicationId,
    EventType EventType,
    string ToEmail,
    string Subject,
    string Body,
    bool IsHtml);

public record EmailSendResult(bool Success, string? Error = null)
{
    public static EmailSendResult Ok() => new(true, null);
    public static EmailSendResult Failed(string error) => new(false, error);
}
