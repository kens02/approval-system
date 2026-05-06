namespace ApprovalSystem.Application.Auth.Dtos;

public record LoginResponse(
    string AccessToken,
    int ExpiresInSeconds,
    LoginUserSummary User);

public record LoginUserSummary(
    Guid Id,
    string DisplayName,
    string Email,
    Guid? TenantId,
    string[] Roles,
    bool IsSystemAdmin);
