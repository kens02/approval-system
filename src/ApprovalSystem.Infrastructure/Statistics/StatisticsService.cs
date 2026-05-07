using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.LeaveBalances.Services;
using ApprovalSystem.Application.Statistics.Dtos;
using ApprovalSystem.Application.Statistics.Services;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Statistics;

public class StatisticsService : IStatisticsService
{
    private const int DefaultWorkMinutesPerDay = 465;
    private const int DefaultFiscalYearStartMonth = 4;

    private readonly ApprovalDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILeaveBalanceService _leaveBalance;

    public StatisticsService(
        ApprovalDbContext db,
        ITenantContext tenant,
        ILeaveBalanceService leaveBalance)
    {
        _db = db;
        _tenant = tenant;
        _leaveBalance = leaveBalance;
    }

    public async Task<LeaveStatistics> GetLeaveStatisticsAsync(
        LeaveStatisticsQuery query, CancellationToken ct = default)
    {
        var (tenantId, currentUserId) = RequireTenantUser();
        var actor = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == currentUserId, ct)
            ?? throw ApplicationServiceException.Forbidden("Acting user not found.");

        var canViewOthers = actor.Roles.HasFlag(UserRole.TimeManager)
                            || actor.Roles.HasFlag(UserRole.SystemAdmin);

        // 自分自身を指定 OR 全件 (UserId=null) のうち権限なしの場合は自分のみに絞る
        if (!canViewOthers)
        {
            if (query.UserId.HasValue && query.UserId.Value != currentUserId)
            {
                throw ApplicationServiceException.Forbidden("Cannot view other users' statistics.");
            }
            // userId 未指定 + 一般ユーザーは自身に強制
            query = query with { UserId = currentUserId };
        }

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        var workMin = settings?.WorkMinutesPerDay ?? DefaultWorkMinutesPerDay;
        var fyStartMonth = settings?.FiscalYearStartMonth ?? DefaultFiscalYearStartMonth;

        var (from, to) = ResolvePeriod(query.Period, query.Year, fyStartMonth);

        // 対象ユーザーの確定（部署フィルタも反映）
        var targetUsers = await ResolveTargetUsersAsync(tenantId, query, ct);
        var targetUserIds = targetUsers.Select(u => u.Id).ToList();

        // Decided / Closed の LeaveApplications を取得
        var leaveData = await _db.Applications
            .Where(a => a.Status == ApplicationStatus.Decided || a.Status == ApplicationStatus.Closed)
            .Where(a => targetUserIds.Contains(a.ApplicantUserId))
            .Join(_db.LeaveApplications,
                a => a.Id, l => l.ApplicationId,
                (a, l) => new { a.ApplicantUserId, l.LeaveType, l.DateFrom, l.TotalMinutes, l.TotalDays })
            .Where(x => x.DateFrom >= from && x.DateFrom <= to)
            .ToListAsync(ct);

        var byMonth = leaveData
            .GroupBy(x => new { x.DateFrom.Year, x.DateFrom.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new MonthlyLeaveSummary(
                $"{g.Key.Year:0000}-{g.Key.Month:00}",
                Math.Round(g.Sum(x => (decimal)x.TotalMinutes / workMin), 2)))
            .ToList();

        // ユーザー別: usedDays は集計、remainingDays は LeaveBalanceService を利用
        var byUser = new List<UserLeaveSummary>();
        foreach (var user in targetUsers)
        {
            var used = leaveData.Where(x => x.ApplicantUserId == user.Id)
                .Sum(x => (decimal)x.TotalMinutes / workMin);
            decimal remaining;
            try
            {
                var bal = await _leaveBalance.GetAsync(user.Id, to, ct);
                remaining = bal.RemainingDays;
            }
            catch
            {
                remaining = 0m;
            }
            byUser.Add(new UserLeaveSummary(user.Id, user.DisplayName,
                Math.Round(used, 2), remaining));
        }

        var byLeaveType = leaveData
            .GroupBy(x => x.LeaveType)
            .Select(g => new LeaveTypeSummary(g.Key,
                Math.Round(g.Sum(x => (decimal)x.TotalMinutes / workMin), 2)))
            .ToList();

        var pendingApproval = await _db.Applications
            .CountAsync(a => a.Status == ApplicationStatus.InProgress, ct);
        var pendingClose = await _db.Applications
            .CountAsync(a => a.Status == ApplicationStatus.Decided, ct);

        return new LeaveStatistics(
            new LeaveStatisticsPeriod(from, to),
            byMonth, byUser, byLeaveType,
            pendingApproval, pendingClose);
    }

    private async Task<List<User>> ResolveTargetUsersAsync(
        Guid tenantId, LeaveStatisticsQuery query, CancellationToken ct)
    {
        var q = _db.Users.Where(u => u.TenantId == tenantId && u.IsActive);
        if (query.UserId.HasValue)
        {
            q = q.Where(u => u.Id == query.UserId.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.Department))
        {
            q = q.Where(u => u.Department == query.Department);
        }
        return await q.OrderBy(u => u.DisplayName).ToListAsync(ct);
    }

    private static (DateOnly From, DateOnly To) ResolvePeriod(
        StatisticsPeriodKind kind, int? year, int fyStartMonth)
    {
        var now = DateTime.UtcNow;
        var defaultYear = kind == StatisticsPeriodKind.Fiscal
            ? (now.Month >= fyStartMonth ? now.Year : now.Year - 1)
            : now.Year;
        var y = year ?? defaultYear;

        return kind switch
        {
            StatisticsPeriodKind.Calendar => (
                new DateOnly(y, 1, 1),
                new DateOnly(y, 12, 31)),
            _ => (
                new DateOnly(y, fyStartMonth, 1),
                new DateOnly(y, fyStartMonth, 1).AddYears(1).AddDays(-1)),
        };
    }

    private (Guid TenantId, Guid UserId) RequireTenantUser()
    {
        var tenantId = _tenant.CurrentTenantId
            ?? throw ApplicationServiceException.Forbidden("Tenant context is required.");
        var userId = _tenant.CurrentUserId
            ?? throw ApplicationServiceException.Forbidden("User context is required.");
        return (tenantId, userId);
    }
}
