using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Masters;

public class ApprovalRouteAdminService : IApprovalRouteAdminService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;

    public ApprovalRouteAdminService(ApprovalDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<RouteListItem>> ListAsync(Guid? applicantUserId, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);

        var routes = await _db.ApprovalRoutes.Where(r => r.TenantId == tenantId)
            .Where(r => !applicantUserId.HasValue || r.ApplicantUserId == applicantUserId.Value)
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        var applicantIds = routes.Select(r => r.ApplicantUserId).Distinct().ToList();
        var applicants = await _db.Users.IgnoreQueryFilters()
            .Where(u => applicantIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var routeIds = routes.Select(r => r.Id).ToList();
        var stepCounts = await _db.ApprovalRouteSteps
            .Where(s => routeIds.Contains(s.RouteId))
            .GroupBy(s => s.RouteId)
            .Select(g => new { RouteId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RouteId, x => x.Count, ct);

        return routes.Select(r => new RouteListItem(
            r.Id,
            r.Name,
            r.ApplicantUserId,
            applicants.TryGetValue(r.ApplicantUserId, out var u) ? u.DisplayName : "(unknown)",
            stepCounts.TryGetValue(r.Id, out var c) ? c : 0)).ToList();
    }

    public async Task<RouteDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var route = await _db.ApprovalRoutes.FirstOrDefaultAsync(r => r.Id == id && r.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Route not found.");

        var steps = await _db.ApprovalRouteSteps
            .Where(s => s.RouteId == id)
            .OrderBy(s => s.StepOrder)
            .ToListAsync(ct);

        var assigneeIds = steps.Select(s => s.AssigneeUserId).Distinct().ToList();
        assigneeIds.Add(route.ApplicantUserId);
        var users = await _db.Users.IgnoreQueryFilters()
            .Where(u => assigneeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var stepDtos = steps.Select(s => new RouteStepDto(
            s.StepOrder, s.StepType, s.AssigneeUserId,
            users.TryGetValue(s.AssigneeUserId, out var u) ? u.DisplayName : null)).ToList();

        var applicantName = users.TryGetValue(route.ApplicantUserId, out var ap) ? ap.DisplayName : "(unknown)";
        return new RouteDetail(route.Id, route.Name, route.ApplicantUserId, applicantName, stepDtos);
    }

    public async Task<Guid> CreateAsync(CreateRouteRequest request, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        ValidateRouteInput(request.Name, request.ApplicantUserId, request.Steps);

        await EnsureApplicantValidAsync(tenantId, request.ApplicantUserId, ct);
        await EnsureAssigneesValidAsync(tenantId, request.Steps, ct);

        if (await _db.ApprovalRoutes.AnyAsync(
                r => r.TenantId == tenantId && r.ApplicantUserId == request.ApplicantUserId, ct))
        {
            throw ApplicationServiceException.Conflict(
                "ROUTE_DUPLICATE",
                "Approval route already exists for this applicant.");
        }

        var route = new ApprovalRoute
        {
            TenantId = tenantId,
            Name = request.Name,
            ApplicantUserId = request.ApplicantUserId,
        };
        _db.ApprovalRoutes.Add(route);

        foreach (var step in request.Steps.OrderBy(s => s.StepOrder))
        {
            _db.ApprovalRouteSteps.Add(new ApprovalRouteStep
            {
                TenantId = tenantId,
                RouteId = route.Id,
                StepOrder = step.StepOrder,
                StepType = step.StepType,
                AssigneeUserId = step.AssigneeUserId,
            });
        }

        await _db.SaveChangesAsync(ct);
        return route.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateRouteRequest request, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        ValidateRouteInput(request.Name, request.ApplicantUserId, request.Steps);

        var route = await _db.ApprovalRoutes.FirstOrDefaultAsync(r => r.Id == id && r.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Route not found.");

        await EnsureApplicantValidAsync(tenantId, request.ApplicantUserId, ct);
        await EnsureAssigneesValidAsync(tenantId, request.Steps, ct);

        if (route.ApplicantUserId != request.ApplicantUserId)
        {
            var dup = await _db.ApprovalRoutes.AnyAsync(
                r => r.TenantId == tenantId && r.ApplicantUserId == request.ApplicantUserId && r.Id != id, ct);
            if (dup)
            {
                throw ApplicationServiceException.Conflict(
                    "ROUTE_DUPLICATE",
                    "Approval route already exists for this applicant.");
            }
        }

        route.Name = request.Name;
        route.ApplicantUserId = request.ApplicantUserId;

        var existingSteps = await _db.ApprovalRouteSteps
            .Where(s => s.RouteId == id).ToListAsync(ct);
        _db.ApprovalRouteSteps.RemoveRange(existingSteps);

        foreach (var step in request.Steps.OrderBy(s => s.StepOrder))
        {
            _db.ApprovalRouteSteps.Add(new ApprovalRouteStep
            {
                TenantId = tenantId,
                RouteId = route.Id,
                StepOrder = step.StepOrder,
                StepType = step.StepType,
                AssigneeUserId = step.AssigneeUserId,
            });
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var route = await _db.ApprovalRoutes.FirstOrDefaultAsync(r => r.Id == id && r.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Route not found.");

        // 当該申請者が in_progress 申請を持っている場合は削除を拒否
        var hasInProgress = await _db.Applications
            .Where(a => a.ApplicantUserId == route.ApplicantUserId)
            .AnyAsync(a => a.Status == ApplicationStatus.InProgress, ct);
        if (hasInProgress)
        {
            throw ApplicationServiceException.Conflict(
                "ROUTE_IN_USE",
                "Cannot delete route while the applicant has in-progress applications.");
        }

        var steps = await _db.ApprovalRouteSteps.Where(s => s.RouteId == id).ToListAsync(ct);
        _db.ApprovalRouteSteps.RemoveRange(steps);
        _db.ApprovalRoutes.Remove(route);
        await _db.SaveChangesAsync(ct);
    }

    private static void ValidateRouteInput(string name, Guid applicantUserId, IReadOnlyList<RouteStepInput> steps)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw ApplicationServiceException.Validation("ROUTE_NAME_REQUIRED", "Route name is required.");
        if (applicantUserId == Guid.Empty)
            throw ApplicationServiceException.Validation("APPLICANT_REQUIRED", "Applicant is required.");
        if (steps is null || steps.Count == 0)
            throw ApplicationServiceException.Validation("STEPS_REQUIRED", "At least one step is required.");

        var ordered = steps.OrderBy(s => s.StepOrder).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].StepOrder != i + 1)
            {
                throw ApplicationServiceException.Validation(
                    "STEPS_NOT_SEQUENTIAL", "Step orders must be sequential starting from 1.");
            }
        }
        if (!steps.Any(s => s.StepType == StepType.Decision))
        {
            throw ApplicationServiceException.Validation(
                "DECISION_STEP_REQUIRED", "Route must contain at least one decision step.");
        }
    }

    private async Task EnsureApplicantValidAsync(Guid tenantId, Guid applicantUserId, CancellationToken ct)
    {
        await AdminAuthorization.EnsureUserBelongsToTenantAsync(
            _db, tenantId, applicantUserId,
            "INVALID_APPLICANT", "Applicant must be an active user in this tenant.", ct);
    }

    private async Task EnsureAssigneesValidAsync(Guid tenantId, IReadOnlyList<RouteStepInput> steps, CancellationToken ct)
    {
        var ids = steps.Select(s => s.AssigneeUserId).Distinct().ToList();
        var validIds = await _db.Users
            .Where(u => u.TenantId == tenantId && u.IsActive && ids.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (validIds.Count != ids.Count)
        {
            throw ApplicationServiceException.Validation(
                "INVALID_ASSIGNEE",
                "All step assignees must be active users in this tenant.");
        }
    }
}
