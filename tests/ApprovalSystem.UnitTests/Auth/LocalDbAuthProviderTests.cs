using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.UnitTests.Auth;

public class LocalDbAuthProviderTests
{
    private static (ApprovalDbContext db, IPasswordHasher hasher) CreateContext()
    {
        var hasher = new BCryptPasswordHasher();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var ctx = new ApprovalDbContext(options, new TestTenantContext());
        return (ctx, hasher);
    }

    [Fact]
    public async Task Authenticate_Succeeds_WithValidCredentials()
    {
        var (db, hasher) = CreateContext();
        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo", IsActive = true });
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "Y", NameFirst = "T", DisplayName = "山田 太郎",
            Email = "yamada@demo.local",
            PasswordHash = hasher.Hash("Demo123!"),
            Roles = UserRole.Applicant,
        });
        await db.SaveChangesAsync();

        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync("demo", "yamada@demo.local", "Demo123!");

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Principal);
        Assert.Equal(tenantId, result.Principal!.TenantId);
        Assert.False(result.Principal.IsSystemAdmin);
    }

    [Fact]
    public async Task Authenticate_Fails_WhenPasswordIsWrong()
    {
        var (db, hasher) = CreateContext();
        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "Y", NameFirst = "T", DisplayName = "Y T",
            Email = "u@demo.local",
            PasswordHash = hasher.Hash("correct"),
            Roles = UserRole.Applicant,
        });
        await db.SaveChangesAsync();

        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync("demo", "u@demo.local", "wrong");

        Assert.False(result.IsSuccess);
        Assert.Equal(AuthFailureReason.InvalidCredentials, result.FailureReason);
    }

    [Fact]
    public async Task Authenticate_Fails_WhenTenantInactive()
    {
        var (db, hasher) = CreateContext();
        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Closed", Code = "closed", IsActive = false });
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "X", NameFirst = "Y", DisplayName = "XY",
            Email = "u@closed.local",
            PasswordHash = hasher.Hash("p"),
            Roles = UserRole.Applicant,
        });
        await db.SaveChangesAsync();

        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync("closed", "u@closed.local", "p");

        Assert.False(result.IsSuccess);
        Assert.Equal(AuthFailureReason.TenantInactive, result.FailureReason);
    }

    [Fact]
    public async Task Authenticate_Fails_WhenTenantNotFound()
    {
        var (db, hasher) = CreateContext();
        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync("missing", "any@x.local", "p");
        Assert.False(result.IsSuccess);
        Assert.Equal(AuthFailureReason.TenantNotFound, result.FailureReason);
    }

    [Fact]
    public async Task Authenticate_SystemAdmin_DoesNotRequireTenantCode()
    {
        var (db, hasher) = CreateContext();
        db.Users.Add(new User
        {
            TenantId = null,
            NameLast = "S", NameFirst = "A", DisplayName = "SysAdmin",
            Email = "admin@system.local",
            PasswordHash = hasher.Hash("Admin123!"),
            Roles = UserRole.SystemAdmin,
        });
        await db.SaveChangesAsync();

        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync(null, "admin@system.local", "Admin123!");

        Assert.True(result.IsSuccess);
        Assert.Null(result.Principal!.TenantId);
        Assert.True(result.Principal.IsSystemAdmin);
    }

    [Fact]
    public async Task Authenticate_Fails_WhenUserInactive()
    {
        var (db, hasher) = CreateContext();
        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "X", NameFirst = "Y", DisplayName = "XY",
            Email = "x@demo.local",
            PasswordHash = hasher.Hash("p"),
            Roles = UserRole.Applicant,
            IsActive = false,
        });
        await db.SaveChangesAsync();

        var provider = new LocalDbAuthProvider(db, hasher);
        var result = await provider.AuthenticateAsync("demo", "x@demo.local", "p");

        Assert.False(result.IsSuccess);
        Assert.Equal(AuthFailureReason.UserInactive, result.FailureReason);
    }
}
