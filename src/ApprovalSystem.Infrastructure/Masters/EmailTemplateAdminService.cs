using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Masters;

public class EmailTemplateAdminService : IEmailTemplateAdminService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;

    public EmailTemplateAdminService(ApprovalDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<EmailTemplateListItem>> ListAsync(
        Guid? routeId, EventType? eventType, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var q = _db.EmailTemplates.Where(t => t.TenantId == tenantId);
        if (routeId.HasValue) q = q.Where(t => t.RouteId == routeId.Value);
        if (eventType.HasValue) q = q.Where(t => t.EventType == eventType.Value);

        var templates = await q
            .OrderBy(t => t.RouteId).ThenBy(t => t.EventType)
            .ToListAsync(ct);

        var routeIds = templates.Where(t => t.RouteId.HasValue).Select(t => t.RouteId!.Value).Distinct().ToList();
        var routes = await _db.ApprovalRoutes
            .Where(r => routeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, ct);

        return templates.Select(t => new EmailTemplateListItem(
            t.Id, t.RouteId,
            t.RouteId.HasValue && routes.TryGetValue(t.RouteId.Value, out var r) ? r.Name : null,
            t.EventType, t.SubjectTemplate, t.IsHtml)).ToList();
    }

    public async Task<EmailTemplateDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var t = await _db.EmailTemplates.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Email template not found.");

        string? routeName = null;
        if (t.RouteId.HasValue)
        {
            routeName = (await _db.ApprovalRoutes.FirstOrDefaultAsync(r => r.Id == t.RouteId.Value, ct))?.Name;
        }
        return new EmailTemplateDetail(
            t.Id, t.RouteId, routeName, t.EventType,
            t.SubjectTemplate, t.BodyTemplate, t.IsHtml);
    }

    public async Task<Guid> CreateAsync(CreateEmailTemplateRequest request, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        Validate(request.SubjectTemplate, request.BodyTemplate);
        await EnsureRouteIfPresentAsync(tenantId, request.RouteId, ct);
        await EnsureNoDuplicateAsync(tenantId, request.RouteId, request.EventType, excludeId: null, ct);

        var entity = new EmailTemplate
        {
            TenantId = tenantId,
            RouteId = request.RouteId,
            EventType = request.EventType,
            SubjectTemplate = request.SubjectTemplate,
            BodyTemplate = request.BodyTemplate,
            IsHtml = request.IsHtml,
        };
        _db.EmailTemplates.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateEmailTemplateRequest request, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        Validate(request.SubjectTemplate, request.BodyTemplate);
        await EnsureRouteIfPresentAsync(tenantId, request.RouteId, ct);

        var entity = await _db.EmailTemplates.FirstOrDefaultAsync(t => t.Id == id && t.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Email template not found.");

        if (entity.RouteId != request.RouteId || entity.EventType != request.EventType)
        {
            await EnsureNoDuplicateAsync(tenantId, request.RouteId, request.EventType, excludeId: id, ct);
        }

        entity.RouteId = request.RouteId;
        entity.EventType = request.EventType;
        entity.SubjectTemplate = request.SubjectTemplate;
        entity.BodyTemplate = request.BodyTemplate;
        entity.IsHtml = request.IsHtml;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await AdminAuthorization.RequireAdminTenantAsync(_db, _tenant, ct);
        var entity = await _db.EmailTemplates.FirstOrDefaultAsync(t => t.Id == id && t.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("Email template not found.");
        _db.EmailTemplates.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }

    private async Task EnsureRouteIfPresentAsync(Guid tenantId, Guid? routeId, CancellationToken ct)
    {
        if (!routeId.HasValue) return;
        var exists = await _db.ApprovalRoutes
            .AnyAsync(r => r.Id == routeId.Value && r.TenantId == tenantId, ct);
        if (!exists)
        {
            throw ApplicationServiceException.Validation(
                "INVALID_ROUTE", "Route does not exist in this tenant.");
        }
    }

    private async Task EnsureNoDuplicateAsync(Guid tenantId, Guid? routeId, EventType eventType,
        Guid? excludeId, CancellationToken ct)
    {
        var dup = await _db.EmailTemplates
            .Where(t => t.TenantId == tenantId
                        && t.RouteId == routeId
                        && t.EventType == eventType
                        && (excludeId == null || t.Id != excludeId))
            .AnyAsync(ct);
        if (dup)
        {
            throw ApplicationServiceException.Conflict(
                "TEMPLATE_DUPLICATE",
                "Template already exists for this (route, eventType).");
        }
    }

    private static void Validate(string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.Length > 200)
            throw ApplicationServiceException.Validation("INVALID_SUBJECT", "Subject must be 1-200 characters.");
        if (string.IsNullOrWhiteSpace(body))
            throw ApplicationServiceException.Validation("INVALID_BODY", "Body is required.");
    }
}
