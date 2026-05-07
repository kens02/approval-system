using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using SettingsEntity = ApprovalSystem.Domain.Entities.SystemSettings;

namespace ApprovalSystem.Infrastructure.Masters;

public class SystemSettingsService : ISystemSettingsService
{
    private const decimal DefaultMonthlyGrant = 2.00m;
    private const decimal DefaultMaxCarryover = 30.00m;
    private const int DefaultWorkMinutes = 465;
    private const int DefaultFiscalStartMonth = 4;

    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;

    public SystemSettingsService(ApprovalDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<SystemSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var tenantId = RequireTenant();
        var entity = await _db.SystemSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        return entity is null
            ? new SystemSettingsDto(DefaultMonthlyGrant, DefaultMaxCarryover, DefaultWorkMinutes, DefaultFiscalStartMonth)
            : new SystemSettingsDto(entity.MonthlyGrantDays, entity.MaxCarryoverDays,
                entity.WorkMinutesPerDay, entity.FiscalYearStartMonth);
    }

    public async Task UpdateAsync(SystemSettingsDto request, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        Validate(request);

        var entity = await _db.SystemSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        if (entity is null)
        {
            entity = new SettingsEntity { TenantId = tenantId };
            _db.SystemSettings.Add(entity);
        }
        entity.MonthlyGrantDays = request.MonthlyGrantDays;
        entity.MaxCarryoverDays = request.MaxCarryoverDays;
        entity.WorkMinutesPerDay = request.WorkMinutesPerDay;
        entity.FiscalYearStartMonth = request.FiscalYearStartMonth;
        await _db.SaveChangesAsync(ct);
    }

    private Guid RequireTenant()
    {
        return _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
    }

    private async Task<Guid> RequireAdminTenantAsync(CancellationToken ct)
    {
        var tenantId = RequireTenant();
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        var actor = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
        if (!actor.Roles.HasFlag(UserRole.TimeManager) && !actor.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden("Only TimeManager or SystemAdmin can update system settings.");
        }
        return tenantId;
    }

    private static void Validate(SystemSettingsDto r)
    {
        if (r.MonthlyGrantDays < 0 || r.MaxCarryoverDays < 0)
            throw ApplicationServiceException.Validation("NEGATIVE_DAYS", "Days values must be non-negative.");
        if (r.WorkMinutesPerDay <= 0 || r.WorkMinutesPerDay > 24 * 60)
            throw ApplicationServiceException.Validation("INVALID_WORK_MINUTES", "WorkMinutesPerDay must be 1-1440.");
        if (r.FiscalYearStartMonth is < 1 or > 12)
            throw ApplicationServiceException.Validation("INVALID_FISCAL_MONTH", "FiscalYearStartMonth must be 1-12.");
    }
}
