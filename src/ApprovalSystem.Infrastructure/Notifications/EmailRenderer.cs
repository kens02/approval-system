using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AppEntity = ApprovalSystem.Domain.Entities.Application;

namespace ApprovalSystem.Infrastructure.Notifications;

public class EmailRenderer : IEmailRenderer
{
    private readonly ApprovalDbContext _db;
    private readonly ScribanTemplateRenderer _scriban;

    public EmailRenderer(ApprovalDbContext db, ScribanTemplateRenderer scriban)
    {
        _db = db;
        _scriban = scriban;
    }

    public async Task<EmailMessage?> BuildAsync(
        Guid tenantId,
        Guid? applicationId,
        EventType eventType,
        string toEmail,
        string? comment,
        CancellationToken ct = default)
    {
        AppEntity? app = null;
        LeaveApplication? leave = null;
        User? applicant = null;
        ApprovalRoute? route = null;

        if (applicationId.HasValue)
        {
            app = await _db.Applications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == applicationId.Value, ct);
            if (app is null) return null;

            leave = await _db.LeaveApplications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.ApplicationId == applicationId.Value, ct);
            applicant = await _db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct);
            route = await _db.ApprovalRoutes.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.ApplicantUserId == app.ApplicantUserId, ct);
        }

        var tenant = await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        var template = await ResolveTemplateAsync(tenantId, route?.Id, eventType, ct);
        var variables = BuildVariables(eventType, app, leave, applicant, tenant, comment);

        var subject = _scriban.Render(template.Subject, variables);
        var body = _scriban.Render(template.Body, variables);

        return new EmailMessage(
            TenantId: tenantId,
            ApplicationId: applicationId,
            EventType: eventType,
            ToEmail: toEmail,
            Subject: subject,
            Body: body,
            IsHtml: template.IsHtml);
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
        AppEntity? app,
        LeaveApplication? leave,
        User? applicant,
        Tenant? tenant,
        string? comment)
    {
        return new Dictionary<string, object?>
        {
            ["application_number"] = app?.ApplicationNumber ?? string.Empty,
            ["application_type"] = app?.ApplicationType.ToString() ?? string.Empty,
            ["applicant_name"] = applicant?.DisplayName ?? string.Empty,
            ["applicant_email"] = applicant?.Email ?? string.Empty,
            ["event"] = eventType.ToString(),
            ["comment"] = comment ?? string.Empty,
            ["current_step_order"] = app?.CurrentStepOrder ?? 0,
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
