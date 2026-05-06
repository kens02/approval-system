namespace ApprovalSystem.Application.Auth;

public enum AuthFailureReason
{
    InvalidCredentials,
    TenantInactive,
    TenantNotFound,
    UserInactive,
}

public record AuthResult
{
    public bool IsSuccess { get; init; }
    public UserPrincipal? Principal { get; init; }
    public AuthFailureReason? FailureReason { get; init; }

    public static AuthResult Success(UserPrincipal principal) => new() { IsSuccess = true, Principal = principal };
    public static AuthResult Failure(AuthFailureReason reason) => new() { IsSuccess = false, FailureReason = reason };
}
