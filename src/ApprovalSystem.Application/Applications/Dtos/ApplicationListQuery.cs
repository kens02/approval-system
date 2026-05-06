using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Applications.Dtos;

public record ApplicationListQuery(
    ApplicationStatus? Status = null,
    Guid? ApplicantUserId = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    int Page = 1,
    int PageSize = 20);
