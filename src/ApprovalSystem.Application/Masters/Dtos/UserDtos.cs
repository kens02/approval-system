namespace ApprovalSystem.Application.Masters.Dtos;

public record UserListItem(
    Guid Id,
    string DisplayName,
    string Email,
    string? Department,
    string[] Roles,
    bool IsActive);

public record UserDetail(
    Guid Id,
    string NameLast,
    string NameFirst,
    string DisplayName,
    string Email,
    string? Department,
    string[] Roles,
    bool IsActive);

public record CreateUserRequest(
    string NameLast,
    string NameFirst,
    string DisplayName,
    string Email,
    string? Department,
    string[] Roles,
    string Password);

public record UpdateUserRequest(
    string NameLast,
    string NameFirst,
    string DisplayName,
    string Email,
    string? Department,
    string[] Roles,
    bool IsActive,
    string? Password);

public record UserListQuery(
    string? SearchText = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20);
