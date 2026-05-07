using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Applications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Applications;

public class SubmitServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid ApplicantId,
        SubmitService Service);

    private static Fixture CreateFixture(bool withRoute = true)
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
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
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.Add(applicant);

        if (withRoute)
        {
            var routeId = Guid.NewGuid();
            db.ApprovalRoutes.Add(new ApprovalRoute
            {
                Id = routeId, TenantId = tenantId, Name = "Standard", ApplicantUserId = applicant.Id,
            });
            db.ApprovalRouteSteps.Add(new ApprovalRouteStep
            {
                TenantId = tenantId, RouteId = routeId, StepOrder = 1,
                StepType = StepType.Approval, AssigneeUserId = applicant.Id,
            });
        }
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = applicant.Id;

        var numberGen = new ApplicationNumberGenerator(db);
        var routeResolver = new ApprovalRouteResolver(db);
        var notifier = new ApprovalSystem.UnitTests.Notifications.CapturingNotificationDispatcher();
        var service = new SubmitService(db, ctx, numberGen, routeResolver, notifier);
        return new Fixture(db, ctx, tenantId, applicant.Id, service);
    }

    private static AppEntity AddDraft(Fixture f)
    {
        var app = new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = f.ApplicantId,
            Status = ApplicationStatus.Draft, ApplicationNumber = string.Empty,
        };
        f.Db.Applications.Add(app);
        f.Db.SaveChanges();
        return app;
    }

    [Fact]
    public async Task Submit_AssignsApplicationNumberAndTransitionsToInProgress()
    {
        var f = CreateFixture();
        var app = AddDraft(f);

        var number = await f.Service.SubmitAsync(app.Id);

        Assert.Matches(@"^\d{4}-\d{2}-\d{4}$", number);
        var saved = await f.Db.Applications.FirstAsync(a => a.Id == app.Id);
        Assert.Equal(ApplicationStatus.InProgress, saved.Status);
        Assert.NotNull(saved.SubmittedAt);
        Assert.Equal(1, saved.CurrentStepOrder);
    }

    [Fact]
    public async Task Submit_OnNonDraft_Throws_Conflict()
    {
        var f = CreateFixture();
        var app = AddDraft(f);
        app.Status = ApplicationStatus.InProgress;
        await f.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() => f.Service.SubmitAsync(app.Id));
        Assert.Equal(ApplicationErrorKind.Conflict, ex.Kind);
    }

    [Fact]
    public async Task Submit_NotByOwner_Throws_Forbidden()
    {
        var f = CreateFixture();
        var app = AddDraft(f);
        f.Tenant.CurrentUserId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() => f.Service.SubmitAsync(app.Id));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }

    [Fact]
    public async Task Submit_WithoutRoute_Throws_Conflict()
    {
        var f = CreateFixture(withRoute: false);
        var app = AddDraft(f);

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() => f.Service.SubmitAsync(app.Id));
        Assert.Equal(ApplicationErrorKind.Conflict, ex.Kind);
        Assert.Equal("ROUTE_NOT_CONFIGURED", ex.Code);
    }
}
