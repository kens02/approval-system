using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Application.Applications.Validation;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.Infrastructure.Applications;

public class ApplicationService : IApplicationService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IApprovalRouteResolver _routeResolver;
    private readonly INotificationDispatcher _notifier;

    public ApplicationService(
        ApprovalDbContext db,
        ITenantContext tenant,
        IApprovalRouteResolver routeResolver,
        INotificationDispatcher notifier)
    {
        _db = db;
        _tenant = tenant;
        _routeResolver = routeResolver;
        _notifier = notifier;
    }

    public async Task<Guid> CreateLeaveAsync(CreateLeaveApplicationRequest request, CancellationToken ct = default)
    {
        var (tenantId, userId) = RequireTenantUser();
        var workMin = await GetWorkMinutesPerDayAsync(tenantId, ct);
        var (totalMinutes, totalDays) = LeaveValidator.ValidateAndCalculate(
            request.TakeUnit, request.DateFrom, request.DateTo,
            request.TimeFrom, request.TimeTo, workMin);

        var app = new AppEntity
        {
            TenantId = tenantId,
            ApplicantUserId = userId,
            ApplicationType = ApplicationType.LeaveAnnualPaid,
            Status = ApplicationStatus.Draft,
            CurrentStepOrder = 0,
            ApplicationNumber = null,
        };

        var leave = new LeaveApplication
        {
            TenantId = tenantId,
            ApplicationId = app.Id,
            LeaveType = request.LeaveType,
            TakeUnit = request.TakeUnit,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            TimeFrom = request.TimeFrom,
            TimeTo = request.TimeTo,
            TotalMinutes = totalMinutes,
            TotalDays = totalDays,
            Reason = request.Reason,
            Remarks = request.Remarks,
        };

        _db.Applications.Add(app);
        _db.LeaveApplications.Add(leave);
        await _db.SaveChangesAsync(ct);
        return app.Id;
    }

    public async Task UpdateLeaveAsync(Guid id, UpdateLeaveApplicationRequest request, CancellationToken ct = default)
    {
        var (tenantId, userId) = RequireTenantUser();
        var app = await LoadOwnedApplicationAsync(id, ct);

        // draft 以外は更新不可（C2 で TimeManager / SystemAdmin の上書きを別途許可する）
        if (app.Status != ApplicationStatus.Draft)
        {
            throw ApplicationServiceException.Conflict(
                "STATUS_NOT_EDITABLE",
                $"Application in status '{app.Status}' cannot be edited.");
        }

        // 申請者本人のみ更新可
        if (app.ApplicantUserId != userId)
        {
            throw ApplicationServiceException.Forbidden("Only the applicant can edit this draft.");
        }

        var leave = await _db.LeaveApplications.FirstOrDefaultAsync(l => l.ApplicationId == app.Id, ct)
            ?? throw ApplicationServiceException.NotFound("Leave detail not found.");

        var workMin = await GetWorkMinutesPerDayAsync(tenantId, ct);
        var (totalMinutes, totalDays) = LeaveValidator.ValidateAndCalculate(
            request.TakeUnit, request.DateFrom, request.DateTo,
            request.TimeFrom, request.TimeTo, workMin);

        leave.LeaveType = request.LeaveType;
        leave.TakeUnit = request.TakeUnit;
        leave.DateFrom = request.DateFrom;
        leave.DateTo = request.DateTo;
        leave.TimeFrom = request.TimeFrom;
        leave.TimeTo = request.TimeTo;
        leave.TotalMinutes = totalMinutes;
        leave.TotalDays = totalDays;
        leave.Reason = request.Reason;
        leave.Remarks = request.Remarks;

        await _db.SaveChangesAsync(ct);
    }

    public async Task CancelAsync(Guid id, CancellationToken ct = default)
    {
        var (_, userId) = RequireTenantUser();
        var app = await LoadOwnedApplicationAsync(id, ct);

        if (app.ApplicantUserId != userId)
        {
            throw ApplicationServiceException.Forbidden("Only the applicant can cancel this application.");
        }

        if (app.Status is ApplicationStatus.Decided or ApplicationStatus.Closed
            or ApplicationStatus.Rejected or ApplicationStatus.Cancelled)
        {
            throw ApplicationServiceException.Conflict(
                "STATUS_NOT_CANCELLABLE",
                $"Application in status '{app.Status}' cannot be cancelled.");
        }

        var wasInProgress = app.Status == ApplicationStatus.InProgress;
        app.Status = ApplicationStatus.Cancelled;
        app.IsDeleted = true;
        await _db.SaveChangesAsync(ct);

        // draft の取消は通知不要。in_progress 中の取消のみ通知（関与済み + TimeManager）
        if (wasInProgress)
        {
            await _notifier.DispatchAsync(EventType.Cancelled, app.Id, ct: ct);
        }
    }

    public async Task<ApplicationDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        var (tenantId, _) = RequireTenantUser();
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound();

        var leave = await _db.LeaveApplications.FirstOrDefaultAsync(l => l.ApplicationId == id, ct);
        var applicant = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct)
            ?? throw ApplicationServiceException.NotFound("Applicant user not found.");

        var route = await _routeResolver.ResolveAsync(tenantId, app.ApplicantUserId, ct);
        var routeSteps = route?.Steps ?? Array.Empty<ApprovalRouteStep>();

        var assigneeIds = routeSteps.Select(s => s.AssigneeUserId).Distinct().ToList();
        var assignees = await _db.Users.IgnoreQueryFilters()
            .Where(u => assigneeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var stepLogs = await _db.ApprovalStepLogs
            .Where(l => l.ApplicationId == id)
            .OrderBy(l => l.ActionAt)
            .ToListAsync(ct);

        var routeView = routeSteps.Select(s =>
        {
            var assignee = assignees.TryGetValue(s.AssigneeUserId, out var u)
                ? new AssigneeSummary(u.Id, u.DisplayName, u.Email)
                : new AssigneeSummary(s.AssigneeUserId, "(未登録ユーザー)", string.Empty);
            var log = stepLogs.FirstOrDefault(l => l.StepOrder == s.StepOrder && l.IsCompleted);
            var statusStr = log is null
                ? (s.StepOrder < app.CurrentStepOrder ? "skipped" : "pending")
                : log.Action.ToString().ToLowerInvariant();
            return new RouteStepView(s.StepOrder, s.StepType, assignee, statusStr, log?.ActionAt, log?.Comment);
        }).ToList();

        var logViews = stepLogs.Select(l =>
        {
            var u = assignees.TryGetValue(l.AssigneeUserId, out var uu) ? uu : null;
            return new StepLogView(
                l.StepOrder, l.StepType, l.Action, l.AssigneeUserId,
                u?.DisplayName ?? "(未登録ユーザー)", l.IsProxy, l.ActionAt, l.Comment);
        }).ToList();

        var leaveView = leave is null ? null : new LeaveSummary(
            leave.LeaveType, leave.TakeUnit, leave.DateFrom, leave.DateTo,
            leave.TimeFrom, leave.TimeTo, leave.TotalMinutes, leave.TotalDays);

        return new ApplicationDetail(
            Id: app.Id,
            ApplicationNumber: app.ApplicationNumber ?? string.Empty,
            Status: app.Status,
            CurrentStepOrder: app.CurrentStepOrder,
            Applicant: new ApplicantSummary(applicant.Id, applicant.DisplayName, applicant.Email, applicant.Department),
            Leave: leaveView,
            Route: routeView,
            Logs: logViews,
            ParentApplicationId: app.ParentApplicationId,
            SubmittedAt: app.SubmittedAt,
            DecidedAt: app.DecidedAt,
            ClosedAt: app.ClosedAt);
    }

    public async Task<PagedResult<ApplicationListItem>> ListAsync(ApplicationListQuery query, CancellationToken ct = default)
    {
        RequireTenantUser();
        var page = query.Page < 1 ? 1 : query.Page;
        var size = query.PageSize is < 1 or > 200 ? 20 : query.PageSize;

        var q = _db.Applications.AsQueryable();
        if (query.Status.HasValue) q = q.Where(a => a.Status == query.Status.Value);
        if (query.ApplicantUserId.HasValue) q = q.Where(a => a.ApplicantUserId == query.ApplicantUserId.Value);

        if (query.DateFrom.HasValue || query.DateTo.HasValue)
        {
            q = from a in q
                join l in _db.LeaveApplications on a.Id equals l.ApplicationId
                where (!query.DateFrom.HasValue || l.DateTo >= query.DateFrom.Value)
                   && (!query.DateTo.HasValue || l.DateFrom <= query.DateTo.Value)
                select a;
        }

        var total = await q.CountAsync(ct);
        var apps = await q
            .OrderByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        var ids = apps.Select(a => a.Id).ToList();
        var leaves = await _db.LeaveApplications
            .Where(l => ids.Contains(l.ApplicationId))
            .ToDictionaryAsync(l => l.ApplicationId, ct);

        var applicantIds = apps.Select(a => a.ApplicantUserId).Distinct().ToList();
        var applicants = await _db.Users.IgnoreQueryFilters()
            .Where(u => applicantIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var items = apps.Select(a =>
        {
            var leave = leaves.TryGetValue(a.Id, out var lv) ? lv : null;
            var leaveSummary = leave is null ? null : new LeaveSummary(
                leave.LeaveType, leave.TakeUnit, leave.DateFrom, leave.DateTo,
                leave.TimeFrom, leave.TimeTo, leave.TotalMinutes, leave.TotalDays);
            var name = applicants.TryGetValue(a.ApplicantUserId, out var u) ? u.DisplayName : "(unknown)";
            return new ApplicationListItem(
                a.Id, a.ApplicationNumber ?? string.Empty, a.ApplicantUserId, name,
                a.Status, a.CurrentStepOrder, leaveSummary, a.SubmittedAt);
        }).ToList();

        return new PagedResult<ApplicationListItem>(items, page, size, total);
    }

    private (Guid TenantId, Guid UserId) RequireTenantUser()
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        return (tenantId, userId);
    }

    private async Task<AppEntity> LoadOwnedApplicationAsync(Guid id, CancellationToken ct)
    {
        return await _db.Applications.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound();
    }

    private async Task<int> GetWorkMinutesPerDayAsync(Guid tenantId, CancellationToken ct)
    {
        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        return settings?.WorkMinutesPerDay ?? 465;
    }
}
