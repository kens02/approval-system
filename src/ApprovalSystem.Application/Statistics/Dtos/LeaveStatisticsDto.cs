using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Statistics.Dtos;

public record LeaveStatistics(
    LeaveStatisticsPeriod Period,
    IReadOnlyList<MonthlyLeaveSummary> ByMonth,
    IReadOnlyList<UserLeaveSummary> ByUser,
    IReadOnlyList<LeaveTypeSummary> ByLeaveType,
    int PendingApprovalCount,
    int PendingCloseCount);

public record LeaveStatisticsPeriod(DateOnly From, DateOnly To);

public record MonthlyLeaveSummary(string Month, decimal TotalDays);

public record UserLeaveSummary(
    Guid UserId,
    string DisplayName,
    decimal UsedDays,
    decimal RemainingDays);

public record LeaveTypeSummary(LeaveType LeaveType, decimal TotalDays);
