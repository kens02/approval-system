using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Enums;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ApprovalSystem.Infrastructure.Auth;

public class JwtTokenService : ITokenService
{
    public const string TenantIdClaim = "tenant_id";
    public const string IsSystemAdminClaim = "is_system_admin";
    public const string RolesClaim = "roles";

    private readonly JwtOptions _options;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        if (Encoding.UTF8.GetByteCount(_options.SigningKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes (256 bits) for HS256.");
        }
    }

    public AccessToken IssueAccessToken(UserPrincipal principal)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(_options.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, principal.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, principal.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(IsSystemAdminClaim, principal.IsSystemAdmin ? "true" : "false"),
            new(RolesClaim, FormatRoles(principal.Roles)),
        };

        if (principal.TenantId.HasValue)
        {
            claims.Add(new Claim(TenantIdClaim, principal.TenantId.Value.ToString()));
        }

        // RoleClaim は標準の `role` クレームにも展開（[Authorize(Roles=...)] 用）
        foreach (var role in EnumerateRoleNames(principal.Roles))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        if (principal.IsSystemAdmin)
        {
            claims.Add(new Claim(ClaimTypes.Role, nameof(UserRole.SystemAdmin)));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: creds);

        var token = new JwtSecurityTokenHandler().WriteToken(jwt);
        var expiresInSeconds = (int)Math.Round((expiresAt - now).TotalSeconds);
        return new AccessToken(token, expiresInSeconds, expiresAt);
    }

    public static string FormatRoles(UserRole roles) =>
        string.Join(",", EnumerateRoleNames(roles));

    private static IEnumerable<string> EnumerateRoleNames(UserRole roles)
    {
        foreach (var value in Enum.GetValues<UserRole>())
        {
            if (value == UserRole.None) continue;
            if (value == UserRole.SystemAdmin) continue; // is_system_admin で別管理
            if (roles.HasFlag(value)) yield return value.ToString();
        }
    }
}
