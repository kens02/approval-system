using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Masters.Dtos;

public record EmailTemplateListItem(
    Guid Id,
    Guid? RouteId,
    string? RouteName,
    EventType EventType,
    string SubjectTemplate,
    bool IsHtml);

public record EmailTemplateDetail(
    Guid Id,
    Guid? RouteId,
    string? RouteName,
    EventType EventType,
    string SubjectTemplate,
    string BodyTemplate,
    bool IsHtml);

public record CreateEmailTemplateRequest(
    Guid? RouteId,
    EventType EventType,
    string SubjectTemplate,
    string BodyTemplate,
    bool IsHtml);

public record UpdateEmailTemplateRequest(
    Guid? RouteId,
    EventType EventType,
    string SubjectTemplate,
    string BodyTemplate,
    bool IsHtml);
