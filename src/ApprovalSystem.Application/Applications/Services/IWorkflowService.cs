using ApprovalSystem.Application.Applications.Dtos;

namespace ApprovalSystem.Application.Applications.Services;

public interface IWorkflowService
{
    Task ApproveAsync(Guid applicationId, string? comment, CancellationToken ct = default);
    Task<RejectResponse> RejectAsync(Guid applicationId, string comment, CancellationToken ct = default);
    Task DecideAsync(Guid applicationId, string? comment, CancellationToken ct = default);
    Task<CloseResponse> CloseAsync(Guid applicationId, CancellationToken ct = default);
}
