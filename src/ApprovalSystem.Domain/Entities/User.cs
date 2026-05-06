using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class User : EntityBase
{
    // システム管理者は null（プラットフォーム横断）。それ以外は所属テナントID
    public Guid? TenantId { get; set; }
    public string NameLast { get; set; } = string.Empty;
    public string NameFirst { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Department { get; set; }
    public UserRole Roles { get; set; } = UserRole.Applicant;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
