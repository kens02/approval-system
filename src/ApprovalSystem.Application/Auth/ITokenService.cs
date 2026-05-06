namespace ApprovalSystem.Application.Auth;

public record AccessToken(string Token, int ExpiresInSeconds, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken IssueAccessToken(UserPrincipal principal);
}
