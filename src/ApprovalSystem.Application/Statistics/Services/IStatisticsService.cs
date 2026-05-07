using ApprovalSystem.Application.Statistics.Dtos;

namespace ApprovalSystem.Application.Statistics.Services;

public interface IStatisticsService
{
    Task<LeaveStatistics> GetLeaveStatisticsAsync(
        LeaveStatisticsQuery query,
        CancellationToken ct = default);
}
