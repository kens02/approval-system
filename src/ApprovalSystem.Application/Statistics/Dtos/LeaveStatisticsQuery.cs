namespace ApprovalSystem.Application.Statistics.Dtos;

public enum StatisticsPeriodKind
{
    Fiscal,
    Calendar,
}

public record LeaveStatisticsQuery(
    StatisticsPeriodKind Period = StatisticsPeriodKind.Fiscal,
    int? Year = null,
    Guid? UserId = null,
    string? Department = null);
