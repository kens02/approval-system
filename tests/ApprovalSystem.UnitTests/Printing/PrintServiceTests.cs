using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Printing.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using ApprovalSystem.Infrastructure.Printing;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Printing;

public class PrintServiceTests
{
    static PrintServiceTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid Yamada,
        Guid AppId,
        PrintService Service);

    private static Fixture CreateFixture()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var tm = NewUser(tenantId, "管理 太郎", UserRole.TimeManager, "総務");
        var yamada = NewUser(tenantId, "山田 太郎", UserRole.Applicant, "営業");

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "デモ組織", Code = "demo" });
        db.Users.AddRange(tm, yamada);
        db.SystemSettings.Add(new Domain.Entities.SystemSettings
        {
            TenantId = tenantId, FiscalYearStartMonth = 4, WorkMinutesPerDay = 465,
        });

        var app = new AppEntity
        {
            TenantId = tenantId, ApplicantUserId = yamada.Id,
            ApplicationNumber = "2026-05-0001",
            Status = ApplicationStatus.Decided,
            CurrentStepOrder = 2,
            SubmittedAt = new DateTime(2026, 5, 1, 9, 0, 0),
            DecidedAt = new DateTime(2026, 5, 2, 10, 0, 0),
        };
        db.Applications.Add(app);
        db.LeaveApplications.Add(new LeaveApplication
        {
            TenantId = tenantId, ApplicationId = app.Id,
            LeaveType = LeaveType.AnnualPaidLeave, TakeUnit = TakeUnit.Day,
            DateFrom = new DateOnly(2026, 5, 10), DateTo = new DateOnly(2026, 5, 10),
            TotalMinutes = 465, TotalDays = 1m,
            Reason = "私用",
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;

        return new Fixture(db, ctx, tenantId, tm.Id, yamada.Id, app.Id, new PrintService(db, ctx));
    }

    private static User NewUser(Guid tenantId, string name, UserRole role, string department) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "X", DisplayName = name,
        Email = $"{name.Replace(" ", "")}@x.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
        Department = department,
    };

    [Fact]
    public async Task GetListData_AsTimeManager_ReturnsAllApps()
    {
        var f = CreateFixture();
        var data = await f.Service.GetListDataAsync(
            new PrintListQuery(StatisticsPeriodKindForPrint.Fiscal, 2026));
        Assert.NotEmpty(data.Rows);
        Assert.Equal("2026-05-0001", data.Rows[0].ApplicationNumber);
        Assert.Equal("デモ組織", data.Header.TenantName);
    }

    [Fact]
    public async Task GetListData_AsApplicant_OnlyOwnApps()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.Yamada;
        var data = await f.Service.GetListDataAsync(
            new PrintListQuery(StatisticsPeriodKindForPrint.Fiscal, 2026));
        Assert.All(data.Rows, r => Assert.Equal("山田 太郎", r.ApplicantDisplayName));
    }

    [Fact]
    public async Task GetListData_ApplicantSpecifyingOther_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.Yamada;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.GetListDataAsync(
                new PrintListQuery(StatisticsPeriodKindForPrint.Fiscal, 2026, ApplicantUserId: f.TimeManagerId)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task GetListPdf_ReturnsBytes()
    {
        var f = CreateFixture();
        var bytes = await f.Service.GetListPdfAsync(
            new PrintListQuery(StatisticsPeriodKindForPrint.Fiscal, 2026));
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
    }

    [Fact]
    public async Task GetFormData_AsApplicant_OwnApplication_Succeeds()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.Yamada;
        var data = await f.Service.GetFormDataAsync(f.AppId);
        Assert.Equal("2026-05-0001", data.ApplicationNumber);
        Assert.Equal("山田 太郎", data.Applicant.DisplayName);
        Assert.NotNull(data.Leave);
    }

    [Fact]
    public async Task GetFormData_AsApplicant_OtherApp_Throws_Forbidden()
    {
        var f = CreateFixture();
        // 別ユーザーで別申請
        var other = NewUser(f.TenantId, "他人", UserRole.Applicant, "X");
        f.Db.Users.Add(other);
        var otherApp = new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = other.Id,
            ApplicationNumber = "OTHER", Status = ApplicationStatus.Draft,
        };
        f.Db.Applications.Add(otherApp);
        await f.Db.SaveChangesAsync();

        f.Tenant.CurrentUserId = f.Yamada;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.GetFormDataAsync(otherApp.Id));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task GetFormPdf_ReturnsValidPdfBytes()
    {
        var f = CreateFixture();
        var bytes = await f.Service.GetFormPdfAsync(f.AppId);
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
    }

    [Fact]
    public async Task GetFormData_NotFound_Throws()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.GetFormDataAsync(Guid.NewGuid()));
        Assert.Equal(ApplicationErrorKind.NotFound, ex.Kind);
    }
}
