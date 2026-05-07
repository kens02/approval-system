using System.Threading.Channels;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Notifications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Notifications;

public class EmailNotificationDispatcherTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid ApplicantId,
        Guid ApproverId,
        Guid DeciderId,
        Guid TimeManagerId,
        Guid AppId,
        TestQueue Queue,
        EmailNotificationDispatcher Dispatcher);

    private static Fixture Create()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var ap = NewUser(tenantId, "山田 太郎", "yamada@x.local", UserRole.Applicant);
        var approver = NewUser(tenantId, "鈴木", "suzuki@x.local", UserRole.Approver);
        var decider = NewUser(tenantId, "佐藤", "sato@x.local", UserRole.Decider);
        var tm = NewUser(tenantId, "田中", "tanaka@x.local", UserRole.TimeManager);

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(ap, approver, decider, tm);

        var routeId = Guid.NewGuid();
        db.ApprovalRoutes.Add(new ApprovalRoute
        {
            Id = routeId, TenantId = tenantId, Name = "R", ApplicantUserId = ap.Id,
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
            TenantId = tenantId, ApplicantUserId = ap.Id,
            ApplicationNumber = "2026-05-0001",
            Status = ApplicationStatus.InProgress,
            CurrentStepOrder = 1,
            SubmittedAt = DateTime.UtcNow,
        };
        db.Applications.Add(app);
        db.LeaveApplications.Add(new LeaveApplication
        {
            TenantId = tenantId, ApplicationId = app.Id,
            LeaveType = LeaveType.AnnualPaidLeave, TakeUnit = TakeUnit.Day,
            DateFrom = new DateOnly(2026, 5, 10), DateTo = new DateOnly(2026, 5, 10),
            TotalMinutes = 465, TotalDays = 1m,
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = ap.Id;

        var queue = new TestQueue();
        var renderer = new EmailRenderer(db, new ScribanTemplateRenderer());
        var dispatcher = new EmailNotificationDispatcher(
            db, queue, renderer,
            NullLogger<EmailNotificationDispatcher>.Instance);

        return new Fixture(db, ctx, tenantId, ap.Id, approver.Id, decider.Id, tm.Id, app.Id, queue, dispatcher);
    }

    private static User NewUser(Guid tenantId, string display, string email, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = display.Split(' ')[0], NameFirst = display.Split(' ').Length > 1 ? display.Split(' ')[1] : "X",
        DisplayName = display, Email = email, PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    [Fact]
    public async Task Submitted_TargetsStep1Assignee()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Submitted, f.AppId);
        Assert.Single(f.Queue.Messages);
        Assert.Equal("suzuki@x.local", f.Queue.Messages[0].ToEmail);
        Assert.Contains("申請が提出されました", f.Queue.Messages[0].Body);
    }

    [Fact]
    public async Task StepApproved_TargetsCurrentStepAssignee()
    {
        var f = Create();
        // step を 2 に進めた状態で発火
        var app = await f.Db.Applications.FirstAsync(a => a.Id == f.AppId);
        app.CurrentStepOrder = 2;
        await f.Db.SaveChangesAsync();

        await f.Dispatcher.DispatchAsync(EventType.StepApproved, f.AppId);
        Assert.Single(f.Queue.Messages);
        Assert.Equal("sato@x.local", f.Queue.Messages[0].ToEmail);
    }

    [Fact]
    public async Task Rejected_TargetsApplicant_AndIncludesComment()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Rejected, f.AppId, "理由が不明");
        Assert.Single(f.Queue.Messages);
        Assert.Equal("yamada@x.local", f.Queue.Messages[0].ToEmail);
        Assert.Contains("理由が不明", f.Queue.Messages[0].Body);
    }

    [Fact]
    public async Task Decided_TargetsApplicantAndAllTimeManagers()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Decided, f.AppId);
        var emails = f.Queue.Messages.Select(m => m.ToEmail).OrderBy(e => e).ToList();
        Assert.Contains("yamada@x.local", emails);
        Assert.Contains("tanaka@x.local", emails);
    }

    [Fact]
    public async Task Closed_TargetsApplicantOnly()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Closed, f.AppId);
        Assert.Single(f.Queue.Messages);
        Assert.Equal("yamada@x.local", f.Queue.Messages[0].ToEmail);
    }

    [Fact]
    public async Task UsesRouteSpecificTemplate_OverTenantWide()
    {
        var f = Create();

        // route 取得
        var route = await f.Db.ApprovalRoutes.FirstAsync();
        f.Db.EmailTemplates.Add(new EmailTemplate
        {
            TenantId = f.TenantId, RouteId = null,
            EventType = EventType.Submitted,
            SubjectTemplate = "TENANT_SUBJ",
            BodyTemplate = "TENANT_BODY",
            IsHtml = false,
        });
        f.Db.EmailTemplates.Add(new EmailTemplate
        {
            TenantId = f.TenantId, RouteId = route.Id,
            EventType = EventType.Submitted,
            SubjectTemplate = "ROUTE_SUBJ",
            BodyTemplate = "ROUTE_BODY",
            IsHtml = false,
        });
        await f.Db.SaveChangesAsync();

        await f.Dispatcher.DispatchAsync(EventType.Submitted, f.AppId);
        Assert.Equal("ROUTE_SUBJ", f.Queue.Messages[0].Subject);
        Assert.Equal("ROUTE_BODY", f.Queue.Messages[0].Body);
    }

    [Fact]
    public async Task FallsBackToBuiltInTemplate_WhenNoneStored()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Submitted, f.AppId);
        Assert.NotEmpty(f.Queue.Messages);
        Assert.Contains("【承認依頼】", f.Queue.Messages[0].Subject);
    }

    [Fact]
    public async Task NonExistentApp_DoesNotThrow_AndDoesNotEnqueue()
    {
        var f = Create();
        await f.Dispatcher.DispatchAsync(EventType.Submitted, Guid.NewGuid());
        Assert.Empty(f.Queue.Messages);
    }

    private class TestQueue : IEmailQueue
    {
        public List<EmailMessage> Messages { get; } = new();
        public ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct = default)
        {
            Messages.Add(message);
            return ValueTask.CompletedTask;
        }
        public async IAsyncEnumerable<EmailMessage> ReadAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            foreach (var m in Messages) yield return m;
            await Task.CompletedTask;
        }
    }
}
