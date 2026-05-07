using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Masters;

public class ApprovalRouteAdminServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid ApplicantId,
        Guid ApplicantTwoId,
        Guid ApproverId,
        Guid DeciderId,
        ApprovalRouteAdminService Service);

    private static Fixture CreateFixture()
    {
        var ctx = new TestTenantContext();
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new ApprovalDbContext(options, ctx);

        var tenantId = Guid.NewGuid();
        var tm = NewUser(tenantId, "TM", UserRole.TimeManager);
        var ap = NewUser(tenantId, "AP", UserRole.Applicant);
        var ap2 = NewUser(tenantId, "AP2", UserRole.Applicant);
        var approver = NewUser(tenantId, "AV", UserRole.Approver);
        var decider = NewUser(tenantId, "DC", UserRole.Decider);

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, ap, ap2, approver, decider);
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;

        return new Fixture(db, ctx, tenantId, tm.Id, ap.Id, ap2.Id, approver.Id, decider.Id,
            new ApprovalRouteAdminService(db, ctx));
    }

    private static User NewUser(Guid tenantId, string name, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "X", DisplayName = $"{name} X",
        Email = $"{name.ToLower()}@demo.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    [Fact]
    public async Task Create_PersistsRouteAndSteps()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateRouteRequest(
            "山田 ルート", f.ApplicantId,
            new[]
            {
                new RouteStepInput(1, StepType.Approval, f.ApproverId),
                new RouteStepInput(2, StepType.Decision, f.DeciderId),
            }));

        var route = await f.Db.ApprovalRoutes.FirstAsync(r => r.Id == id);
        var steps = await f.Db.ApprovalRouteSteps.Where(s => s.RouteId == id).OrderBy(s => s.StepOrder).ToListAsync();

        Assert.Equal(f.ApplicantId, route.ApplicantUserId);
        Assert.Equal(2, steps.Count);
        Assert.Equal(StepType.Decision, steps[1].StepType);
    }

    [Fact]
    public async Task Create_DuplicateApplicant_Throws_Conflict()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateRouteRequest(
            "Route1", f.ApplicantId,
            new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) }));

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateRouteRequest(
                "Route2", f.ApplicantId,
                new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) })));
        Assert.Equal("ROUTE_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Create_NonSequentialSteps_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateRouteRequest(
                "R", f.ApplicantId,
                new[]
                {
                    new RouteStepInput(1, StepType.Approval, f.ApproverId),
                    new RouteStepInput(3, StepType.Decision, f.DeciderId),
                })));
        Assert.Equal("STEPS_NOT_SEQUENTIAL", ex.Code);
    }

    [Fact]
    public async Task Create_WithoutDecisionStep_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateRouteRequest(
                "R", f.ApplicantId,
                new[] { new RouteStepInput(1, StepType.Approval, f.ApproverId) })));
        Assert.Equal("DECISION_STEP_REQUIRED", ex.Code);
    }

    [Fact]
    public async Task Create_AssigneeNotInTenant_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateRouteRequest(
                "R", f.ApplicantId,
                new[] { new RouteStepInput(1, StepType.Decision, Guid.NewGuid()) })));
        Assert.Equal("INVALID_ASSIGNEE", ex.Code);
    }

    [Fact]
    public async Task Update_ReplacesStepsCompletely()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateRouteRequest(
            "R", f.ApplicantId,
            new[]
            {
                new RouteStepInput(1, StepType.Approval, f.ApproverId),
                new RouteStepInput(2, StepType.Decision, f.DeciderId),
            }));

        await f.Service.UpdateAsync(id, new UpdateRouteRequest(
            "R改", f.ApplicantId,
            new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) }));

        var steps = await f.Db.ApprovalRouteSteps.Where(s => s.RouteId == id).ToListAsync();
        Assert.Single(steps);
        Assert.Equal(StepType.Decision, steps[0].StepType);
        var route = await f.Db.ApprovalRoutes.FirstAsync(r => r.Id == id);
        Assert.Equal("R改", route.Name);
    }

    [Fact]
    public async Task Delete_WithoutInProgress_Succeeds()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateRouteRequest(
            "R", f.ApplicantId,
            new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) }));

        await f.Service.DeleteAsync(id);

        Assert.False(await f.Db.ApprovalRoutes.AnyAsync(r => r.Id == id));
        Assert.False(await f.Db.ApprovalRouteSteps.AnyAsync(s => s.RouteId == id));
    }

    [Fact]
    public async Task Delete_WithInProgressApplication_Throws_Conflict()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateRouteRequest(
            "R", f.ApplicantId,
            new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) }));

        f.Db.Applications.Add(new AppEntity
        {
            TenantId = f.TenantId, ApplicantUserId = f.ApplicantId,
            ApplicationNumber = "2026-05-0001",
            Status = ApplicationStatus.InProgress, CurrentStepOrder = 1,
            SubmittedAt = DateTime.UtcNow,
        });
        await f.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.DeleteAsync(id));
        Assert.Equal("ROUTE_IN_USE", ex.Code);
    }

    [Fact]
    public async Task List_ReturnsItemsWithStepCount()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateRouteRequest(
            "R1", f.ApplicantId,
            new[]
            {
                new RouteStepInput(1, StepType.Approval, f.ApproverId),
                new RouteStepInput(2, StepType.Decision, f.DeciderId),
            }));
        await f.Service.CreateAsync(new CreateRouteRequest(
            "R2", f.ApplicantTwoId,
            new[] { new RouteStepInput(1, StepType.Decision, f.DeciderId) }));

        var items = await f.Service.ListAsync(applicantUserId: null);
        Assert.Equal(2, items.Count);
        Assert.Contains(items, i => i.Name == "R1" && i.StepCount == 2);
        Assert.Contains(items, i => i.Name == "R2" && i.StepCount == 1);
    }

    [Fact]
    public async Task NonAdmin_AccessThrows_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(
            () => f.Service.ListAsync(null));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }
}
