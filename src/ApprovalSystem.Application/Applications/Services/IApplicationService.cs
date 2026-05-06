using ApprovalSystem.Application.Applications.Dtos;

namespace ApprovalSystem.Application.Applications.Services;

public interface IApplicationService
{
    Task<Guid> CreateLeaveAsync(CreateLeaveApplicationRequest request, CancellationToken ct = default);
    Task UpdateLeaveAsync(Guid id, UpdateLeaveApplicationRequest request, CancellationToken ct = default);
    Task CancelAsync(Guid id, CancellationToken ct = default);
    Task<ApplicationDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<ApplicationListItem>> ListAsync(ApplicationListQuery query, CancellationToken ct = default);
}

public interface ISubmitService
{
    Task<string> SubmitAsync(Guid id, CancellationToken ct = default);
}
