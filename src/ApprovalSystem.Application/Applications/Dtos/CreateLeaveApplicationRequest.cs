using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Applications.Dtos;

public record CreateLeaveApplicationRequest(
    LeaveType LeaveType,
    TakeUnit TakeUnit,
    DateOnly DateFrom,
    DateOnly DateTo,
    TimeOnly? TimeFrom,
    TimeOnly? TimeTo,
    string? Reason,
    string? Remarks);

public record UpdateLeaveApplicationRequest(
    LeaveType LeaveType,
    TakeUnit TakeUnit,
    DateOnly DateFrom,
    DateOnly DateTo,
    TimeOnly? TimeFrom,
    TimeOnly? TimeTo,
    string? Reason,
    string? Remarks);
