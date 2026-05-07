using ApprovalSystem.Application.Masters.Dtos;

namespace ApprovalSystem.Application.Masters.Services;

public interface IApprovalRouteAdminService
{
    Task<IReadOnlyList<RouteListItem>> ListAsync(Guid? applicantUserId, CancellationToken ct = default);
    Task<RouteDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task<Guid> CreateAsync(CreateRouteRequest request, CancellationToken ct = default);
    Task UpdateAsync(Guid id, UpdateRouteRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
