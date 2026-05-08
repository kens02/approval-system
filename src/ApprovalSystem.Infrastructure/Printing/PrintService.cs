using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Printing.Dtos;
using ApprovalSystem.Application.Printing.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using ApprovalSystem.Infrastructure.Printing.Pdf;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.Infrastructure.Printing;

public class PrintService : IPrintService
{
    private const int DefaultFiscalStartMonth = 4;

    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;

    public PrintService(ApprovalDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<PrintListData> GetListDataAsync(PrintListQuery query, CancellationToken ct = default)
    {
        var (tenantId, currentUserId) = RequireTenantUser();
        var actor = await LoadActorAsync(currentUserId, ct);
        var canViewOthers = actor.Roles.HasFlag(UserRole.TimeManager)
                            || actor.Roles.HasFlag(UserRole.SystemAdmin);

        // applicantId 指定時は権限チェック
        if (query.ApplicantUserId.HasValue
            && query.ApplicantUserId.Value != currentUserId
            && !canViewOthers)
        {
            throw ApplicationServiceException.Forbidden("Cannot view other users' applications.");
        }

        // 一般ユーザーは applicantId 未指定でも自身に絞る
        if (!canViewOthers)
        {
            query = query with { ApplicantUserId = currentUserId };
        }

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        var fyStartMonth = settings?.FiscalYearStartMonth ?? DefaultFiscalStartMonth;
        var (from, to) = ResolvePeriod(query.Period, query.Year, fyStartMonth);

        var q = _db.Applications.AsQueryable();
        if (query.ApplicantUserId.HasValue)
        {
            q = q.Where(a => a.ApplicantUserId == query.ApplicantUserId.Value);
        }
        if (query.Status.HasValue)
        {
            q = q.Where(a => a.Status == query.Status.Value);
        }

        var apps = await q.OrderByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

        var ids = apps.Select(a => a.Id).ToList();
        var leaves = await _db.LeaveApplications
            .Where(l => ids.Contains(l.ApplicationId))
            .ToDictionaryAsync(l => l.ApplicationId, ct);

        // 期間フィルタ: SubmittedAt 基準（無提出は対象外）
        var rowsRaw = apps.Where(a =>
        {
            if (!a.SubmittedAt.HasValue) return false;
            var submitted = DateOnly.FromDateTime(a.SubmittedAt.Value);
            return submitted >= from && submitted <= to;
        }).ToList();

        var applicantIds = rowsRaw.Select(a => a.ApplicantUserId).Distinct().ToList();
        var applicants = await _db.Users.IgnoreQueryFilters()
            .Where(u => applicantIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var rows = rowsRaw.Select(a =>
        {
            var leave = leaves.TryGetValue(a.Id, out var l) ? l : null;
            var name = applicants.TryGetValue(a.ApplicantUserId, out var u) ? u.DisplayName : "(unknown)";
            var dept = applicants.TryGetValue(a.ApplicantUserId, out var u2) ? u2.Department : null;
            return new PrintListRow(
                a.ApplicationNumber ?? string.Empty, name, dept,
                leave?.DateFrom, leave?.DateTo,
                leave?.TotalDays ?? 0m,
                a.Status, a.SubmittedAt, a.DecidedAt);
        }).ToList();

        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenantId, ct);

        return new PrintListData(
            new PrintListHeader(tenant?.Name ?? string.Empty, DateTime.UtcNow, from, to),
            rows);
    }

    public async Task<byte[]> GetListPdfAsync(PrintListQuery query, CancellationToken ct = default)
    {
        var data = await GetListDataAsync(query, ct);
        return PrintListDocument.Generate(data);
    }

    public async Task<PrintFormData> GetFormDataAsync(Guid applicationId, CancellationToken ct = default)
    {
        var (tenantId, currentUserId) = RequireTenantUser();
        var actor = await LoadActorAsync(currentUserId, ct);
        var canViewOthers = actor.Roles.HasFlag(UserRole.TimeManager)
                            || actor.Roles.HasFlag(UserRole.SystemAdmin);

        var app = await _db.Applications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Application not found.");

        if (app.ApplicantUserId != currentUserId && !canViewOthers)
        {
            throw ApplicationServiceException.Forbidden("Cannot view this application.");
        }

        var leave = await _db.LeaveApplications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.ApplicationId == app.Id, ct);
        var applicant = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct)
            ?? throw ApplicationServiceException.NotFound("Applicant not found.");

