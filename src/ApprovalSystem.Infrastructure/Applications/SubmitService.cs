using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Applications;

public class SubmitService : ISubmitService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IApplicationNumberGenerator _numberGenerator;
    private readonly IApprovalRouteResolver _routeResolver;
    private readonly INotificationDispatcher _notifier;

    public SubmitService(
        ApprovalDbContext db,
        ITenantContext tenant,
        IApplicationNumberGenerator numberGenerator,
        IApprovalRouteResolver routeResolver,
        INotificationDispatcher notifier)
    {
        _db = db;
        _tenant = tenant;
        _numberGenerator = numberGenerator;
        _routeResolver = routeResolver;
        _notifier = notifier;
    }

    public async Task<string> SubmitAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");

        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound();

        if (app.ApplicantUserId != userId)
        {
            throw ApplicationServiceException.Forbidden("Only the applicant can submit this application.");
        }

        if (app.Status != ApplicationStatus.Draft)
        {
            throw ApplicationServiceException.Conflict(
                "STATUS_NOT_SUBMITTABLE",
                $"Application in status '{app.Status}' cannot be submitted.");
        }

        // ルート解決（未登録は提出不可）
        var route = await _routeResolver.ResolveAsync(tenantId, app.ApplicantUserId, ct);
        if (route is null || route.Steps.Count == 0)
        {
            throw ApplicationServiceException.Conflict(
                "ROUTE_NOT_CONFIGURED",
                "Approval route is not configured for the applicant.");
        }

        var now = DateTime.UtcNow;
        app.ApplicationNumber = await _numberGenerator.GenerateAsync(tenantId, now, ct);
        app.Status = ApplicationStatus.InProgress;
        app.CurrentStepOrder = route.Steps[0].StepOrder;
        app.SubmittedAt = now;


        await _db.SaveChangesAsync(ct);
        await _notifier.DispatchAsync(EventType.Submitted, app.Id, ct: ct);
        return app.ApplicationNumber!;
    }
}
