using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Applications.Dtos;

public record ApplicationListItem(
    Guid Id,
    string ApplicationNumber,
    Guid ApplicantUserId,
    string ApplicantDisplayName,
    ApplicationStatus Status,
    int CurrentStepOrder,
    LeaveSummary? Leave,
    DateTime? SubmittedAt);

public record LeaveSummary(
    LeaveType LeaveType,
    TakeUnit TakeUnit,
    DateOnly DateFrom,
    DateOnly DateTo,
    TimeOnly? TimeFrom,
    TimeOnly? TimeTo,
    int TotalMinutes,
    decimal TotalDays);
