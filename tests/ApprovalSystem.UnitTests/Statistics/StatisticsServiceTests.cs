using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Statistics.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.LeaveBalances;
using ApprovalSystem.Infrastructure.Persistence;
using ApprovalSystem.Infrastructure.Statistics;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Statistics;

public class StatisticsServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid Yamada,
        Guid Sato,
        StatisticsService Service);

    private static Fixture CreateFixture(int fyStartMonth = 4)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var tm = NewUser(tenantId, "管", UserRole.TimeManager, "総務");
        var yamada = NewUser(tenantId, "山田", UserRole.Applicant, "営業");
        var sato = NewUser(tenantId, "佐藤", UserRole.Applicant, "営業");

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, yamada, sato);
        db.SystemSettings.Add(new Domain.Entities.SystemSettings
        {
            TenantId = tenantId,
            FiscalYearStartMonth = fyStartMonth,
            WorkMinutesPerDay = 465,
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;

        var balanceService = new LeaveBalanceService(db, ctx);
        var service = new StatisticsService(db, ctx, balanceService);
        return new Fixture(db, ctx, tenantId, tm.Id, yamada.Id, sato.Id, service);
    }

    private static User NewUser(Guid tenantId, string name, UserRole role, string department) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "X", DisplayName = $"{name} X",
        Email = $"{name.ToLower()}@x.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
        Department = department,
    };

    private static void AddDecidedLeave(ApprovalDbContext db, Guid tenantId, Guid userId,
        DateOnly dateFrom, decimal totalDays, ApplicationStatus status = ApplicationStatus.Decided,
        LeaveType leaveType = LeaveType.AnnualPaidLeave)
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
            TenantId = tenantId, ApplicationId = app.Id,
            LeaveType = leaveType, TakeUnit = TakeUnit.Day,
            DateFrom = dateFrom, DateTo = dateFrom,
            TotalMinutes = (int)(totalDays * 465),
            TotalDays = totalDays,
        });
    }

    [Fact]
    public async Task FiscalPeriod_AggregatesByMonth_ForDecidedAndClosed()
    {
        var f = CreateFixture(fyStartMonth: 4);
        // FY 2026: 2026/4 - 2027/3
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 5, 10), 1m);
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 5, 20), 0.5m);
        AddDecidedLeave(f.Db, f.TenantId, f.Sato, new DateOnly(2026, 6, 1), 2m, ApplicationStatus.Closed);
        // 範囲外（前 FY、Rejected）
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 3, 1), 99m);
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 7, 1), 99m, ApplicationStatus.Rejected);
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026));

        Assert.Equal(new DateOnly(2026, 4, 1), stats.Period.From);
        Assert.Equal(new DateOnly(2027, 3, 31), stats.Period.To);
        Assert.Equal(2, stats.ByMonth.Count);
        Assert.Equal("2026-05", stats.ByMonth[0].Month);
        Assert.Equal(1.5m, stats.ByMonth[0].TotalDays);
        Assert.Equal("2026-06", stats.ByMonth[1].Month);
        Assert.Equal(2m, stats.ByMonth[1].TotalDays);
    }

    [Fact]
    public async Task CalendarPeriod_UsesJanToDec()
    {
        var f = CreateFixture(fyStartMonth: 4);
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 1, 10), 1m);
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 12, 25), 1m);
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2027, 1, 1), 99m);
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Calendar, 2026));

        Assert.Equal(new DateOnly(2026, 1, 1), stats.Period.From);
        Assert.Equal(new DateOnly(2026, 12, 31), stats.Period.To);
        Assert.Equal(2, stats.ByMonth.Count);
    }

    [Fact]
    public async Task ByLeaveType_GroupsCorrectly()
    {
        var f = CreateFixture();
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 5, 10), 2m);
        AddDecidedLeave(f.Db, f.TenantId, f.Sato, new DateOnly(2026, 5, 20), 3m);
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026));
        Assert.Single(stats.ByLeaveType);
        Assert.Equal(LeaveType.AnnualPaidLeave, stats.ByLeaveType[0].LeaveType);
        Assert.Equal(5m, stats.ByLeaveType[0].TotalDays);
    }

    [Fact]
    public async Task PendingCounts_ReflectStatuses()
    {
        var f = CreateFixture();
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = f.Yamada,
            ApplicationNumber = "X1", Status = ApplicationStatus.InProgress,
        });
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = f.Yamada,
            ApplicationNumber = "X2", Status = ApplicationStatus.InProgress,
        });
        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = f.Sato,
            ApplicationNumber = "X3", Status = ApplicationStatus.Decided,
        });
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026));
        Assert.Equal(2, stats.PendingApprovalCount);
        Assert.Equal(1, stats.PendingCloseCount);
    }

    [Fact]
    public async Task ApplicantViewingOtherUser_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.Yamada;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.GetLeaveStatisticsAsync(
                new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026, UserId: f.Sato)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task ApplicantWithoutUserId_GetsOnlyOwnStats()
    {
        var f = CreateFixture();
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 5, 10), 1m);
        AddDecidedLeave(f.Db, f.TenantId, f.Sato, new DateOnly(2026, 5, 10), 5m);
        await f.Db.SaveChangesAsync();

        f.Tenant.CurrentUserId = f.Yamada;
        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026));
        Assert.Single(stats.ByUser);
        Assert.Equal(f.Yamada, stats.ByUser[0].UserId);
        Assert.Equal(1m, stats.ByUser[0].UsedDays);
    }

    [Fact]
    public async Task DepartmentFilter_RestrictsByUser()
    {
        var f = CreateFixture();
        AddDecidedLeave(f.Db, f.TenantId, f.Yamada, new DateOnly(2026, 5, 10), 1m); // 営業
        AddDecidedLeave(f.Db, f.TenantId, f.TimeManagerId, new DateOnly(2026, 5, 11), 1m); // 総務
        await f.Db.SaveChangesAsync();

        var stats = await f.Service.GetLeaveStatisticsAsync(
            new LeaveStatisticsQuery(StatisticsPeriodKind.Fiscal, 2026, Department: "営業"));

        Assert.All(stats.ByUser, u => Assert.NotEqual(f.TimeManagerId, u.UserId));
        // 営業の合計
        Assert.Equal(1m, stats.ByMonth.Sum(m => m.TotalDays));
    }
}
