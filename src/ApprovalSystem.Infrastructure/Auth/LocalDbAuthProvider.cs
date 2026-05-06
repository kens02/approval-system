using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Auth;

public class LocalDbAuthProvider : IAuthProvider
{
    private readonly ApprovalDbContext _db;
    private readonly IPasswordHasher _hasher;

    public LocalDbAuthProvider(ApprovalDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    public async Task<AuthResult> AuthenticateAsync(string? tenantCode, string email, string password, CancellationToken ct = default)
    {
        // Global Query Filter があるため、認証時のみ全件アクセスが必要。IgnoreQueryFilters で回避
        Tenant? tenant = null;
        if (!string.IsNullOrWhiteSpace(tenantCode))
        {
            tenant = await _db.Tenants
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Code == tenantCode, ct);
            if (tenant is null) return AuthResult.Failure(AuthFailureReason.TenantNotFound);
            if (!tenant.IsActive) return AuthResult.Failure(AuthFailureReason.TenantInactive);
        }

        // SystemAdmin は tenantId = null の User を検索
        // 一般ユーザーは tenant.Id でスコープ
        var query = _db.Users.IgnoreQueryFilters().Where(u => u.Email == email);
        query = tenant is null
            ? query.Where(u => u.TenantId == null)
            : query.Where(u => u.TenantId == tenant.Id);

        var user = await query.FirstOrDefaultAsync(ct);
        if (user is null) return AuthResult.Failure(AuthFailureReason.InvalidCredentials);
        if (!user.IsActive) return AuthResult.Failure(AuthFailureReason.UserInactive);
        if (!_hasher.Verify(password, user.PasswordHash)) return AuthResult.Failure(AuthFailureReason.InvalidCredentials);

        var isSystemAdmin = user.Roles.HasFlag(UserRole.SystemAdmin);
        var principal = new UserPrincipal(
            Id: user.Id,
            TenantId: user.TenantId,
            Email: user.Email,
            DisplayName: user.DisplayName,
            Roles: user.Roles,
            IsSystemAdmin: isSystemAdmin);

        return AuthResult.Success(principal);
    }
}
