namespace ApprovalSystem.Application.Auth.Dtos;

public record LoginRequest(string? TenantCode, string Email, string Password);
