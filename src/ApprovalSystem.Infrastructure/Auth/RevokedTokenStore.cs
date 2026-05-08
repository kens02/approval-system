using ApprovalSystem.Application.Auth;

namespace ApprovalSystem.Infrastructure.Auth;

public class RevokedTokenStore : IRevokedTokenStore
{
    private readonly HashSet<string> _jtis = new();
    private readonly object _lock = new();

    public void Revoke(string jti)
    {
        lock (_lock) _jtis.Add(jti);
    }

    public bool IsRevoked(string jti)
    {
        lock (_lock) return _jtis.Contains(jti);
    }
}
