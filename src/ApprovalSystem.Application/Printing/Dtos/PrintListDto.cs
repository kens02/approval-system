using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Printing.Dtos;

public record PrintListHeader(
    string TenantName,
    DateTime GeneratedAt,
    DateOnly? PeriodFrom,
    DateOnly? PeriodTo);

public record PrintListRow(
    string ApplicationNumber,
    string ApplicantDisplayName,
    string? Department,
    DateOnly? DateFrom,
    DateOnly? DateTo,
    decimal TotalDays,
    ApplicationStatus Status,
    DateTime? SubmittedAt,
    DateTime? DecidedAt);

public record PrintListData(
    PrintListHeader Header,
    IReadOnlyList<PrintListRow> Rows);

public record PrintListQuery(
    StatisticsPeriodKindForPrint Period = StatisticsPeriodKindForPrint.Fiscal,
    int? Year = null,
    Guid? ApplicantUserId = null,
    ApplicationStatus? Status = null);

public enum StatisticsPeriodKindForPrint
{
    Fiscal,
    Calendar,
}
