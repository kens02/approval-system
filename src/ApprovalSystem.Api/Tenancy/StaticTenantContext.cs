using ApprovalSystem.Application.Abstractions;

namespace ApprovalSystem.Api.Tenancy;

// 後続の認証 PR で HttpContext + JWT クレームから取得する実装に差し替える
public class StaticTenantContext : ITenantContext
{
    public Guid? CurrentTenantId => null;
    public Guid? CurrentUserId => null;
}
