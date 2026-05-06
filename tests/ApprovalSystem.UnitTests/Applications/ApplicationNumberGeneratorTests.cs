using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Applications;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.UnitTests.Applications;

public class ApplicationNumberGeneratorTests
{
    private static ApprovalDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new ApprovalDbContext(options, new TestTenantContext());
    }

    [Fact]
    public async Task GeneratesSequentialNumbers_WithinSameMonth()
    {
        var ctx = NewContext();
        var tenant = Guid.NewGuid();
        var gen = new ApplicationNumberGenerator(ctx);
        var t = new DateTime(2026, 5, 1);

        var n1 = await gen.GenerateAsync(tenant, t);
        ctx.Applications.Add(new AppEntity
        {
            TenantId = tenant, ApplicantUserId = Guid.NewGuid(),
            ApplicationNumber = n1, Status = ApplicationStatus.InProgress,
        });
        await ctx.SaveChangesAsync();

        var n2 = await gen.GenerateAsync(tenant, t);

        Assert.Equal("2026-05-0001", n1);
        Assert.Equal("2026-05-0002", n2);
    }

    [Fact]
    public async Task ResetsNumberAcrossMonths()
    {
        var ctx = NewContext();
        var tenant = Guid.NewGuid();
        var gen = new ApplicationNumberGenerator(ctx);

        var nMay = await gen.GenerateAsync(tenant, new DateTime(2026, 5, 1));
        ctx.Applications.Add(new AppEntity
        {
            TenantId = tenant, ApplicantUserId = Guid.NewGuid(),
            ApplicationNumber = nMay, Status = ApplicationStatus.InProgress,
        });
        await ctx.SaveChangesAsync();

        var nJun = await gen.GenerateAsync(tenant, new DateTime(2026, 6, 5));
        Assert.Equal("2026-05-0001", nMay);
        Assert.Equal("2026-06-0001", nJun);
    }

    [Fact]
    public async Task TenantsHaveIndependentSequences()
    {
        var ctx = NewContext();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var gen = new ApplicationNumberGenerator(ctx);
        var t = new DateTime(2026, 5, 1);

        var nA = await gen.GenerateAsync(tenantA, t);
        ctx.Applications.Add(new AppEntity
        {
            TenantId = tenantA, ApplicantUserId = Guid.NewGuid(),
            ApplicationNumber = nA, Status = ApplicationStatus.InProgress,
        });
        await ctx.SaveChangesAsync();

        var nB = await gen.GenerateAsync(tenantB, t);
        Assert.Equal("2026-05-0001", nA);
        Assert.Equal("2026-05-0001", nB);
    }
}
