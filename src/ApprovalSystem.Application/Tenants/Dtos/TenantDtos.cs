namespace ApprovalSystem.Application.Tenants.Dtos;

public record TenantListItem(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    DateTime CreatedAt);

public record TenantDetail(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record InitialAdminInput(
    string Email,
    string DisplayName,
    string Password);

public record CreateTenantRequest(
    string Code,
    string Name,
    InitialAdminInput InitialAdmin);

public record UpdateTenantRequest(
    string Name,
    bool IsActive);

public record TenantListQuery(
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 50);
