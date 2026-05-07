using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Printing.Dtos;

public record PrintFormApplicant(
    string DisplayName,
    string Email,
    string? Department);

public record PrintFormLeave(
    LeaveType LeaveType,
    TakeUnit TakeUnit,
    DateOnly DateFrom,
    DateOnly DateTo,
    TimeOnly? TimeFrom,
    TimeOnly? TimeTo,
    int TotalMinutes,
    decimal TotalDays,
    string? Reason,
    string? Remarks);

public record PrintFormRouteStep(
    int StepOrder,
    StepType StepType,
    string AssigneeDisplayName,
    string Status,
    DateTime? ActionAt,
    string? Comment,
    bool IsProxy);

public record PrintFormDecision(
    string? DecidedBy,
    DateTime? DecidedAt,
    string? ClosedBy,
    DateTime? ClosedAt);

public record PrintFormData(
    string TenantName,
    string ApplicationNumber,
    ApplicationStatus Status,
    PrintFormApplicant Applicant,
    PrintFormLeave? Leave,
    IReadOnlyList<PrintFormRouteStep> Route,
    PrintFormDecision Decision);
