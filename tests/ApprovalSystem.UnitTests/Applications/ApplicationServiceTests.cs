using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Applications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.UnitTests.Applications;

public class ApplicationServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid Applicant,
        Guid Approver,
        ApplicationService Service);

    private static Fixture CreateFixture(string? dbName = null)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var applicant = new User
        {
            TenantId = tenantId,
            NameLast = "Y", NameFirst = "T", DisplayName = "山田 太郎",
            Email = "yamada@demo.local", PasswordHash = "x", Roles = UserRole.Applicant,
        };
        var approver = new User
        {
            TenantId = tenantId,
            NameLast = "S", NameFirst = "H", DisplayName = "鈴木 花子",
            Email = "suzuki@demo.local", PasswordHash = "x", Roles = UserRole.Approver,
        };
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(applicant, approver);
        db.SystemSettings.Add(new SystemSettings { TenantId = tenantId });

        var routeId = Guid.NewGuid();
        db.ApprovalRoutes.Add(new ApprovalRoute
        {
            Id = routeId, TenantId = tenantId, Name = "Standard", ApplicantUserId = applicant.Id,
        });
        db.ApprovalRouteSteps.Add(new ApprovalRouteStep
        {
            TenantId = tenantId, RouteId = routeId, StepOrder = 1,
            StepType = StepType.Approval, AssigneeUserId = approver.Id,
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = applicant.Id;

        var routeResolver = new ApprovalRouteResolver(db);
        var notifier = new ApprovalSystem.UnitTests.Notifications.CapturingNotificationDispatcher();
        var service = new ApplicationService(db, ctx, routeResolver, notifier);
        return new Fixture(db, ctx, tenantId, applicant.Id, approver.Id, service);
    }

    private static CreateLeaveApplicationRequest HourLeave(int month = 5) => new(
        LeaveType.AnnualPaidLeave, TakeUnit.Hour,
        new DateOnly(2026, month, 10), new DateOnly(2026, month, 10),
        new TimeOnly(9, 0), new TimeOnly(11, 0),
        "私用", null);

    [Fact]
    public async Task CreateLeave_PersistsDraftWithLeaveDetail()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());

        var app = await f.Db.Applications.FirstAsync(a => a.Id == id);
        var leave = await f.Db.LeaveApplications.FirstAsync(l => l.ApplicationId == id);

        Assert.Equal(ApplicationStatus.Draft, app.Status);
        Assert.Equal(f.Applicant, app.ApplicantUserId);
        Assert.Equal(120, leave.TotalMinutes);
    }

    [Fact]
    public async Task CreateLeave_ThrowsValidationException_OnInvalidInput()
    {
        var f = CreateFixture();
        var bad = new CreateLeaveApplicationRequest(
            LeaveType.AnnualPaidLeave, TakeUnit.Hour,
            new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 11), // 別日
            new TimeOnly(9, 0), new TimeOnly(11, 0), null, null);

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateLeaveAsync(bad));
        Assert.Equal(ApplicationErrorKind.Validation, ex.Kind);
    }

    [Fact]
    public async Task UpdateLeave_OnDraft_UpdatesValues()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());

        await f.Service.UpdateLeaveAsync(id, new UpdateLeaveApplicationRequest(
            LeaveType.AnnualPaidLeave, TakeUnit.Day,
            new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 11),
            null, null, "改訂", "備考"));

        var leave = await f.Db.LeaveApplications.FirstAsync(l => l.ApplicationId == id);
        Assert.Equal(TakeUnit.Day, leave.TakeUnit);
        Assert.Equal(new DateOnly(2026, 5, 11), leave.DateTo);
        Assert.Equal("改訂", leave.Reason);
    }

    [Fact]
    public async Task UpdateLeave_NotByOwner_Returns403_Forbidden()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());

        f.Tenant.CurrentUserId = Guid.NewGuid(); // 別人になりすまし
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateLeaveAsync(id, new UpdateLeaveApplicationRequest(
                LeaveType.AnnualPaidLeave, TakeUnit.Hour,
                new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 10),
                new TimeOnly(9, 0), new TimeOnly(10, 0), null, null)));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task UpdateLeave_OnInProgress_Returns409_Conflict()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());
        // ステータスを直接 InProgress に書き換え（提出シミュレーション）
        var app = await f.Db.Applications.FirstAsync(a => a.Id == id);
        app.Status = ApplicationStatus.InProgress;
        await f.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateLeaveAsync(id, new UpdateLeaveApplicationRequest(
                LeaveType.AnnualPaidLeave, TakeUnit.Hour,
                new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 10),
                new TimeOnly(9, 0), new TimeOnly(10, 0), null, null)));
        Assert.Equal(ApplicationErrorKind.Conflict, ex.Kind);
    }

    [Fact]
    public async Task Cancel_DraftSetsStatusCancelledAndSoftDeletes()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());

        await f.Service.CancelAsync(id);

        var app = await f.Db.Applications.IgnoreQueryFilters().FirstAsync(a => a.Id == id);
        Assert.Equal(ApplicationStatus.Cancelled, app.Status);
        Assert.True(app.IsDeleted);
    }

    [Fact]
    public async Task List_FiltersByStatusAndApplicant()
    {
        var f = CreateFixture();
        await f.Service.CreateLeaveAsync(HourLeave());
        await f.Service.CreateLeaveAsync(HourLeave(month: 6));

        var result = await f.Service.ListAsync(new ApplicationListQuery(Status: ApplicationStatus.Draft));
        Assert.Equal(2, result.TotalCount);
        Assert.All(result.Items, i => Assert.Equal(ApplicationStatus.Draft, i.Status));
    }

    [Fact]
    public async Task Get_ReturnsRouteAndApplicantInfo()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateLeaveAsync(HourLeave());

        var detail = await f.Service.GetAsync(id);
        Assert.Equal(f.Applicant, detail.Applicant.Id);
        Assert.NotNull(detail.Leave);
        Assert.Single(detail.Route);
        Assert.Equal(StepType.Approval, detail.Route[0].StepType);
    }
}
