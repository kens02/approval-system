using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Masters.Dtos;

public record RouteListItem(
    Guid Id,
    string Name,
    Guid ApplicantUserId,
    string ApplicantDisplayName,
    int StepCount);

public record RouteStepDto(
    int StepOrder,
    StepType StepType,
    Guid AssigneeUserId,
    string? AssigneeDisplayName);

public record RouteDetail(
    Guid Id,
    string Name,
    Guid ApplicantUserId,
    string ApplicantDisplayName,
    IReadOnlyList<RouteStepDto> Steps);

public record CreateRouteRequest(
    string Name,
    Guid ApplicantUserId,
    IReadOnlyList<RouteStepInput> Steps);

public record UpdateRouteRequest(
    string Name,
    Guid ApplicantUserId,
    IReadOnlyList<RouteStepInput> Steps);

public record RouteStepInput(int StepOrder, StepType StepType, Guid AssigneeUserId);
