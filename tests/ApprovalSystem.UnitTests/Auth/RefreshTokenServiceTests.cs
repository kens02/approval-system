using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApprovalSystem.UnitTests.Auth;

public class RefreshTokenServiceTests
{
    private static ApprovalDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options, new TestTenantContext());

    private static JwtOptions DefaultJwtOptions() => new()
    {
        Issuer = "TestIssuer",
        Audience = "TestAudience",
        SigningKey = "test-signing-key-which-is-at-least-32-characters-long",
        ExpirationMinutes = 60,
        RefreshTokenExpirationDays = 7,
    };

    private static RefreshTokenService CreateService(ApprovalDbContext db, IRevokedTokenStore? store = null) =>
        new(db,
            new JwtTokenService(Options.Create(DefaultJwtOptions())),
            store ?? new RevokedTokenStore(),
            Options.Create(DefaultJwtOptions()));

    private static UserPrincipal CreatePrincipal(Guid userId, Guid tenantId) =>
        new(Id: userId, TenantId: tenantId, Email: "u@t", DisplayName: "U", Roles: UserRole.Applicant, IsSystemAdmin: false);

    [Fact]
    public async Task IssueAsync_StoresHashedToken_AndReturnsRawToken()
    {
        var db = CreateContext();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var service = CreateService(db);

        var raw = await service.IssueAsync(CreatePrincipal(userId, tenantId), CancellationToken.None);

        Assert.NotEmpty(raw);
        var stored = await db.RefreshTokens.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(userId, stored.UserId);
        Assert.Equal(tenantId, stored.TenantId);
        Assert.NotEqual(raw, stored.TokenHash);
        Assert.Null(stored.RevokedAt);
    }

    [Fact]
    public async Task RefreshAsync_ReturnsNewTokens_AndRevokesOld()
    {
        var db = CreateContext();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId, TenantId = tenantId,
            NameLast = "U", NameFirst = "T", DisplayName = "UT",
            Email = "u@t", PasswordHash = "x", Roles = UserRole.Applicant, IsActive = true,
        });
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var raw = await service.IssueAsync(CreatePrincipal(userId, tenantId), CancellationToken.None);

        var result = await service.RefreshAsync(raw, CancellationToken.None);

        Assert.NotNull(result);
        Assert.NotEmpty(result!.Value.AccessToken.Token);
        Assert.NotEmpty(result.Value.RefreshToken);
        Assert.NotEqual(raw, result.Value.RefreshToken);

        // 古いトークンが失効していること
        var oldToken = await db.RefreshTokens.IgnoreQueryFilters()
            .FirstAsync(t => t.RevokedAt != null);
        Assert.NotNull(oldToken.RevokedAt);

        // 新しいトークンが追加されていること
        Assert.Equal(2, await db.RefreshTokens.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task RefreshAsync_ReturnsNull_WhenTokenIsInvalid()
    {
        var db = CreateContext();
        var service = CreateService(db);

        var result = await service.RefreshAsync("no-such-token", CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RefreshAsync_ReturnsNull_WhenTokenIsAlreadyRevoked()
    {
        var db = CreateContext();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId, TenantId = tenantId,
            NameLast = "U", NameFirst = "T", DisplayName = "UT",
            Email = "u@t", PasswordHash = "x", Roles = UserRole.Applicant, IsActive = true,
        });
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var raw = await service.IssueAsync(CreatePrincipal(userId, tenantId), CancellationToken.None);

        // 1 回目: 成功
        var first = await service.RefreshAsync(raw, CancellationToken.None);
        Assert.NotNull(first);

        // 2 回目（使用済みトークンの再利用）: 失敗
        var second = await service.RefreshAsync(raw, CancellationToken.None);
        Assert.Null(second);
    }

    [Fact]
    public async Task RevokeAsync_RevokesRefreshToken_AndAddsJtiToStore()
    {
        var db = CreateContext();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var store = new RevokedTokenStore();
        var service = CreateService(db, store);

        var raw = await service.IssueAsync(CreatePrincipal(userId, tenantId), CancellationToken.None);
        var jti = "test-jti-value";

        await service.RevokeAsync(raw, jti, CancellationToken.None);

        var token = await db.RefreshTokens.IgnoreQueryFilters().SingleAsync();
        Assert.NotNull(token.RevokedAt);
        Assert.True(store.IsRevoked(jti));
    }
}

public class RevokedTokenStoreTests
{
    [Fact]
    public void Revoke_And_IsRevoked_WorkCorrectly()
    {
        var store = new RevokedTokenStore();
        var jti = Guid.NewGuid().ToString();

        Assert.False(store.IsRevoked(jti));
        store.Revoke(jti);
        Assert.True(store.IsRevoked(jti));
    }

    [Fact]
    public void IsRevoked_ReturnsFalse_ForUnknownJti()
    {
        var store = new RevokedTokenStore();
        Assert.False(store.IsRevoked("unknown"));
    }
}
