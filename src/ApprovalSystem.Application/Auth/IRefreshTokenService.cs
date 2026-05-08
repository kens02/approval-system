namespace ApprovalSystem.Application.Auth;

public interface IRefreshTokenService
{
    Task<string> IssueAsync(UserPrincipal principal, CancellationToken ct);
    Task<(AccessToken AccessToken, string RefreshToken)?> RefreshAsync(string rawToken, CancellationToken ct);
    Task RevokeAsync(string rawToken, string accessJti, CancellationToken ct);
}
