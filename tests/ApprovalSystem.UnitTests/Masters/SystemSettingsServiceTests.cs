using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.UnitTests.Masters;

public class SystemSettingsServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid ApplicantId,
        SystemSettingsService Service);

    private static Fixture CreateFixture(bool seedSettings = false)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var tm = new User
        {
            TenantId = tenantId,
            NameLast = "管", NameFirst = "理", DisplayName = "管理者",
            Email = "m@demo.local", PasswordHash = "x", Roles = UserRole.TimeManager,
        };
        var ap = new User
        {
            TenantId = tenantId,
            NameLast = "山", NameFirst = "田", DisplayName = "山田",
            Email = "y@demo.local", PasswordHash = "x", Roles = UserRole.Applicant,
        };
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, ap);
        if (seedSettings)
        {
            db.SystemSettings.Add(new Domain.Entities.SystemSettings
            {
                TenantId = tenantId,
                MonthlyGrantDays = 1.5m,
                MaxCarryoverDays = 25m,
                WorkMinutesPerDay = 480,
                FiscalYearStartMonth = 1,
            });
        }
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;
        return new Fixture(db, ctx, tenantId, tm.Id, ap.Id, new SystemSettingsService(db, ctx));
    }

    [Fact]
    public async Task Get_ReturnsDefaults_WhenSettingsMissing()
    {
        var f = CreateFixture();
        var s = await f.Service.GetAsync();
        Assert.Equal(2.00m, s.MonthlyGrantDays);
        Assert.Equal(30.00m, s.MaxCarryoverDays);
        Assert.Equal(465, s.WorkMinutesPerDay);
        Assert.Equal(4, s.FiscalYearStartMonth);
    }

    [Fact]
    public async Task Get_ReturnsStoredValues()
    {
        var f = CreateFixture(seedSettings: true);
        var s = await f.Service.GetAsync();
        Assert.Equal(1.5m, s.MonthlyGrantDays);
        Assert.Equal(480, s.WorkMinutesPerDay);
        Assert.Equal(1, s.FiscalYearStartMonth);
    }

    [Fact]
    public async Task Update_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(new SystemSettingsDto(2m, 30m, 465, 4)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Update_AsTimeManager_Inserts_WhenMissing()
    {
        var f = CreateFixture();
        await f.Service.UpdateAsync(new SystemSettingsDto(3m, 40m, 480, 1));

        var stored = await f.Db.SystemSettings.FirstAsync();
        Assert.Equal(3m, stored.MonthlyGrantDays);
        Assert.Equal(1, stored.FiscalYearStartMonth);
    }

    [Fact]
    public async Task Update_AsTimeManager_Updates_WhenPresent()
    {
        var f = CreateFixture(seedSettings: true);
        await f.Service.UpdateAsync(new SystemSettingsDto(0m, 0m, 1, 12));

        var stored = await f.Db.SystemSettings.FirstAsync();
        Assert.Equal(12, stored.FiscalYearStartMonth);
        Assert.Equal(1, stored.WorkMinutesPerDay);
    }

    [Fact]
    public async Task Update_InvalidFiscalMonth_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(new SystemSettingsDto(2m, 30m, 465, 13)));
        Assert.Equal("INVALID_FISCAL_MONTH", ex.Code);
    }

    [Fact]
    public async Task Update_InvalidWorkMinutes_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(new SystemSettingsDto(2m, 30m, 0, 4)));
        Assert.Equal("INVALID_WORK_MINUTES", ex.Code);
    }

    [Fact]
    public async Task Update_NegativeDays_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(new SystemSettingsDto(-1m, 30m, 465, 4)));
        Assert.Equal("NEGATIVE_DAYS", ex.Code);
    }
}
