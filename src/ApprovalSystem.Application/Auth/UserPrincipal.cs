using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Auth;

public record UserPrincipal(
    Guid Id,
    Guid? TenantId,
    string Email,
    string DisplayName,
    UserRole Roles,
    bool IsSystemAdmin);
