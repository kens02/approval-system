using System.Security.Cryptography;
using System.Text;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApprovalSystem.Infrastructure.Auth;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly ApprovalDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly IRevokedTokenStore _revokedStore;
    private readonly int _expirationDays;

    public RefreshTokenService(
        ApprovalDbContext db,
        ITokenService tokenService,
        IRevokedTokenStore revokedStore,
        IOptions<JwtOptions> options)
    {
        _db = db;
        _tokenService = tokenService;
        _revokedStore = revokedStore;
        _expirationDays = options.Value.RefreshTokenExpirationDays;
    }

    public async Task<string> IssueAsync(UserPrincipal principal, CancellationToken ct)
    {
        var raw = GenerateRawToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = principal.Id,
            TenantId = principal.TenantId,
            TokenHash = Hash(raw),
            ExpiresAt = DateTime.UtcNow.AddDays(_expirationDays),
        });
        await _db.SaveChangesAsync(ct);
        return raw;
    }

    public async Task<(AccessToken AccessToken, string RefreshToken)?> RefreshAsync(string rawToken, CancellationToken ct)
    {
        var hash = Hash(rawToken);
        var stored = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null && t.ExpiresAt > DateTime.UtcNow, ct);

        if (stored is null) return null;

        var user = await _db.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == stored.UserId && u.IsActive, ct);

        if (user is null) return null;

        // ローテーション: 古いトークンを失効させ新しいものを発行
        stored.RevokedAt = DateTime.UtcNow;

        var principal = BuildPrincipal(user);
        var accessToken = _tokenService.IssueAccessToken(principal);

        var newRaw = GenerateRawToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TenantId = stored.TenantId,
            TokenHash = Hash(newRaw),
            ExpiresAt = DateTime.UtcNow.AddDays(_expirationDays),
        });

        await _db.SaveChangesAsync(ct);
        return (accessToken, newRaw);
    }

    public async Task RevokeAsync(string rawToken, string accessJti, CancellationToken ct)
    {
        var hash = Hash(rawToken);
        var stored = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, ct);

        if (stored is not null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        _revokedStore.Revoke(accessJti);
    }

    private static string GenerateRawToken() =>
        Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");

    private static string Hash(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static UserPrincipal BuildPrincipal(Domain.Entities.User user) =>
        new(
            Id: user.Id,
            TenantId: user.TenantId,
            Email: user.Email,
            DisplayName: user.DisplayName,
            Roles: user.Roles,
            IsSystemAdmin: user.Roles.HasFlag(UserRole.SystemAdmin));
}
