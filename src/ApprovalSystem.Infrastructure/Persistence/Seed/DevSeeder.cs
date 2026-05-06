using ApprovalSystem.Application.Auth;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Persistence.Seed;

// 開発環境用のデモシード。Production では呼び出さない。
public static class DevSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApprovalDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        // EnsureCreated は InMemory / 未マイグレーションDB 両方で動作
        await db.Database.EnsureCreatedAsync();

        // 既にテナントがあればスキップ
        if (await db.Tenants.IgnoreQueryFilters().AnyAsync())
        {
            return;
        }

        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            Name = "デモ組織",
            Code = "demo",
            IsActive = true,
        });

        // システム管理者（tenant_id = null）
        db.Users.Add(new User
        {
            TenantId = null,
            NameLast = "Sys",
            NameFirst = "Admin",
            DisplayName = "システム管理者",
            Email = "admin@system.local",
            PasswordHash = hasher.Hash("Admin123!"),
            Roles = UserRole.SystemAdmin,
            IsActive = true,
        });

        // テナント所属の一般ユーザー
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "山田",
            NameFirst = "太郎",
            DisplayName = "山田 太郎",
            Email = "yamada@demo.local",
            Department = "営業部",
            PasswordHash = hasher.Hash("Demo123!"),
            Roles = UserRole.Applicant | UserRole.Approver,
            IsActive = true,
        });

        // 時間管理者
        db.Users.Add(new User
        {
            TenantId = tenantId,
            NameLast = "鈴木",
            NameFirst = "花子",
            DisplayName = "鈴木 花子",
            Email = "suzuki@demo.local",
            Department = "総務部",
            PasswordHash = hasher.Hash("Demo123!"),
            Roles = UserRole.Applicant | UserRole.Decider | UserRole.TimeManager,
            IsActive = true,
        });

        await db.SaveChangesAsync();
    }
}
