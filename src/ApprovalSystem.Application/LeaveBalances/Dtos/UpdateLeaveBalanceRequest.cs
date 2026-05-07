namespace ApprovalSystem.Application.LeaveBalances.Dtos;

public record UpdateLeaveBalanceRequest(
    int BalanceYear,
    int BalanceMonth,
    decimal CarryOverDays,
    decimal GrantedDays);
