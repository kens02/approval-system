using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Domain.Entities;
using ApprovalSystem.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ApprovalSystem.Infrastructure.Persistence;

public class ApprovalDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public ApprovalDbContext(DbContextOptions<ApprovalDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ApprovalRoute> ApprovalRoutes => Set<ApprovalRoute>();
    public DbSet<ApprovalRouteStep> ApprovalRouteSteps => Set<ApprovalRouteStep>();
    public DbSet<Domain.Entities.Application> Applications => Set<Domain.Entities.Application>();
    public DbSet<LeaveApplication> LeaveApplications => Set<LeaveApplication>();
    public DbSet<ApprovalStepLog> ApprovalStepLogs => Set<ApprovalStepLog>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TenantSequence> TenantSequences => Set<TenantSequence>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        ConfigureTenant(b);
        ConfigureUser(b);
        ConfigureApprovalRoute(b);
        ConfigureApprovalRouteStep(b);
        ConfigureApplication(b);
        ConfigureLeaveApplication(b);
        ConfigureApprovalStepLog(b);
        ConfigureLeaveBalance(b);
        ConfigureSystemSettings(b);
        ConfigureEmailTemplate(b);
        ConfigureEmailLog(b);
        ConfigureRefreshToken(b);
        ConfigureTenantSequence(b);

        ApplyTenantQueryFilters(b);
        ApplyEnumToStringConversions(b);
    }

    public override int SaveChanges()
    {
        ApplyTimestamps();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<EntityBase>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    private static void ConfigureTenant(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.ToTable("tenants");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });
    }

    private static void ConfigureUser(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.NameLast).HasMaxLength(50).IsRequired();
            e.Property(x => x.NameFirst).HasMaxLength(50).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Email).HasMaxLength(255).IsRequired();
            e.Property(x => x.Department).HasMaxLength(100);
            e.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
            e.Property(x => x.Roles).HasConversion<int>();
            e.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.IsActive });
        });
    }

    private static void ConfigureApprovalRoute(ModelBuilder b)
    {
        b.Entity<ApprovalRoute>(e =>
        {
            e.ToTable("approval_routes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.ApplicantUserId }).IsUnique();
        });
    }

    private static void ConfigureApprovalRouteStep(ModelBuilder b)
    {
        b.Entity<ApprovalRouteStep>(e =>
        {
            e.ToTable("approval_route_steps");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.RouteId, x.StepOrder }).IsUnique();
        });
    }

    private static void ConfigureApplication(ModelBuilder b)
    {
        b.Entity<Domain.Entities.Application>(e =>
        {
            e.ToTable("applications");
            e.HasKey(x => x.Id);
            e.Property(x => x.ApplicationNumber).HasMaxLength(15);
            e.HasIndex(x => new { x.TenantId, x.ApplicationNumber }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Status, x.CurrentStepOrder });
            e.HasIndex(x => new { x.TenantId, x.ApplicantUserId, x.SubmittedAt });
            e.HasIndex(x => x.ParentApplicationId);
        });
    }

    private static void ConfigureLeaveApplication(ModelBuilder b)
    {
        b.Entity<LeaveApplication>(e =>
        {
            e.ToTable("leave_applications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.Remarks).HasMaxLength(1000);
            e.Property(x => x.TotalDays).HasPrecision(5, 2);
            e.HasIndex(x => new { x.TenantId, x.ApplicationId }).IsUnique();
        });
    }

    private static void ConfigureApprovalStepLog(ModelBuilder b)
    {
        b.Entity<ApprovalStepLog>(e =>
        {
            e.ToTable("approval_step_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Comment).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ApplicationId, x.StepOrder });
        });
    }

    private static void ConfigureLeaveBalance(ModelBuilder b)
    {
        b.Entity<LeaveBalance>(e =>
        {
            e.ToTable("leave_balances");
            e.HasKey(x => x.Id);
            e.Property(x => x.CarryOverDays).HasPrecision(5, 2);
            e.Property(x => x.GrantedDays).HasPrecision(5, 2);
            e.HasIndex(x => new { x.TenantId, x.UserId, x.BalanceYear, x.BalanceMonth }).IsUnique();
        });
    }

    private static void ConfigureSystemSettings(ModelBuilder b)
    {
        b.Entity<SystemSettings>(e =>
        {
            e.ToTable("system_settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.MonthlyGrantDays).HasPrecision(5, 2);
            e.Property(x => x.MaxCarryoverDays).HasPrecision(5, 2);
            e.HasIndex(x => x.TenantId).IsUnique();
        });
    }

    private static void ConfigureEmailTemplate(ModelBuilder b)
    {
        b.Entity<EmailTemplate>(e =>
        {
            e.ToTable("email_templates");
            e.HasKey(x => x.Id);
            e.Property(x => x.SubjectTemplate).HasMaxLength(200).IsRequired();
            e.Property(x => x.BodyTemplate).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.RouteId, x.EventType }).IsUnique();
        });
    }

    private static void ConfigureEmailLog(ModelBuilder b)
    {
        b.Entity<EmailLog>(e =>
        {
            e.ToTable("email_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.ToEmail).HasMaxLength(255).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            e.Property(x => x.ErrorMessage).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.SentAt });
            e.HasIndex(x => new { x.Status, x.SentAt });
        });
    }

    private static void ConfigureRefreshToken(ModelBuilder b)
    {
        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
        });
    }

    private static void ConfigureTenantSequence(ModelBuilder b)
    {
        b.Entity<TenantSequence>(e =>
        {
            e.ToTable("tenant_sequences");
            e.HasKey(x => new { x.TenantId, x.YearMonth });
            e.Property(x => x.YearMonth).HasMaxLength(7).IsRequired();
        });
    }

    private void ApplyTenantQueryFilters(ModelBuilder b)
    {
        // ITenantOwned を実装するエンティティに自動的にテナントフィルタを適用
        b.Entity<User>().HasQueryFilter(u => u.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<ApprovalRoute>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<ApprovalRouteStep>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<Domain.Entities.Application>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId && !e.IsDeleted);
        b.Entity<LeaveApplication>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<ApprovalStepLog>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<LeaveBalance>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<SystemSettings>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<EmailTemplate>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
        b.Entity<EmailLog>().HasQueryFilter(e => e.TenantId == _tenantContext.CurrentTenantId);
    }

    private static void ApplyEnumToStringConversions(ModelBuilder b)
    {
        b.Entity<User>().Property(x => x.Roles).HasConversion<int>();
        b.Entity<ApprovalRouteStep>().Property(x => x.StepType).HasConversion<string>().HasMaxLength(20);
        b.Entity<Domain.Entities.Application>().Property(x => x.ApplicationType).HasConversion<string>().HasMaxLength(30);
        b.Entity<Domain.Entities.Application>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<LeaveApplication>().Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(30);
        b.Entity<LeaveApplication>().Property(x => x.TakeUnit).HasConversion<string>().HasMaxLength(10);
        b.Entity<ApprovalStepLog>().Property(x => x.StepType).HasConversion<string>().HasMaxLength(20);
        b.Entity<ApprovalStepLog>().Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
        b.Entity<EmailTemplate>().Property(x => x.EventType).HasConversion<string>().HasMaxLength(30);
        b.Entity<EmailLog>().Property(x => x.EventType).HasConversion<string>().HasMaxLength(30);
        b.Entity<EmailLog>().Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
    }
}
