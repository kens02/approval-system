using ApprovalSystem.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ApprovalSystem.Infrastructure.Persistence;

// dotnet ef migrations add 用のデザインタイムファクトリ。
// 実行時には使われず、マイグレーション生成時にのみ利用される。
public class ApprovalDbContextFactory : IDesignTimeDbContextFactory<ApprovalDbContext>
{
    public ApprovalDbContext CreateDbContext(string[] args)
    {
        const string cs = "Server=localhost;Port=3306;Database=approval_system;User=approval;Password=approval;";
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseMySql(cs, new MySqlServerVersion(new Version(8, 0, 0)))
            .Options;
        return new ApprovalDbContext(options, new DesignTimeTenantContext());
    }
}

// マイグレーション生成時のみ使うヌル実装。クエリフィルタは動かない。
file sealed class DesignTimeTenantContext : ITenantContext
{
    public Guid? CurrentTenantId => null;
    public Guid? CurrentUserId => null;
}
