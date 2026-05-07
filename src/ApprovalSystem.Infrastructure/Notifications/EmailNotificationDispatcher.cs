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
    private readonly IEmailRenderer _renderer;
    private readonly ILogger<EmailNotificationDispatcher> _logger;

    public EmailNotificationDispatcher(
        ApprovalDbContext db,
        IEmailQueue queue,
        IEmailRenderer renderer,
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

            var applicant = await _db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct);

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

            foreach (var to in recipients.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var msg = await _renderer.BuildAsync(app.TenantId, app.Id, eventType, to, comment, ct);
                if (msg is not null)
                {
                    await _queue.EnqueueAsync(msg, ct);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DispatchAsync failed for {Event} {AppId}", eventType, applicationId);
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
}
