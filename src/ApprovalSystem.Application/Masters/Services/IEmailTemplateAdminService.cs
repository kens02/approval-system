using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Masters.Services;

public interface IEmailTemplateAdminService
{
    Task<IReadOnlyList<EmailTemplateListItem>> ListAsync(
        Guid? routeId, EventType? eventType, CancellationToken ct = default);
    Task<EmailTemplateDetail> GetAsync(Guid id, CancellationToken ct = default);
    Task<Guid> CreateAsync(CreateEmailTemplateRequest request, CancellationToken ct = default);
    Task UpdateAsync(Guid id, UpdateEmailTemplateRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
