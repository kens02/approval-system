using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Notifications.Dtos;

public record EmailLogListItem(
    Guid Id,
    Guid? ApplicationId,
    string? ApplicationNumber,
    EventType EventType,
    string ToEmail,
    string Subject,
    DateTime SentAt,
    EmailSendStatus Status);

public record EmailLogDetail(
    Guid Id,
    Guid? ApplicationId,
    string? ApplicationNumber,
    EventType EventType,
    string ToEmail,
    string Subject,
    DateTime SentAt,
    EmailSendStatus Status,
    string? ErrorMessage);

public record EmailLogQuery(
    EmailSendStatus? Status = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    Guid? ApplicationId = null,
    int Page = 1,
    int PageSize = 50);
