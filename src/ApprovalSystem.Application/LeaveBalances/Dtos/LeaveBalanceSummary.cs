namespace ApprovalSystem.Application.LeaveBalances.Dtos;

public record LeaveBalanceSummary(
    Guid UserId,
    DateOnly AsOf,
    int FiscalYear,
    decimal CarriedOverDays,
    decimal GrantedDaysYTD,
    decimal UsedDaysYTD,
    decimal RemainingDays,
    int RemainingMinutes);
