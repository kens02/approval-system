using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Applications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Applications;

public class WorkflowServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid ApplicantId,
        Guid ApproverId,
        Guid DeciderId,
        Guid TimeManagerId,
        WorkflowService Service,
        Guid InProgressAppId);

    // 山田(申請者) → 鈴木(承認 step1) → 佐藤(決裁 step2)、田中(時間管理者)
    private static Fixture CreateFixture(ApplicationStatus status = ApplicationStatus.InProgress, int currentStep = 1)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var applicant = NewUser(tenantId, "山田", UserRole.Applicant);
        var approver = NewUser(tenantId, "鈴木", UserRole.Approver);
        var decider = NewUser(tenantId, "佐藤", UserRole.Decider);
        var timeManager = NewUser(tenantId, "田中", UserRole.TimeManager);

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(applicant, approver, decider, timeManager);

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
        db.ApprovalRouteSteps.Add(new ApprovalRouteStep
        {
            TenantId = tenantId, RouteId = routeId, StepOrder = 2,
            StepType = StepType.Decision, AssigneeUserId = decider.Id,
        });

        var app = new AppEntity
        {
            TenantId = tenantId,
            ApplicantUserId = applicant.Id,
            ApplicationNumber = "2026-05-0001",
            Status = status,
            CurrentStepOrder = currentStep,
            SubmittedAt = DateTime.UtcNow,
        };
        db.Applications.Add(app);
        db.LeaveApplications.Add(new LeaveApplication
        {
            TenantId = tenantId,
            ApplicationId = app.Id,
            LeaveType = LeaveType.AnnualPaidLeave,
            TakeUnit = TakeUnit.Hour,
            DateFrom = new DateOnly(2026, 5, 10),
            DateTo = new DateOnly(2026, 5, 10),
            TimeFrom = new TimeOnly(9, 0),
            TimeTo = new TimeOnly(11, 0),
            TotalMinutes = 120, TotalDays = 0.26m,
            Reason = "私用",
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = approver.Id;

        var resolver = new ApprovalRouteResolver(db);
        var notifier = new ApprovalSystem.UnitTests.Notifications.CapturingNotificationDispatcher();
        var service = new WorkflowService(db, ctx, resolver, notifier);
        return new Fixture(db, ctx, tenantId, applicant.Id, approver.Id, decider.Id, timeManager.Id, service, app.Id);
    }

    private static User NewUser(Guid tenantId, string name, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "Test", DisplayName = $"{name} Test",
        Email = $"{name.ToLower()}@demo.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    [Fact]
    public async Task Approve_FirstStep_AdvancesCurrentStepAndLogsAction()
    {
        var f = CreateFixture();
        await f.Service.ApproveAsync(f.InProgressAppId, "OK");

        var app = await f.Db.Applications.FirstAsync(a => a.Id == f.InProgressAppId);
        Assert.Equal(2, app.CurrentStepOrder);
        Assert.Equal(ApplicationStatus.InProgress, app.Status);

        var log = await f.Db.ApprovalStepLogs.SingleAsync(l => l.ApplicationId == f.InProgressAppId);
        Assert.Equal(StepAction.Approved, log.Action);
        Assert.Equal(f.ApproverId, log.AssigneeUserId);
        Assert.False(log.IsProxy);
    }

    [Fact]
    public async Task Approve_ByNonAssignee_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.DeciderId; // 担当外（決裁者だが step1 は承認担当ではない）

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ApproveAsync(f.InProgressAppId, null));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Approve_OnDecisionStep_Throws_Conflict()
    {
        var f = CreateFixture(currentStep: 2);
        f.Tenant.CurrentUserId = f.DeciderId;

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ApproveAsync(f.InProgressAppId, null));
        Assert.Equal("STEP_REQUIRES_DECIDE", ex.Code);
    }

    [Fact]
    public async Task Approve_ByTimeManager_LogsAsProxy()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.TimeManagerId;

        await f.Service.ApproveAsync(f.InProgressAppId, "代行承認");

        var log = await f.Db.ApprovalStepLogs.SingleAsync(l => l.ApplicationId == f.InProgressAppId);
        Assert.True(log.IsProxy);
        Assert.Equal(f.TimeManagerId, log.AssigneeUserId);
    }

    [Fact]
    public async Task Decide_OnDecisionStep_TransitionsToDecided()
    {
        var f = CreateFixture(currentStep: 2);
        f.Tenant.CurrentUserId = f.DeciderId;

        await f.Service.DecideAsync(f.InProgressAppId, "OK");

        var app = await f.Db.Applications.FirstAsync(a => a.Id == f.InProgressAppId);
        Assert.Equal(ApplicationStatus.Decided, app.Status);
        Assert.NotNull(app.DecidedAt);
    }

    [Fact]
    public async Task Decide_OnApprovalStep_Throws_Conflict()
    {
        var f = CreateFixture(); // step 1 は Approval
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.DecideAsync(f.InProgressAppId, null));
        Assert.Equal("STEP_NOT_DECIDABLE", ex.Code);
    }

    [Fact]
    public async Task Reject_RequiresComment()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.RejectAsync(f.InProgressAppId, ""));
        Assert.Equal("COMMENT_REQUIRED", ex.Code);
    }

    [Fact]
    public async Task Reject_SoftDeletesOriginalAndCreatesNewDraftWithParentLink()
    {
        var f = CreateFixture();
        var result = await f.Service.RejectAsync(f.InProgressAppId, "理由不明確");

        var orig = await f.Db.Applications.IgnoreQueryFilters().FirstAsync(a => a.Id == f.InProgressAppId);
        Assert.Equal(ApplicationStatus.Rejected, orig.Status);
        Assert.True(orig.IsDeleted);

        var newApp = await f.Db.Applications.IgnoreQueryFilters().FirstAsync(a => a.Id == result.NewApplicationId);
        Assert.Equal(ApplicationStatus.Draft, newApp.Status);
        Assert.Equal(f.InProgressAppId, newApp.ParentApplicationId);
        Assert.Equal(string.Empty, newApp.ApplicationNumber);

        var newLeave = await f.Db.LeaveApplications.IgnoreQueryFilters()
            .FirstAsync(l => l.ApplicationId == newApp.Id);
        Assert.Equal(120, newLeave.TotalMinutes);
    }

    [Fact]
    public async Task Close_TimeManager_TransitionsToClosed()
    {
        var f = CreateFixture(status: ApplicationStatus.Decided, currentStep: 2);
        var app = await f.Db.Applications.FirstAsync();
        app.DecidedAt = DateTime.UtcNow;
        await f.Db.SaveChangesAsync();

        f.Tenant.CurrentUserId = f.TimeManagerId;
        var result = await f.Service.CloseAsync(app.Id);

        Assert.Equal("Closed", result.Status);
        var loaded = await f.Db.Applications.FirstAsync(a => a.Id == app.Id);
        Assert.Equal(ApplicationStatus.Closed, loaded.Status);
        Assert.Equal(f.TimeManagerId, loaded.ClosedByUserId);
        Assert.NotNull(loaded.ClosedAt);

        var closeLog = await f.Db.ApprovalStepLogs
            .Where(l => l.ApplicationId == app.Id && l.Action == StepAction.Closed)
            .SingleAsync();
        Assert.Equal(-1, closeLog.StepOrder);
    }

    [Fact]
    public async Task Close_NonTimeManager_Throws_Forbidden()
    {
        var f = CreateFixture(status: ApplicationStatus.Decided, currentStep: 2);
        // approver には TimeManager 権限なし
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.CloseAsync(f.InProgressAppId));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Close_OnNonDecided_Throws_Conflict()
    {
        var f = CreateFixture(); // status=InProgress
        f.Tenant.CurrentUserId = f.TimeManagerId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.CloseAsync(f.InProgressAppId));
        Assert.Equal("STATUS_NOT_CLOSABLE", ex.Code);
    }
}
