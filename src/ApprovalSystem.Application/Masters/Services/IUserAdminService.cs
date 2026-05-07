using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Masters.Dtos;

namespace ApprovalSystem.Application.Masters.Services;

public interface IUserAdminService
{
    Task<PagedResult<UserListItem>> ListAsync(UserListQuery query, CancellationToken ct = default);
    Task<UserDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task<Guid> CreateAsync(CreateUserRequest request, CancellationToken ct = default);
    Task UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct = default);
    Task DeactivateAsync(Guid id, CancellationToken ct = default);
}
