namespace ApprovalSystem.Application.Tenants.Dtos;

public record ApplicationCountByStatus(
    int Total,
    int Draft,
    int InProgress,
    int Decided,
    int Closed,
    int Rejected,
    int Cancelled);

public record TenantStats(
    Guid TenantId,
    int UserCount,
    ApplicationCountByStatus ApplicationCount,
    DateTime? LastActivityAt);
