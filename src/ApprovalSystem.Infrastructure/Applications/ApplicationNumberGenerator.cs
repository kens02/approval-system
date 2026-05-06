using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalSystem.Infrastructure.Applications;

public class ApplicationNumberGenerator : IApplicationNumberGenerator
{
    private readonly ApprovalDbContext _db;

    public ApplicationNumberGenerator(ApprovalDbContext db)
    {
        _db = db;
    }

    public async Task<string> GenerateAsync(Guid tenantId, DateTime submittedAtUtc, CancellationToken ct = default)
    {
        var prefix = $"{submittedAtUtc:yyyy-MM}-";

        // 当該テナント・当該年月の最大連番を取得（IgnoreQueryFilters で IsDeleted も含めて衝突を避ける）
        var existingNumbers = await _db.Applications
            .IgnoreQueryFilters()
            .Where(a => a.TenantId == tenantId && a.ApplicationNumber.StartsWith(prefix))
            .Select(a => a.ApplicationNumber)
            .ToListAsync(ct);

        var max = existingNumbers
            .Select(n => int.TryParse(n[prefix.Length..], out var v) ? v : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}{(max + 1):0000}";
    }
}
