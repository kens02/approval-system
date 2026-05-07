using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Masters;

internal static class AdminAuthorization
{
    public static async Task<Guid> RequireAdminTenantAsync(
        ApprovalDbContext db, ITenantContext tenant, CancellationToken ct)
    {
        var tenantId = tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        var actor = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
        if (!actor.Roles.HasFlag(UserRole.TimeManager) && !actor.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden(
                "Only TimeManager or SystemAdmin can manage masters.");
        }
        return tenantId;
    }

    public static async Task EnsureUserBelongsToTenantAsync(
        ApprovalDbContext db, Guid tenantId, Guid userId, string code, string message, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.TenantId == tenantId, ct);
        if (user is null || !user.IsActive)
        {
            throw ApplicationServiceException.Validation(code, message);
        }
        _ = user is User; // suppress unused-warning safeguard
    }
}
