using ApprovalSystem.Application.Masters.Dtos;

namespace ApprovalSystem.Application.Masters.Services;

public interface ISystemSettingsService
{
    Task<SystemSettingsDto> GetAsync(CancellationToken ct = default);
    Task UpdateAsync(SystemSettingsDto request, CancellationToken ct = default);
}
