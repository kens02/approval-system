using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Applications.Dtos;

public record ApplicationDetail(
    Guid Id,
    string ApplicationNumber,
    ApplicationStatus Status,
    int CurrentStepOrder,
    ApplicantSummary Applicant,
    LeaveSummary? Leave,
    IReadOnlyList<RouteStepView> Route,
    IReadOnlyList<StepLogView> Logs,
    Guid? ParentApplicationId,
    DateTime? SubmittedAt,
    DateTime? DecidedAt,
    DateTime? ClosedAt);

public record ApplicantSummary(Guid Id, string DisplayName, string Email, string? Department);

public record RouteStepView(
    int StepOrder,
    StepType StepType,
    AssigneeSummary Assignee,
    string Status,                      // pending / approved / rejected / decided / skipped
    DateTime? ActionAt,
    string? Comment);

public record AssigneeSummary(Guid Id, string DisplayName, string Email);

public record StepLogView(
    int StepOrder,
    StepType StepType,
    StepAction Action,
    Guid AssigneeUserId,
    string AssigneeDisplayName,
    bool IsProxy,
    DateTime ActionAt,
    string? Comment);
