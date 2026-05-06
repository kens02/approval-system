namespace ApprovalSystem.Application.Applications.Services;

public interface IApplicationNumberGenerator
{
    Task<string> GenerateAsync(Guid tenantId, DateTime submittedAtUtc, CancellationToken ct = default);
}
