using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Tenants.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using ApprovalSystem.Infrastructure.Persistence;
using ApprovalSystem.Infrastructure.Tenants;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Tenants;

public class TenantAdminServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid SystemAdminId,
        Guid TimeManagerId,
        Guid ApplicantId,
        Guid ExistingTenantId,
        TenantAdminService Service);

    private static Fixture CreateFixture()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var existingTenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = existingTenantId, Name = "既存", Code = "existing", IsActive = true });

        var sysAdmin = new User
        {
            TenantId = null,
            NameLast = "Sys", NameFirst = "Admin", DisplayName = "System Admin",
            Email = "admin@system.local", PasswordHash = "x",
            Roles = UserRole.SystemAdmin,
        };
        var tm = new User
        {
            TenantId = existingTenantId,
            NameLast = "TM", NameFirst = "Y", DisplayName = "TimeManager",
            Email = "tm@x.local", PasswordHash = "x",
            Roles = UserRole.TimeManager,
        };
        var ap = new User
        {
            TenantId = existingTenantId,
            NameLast = "AP", NameFirst = "Y", DisplayName = "Applicant",
            Email = "ap@x.local", PasswordHash = "x",
            Roles = UserRole.Applicant,
        };
        db.Users.AddRange(sysAdmin, tm, ap);
        db.SaveChanges();

        ctx.CurrentTenantId = null; // SystemAdmin はテナント横断
        ctx.CurrentUserId = sysAdmin.Id;

        var hasher = new BCryptPasswordHasher();
        var service = new TenantAdminService(db, ctx, hasher);
        return new Fixture(db, ctx, sysAdmin.Id, tm.Id, ap.Id, existingTenantId, service);
    }

    [Fact]
    public async Task NonSystemAdmin_AllOperations_Throw_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;

        var ex1 = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ListAsync(new TenantListQuery()));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex1.Kind);

        var ex2 = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.GetAsync(f.ExistingTenantId));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex2.Kind);

        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex3 = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.GetStatsAsync(f.ExistingTenantId));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex3.Kind);
    }

    [Fact]
    public async Task List_ReturnsAllTenants_WithoutGlobalFilter()
    {
        var f = CreateFixture();
        var result = await f.Service.ListAsync(new TenantListQuery());
        Assert.True(result.TotalCount >= 1);
    }

    [Fact]
    public async Task Create_PersistsTenantAndInitialAdmin()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateTenantRequest(
            Code: "acme",
            Name: "ACME 株式会社",
            InitialAdmin: new InitialAdminInput(
                Email: "admin@acme",
                DisplayName: "ACME 管理者",
                Password: "InitPass1!")));

        var tenant = await f.Db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Id == id);
        Assert.Equal("acme", tenant.Code);
        Assert.True(tenant.IsActive);

        var admin = await f.Db.Users.IgnoreQueryFilters()
            .FirstAsync(u => u.TenantId == id && u.Email == "admin@acme");
        Assert.True(admin.Roles.HasFlag(UserRole.TimeManager));
        Assert.NotEqual("InitPass1!", admin.PasswordHash);
    }

    [Fact]
    public async Task Create_DuplicateCode_Throws_Conflict()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateTenantRequest(
                "existing", "重複",
                new InitialAdminInput("a@b.local", "X", "passpass"))));
        Assert.Equal("TENANT_CODE_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Create_InvalidAdminEmail_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateTenantRequest(
                "newone", "新規",
                new InitialAdminInput("invalid-email", "X", "passpass"))));
        Assert.Equal("INVALID_ADMIN_EMAIL", ex.Code);
    }

    [Fact]
    public async Task Create_ShortPassword_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateTenantRequest(
                "newone", "新規",
                new InitialAdminInput("a@b.local", "X", "abc"))));
        Assert.Equal("INVALID_ADMIN_PASSWORD", ex.Code);
    }

    [Fact]
    public async Task Update_ChangesNameAndIsActive()
    {
        var f = CreateFixture();
        await f.Service.UpdateAsync(f.ExistingTenantId,
            new UpdateTenantRequest("新名前", IsActive: false));

        var tenant = await f.Db.Tenants.IgnoreQueryFilters()
            .FirstAsync(t => t.Id == f.ExistingTenantId);
        Assert.Equal("新名前", tenant.Name);
        Assert.False(tenant.IsActive);
    }

    [Fact]
    public async Task Deactivate_SetsIsActiveFalse_AndIdempotent()
    {
        var f = CreateFixture();
        await f.Service.DeactivateAsync(f.ExistingTenantId);
        await f.Service.DeactivateAsync(f.ExistingTenantId);  // 2回目もエラーなし
        var tenant = await f.Db.Tenants.IgnoreQueryFilters()
            .FirstAsync(t => t.Id == f.ExistingTenantId);
        Assert.False(tenant.IsActive);
    }

    [Fact]
    public async Task GetStats_ReturnsCounts()
    {
        var f = CreateFixture();
        // 申請を 4 件追加
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.ExistingTenantId, ApplicantUserId = f.ApplicantId,
            ApplicationNumber = "X1", Status = ApplicationStatus.InProgress,
            SubmittedAt = new DateTime(2026, 5, 1),
        });
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.ExistingTenantId, ApplicantUserId = f.ApplicantId,
            ApplicationNumber = "X2", Status = ApplicationStatus.Decided,
            SubmittedAt = new DateTime(2026, 5, 5),
        });
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.ExistingTenantId, ApplicantUserId = f.ApplicantId,
            ApplicationNumber = "X3", Status = ApplicationStatus.Closed,
            SubmittedAt = new DateTime(2026, 5, 10),
        });
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.ExistingTenantId, ApplicantUserId = f.ApplicantId,
            ApplicationNumber = "X4", Status = ApplicationStatus.Rejected,
            IsDeleted = true, SubmittedAt = new DateTime(2026, 5, 15),
        });
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetStatsAsync(f.ExistingTenantId);
        Assert.Equal(4, stats.ApplicationCount.Total);
        Assert.Equal(1, stats.ApplicationCount.InProgress);
        Assert.Equal(1, stats.ApplicationCount.Decided);
        Assert.Equal(1, stats.ApplicationCount.Closed);
        Assert.Equal(1, stats.ApplicationCount.Rejected);
        Assert.Equal(2, stats.UserCount); // tm + ap
        Assert.Equal(new DateTime(2026, 5, 15), stats.LastActivityAt);
    }

    [Fact]
    public async Task GetStats_NotFound_Throws()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.GetStatsAsync(Guid.NewGuid()));
        Assert.Equal(ApplicationErrorKind.NotFound, ex.Kind);
    }
}
