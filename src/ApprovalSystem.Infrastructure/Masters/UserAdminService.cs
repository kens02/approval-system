using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Application.Masters;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Masters;

public class UserAdminService : IUserAdminService
{
    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPasswordHasher _hasher;

    public UserAdminService(ApprovalDbContext db, ITenantContext tenant, IPasswordHasher hasher)
    {
        _db = db;
        _tenant = tenant;
        _hasher = hasher;
    }

    public async Task<PagedResult<UserListItem>> ListAsync(UserListQuery query, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var size = query.PageSize is < 1 or > 200 ? 20 : query.PageSize;

        var q = _db.Users.AsQueryable().Where(u => u.TenantId == tenantId);
        if (query.IsActive.HasValue)
        {
            q = q.Where(u => u.IsActive == query.IsActive.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var s = query.SearchText.Trim();
            q = q.Where(u =>
                u.Email.Contains(s) || u.DisplayName.Contains(s)
                || u.NameLast.Contains(s) || u.NameFirst.Contains(s));
        }

        var total = await q.CountAsync(ct);
        var users = await q
            .OrderBy(u => u.DisplayName)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);

        var items = users.Select(u => new UserListItem(
            u.Id, u.DisplayName, u.Email, u.Department,
            RoleNames.ToStrings(u.Roles), u.IsActive)).ToList();

        return new PagedResult<UserListItem>(items, page, size, total);
    }

    public async Task<UserDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("User not found.");

        return new UserDetail(
            user.Id, user.NameLast, user.NameFirst, user.DisplayName,
            user.Email, user.Department,
            RoleNames.ToStrings(user.Roles), user.IsActive);
    }

    public async Task<Guid> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        ValidateUserInput(request.Email, request.NameLast, request.NameFirst, request.DisplayName, request.Password);

        var roles = RoleNames.FromStrings(request.Roles);
        if (roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden("SystemAdmin role cannot be assigned via this endpoint.");
        }

        if (await _db.Users.AnyAsync(u => u.TenantId == tenantId && u.Email == request.Email, ct))
        {
            throw ApplicationServiceException.Conflict("EMAIL_DUPLICATE", "Email is already used in this tenant.");
        }

        var user = new User
        {
            TenantId = tenantId,
            NameLast = request.NameLast,
            NameFirst = request.NameFirst,
            DisplayName = request.DisplayName,
            Email = request.Email,
            Department = request.Department,
            Roles = roles == UserRole.None ? UserRole.Applicant : roles,
            PasswordHash = _hasher.Hash(request.Password),
            IsActive = true,
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return user.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("User not found.");

        ValidateUserInput(request.Email, request.NameLast, request.NameFirst, request.DisplayName, request.Password ?? null);

        var roles = RoleNames.FromStrings(request.Roles);
        if (roles.HasFlag(UserRole.SystemAdmin) && !user.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden("SystemAdmin role cannot be granted via this endpoint.");
        }

        if (!string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase))
        {
            var dup = await _db.Users.AnyAsync(
                u => u.TenantId == tenantId && u.Id != id && u.Email == request.Email, ct);
            if (dup)
            {
                throw ApplicationServiceException.Conflict("EMAIL_DUPLICATE", "Email is already used in this tenant.");
            }
        }

        user.NameLast = request.NameLast;
        user.NameFirst = request.NameFirst;
        user.DisplayName = request.DisplayName;
        user.Email = request.Email;
        user.Department = request.Department;
        user.Roles = roles == UserRole.None ? UserRole.Applicant : roles;
        user.IsActive = request.IsActive;

        if (!string.IsNullOrEmpty(request.Password))
        {
            user.PasswordHash = _hasher.Hash(request.Password);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = await RequireAdminTenantAsync(ct);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct)
            ?? throw ApplicationServiceException.NotFound("User not found.");
        if (!user.IsActive) return;
        user.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }

    private async Task<Guid> RequireAdminTenantAsync(CancellationToken ct)
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        var actor = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
        if (!actor.Roles.HasFlag(UserRole.TimeManager) && !actor.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden("Only TimeManager or SystemAdmin can manage users.");
        }
        return tenantId;
    }

    private static void ValidateUserInput(string email, string nameLast, string nameFirst,
        string displayName, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw ApplicationServiceException.Validation("INVALID_EMAIL", "Email is invalid.");
        if (string.IsNullOrWhiteSpace(nameLast) || string.IsNullOrWhiteSpace(nameFirst)
            || string.IsNullOrWhiteSpace(displayName))
            throw ApplicationServiceException.Validation("REQUIRED_NAME", "Name fields are required.");
        if (password is not null && password.Length is < 6 or > 200)
            throw ApplicationServiceException.Validation("INVALID_PASSWORD", "Password must be 6-200 characters.");
    }
}
