using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.LeaveBalances.Dtos;
using ApprovalSystem.Application.LeaveBalances.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.LeaveBalances;

public class LeaveBalanceService : ILeaveBalanceService
{
    private const int DefaultWorkMinutesPerDay = 465;
    private const int DefaultFiscalYearStartMonth = 4;

    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;

    public LeaveBalanceService(ApprovalDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeaveBalanceSummary> GetAsync(Guid userId, DateOnly asOf, CancellationToken ct = default)
    {
        var (tenantId, currentUserId) = RequireTenantUser();
        var actor = await LoadActorAsync(currentUserId, ct);

        var canViewOthers = actor.Roles.HasFlag(UserRole.TimeManager)
                            || actor.Roles.HasFlag(UserRole.SystemAdmin);
        if (userId != currentUserId && !canViewOthers)
        {
            throw ApplicationServiceException.Forbidden(
                "You can only view your own leave balance.");
        }

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        var workMin = settings?.WorkMinutesPerDay ?? DefaultWorkMinutesPerDay;
        var fyStartMonth = settings?.FiscalYearStartMonth ?? DefaultFiscalYearStartMonth;

        var fiscalYear = ResolveFiscalYear(asOf, fyStartMonth);
        var fyStart = new DateOnly(fiscalYear, fyStartMonth, 1);

        // 当該ユーザーのFY内の全 LeaveBalances 行
        var balances = await _db.LeaveBalances
            .Where(b => b.UserId == userId)
            .ToListAsync(ct);

        var inRange = balances.Where(b => InFiscalYear(b.BalanceYear, b.BalanceMonth, fyStart, asOf)).ToList();

        var carryOver = inRange
            .Where(b => b.BalanceYear == fyStart.Year && b.BalanceMonth == fyStart.Month)
            .Sum(b => b.CarryOverDays);

        var grantedYtd = inRange.Sum(b => b.GrantedDays);

        // 使用分: Decided/Closed の LeaveApplications で date_from が FY 範囲かつ asOf 以前
        var usedMinutes = await _db.Applications
            .Where(a => a.ApplicantUserId == userId)
            .Where(a => a.Status == ApplicationStatus.Decided || a.Status == ApplicationStatus.Closed)
            .Join(
                _db.LeaveApplications,
                a => a.Id,
                l => l.ApplicationId,
                (a, l) => new { l.DateFrom, l.TotalMinutes })
            .Where(x => x.DateFrom >= fyStart && x.DateFrom <= asOf)
            .SumAsync(x => (int?)x.TotalMinutes, ct) ?? 0;

        var usedDays = Math.Round((decimal)usedMinutes / workMin, 2);
        var remainingDays = Math.Round(carryOver + grantedYtd - usedDays, 2);
        var remainingMinutes = (int)(remainingDays * workMin);

        _ = tenantId; // 触れることで Global Filter 経由のスコープが活きる
        return new LeaveBalanceSummary(
            UserId: userId,
            AsOf: asOf,
            FiscalYear: fiscalYear,
            CarriedOverDays: carryOver,
            GrantedDaysYTD: grantedYtd,
            UsedDaysYTD: usedDays,
            RemainingDays: remainingDays,
            RemainingMinutes: remainingMinutes);
    }

    public async Task UpdateAsync(Guid userId, UpdateLeaveBalanceRequest request, CancellationToken ct = default)
    {
        var (tenantId, currentUserId) = RequireTenantUser();
        var actor = await LoadActorAsync(currentUserId, ct);
        if (!actor.Roles.HasFlag(UserRole.TimeManager) && !actor.Roles.HasFlag(UserRole.SystemAdmin))
        {
            throw ApplicationServiceException.Forbidden(
                "Only TimeManager or SystemAdmin can update leave balances.");
        }

        if (request.BalanceMonth is < 1 or > 12)
        {
            throw ApplicationServiceException.Validation("INVALID_MONTH", "balanceMonth must be 1-12.");
        }
        if (request.CarryOverDays < 0 || request.GrantedDays < 0)
        {
            throw ApplicationServiceException.Validation("NEGATIVE_DAYS", "Days values must be non-negative.");
        }

        var existing = await _db.LeaveBalances.FirstOrDefaultAsync(
            b => b.UserId == userId
                 && b.BalanceYear == request.BalanceYear
                 && b.BalanceMonth == request.BalanceMonth, ct);

        if (existing is null)
        {
            _db.LeaveBalances.Add(new LeaveBalance
            {
                TenantId = tenantId,
                UserId = userId,
                BalanceYear = request.BalanceYear,
                BalanceMonth = request.BalanceMonth,
                CarryOverDays = request.CarryOverDays,
                GrantedDays = request.GrantedDays,
                UsedMinutes = 0,
            });
        }
        else
        {
            existing.CarryOverDays = request.CarryOverDays;
            existing.GrantedDays = request.GrantedDays;
        }

        await _db.SaveChangesAsync(ct);
    }

    private (Guid TenantId, Guid UserId) RequireTenantUser()
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        return (tenantId, userId);
    }

    private async Task<User> LoadActorAsync(Guid userId, CancellationToken ct)
    {
        return await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");
    }

    private static int ResolveFiscalYear(DateOnly asOf, int startMonth)
    {
        return asOf.Month >= startMonth ? asOf.Year : asOf.Year - 1;
    }

    private static bool InFiscalYear(int balanceYear, int balanceMonth, DateOnly fyStart, DateOnly asOf)
    {
        var rowDate = new DateOnly(balanceYear, balanceMonth, 1);
        return rowDate >= fyStart && rowDate <= asOf;
    }
}
