using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.LeaveBalances.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.LeaveBalances;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.LeaveBalances;

public class LeaveBalanceServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid UserId,
        Guid OtherUserId,
        Guid TimeManagerId,
        LeaveBalanceService Service);

    private static Fixture CreateFixture(int fyStartMonth = 4, int workMin = 465)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var user = NewUser(tenantId, "山田", UserRole.Applicant);
        var other = NewUser(tenantId, "他人", UserRole.Applicant);
        var tm = NewUser(tenantId, "管理", UserRole.TimeManager);

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(user, other, tm);
        db.SystemSettings.Add(new SystemSettings
        {
            TenantId = tenantId,
            FiscalYearStartMonth = fyStartMonth,
            WorkMinutesPerDay = workMin,
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = user.Id;

        var service = new LeaveBalanceService(db, ctx);
        return new Fixture(db, ctx, tenantId, user.Id, other.Id, tm.Id, service);
    }

    private static User NewUser(Guid tenantId, string name, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "Test", DisplayName = $"{name} Test",
        Email = $"{name.ToLower()}@demo.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    private static void AddBalance(ApprovalDbContext db, Guid tenantId, Guid userId, int year, int month,
        decimal carryOver = 0, decimal granted = 0)
    {
        db.LeaveBalances.Add(new LeaveBalance
        {
            TenantId = tenantId, UserId = userId,
            BalanceYear = year, BalanceMonth = month,
            CarryOverDays = carryOver, GrantedDays = granted,
        });
    }

    private static void AddDecidedLeave(ApprovalDbContext db, Guid tenantId, Guid userId,
        DateOnly dateFrom, int totalMinutes, ApplicationStatus status = ApplicationStatus.Decided)
    {
        var app = new AppEntity
        {
            TenantId = tenantId, ApplicantUserId = userId,
            ApplicationNumber = $"X-{Guid.NewGuid():N}".Substring(0, 14),
            Status = status,
        };
        db.Applications.Add(app);
        db.LeaveApplications.Add(new LeaveApplication
        {
            TenantId = tenantId,
            ApplicationId = app.Id,
            LeaveType = LeaveType.AnnualPaidLeave,
            TakeUnit = totalMinutes < 465 ? TakeUnit.Hour : TakeUnit.Day,
            DateFrom = dateFrom, DateTo = dateFrom,
            TotalMinutes = totalMinutes,
            TotalDays = Math.Round((decimal)totalMinutes / 465m, 2),
        });
    }

    [Fact]
    public async Task Get_AggregatesCarryOverGrantedAndUsed_WithinFiscalYear()
    {
        var f = CreateFixture(fyStartMonth: 4);
        // FY 2026: 2026/4 - 2027/3
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 4, carryOver: 12.0m, granted: 2.0m);
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 5, granted: 2.0m);
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 6, granted: 2.0m);
        // 範囲外（前 FY、当月超）
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 3, granted: 99m);
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 7, granted: 99m); // asOf 後

        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 10), totalMinutes: 465);  // 1日
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 12), totalMinutes: 120);  // 2時間
        // 範囲外（FY 前、Rejected）
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 3, 1), totalMinutes: 999, status: ApplicationStatus.Decided);
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 20), totalMinutes: 999, status: ApplicationStatus.Rejected);
        await f.Db.SaveChangesAsync();

        var summary = await f.Service.GetAsync(f.UserId, new DateOnly(2026, 6, 30));

        Assert.Equal(2026, summary.FiscalYear);
        Assert.Equal(12.0m, summary.CarriedOverDays);
        Assert.Equal(6.0m, summary.GrantedDaysYTD);
        Assert.Equal(Math.Round(585m / 465m, 2), summary.UsedDaysYTD);
        Assert.Equal(Math.Round(12.0m + 6.0m - Math.Round(585m / 465m, 2), 2), summary.RemainingDays);
    }

    [Fact]
    public async Task Get_FiscalYear_RollsBackForMonthsBeforeStart()
    {
        var f = CreateFixture(fyStartMonth: 4);
        // FY 2025 (2025/4 - 2026/3) の繰越行
        AddBalance(f.Db, f.TenantId, f.UserId, 2025, 4, carryOver: 8.0m, granted: 2.0m);
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 1, granted: 2.0m);
        await f.Db.SaveChangesAsync();

        // 2026/3 → FY 2025
        var summary = await f.Service.GetAsync(f.UserId, new DateOnly(2026, 3, 31));

        Assert.Equal(2025, summary.FiscalYear);
        Assert.Equal(8.0m, summary.CarriedOverDays);
        Assert.Equal(4.0m, summary.GrantedDaysYTD);
    }

    [Fact]
    public async Task Get_RejectedAndCancelled_AreExcludedFromUsage()
    {
        var f = CreateFixture();
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 4, carryOver: 10m);
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 10), 465, ApplicationStatus.Rejected);
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 11), 465, ApplicationStatus.Cancelled);
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 12), 465, ApplicationStatus.Draft);
        AddDecidedLeave(f.Db, f.TenantId, f.UserId, new DateOnly(2026, 5, 13), 465, ApplicationStatus.InProgress);
        await f.Db.SaveChangesAsync();

        var summary = await f.Service.GetAsync(f.UserId, new DateOnly(2026, 6, 30));
        Assert.Equal(0m, summary.UsedDaysYTD);
        Assert.Equal(10.0m, summary.RemainingDays);
    }

    [Fact]
    public async Task Get_OtherUser_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.GetAsync(f.OtherUserId, new DateOnly(2026, 6, 1)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Get_OtherUser_AsTimeManager_Succeeds()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;

        var summary = await f.Service.GetAsync(f.OtherUserId, new DateOnly(2026, 6, 1));
        Assert.Equal(f.OtherUserId, summary.UserId);
    }

    [Fact]
    public async Task Update_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(f.UserId,
                new UpdateLeaveBalanceRequest(2026, 4, 10m, 2m)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Update_AsTimeManager_Inserts_WhenNotExists()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;

        await f.Service.UpdateAsync(f.UserId,
            new UpdateLeaveBalanceRequest(2026, 4, 12m, 2m));

        var saved = await f.Db.LeaveBalances.FirstAsync(b => b.UserId == f.UserId && b.BalanceMonth == 4);
        Assert.Equal(12m, saved.CarryOverDays);
        Assert.Equal(2m, saved.GrantedDays);
    }

    [Fact]
    public async Task Update_AsTimeManager_Updates_WhenExists()
    {
        var f = CreateFixture();
        AddBalance(f.Db, f.TenantId, f.UserId, 2026, 5, granted: 1m);
        await f.Db.SaveChangesAsync();
        f.Tenant.CurrentUserId = f.TimeManagerId;

        await f.Service.UpdateAsync(f.UserId,
            new UpdateLeaveBalanceRequest(2026, 5, 0m, 5m));

        var saved = await f.Db.LeaveBalances.FirstAsync(b => b.UserId == f.UserId && b.BalanceMonth == 5);
        Assert.Equal(5m, saved.GrantedDays);
    }

    [Fact]
    public async Task Update_InvalidMonth_Throws_Validation()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(f.UserId, new UpdateLeaveBalanceRequest(2026, 13, 0m, 0m)));
        Assert.Equal("INVALID_MONTH", ex.Code);
    }

    [Fact]
    public async Task Update_NegativeDays_Throws_Validation()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(f.UserId, new UpdateLeaveBalanceRequest(2026, 4, -1m, 0m)));
        Assert.Equal("NEGATIVE_DAYS", ex.Code);
    }
}
