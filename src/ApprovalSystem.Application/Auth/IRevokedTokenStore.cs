namespace ApprovalSystem.Application.Auth;

public interface IRevokedTokenStore
{
    void Revoke(string jti);
    bool IsRevoked(string jti);
}
