using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Tenants.Dtos;

namespace ApprovalSystem.Application.Tenants.Services;

public interface ITenantAdminService
{
    Task<PagedResult<TenantListItem>> ListAsync(TenantListQuery query, CancellationToken ct = default);
    Task<TenantDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task<Guid> CreateAsync(CreateTenantRequest request, CancellationToken ct = default);
    Task UpdateAsync(Guid id, UpdateTenantRequest request, CancellationToken ct = default);
    Task DeactivateAsync(Guid id, CancellationToken ct = default);
    Task<TenantStats> GetStatsAsync(Guid id, CancellationToken ct = default);
}
