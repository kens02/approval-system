using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests;

public class ApprovalDbContextTests
{
    private static ApprovalDbContext CreateContext(TestTenantContext tenantContext, string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new ApprovalDbContext(options, tenantContext);
    }

    [Fact]
    public async Task CanAddAndQueryTenant()
    {
        var ctx = CreateContext(new TestTenantContext());
        var tenant = new Tenant { Name = "Acme", Code = "acme" };
        ctx.Tenants.Add(tenant);
        await ctx.SaveChangesAsync();

        var loaded = await ctx.Tenants.FirstAsync(t => t.Code == "acme");
        Assert.Equal("Acme", loaded.Name);
        Assert.NotEqual(default, loaded.CreatedAt);
        Assert.NotEqual(default, loaded.UpdatedAt);
    }

    [Fact]
    public async Task GlobalQueryFilter_OnlyReturnsCurrentTenantData()
    {
        var dbName = Guid.NewGuid().ToString();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var ctxA = CreateContext(new TestTenantContext { CurrentTenantId = tenantA }, dbName);
        ctxA.Applications.Add(new AppEntity
        {
            TenantId = tenantA,
            ApplicationNumber = "2026-05-0001",
            ApplicantUserId = Guid.NewGuid(),
            Status = ApplicationStatus.Draft,
        });
        ctxA.Applications.Add(new AppEntity
        {
            TenantId = tenantB,
            ApplicationNumber = "2026-05-0001",
            ApplicantUserId = Guid.NewGuid(),
            Status = ApplicationStatus.Draft,
        });
        await ctxA.SaveChangesAsync();

        var ctxA2 = CreateContext(new TestTenantContext { CurrentTenantId = tenantA }, dbName);
        var listA = await ctxA2.Applications.ToListAsync();
        Assert.Single(listA);
        Assert.Equal(tenantA, listA[0].TenantId);

        var ctxB = CreateContext(new TestTenantContext { CurrentTenantId = tenantB }, dbName);
        var listB = await ctxB.Applications.ToListAsync();
        Assert.Single(listB);
        Assert.Equal(tenantB, listB[0].TenantId);
    }

    [Fact]
    public async Task SoftDeletedApplications_AreFilteredOut()
    {
        var tenant = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString();

        var ctx = CreateContext(new TestTenantContext { CurrentTenantId = tenant }, dbName);
        ctx.Applications.Add(new AppEntity
        {
            TenantId = tenant,
            ApplicationNumber = "2026-05-0001",
            ApplicantUserId = Guid.NewGuid(),
            Status = ApplicationStatus.Draft,
            IsDeleted = false,
        });
        ctx.Applications.Add(new AppEntity
        {
            TenantId = tenant,
            ApplicationNumber = "2026-05-0002",
            ApplicantUserId = Guid.NewGuid(),
            Status = ApplicationStatus.Rejected,
            IsDeleted = true,
        });
        await ctx.SaveChangesAsync();

        var ctx2 = CreateContext(new TestTenantContext { CurrentTenantId = tenant }, dbName);
        var visible = await ctx2.Applications.ToListAsync();
        Assert.Single(visible);
        Assert.False(visible[0].IsDeleted);
    }

    [Fact]
    public async Task UpdatedAt_IsRefreshedOnModify()
    {
        var ctx = CreateContext(new TestTenantContext());
        var tenant = new Tenant { Name = "Initial", Code = "init" };
        ctx.Tenants.Add(tenant);
        await ctx.SaveChangesAsync();
        var firstUpdatedAt = tenant.UpdatedAt;

        await Task.Delay(10);
        tenant.Name = "Modified";
        await ctx.SaveChangesAsync();

        Assert.True(tenant.UpdatedAt > firstUpdatedAt);
    }

    [Fact]
    public async Task UserRoles_PersistAsFlagsInt()
    {
        var tenant = Guid.NewGuid();
        var ctx = CreateContext(new TestTenantContext { CurrentTenantId = tenant });
        var user = new User
        {
            TenantId = tenant,
            NameLast = "山田",
            NameFirst = "太郎",
            DisplayName = "山田 太郎",
            Email = "yamada@example.com",
            PasswordHash = "x",
            Roles = UserRole.Applicant | UserRole.Approver,
        };
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();

        var loaded = await ctx.Users.FirstAsync(u => u.Email == "yamada@example.com");
        Assert.True(loaded.Roles.HasFlag(UserRole.Applicant));
        Assert.True(loaded.Roles.HasFlag(UserRole.Approver));
        Assert.False(loaded.Roles.HasFlag(UserRole.SystemAdmin));
    }
}
