using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ApprovalSystem.UnitTests.Auth;

public class JwtTokenServiceTests
{
    private static JwtOptions DefaultOptions() => new()
    {
        Issuer = "TestIssuer",
        Audience = "TestAudience",
        SigningKey = "test-signing-key-which-is-at-least-32-characters-long",
        ExpirationMinutes = 60,
    };

    private static JwtTokenService CreateService(JwtOptions? options = null) =>
        new(Options.Create(options ?? DefaultOptions()));

    [Fact]
    public void IssueAccessToken_ProducesValidTokenWithExpectedClaims()
    {
        var service = CreateService();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var principal = new UserPrincipal(
            Id: userId,
            TenantId: tenantId,
            Email: "yamada@demo.local",
            DisplayName: "山田 太郎",
            Roles: UserRole.Applicant | UserRole.Approver,
            IsSystemAdmin: false);

        var token = service.IssueAccessToken(principal);
        Assert.NotEmpty(token.Token);
        Assert.True(token.ExpiresInSeconds > 3500);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);
        Assert.Equal(userId.ToString(), jwt.Subject);
        Assert.Equal("yamada@demo.local", jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal(tenantId.ToString(), jwt.Claims.First(c => c.Type == JwtTokenService.TenantIdClaim).Value);
        Assert.Equal("false", jwt.Claims.First(c => c.Type == JwtTokenService.IsSystemAdminClaim).Value);

        var rolesClaim = jwt.Claims.First(c => c.Type == JwtTokenService.RolesClaim).Value;
        Assert.Contains("Applicant", rolesClaim);
        Assert.Contains("Approver", rolesClaim);
    }

    [Fact]
    public void IssueAccessToken_OmitsTenantClaim_ForSystemAdmin()
    {
        var service = CreateService();
        var principal = new UserPrincipal(
            Id: Guid.NewGuid(),
            TenantId: null,
            Email: "admin@system.local",
            DisplayName: "Admin",
            Roles: UserRole.SystemAdmin,
            IsSystemAdmin: true);

        var token = service.IssueAccessToken(principal);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);

        Assert.DoesNotContain(jwt.Claims, c => c.Type == JwtTokenService.TenantIdClaim);
        Assert.Equal("true", jwt.Claims.First(c => c.Type == JwtTokenService.IsSystemAdminClaim).Value);
    }

    [Fact]
    public void Constructor_Throws_WhenSigningKeyTooShort()
    {
        var options = new JwtOptions
        {
            Issuer = "i",
            Audience = "a",
            SigningKey = "too-short",
            ExpirationMinutes = 60,
        };
        Assert.Throws<InvalidOperationException>(() => new JwtTokenService(Options.Create(options)));
    }

    [Fact]
    public void IssuedToken_IsValidatable_WithSameKey()
    {
        var opts = DefaultOptions();
        var service = CreateService(opts);
        var principal = new UserPrincipal(
            Id: Guid.NewGuid(),
            TenantId: Guid.NewGuid(),
            Email: "u@e",
            DisplayName: "U",
            Roles: UserRole.Applicant,
            IsSystemAdmin: false);

        var token = service.IssueAccessToken(principal);
        var validationParams = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = opts.Issuer,
            ValidateAudience = true,
            ValidAudience = opts.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.SigningKey)),
            ValidateLifetime = true,
        };

        var handler = new JwtSecurityTokenHandler();
        var claimsPrincipal = handler.ValidateToken(token.Token, validationParams, out _);
        Assert.NotNull(claimsPrincipal.Identity);
        Assert.True(claimsPrincipal.Identity!.IsAuthenticated);
    }
}
