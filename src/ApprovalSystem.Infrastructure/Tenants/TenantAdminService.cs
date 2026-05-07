using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Application.Tenants.Dtos;
using ApprovalSystem.Application.Tenants.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Tenants;

public class TenantAdminService : ITenantAdminService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPasswordHasher _hasher;

    public TenantAdminService(ApprovalDbContext db, ITenantContext tenant, IPasswordHasher hasher)
    {
        _db = db;
        _tenant = tenant;
        _hasher = hasher;
    }

    public async Task<PagedResult<TenantListItem>> ListAsync(TenantListQuery query, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var size = query.PageSize is < 1 or > 200 ? 50 : query.PageSize;

        var q = _db.Tenants.IgnoreQueryFilters().AsQueryable();
        if (query.IsActive.HasValue)
        {
            q = q.Where(t => t.IsActive == query.IsActive.Value);
        }

        var total = await q.CountAsync(ct);
        var tenants = await q.OrderBy(t => t.Code)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);

        var items = tenants.Select(t => new TenantListItem(
            t.Id, t.Code, t.Name, t.IsActive, t.CreatedAt)).ToList();
        return new PagedResult<TenantListItem>(items, page, size, total);
    }

    public async Task<TenantDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);
        var t = await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound("Tenant not found.");
        return new TenantDetail(t.Id, t.Code, t.Name, t.IsActive, t.CreatedAt, t.UpdatedAt);
    }

    public async Task<Guid> CreateAsync(CreateTenantRequest request, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);
        ValidateCreate(request);

        var existing = await _db.Tenants.IgnoreQueryFilters()
            .AnyAsync(t => t.Code == request.Code, ct);
        if (existing)
        {
            throw ApplicationServiceException.Conflict(
                "TENANT_CODE_DUPLICATE", "Tenant code is already in use.");
        }

        var tenant = new Tenant
        {
            Code = request.Code,
            Name = request.Name,
            IsActive = true,
        };
        _db.Tenants.Add(tenant);

        var admin = new User
        {
            TenantId = tenant.Id,
            NameLast = request.InitialAdmin.DisplayName,
            NameFirst = "X",
            DisplayName = request.InitialAdmin.DisplayName,
            Email = request.InitialAdmin.Email,
            PasswordHash = _hasher.Hash(request.InitialAdmin.Password),
            Roles = UserRole.TimeManager | UserRole.Applicant,
            IsActive = true,
        };
        _db.Users.Add(admin);

        await _db.SaveChangesAsync(ct);
        return tenant.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateTenantRequest request, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw ApplicationServiceException.Validation("REQUIRED_NAME", "Tenant name is required.");
        }
        var tenant = await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound("Tenant not found.");
        tenant.Name = request.Name;
        tenant.IsActive = request.IsActive;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);
        var tenant = await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ApplicationServiceException.NotFound("Tenant not found.");
        if (!tenant.IsActive) return;
        tenant.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<TenantStats> GetStatsAsync(Guid id, CancellationToken ct = default)
    {
        await RequireSystemAdminAsync(ct);

        var exists = await _db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Id == id, ct);
        if (!exists)
        {
            throw ApplicationServiceException.NotFound("Tenant not found.");
        }

        var userCount = await _db.Users.IgnoreQueryFilters()
            .CountAsync(u => u.TenantId == id, ct);

        var apps = await _db.Applications.IgnoreQueryFilters()
            .Where(a => a.TenantId == id)
            .ToListAsync(ct);

        var counts = new ApplicationCountByStatus(
            Total: apps.Count,
            Draft: apps.Count(a => a.Status == ApplicationStatus.Draft),
            InProgress: apps.Count(a => a.Status == ApplicationStatus.InProgress),
            Decided: apps.Count(a => a.Status == ApplicationStatus.Decided),
            Closed: apps.Count(a => a.Status == ApplicationStatus.Closed),
            Rejected: apps.Count(a => a.Status == ApplicationStatus.Rejected),
            Cancelled: apps.Count(a => a.Status == ApplicationStatus.Cancelled));

        var lastActivity = apps
            .Select(a => a.SubmittedAt ?? a.CreatedAt)
            .DefaultIfEmpty()
            .Max();

        return new TenantStats(
            id,
            userCount,
            counts,
            lastActivity == default ? null : lastActivity);
    }

    private async Task RequireSystemAdminAsync(CancellationToken ct)
    {
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        var actor = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
        if (!actor.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden("Only SystemAdmin can manage tenants.");
        }
    }

    private static void ValidateCreate(CreateTenantRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 50)
        {
            throw ApplicationServiceException.Validation("INVALID_CODE", "Code must be 1-50 characters.");
        }
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 100)
        {
            throw ApplicationServiceException.Validation("INVALID_NAME", "Name must be 1-100 characters.");
        }
        if (request.InitialAdmin is null
            || string.IsNullOrWhiteSpace(request.InitialAdmin.Email)
            || !request.InitialAdmin.Email.Contains('@'))
        {
            throw ApplicationServiceException.Validation("INVALID_ADMIN_EMAIL", "Initial admin email is invalid.");
        }
        if (string.IsNullOrWhiteSpace(request.InitialAdmin.DisplayName))
        {
            throw ApplicationServiceException.Validation("INVALID_ADMIN_NAME", "Initial admin display name is required.");
        }
        if (string.IsNullOrEmpty(request.InitialAdmin.Password) || request.InitialAdmin.Password.Length < 6)
        {
            throw ApplicationServiceException.Validation(
                "INVALID_ADMIN_PASSWORD", "Initial admin password must be at least 6 characters.");
        }
    }
}
