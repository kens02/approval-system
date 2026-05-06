namespace ApprovalSystem.Application.Auth;

public interface IAuthProvider
{
    // tenantCode が null/空 の場合は SystemAdmin としてプラットフォーム認証
    Task<AuthResult> AuthenticateAsync(string? tenantCode, string email, string password, CancellationToken ct = default);
}
