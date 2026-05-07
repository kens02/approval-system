using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Notifications.Dtos;

namespace ApprovalSystem.Application.Notifications.Services;

public interface IEmailLogService
{
    Task<PagedResult<EmailLogListItem>> ListAsync(EmailLogQuery query, CancellationToken ct = default);
    Task<EmailLogDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task ResendAsync(Guid id, CancellationToken ct = default);
}
