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
        var yearMonth = submittedAtUtc.ToString("yyyy-MM");

        int seq;
        if (_db.Database.IsRelational())
        {
            // MySQL: INSERT ... ON DUPLICATE KEY UPDATE でアトミックにインクリメント。
            // 単一ステートメントなので行ロック不要。並列提出でも衝突しない。
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO tenant_sequences (`TenantId`, `YearMonth`, `LastSeq`)
                VALUES ({tenantId}, {yearMonth}, 1)
                ON DUPLICATE KEY UPDATE `LastSeq` = `LastSeq` + 1
                """, ct);

            seq = await _db.TenantSequences
                .Where(s => s.TenantId == tenantId && s.YearMonth == yearMonth)
                .Select(s => s.LastSeq)
                .SingleAsync(ct);
        }
        else
        {
            // InMemory（開発・テスト用）: LINQ で既存最大値を取得してインクリメント。
            // EF Core InMemory は生 SQL 非対応のためフォールバック。
            var prefix = $"{yearMonth}-";
            var existingNumbers = await _db.Applications
                .IgnoreQueryFilters()
                .Where(a => a.TenantId == tenantId && a.ApplicationNumber != null && a.ApplicationNumber.StartsWith(prefix))
                .Select(a => a.ApplicationNumber)
                .ToListAsync(ct);

            seq = existingNumbers
                .Select(n => n != null && int.TryParse(n[prefix.Length..], out var v) ? v : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;
        }

        return $"{yearMonth}-{seq:0000}";
    }
}
