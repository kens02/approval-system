using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.UnitTests.Masters;

public class UserAdminServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid ApplicantId,
        UserAdminService Service);

    private static Fixture CreateFixture()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);
        var hasher = new BCryptPasswordHasher();

        var tenantId = Guid.NewGuid();
        var tm = new User
        {
            TenantId = tenantId,
            NameLast = "管", NameFirst = "理", DisplayName = "管理者",
            Email = "manager@demo.local", PasswordHash = "x",
            Roles = UserRole.TimeManager,
        };
        var applicant = new User
        {
            TenantId = tenantId,
            NameLast = "山", NameFirst = "田", DisplayName = "山田",
            Email = "y@demo.local", PasswordHash = "x",
            Roles = UserRole.Applicant,
        };
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, applicant);
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;
        var service = new UserAdminService(db, ctx, hasher);
        return new Fixture(db, ctx, tenantId, tm.Id, applicant.Id, service);
    }

    [Fact]
    public async Task List_ReturnsTenantUsers()
    {
        var f = CreateFixture();
        var result = await f.Service.ListAsync(new UserListQuery());
        Assert.Equal(2, result.TotalCount);
        Assert.Contains(result.Items, u => u.Email == "manager@demo.local");
    }

    [Fact]
    public async Task List_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ListAsync(new UserListQuery()));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task List_FiltersBySearchTextAndIsActive()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateUserRequest(
            "佐藤", "次郎", "佐藤 次郎", "sato@demo.local", "総務部",
            new[] { "Applicant" }, "InitPass1!"));
        var byEmail = await f.Service.ListAsync(new UserListQuery(SearchText: "sato"));
        Assert.Single(byEmail.Items);

        var inactive = await f.Service.ListAsync(new UserListQuery(IsActive: false));
        Assert.Empty(inactive.Items);
    }

    [Fact]
    public async Task Create_PersistsUserWithHashedPassword()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateUserRequest(
            "新", "規", "新規 太郎", "new@demo.local", "技術部",
            new[] { "Applicant", "Approver" }, "InitPass1!"));

        var saved = await f.Db.Users.FirstAsync(u => u.Id == id);
        Assert.True(saved.Roles.HasFlag(UserRole.Approver));
        Assert.True(saved.IsActive);
        Assert.NotEqual("InitPass1!", saved.PasswordHash);
    }

    [Fact]
    public async Task Create_DuplicateEmailInSameTenant_Throws_Conflict()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateUserRequest(
                "重", "複", "重複", "y@demo.local", null,
                new[] { "Applicant" }, "InitPass1!")));
        Assert.Equal("EMAIL_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Create_SystemAdminRole_Throws_Forbidden()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateUserRequest(
                "誤", "操作", "誤操作", "evil@demo.local", null,
                new[] { "SystemAdmin" }, "InitPass1!")));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Update_UpdatesFieldsAndPasswordWhenProvided()
    {
        var f = CreateFixture();
        var beforeHash = (await f.Db.Users.FirstAsync(u => u.Id == f.ApplicantId)).PasswordHash;

        await f.Service.UpdateAsync(f.ApplicantId, new UpdateUserRequest(
            "山田", "太郎", "山田 太郎", "yamada@demo.local", "営業部2",
            new[] { "Applicant", "Approver" }, IsActive: true, Password: "NewPass1!"));

        var saved = await f.Db.Users.FirstAsync(u => u.Id == f.ApplicantId);
        Assert.True(saved.Roles.HasFlag(UserRole.Approver));
        Assert.Equal("営業部2", saved.Department);
        Assert.NotEqual(beforeHash, saved.PasswordHash);
    }

    [Fact]
    public async Task Update_ChangingEmailToExistingOne_Throws_Conflict()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(f.ApplicantId, new UpdateUserRequest(
                "山", "田", "山田", "manager@demo.local", null,
                new[] { "Applicant" }, true, null)));
        Assert.Equal("EMAIL_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Deactivate_SetsIsActiveFalse_AndIsIdempotent()
    {
        var f = CreateFixture();
        await f.Service.DeactivateAsync(f.ApplicantId);
        await f.Service.DeactivateAsync(f.ApplicantId); // 二回目も成功
        var saved = await f.Db.Users.FirstAsync(u => u.Id == f.ApplicantId);
        Assert.False(saved.IsActive);
    }
}
