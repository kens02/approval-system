using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Applications;

public class ApprovalRouteResolver : IApprovalRouteResolver
{
    private readonly ApprovalDbContext _db;

    public ApprovalRouteResolver(ApprovalDbContext db)
    {
        _db = db;
    }

    public async Task<RouteWithSteps?> ResolveAsync(Guid tenantId, Guid applicantUserId, CancellationToken ct = default)
    {
        var route = await _db.ApprovalRoutes
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.ApplicantUserId == applicantUserId, ct);
        if (route is null) return null;

        var steps = await _db.ApprovalRouteSteps
            .IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && s.RouteId == route.Id)
            .OrderBy(s => s.StepOrder)
            .ToListAsync(ct);

        return new RouteWithSteps(route, steps);
    }
}
