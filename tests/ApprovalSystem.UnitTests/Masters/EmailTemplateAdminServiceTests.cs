using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.UnitTests.Masters;

public class EmailTemplateAdminServiceTests
{
    private record Fixture(
        ApprovalDbContext Db,
        TestTenantContext Tenant,
        Guid TenantId,
        Guid TimeManagerId,
        Guid ApplicantId,
        Guid RouteId,
        EmailTemplateAdminService Service);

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
        db.Tenants.Add(new Tenant { Id = tenantId, Name = "Demo", Code = "demo" });
        db.Users.AddRange(tm, ap);

        var routeId = Guid.NewGuid();
        db.ApprovalRoutes.Add(new ApprovalRoute
        {
            Id = routeId, TenantId = tenantId, Name = "RouteA", ApplicantUserId = ap.Id,
        });
        db.SaveChanges();

        ctx.CurrentTenantId = tenantId;
        ctx.CurrentUserId = tm.Id;

        return new Fixture(db, ctx, tenantId, tm.Id, ap.Id, routeId,
            new EmailTemplateAdminService(db, ctx));
    }

    private static User NewUser(Guid tenantId, string name, UserRole role) => new()
    {
        TenantId = tenantId,
        NameLast = name, NameFirst = "X", DisplayName = $"{name} X",
        Email = $"{name.ToLower()}@demo.local", PasswordHash = "x",
        Roles = role | UserRole.Applicant,
    };

    [Fact]
    public async Task Create_TenantWideAndRouteSpecific_BothPersist()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Submitted, "Tenant Subj", "Tenant Body", false));
        await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            f.RouteId, EventType.Submitted, "Route Subj", "Route Body", false));

        var list = await f.Service.ListAsync(routeId: null, eventType: null);
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public async Task Create_DuplicateTenantWide_Throws_Conflict()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Submitted, "Subj", "Body", false));
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateEmailTemplateRequest(
                null, EventType.Submitted, "Subj2", "Body2", false)));
        Assert.Equal("TEMPLATE_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Create_DuplicateRouteSpecific_Throws_Conflict()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            f.RouteId, EventType.Submitted, "S", "B", false));
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateEmailTemplateRequest(
                f.RouteId, EventType.Submitted, "S", "B", false)));
        Assert.Equal("TEMPLATE_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Create_UnknownRouteId_Throws_Validation()
    {
        var f = CreateFixture();
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateEmailTemplateRequest(
                Guid.NewGuid(), EventType.Submitted, "S", "B", false)));
        Assert.Equal("INVALID_ROUTE", ex.Code);
    }

    [Fact]
    public async Task Update_ChangingRouteOrEvent_DetectsDuplicate()
    {
        var f = CreateFixture();
        await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Submitted, "S", "B", false));
        var idForUpdate = await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Decided, "S2", "B2", false));

        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.UpdateAsync(idForUpdate, new UpdateEmailTemplateRequest(
                null, EventType.Submitted, "S2", "B2", false)));
        Assert.Equal("TEMPLATE_DUPLICATE", ex.Code);
    }

    [Fact]
    public async Task Update_PersistsChanges()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Submitted, "Old", "OldBody", false));

        await f.Service.UpdateAsync(id, new UpdateEmailTemplateRequest(
            null, EventType.Submitted, "New", "NewBody", true));

        var detail = await f.Service.GetAsync(id);
        Assert.Equal("New", detail.SubjectTemplate);
        Assert.True(detail.IsHtml);
    }

    [Fact]
    public async Task Delete_RemovesTemplate()
    {
        var f = CreateFixture();
        var id = await f.Service.CreateAsync(new CreateEmailTemplateRequest(
            null, EventType.Submitted, "S", "B", false));
        await f.Service.DeleteAsync(id);
        Assert.False(await f.Db.EmailTemplates.AnyAsync(t => t.Id == id));
    }

    [Fact]
    public async Task Validate_RejectsEmptySubjectAndBody()
    {
        var f = CreateFixture();
        var ex1 = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateEmailTemplateRequest(
                null, EventType.Submitted, "  ", "B", false)));
        Assert.Equal("INVALID_SUBJECT", ex1.Code);

        var ex2 = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.CreateAsync(new CreateEmailTemplateRequest(
                null, EventType.Submitted, "S", " ", false)));
        Assert.Equal("INVALID_BODY", ex2.Code);
    }

    [Fact]
    public async Task NonAdmin_AccessThrows_Forbidden()
    {
        var f = CreateFixture();
        f.Tenant.CurrentUserId = f.ApplicantId;
        var ex = await Assert.ThrowsAsync<ApplicationServiceException>(() =>
            f.Service.ListAsync(null, null));
        Assert.Equal(ApplicationErrorKind.Forbidden, ex.Kind);
    }
}
