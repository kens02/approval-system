using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.Infrastructure.Applications;

public class WorkflowService : IWorkflowService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IApprovalRouteResolver _routeResolver;
    private readonly INotificationDispatcher _notifier;

    public WorkflowService(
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

    public async Task ApproveAsync(Guid applicationId, string? comment, CancellationToken ct = default)
    {
        var (app, currentStep, actor, isProxy) = await LoadInProgressContextAsync(applicationId, ct);

        // 決裁ステップは Decide エンドポイントを使う
        if (currentStep.StepType == StepType.Decision)
        {
            throw ApplicationServiceException.Conflict(
                "STEP_REQUIRES_DECIDE", "Use the decide endpoint for the decision step.");
        }

        await AddStepLogAsync(app, currentStep, actor.Id, isProxy, StepAction.Approved, comment, completed: true, ct);

        // 次ステップへ進める
        var (tenantId, _) = RequireTenantUser();
        var route = await _routeResolver.ResolveAsync(tenantId, app.ApplicantUserId, ct)
            ?? throw ApplicationServiceException.Conflict("ROUTE_NOT_CONFIGURED", "Route disappeared.");
        var next = route.Steps.FirstOrDefault(s => s.StepOrder > currentStep.StepOrder);
        if (next is not null)
        {
            app.CurrentStepOrder = next.StepOrder;
        }
        // 次ステップが無い場合（Approval が最終）は decide が来るのを待つ仕様ではないため、
        // 念のため status を在庫しない（仕様上は最終 Decision が必須）

        await _db.SaveChangesAsync(ct);

        if (next is not null)
        {
            await _notifier.DispatchAsync(EventType.StepApproved, app.Id, comment, ct);
        }
    }

    public async Task<RejectResponse> RejectAsync(Guid applicationId, string comment, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            throw ApplicationServiceException.Validation("COMMENT_REQUIRED", "Comment is required for rejection.");
        }

        var (app, currentStep, actor, isProxy) = await LoadInProgressContextAsync(applicationId, ct);

        await AddStepLogAsync(app, currentStep, actor.Id, isProxy, StepAction.Rejected, comment, completed: true, ct);

        // 元申請: rejected + ソフトデリート
        app.Status = ApplicationStatus.Rejected;
        app.IsDeleted = true;

        // 新申請を draft で複製（採番なし、parent 連結）
        var newApp = new AppEntity
        {
            TenantId = app.TenantId,
            ApplicantUserId = app.ApplicantUserId,
            ApplicationType = app.ApplicationType,
            Status = ApplicationStatus.Draft,
            CurrentStepOrder = 0,
            ParentApplicationId = app.Id,
            ApplicationNumber = null,
        };
        _db.Applications.Add(newApp);

        var leave = await _db.LeaveApplications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.ApplicationId == app.Id, ct);
        if (leave is not null)
        {
            _db.LeaveApplications.Add(new LeaveApplication
            {
                TenantId = leave.TenantId,
                ApplicationId = newApp.Id,
                LeaveType = leave.LeaveType,
                TakeUnit = leave.TakeUnit,
                DateFrom = leave.DateFrom,
                DateTo = leave.DateTo,
                TimeFrom = leave.TimeFrom,
                TimeTo = leave.TimeTo,
                TotalMinutes = leave.TotalMinutes,
                TotalDays = leave.TotalDays,
                Reason = leave.Reason,
                Remarks = leave.Remarks,
            });
        }

        await _db.SaveChangesAsync(ct);
        await _notifier.DispatchAsync(EventType.Rejected, app.Id, comment, ct);
        return new RejectResponse(newApp.Id, newApp.ApplicationNumber ?? string.Empty);
    }

    public async Task DecideAsync(Guid applicationId, string? comment, CancellationToken ct = default)
    {
        var (app, currentStep, actor, isProxy) = await LoadInProgressContextAsync(applicationId, ct);

        if (currentStep.StepType != StepType.Decision)
        {
            throw ApplicationServiceException.Conflict(
                "STEP_NOT_DECIDABLE", "Current step is not a decision step.");
        }

        await AddStepLogAsync(app, currentStep, actor.Id, isProxy, StepAction.Decided, comment, completed: true, ct);

        var now = DateTime.UtcNow;
        app.Status = ApplicationStatus.Decided;
        app.DecidedAt = now;

        await _db.SaveChangesAsync(ct);
        await _notifier.DispatchAsync(EventType.Decided, app.Id, comment, ct);
    }

    public async Task<CloseResponse> CloseAsync(Guid applicationId, CancellationToken ct = default)
    {
        var (tenantId, userId) = RequireTenantUser();
        var actor = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");

        var canClose = actor.Roles.HasFlag(UserRole.TimeManager)
                       || actor.Roles.HasFlag(UserRole.SystemAdmin);
        if (!canClose)
        {
            throw ApplicationServiceException.Forbidden("Only TimeManager or SystemAdmin can close applications.");
        }

        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId, ct)
            ?? throw ApplicationServiceException.NotFound();

        if (app.Status != ApplicationStatus.Decided)
        {
            throw ApplicationServiceException.Conflict(
                "STATUS_NOT_CLOSABLE", $"Application in status '{app.Status}' cannot be closed.");
        }

        var now = DateTime.UtcNow;
        app.Status = ApplicationStatus.Closed;
        app.ClosedAt = now;
        app.ClosedByUserId = userId;

        // フロー外のクローズログ
        _db.ApprovalStepLogs.Add(new ApprovalStepLog
        {
            TenantId = tenantId,
            ApplicationId = app.Id,
            StepOrder = -1,
            StepType = StepType.Decision,
            AssigneeUserId = userId,
            Action = StepAction.Closed,
            IsProxy = false,
            ActionAt = now,
            Comment = null,
            IsCompleted = true,
        });

        await _db.SaveChangesAsync(ct);
        await _notifier.DispatchAsync(EventType.Closed, app.Id, ct: ct);
        return new CloseResponse(app.Id, app.Status.ToString(), now);
    }

    private async Task<(AppEntity App, ApprovalRouteStep CurrentStep, User Actor, bool IsProxy)>
        LoadInProgressContextAsync(Guid applicationId, CancellationToken ct)
    {
        var (tenantId, userId) = RequireTenantUser();
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId, ct)
            ?? throw ApplicationServiceException.NotFound();

        if (app.Status != ApplicationStatus.InProgress)
        {
            throw ApplicationServiceException.Conflict(
                "STATUS_NOT_ACTIONABLE",
                $"Application in status '{app.Status}' cannot be processed.");
        }

        var route = await _routeResolver.ResolveAsync(tenantId, app.ApplicantUserId, ct)
            ?? throw ApplicationServiceException.Conflict("ROUTE_NOT_CONFIGURED", "Approval route not configured.");

        var currentStep = route.Steps.FirstOrDefault(s => s.StepOrder == app.CurrentStepOrder)
            ?? throw ApplicationServiceException.Conflict("STEP_NOT_FOUND",
                $"Step {app.CurrentStepOrder} not configured on the route.");

        var actor = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");

        var isAssignee = currentStep.AssigneeUserId == userId;
        var isProxy = !isAssignee && actor.Roles.HasFlag(UserRole.TimeManager);
        if (!isAssignee && !isProxy)
        {
            throw ApplicationServiceException.Forbidden(
                "Only the step assignee or TimeManager (proxy) can act on this step.");
        }

        return (app, currentStep, actor, isProxy);
    }

    private async Task AddStepLogAsync(
        AppEntity app,
        ApprovalRouteStep currentStep,
        Guid actorUserId,
        bool isProxy,
        StepAction action,
        string? comment,
        bool completed,
        CancellationToken ct)
    {
        _db.ApprovalStepLogs.Add(new ApprovalStepLog
        {
            TenantId = app.TenantId,
            ApplicationId = app.Id,
            StepOrder = currentStep.StepOrder,
            StepType = currentStep.StepType,
            AssigneeUserId = actorUserId,
            Action = action,
            IsProxy = isProxy,
            ActionAt = DateTime.UtcNow,
            Comment = comment,
            IsCompleted = completed,
        });
        await Task.CompletedTask;
    }

    private (Guid TenantId, Guid UserId) RequireTenantUser()
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        return (tenantId, userId);
    }
}
