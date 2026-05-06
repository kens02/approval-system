using System.IdentityModel.Tokens.Jwt;
using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Infrastructure.Auth;

namespace ApprovalSystem.Api.Tenancy;

public class HttpContextTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpContextTenantContext(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public Guid? CurrentTenantId
    {
        get
        {
            var value = _accessor.HttpContext?.User.FindFirst(JwtTokenService.TenantIdClaim)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid? CurrentUserId
    {
        get
        {
            var value = _accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }
}