        var route = await _db.ApprovalRoutes.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.ApplicantUserId == app.ApplicantUserId, ct);

        var steps = route is null
            ? new List<ApprovalRouteStep>()
            : await _db.ApprovalRouteSteps.IgnoreQueryFilters()
                .Where(s => s.RouteId == route.Id)
                .OrderBy(s => s.StepOrder)
                .ToListAsync(ct);

        var assigneeIds = steps.Select(s => s.AssigneeUserId).Distinct().ToList();
        var assignees = await _db.Users.IgnoreQueryFilters()
            .Where(u => assigneeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var stepLogs = await _db.ApprovalStepLogs
            .Where(l => l.ApplicationId == app.Id)
            .OrderBy(l => l.ActionAt)
            .ToListAsync(ct);

        var routeView = steps.Select(s =>
        {
            var name = assignees.TryGetValue(s.AssigneeUserId, out var u) ? u.DisplayName : "(unknown)";
            var log = stepLogs.FirstOrDefault(l => l.StepOrder == s.StepOrder && l.IsCompleted);
            var statusStr = log is null
                ? (s.StepOrder < app.CurrentStepOrder ? "skipped" : "pending")
                : log.Action.ToString().ToLowerInvariant();
            return new PrintFormRouteStep(
                s.StepOrder, s.StepType, name, statusStr,
                log?.ActionAt, log?.Comment, log?.IsProxy ?? false);
        }).ToList();

        var decisionLog = stepLogs.FirstOrDefault(l => l.Action == StepAction.Decided);
        var closeLog = stepLogs.FirstOrDefault(l => l.Action == StepAction.Closed);

        var decisionInfo = new PrintFormDecision(
            DecidedBy: decisionLog is not null && assignees.TryGetValue(decisionLog.AssigneeUserId, out var du)
                ? du.DisplayName : null,
            DecidedAt: app.DecidedAt,
            ClosedBy: closeLog is not null && app.ClosedByUserId.HasValue
                ? (await _db.Users.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.Id == app.ClosedByUserId.Value, ct))?.DisplayName
                : null,
            ClosedAt: app.ClosedAt);

        var leaveDto = leave is null ? null : new PrintFormLeave(
            leave.LeaveType, leave.TakeUnit,
            leave.DateFrom, leave.DateTo,
            leave.TimeFrom, leave.TimeTo,
            leave.TotalMinutes, leave.TotalDays,
            leave.Reason, leave.Remarks);

        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenantId, ct);

        return new PrintFormData(
            tenant?.Name ?? string.Empty,
            string.IsNullOrEmpty(app.ApplicationNumber) ? "(未採番)" : app.ApplicationNumber,
            app.Status,
            new PrintFormApplicant(applicant.DisplayName, applicant.Email, applicant.Department),
            leaveDto,
            routeView,
            decisionInfo);
    }

    public async Task<byte[]> GetFormPdfAsync(Guid applicationId, CancellationToken ct = default)
    {
        var data = await GetFormDataAsync(applicationId, ct);
        return PrintFormDocument.Generate(data);
    }

    private (Guid TenantId, Guid UserId) RequireTenantUser()
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        return (tenantId, userId);
    }

    private async Task<User> LoadActorAsync(Guid userId, CancellationToken ct)
    {
        return await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
    }

    private static (DateOnly From, DateOnly To) ResolvePeriod(
        StatisticsPeriodKindForPrint kind, int? year, int fyStartMonth)
    {
        var now = DateTime.UtcNow;
        var defaultYear = kind == StatisticsPeriodKindForPrint.Fiscal
            ? (now.Month >= fyStartMonth ? now.Year : now.Year - 1)
            : now.Year;
        var y = year ?? defaultYear;

        return kind switch
        {
            StatisticsPeriodKindForPrint.Calendar => (
                new DateOnly(y, 1, 1),
                new DateOnly(y, 12, 31)),
            _ => (
                new DateOnly(y, fyStartMonth, 1),
                new DateOnly(y, fyStartMonth, 1).AddYears(1).AddDays(-1)),
        };
    }
}
