using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.Infrastructure.Notifications;

public class EmailNotificationDispatcher : INotificationDispatcher
{
    private readonly ApprovalDbContext _db;
    private readonly IEmailQueue _queue;
    private readonly ScribanTemplateRenderer _renderer;
    private readonly ILogger<EmailNotificationDispatcher> _logger;

    public EmailNotificationDispatcher(
        ApprovalDbContext db,
        IEmailQueue queue,
        ScribanTemplateRenderer renderer,
        ILogger<EmailNotificationDispatcher> logger)
    {
        _db = db;
        _queue = queue;
        _renderer = renderer;
        _logger = logger;
    }

    public async Task DispatchAsync(
        EventType eventType,
        Guid applicationId,
        string? comment = null,
        CancellationToken ct = default)
    {
        try
        {
            var app = await _db.Applications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == applicationId, ct);
            if (app is null)
            {
                _logger.LogWarning("Notification skipped: application {Id} not found", applicationId);
                return;
            }

            var leave = await _db.LeaveApplications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.ApplicationId == applicationId, ct);

            var applicant = await _db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct);

            var tenant = await _db.Tenants.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == app.TenantId, ct);

            var route = await _db.ApprovalRoutes.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.TenantId == app.TenantId && r.ApplicantUserId == app.ApplicantUserId, ct);

            var steps = route is null
                ? new List<ApprovalRouteStep>()
                : await _db.ApprovalRouteSteps.IgnoreQueryFilters()
                    .Where(s => s.RouteId == route.Id)
                    .OrderBy(s => s.StepOrder)
                    .ToListAsync(ct);

            var recipients = await ResolveRecipientsAsync(eventType, app, applicant, steps, ct);
            if (recipients.Count == 0) return;

            var template = await ResolveTemplateAsync(app.TenantId, route?.Id, eventType, ct);
            var variables = BuildVariables(eventType, app, leave, applicant, tenant, comment);

            var subject = _renderer.Render(template.Subject, variables);
            var body = _renderer.Render(template.Body, variables);

            foreach (var to in recipients.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                await _queue.EnqueueAsync(new EmailMessage(
                    TenantId: app.TenantId,
                    ApplicationId: app.Id,
                    EventType: eventType,
                    ToEmail: to,
                    Subject: subject,
                    Body: body,
                    IsHtml: template.IsHtml), ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DispatchAsync failed for {Event} {AppId}", eventType, applicationId);
            // 通知の失敗で本処理を巻き戻さないため、例外は飲み込む
        }
    }

    private async Task<List<string>> ResolveRecipientsAsync(
        EventType eventType,
        AppEntity app,
        User? applicant,
        IReadOnlyList<ApprovalRouteStep> steps,
        CancellationToken ct)
    {
        var result = new List<string>();
        var assigneeIds = steps.Select(s => s.AssigneeUserId).Distinct().ToList();
        var users = await _db.Users.IgnoreQueryFilters()
            .Where(u => assigneeIds.Contains(u.Id) && u.IsActive)
            .ToListAsync(ct);
        var byId = users.ToDictionary(u => u.Id);

        switch (eventType)
        {
            case EventType.Submitted:
            {
                var first = steps.FirstOrDefault();
                if (first is not null && byId.TryGetValue(first.AssigneeUserId, out var u))
                {
                    result.Add(u.Email);
                }
                break;
            }
            case EventType.StepApproved:
            {
                var next = steps.FirstOrDefault(s => s.StepOrder == app.CurrentStepOrder);
                if (next is not null && byId.TryGetValue(next.AssigneeUserId, out var u))
                {
                    result.Add(u.Email);
                }
                break;
            }
            case EventType.Rejected:
            case EventType.Closed:
            {
                if (applicant is not null) result.Add(applicant.Email);
                break;
            }
            case EventType.Decided:
            {
                if (applicant is not null) result.Add(applicant.Email);
                var managers = await GetTimeManagerEmailsAsync(app.TenantId, ct);
                result.AddRange(managers);
                break;
            }
            case EventType.Cancelled:
            {
                // 関与済みステップ担当者 + TimeManager
                var doneStepOrders = await _db.ApprovalStepLogs
                    .Where(l => l.ApplicationId == app.Id && l.IsCompleted)
                    .Select(l => l.AssigneeUserId)
                    .Distinct()
                    .ToListAsync(ct);
                var doneAssignees = await _db.Users.IgnoreQueryFilters()
                    .Where(u => doneStepOrders.Contains(u.Id) && u.IsActive)
                    .Select(u => u.Email)
                    .ToListAsync(ct);
                result.AddRange(doneAssignees);
                var managers = await GetTimeManagerEmailsAsync(app.TenantId, ct);
                result.AddRange(managers);
                break;
            }
        }

        return result;
    }

    private async Task<List<string>> GetTimeManagerEmailsAsync(Guid tenantId, CancellationToken ct)
    {
        var users = await _db.Users.IgnoreQueryFilters()
            .Where(u => u.TenantId == tenantId && u.IsActive)
            .ToListAsync(ct);
        return users.Where(u => u.Roles.HasFlag(UserRole.TimeManager))
            .Select(u => u.Email).ToList();
    }

    private async Task<TemplateMaterial> ResolveTemplateAsync(
        Guid tenantId, Guid? routeId, EventType eventType, CancellationToken ct)
    {
        if (routeId.HasValue)
        {
            var routeTemplate = await _db.EmailTemplates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    t => t.TenantId == tenantId && t.RouteId == routeId.Value && t.EventType == eventType, ct);
            if (routeTemplate is not null)
            {
                return new TemplateMaterial(routeTemplate.SubjectTemplate, routeTemplate.BodyTemplate, routeTemplate.IsHtml);
            }
        }

        var tenantTemplate = await _db.EmailTemplates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                t => t.TenantId == tenantId && t.RouteId == null && t.EventType == eventType, ct);
        if (tenantTemplate is not null)
        {
            return new TemplateMaterial(tenantTemplate.SubjectTemplate, tenantTemplate.BodyTemplate, tenantTemplate.IsHtml);
        }

        var fallback = DefaultTemplates.For(eventType);
        return new TemplateMaterial(fallback.Subject, fallback.Body, IsHtml: false);
    }

    private static IReadOnlyDictionary<string, object?> BuildVariables(
        EventType eventType,
        AppEntity app,
        LeaveApplication? leave,
        User? applicant,
        Tenant? tenant,
        string? comment)
    {
        return new Dictionary<string, object?>
        {
            ["application_number"] = app.ApplicationNumber,
            ["application_type"] = app.ApplicationType.ToString(),
            ["applicant_name"] = applicant?.DisplayName ?? string.Empty,
            ["applicant_email"] = applicant?.Email ?? string.Empty,
            ["event"] = eventType.ToString(),
            ["comment"] = comment ?? string.Empty,
            ["current_step_order"] = app.CurrentStepOrder,
            ["date_from"] = leave?.DateFrom.ToString("yyyy-MM-dd") ?? string.Empty,
            ["date_to"] = leave?.DateTo.ToString("yyyy-MM-dd") ?? string.Empty,
            ["time_from"] = leave?.TimeFrom?.ToString("HH:mm") ?? string.Empty,
            ["time_to"] = leave?.TimeTo?.ToString("HH:mm") ?? string.Empty,
            ["total_minutes"] = leave?.TotalMinutes ?? 0,
            ["total_days"] = leave?.TotalDays ?? 0m,
            ["tenant_name"] = tenant?.Name ?? string.Empty,
        };
    }

    private record TemplateMaterial(string Subject, string Body, bool IsHtml);
}
