using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Application.Notifications.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Notifications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Notifications;

public class EmailLogServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid ApplicantId,
        Guid AppId,
        TestQueue Queue,
        EmailLogService Service);

    private static Fixture CreateFixture()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var tm = NewUser(tenantId, "TM", "tm@x.local", UserRole.TimeManager);
        var ap = NewUser(tenantId, "AP", "ap@x.local", UserRole.Applicant);
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, ap);

        var app = new AppEntity
        {
            TenantId = tenantId, ApplicantUserId = ap.Id,
            ApplicationNumber = "2026-05-0001",
            Status = ApplicationStatus.Decided,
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
        ctx.CurrentUserId = tm.Id;

        var queue = new TestQueue();
        var renderer = new EmailRenderer(db, new ScribanTemplateRenderer());
        var service = new EmailLogService(db, ctx, renderer, queue);

        return new Fixture(db, ctx, tenantId, tm.Id, ap.Id, app.Id, queue, service);
    }

    private static User NewUser(Guid tenantId, string name, string email, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "X", DisplayName = $"{name} X",
        Email = email, PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    private static EmailLog NewLog(Guid tenantId, Guid? appId, EventType ev, EmailSendStatus status,
        DateTime? sentAt = null) => new()
    {
        TenantId = tenantId,
        ApplicationId = appId,
        EventType = ev,
        ToEmail = "x@x.local",
        Subject = "S",
        SentAt = sentAt ?? DateTime.UtcNow,
        Status = status,
    };

    [Fact]
    public async Task List_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ListAsync(new EmailLogQuery()));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task List_FiltersByStatus()
    {
        var f = CreateFixture();
        f.Db.EmailLogs.Add(NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Success));
        f.Db.EmailLogs.Add(NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Failed));
        await f.Db.SaveChangesAsync();

        var failed = await f.Service.ListAsync(new EmailLogQuery(Status: EmailSendStatus.Failed));
        Assert.Equal(1, failed.TotalCount);
        Assert.Equal(EmailSendStatus.Failed, failed.Items[0].Status);
    }

    [Fact]
    public async Task List_FiltersByDateRange()
    {
        var f = CreateFixture();
        f.Db.EmailLogs.Add(NewLog(f.TenantId, f.AppId, EventType.Submitted,
            EmailSendStatus.Success, new DateTime(2026, 5, 1, 12, 0, 0)));
        f.Db.EmailLogs.Add(NewLog(f.TenantId, f.AppId, EventType.Submitted,
            EmailSendStatus.Success, new DateTime(2026, 5, 10, 12, 0, 0)));
        await f.Db.SaveChangesAsync();

        var result = await f.Service.ListAsync(new EmailLogQuery(
            DateFrom: new DateTime(2026, 5, 5),
            DateTo: new DateTime(2026, 5, 15)));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_IncludesApplicationNumber()
    {
        var f = CreateFixture();
        f.Db.EmailLogs.Add(NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Success));
        await f.Db.SaveChangesAsync();

        var result = await f.Service.ListAsync(new EmailLogQuery());
        Assert.Equal("2026-05-0001", result.Items[0].ApplicationNumber);
    }

    [Fact]
    public async Task Get_NotFound_Throws()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.GetAsync(Guid.NewGuid()));
        Assert.Equal(ApplicationErrorKind.NotFound, ex.Kind);
    }

    [Fact]
    public async Task Get_ReturnsErrorMessage_ForFailed()
    {
        var f = CreateFixture();
        var log = NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Failed);
        log.ErrorMessage = "smtp connection refused";
        f.Db.EmailLogs.Add(log);
        await f.Db.SaveChangesAsync();

        var detail = await f.Service.GetAsync(log.Id);
        Assert.Equal("smtp connection refused", detail.ErrorMessage);
    }

    [Fact]
    public async Task Resend_EnqueuesNewMessage_WithSameRecipient()
    {
        var f = CreateFixture();
        var log = NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Failed);
        log.ToEmail = "specific@x.local";
        f.Db.EmailLogs.Add(log);
        await f.Db.SaveChangesAsync();

        await f.Service.ResendAsync(log.Id);

        Assert.Single(f.Queue.Messages);
        Assert.Equal("specific@x.local", f.Queue.Messages[0].ToEmail);
        Assert.Equal(EventType.Submitted, f.Queue.Messages[0].EventType);
    }

    [Fact]
    public async Task Resend_AsApplicant_Throws_Forbidden()
    {
        var f = CreateFixture();
        var log = NewLog(f.TenantId, f.AppId, EventType.Submitted, EmailSendStatus.Failed);
        f.Db.EmailLogs.Add(log);
        await f.Db.SaveChangesAsync();

        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ResendAsync(log.Id));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Resend_NotFound_Throws()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.ResendAsync(Guid.NewGuid()));
        Assert.Equal(ApplicationErrorKind.NotFound, ex.Kind);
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
