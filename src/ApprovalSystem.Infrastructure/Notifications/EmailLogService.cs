using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Application.Notifications.Dtos;
using ApprovalSystem.Application.Notifications.Services;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Notifications;

public class EmailLogService : IEmailLogService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IEmailRenderer _renderer;
    private readonly IEmailQueue _queue;

    public EmailLogService(
        ApprovalDbContext db,
        ITenantContext tenant,
        IEmailRenderer renderer,
        IEmailQueue queue)
    {
        _db = db;
        _tenant = tenant;
        _renderer = renderer;
        _queue = queue;
    }

    public async Task<PagedResult<EmailLogListItem>> ListAsync(EmailLogQuery query, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var size = query.PageSize is < 1 or > 200 ? 50 : query.PageSize;

        var q = _db.EmailLogs.Where(l => l.TenantId == tenantId);
        if (query.Status.HasValue) q = q.Where(l => l.Status == query.Status.Value);
        if (query.DateFrom.HasValue) q = q.Where(l => l.SentAt >= query.DateFrom.Value);
        if (query.DateTo.HasValue) q = q.Where(l => l.SentAt < query.DateTo.Value.AddDays(1));
        if (query.ApplicationId.HasValue) q = q.Where(l => l.ApplicationId == query.ApplicationId.Value);

        var total = await q.CountAsync(ct);
        var logs = await q
            .OrderByDescending(l => l.SentAt)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);

        var appIds = logs.Where(l => l.ApplicationId.HasValue)
            .Select(l => l.ApplicationId!.Value).Distinct().ToList();
        var appNumbers = await _db.Applications.IgnoreQueryFilters()
            .Where(a => appIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.ApplicationNumber, ct);

        var items = logs.Select(l => new EmailLogListItem(
            l.Id, l.ApplicationId,
            l.ApplicationId.HasValue && appNumbers.TryGetValue(l.ApplicationId.Value, out var num) ? num : null,
            l.EventType, l.ToEmail, l.Subject, l.SentAt, l.Status)).ToList();

        return new PagedResult<EmailLogListItem>(items, page, size, total);
    }

    public async Task<EmailLogDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var log = await _db.EmailLogs
            .FirstOrDefaultAsync(l => l.Id == id && l.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Email log not found.");

        string? appNumber = null;
        if (log.ApplicationId.HasValue)
        {
            appNumber = (await _db.Applications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == log.ApplicationId.Value, ct))?.ApplicationNumber;
        }

        return new EmailLogDetail(
            log.Id, log.ApplicationId, appNumber,
            log.EventType, log.ToEmail, log.Subject,
            log.SentAt, log.Status, log.ErrorMessage);
    }

    public async Task ResendAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var log = await _db.EmailLogs
            .FirstOrDefaultAsync(l => l.Id == id && l.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Email log not found.");

        // 元の (tenant, application, event, recipient) からテンプレートを再選定して
        // 新規 EmailMessage を組み立て、キューに投入する
        var msg = await _renderer.BuildAsync(
            tenantId, log.ApplicationId, log.EventType, log.ToEmail, comment: null, ct);
        if (msg is null)
        {
            throw ApplicationServiceException.Conflict(
                "RESEND_UNAVAILABLE",
                "Cannot resend: associated application not found.");
        }

        await _queue.EnqueueAsync(msg, ct);
    }
}
