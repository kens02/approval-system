using ApprovalSystem.Application.LeaveBalances.Dtos;

namespace ApprovalSystem.Application.LeaveBalances.Services;

public interface ILeaveBalanceService
{
    Task<LeaveBalanceSummary> GetAsync(Guid userId, DateOnly asOf, CancellationToken ct = default);
    Task UpdateAsync(Guid userId, UpdateLeaveBalanceRequest request, CancellationToken ct = default);
}
