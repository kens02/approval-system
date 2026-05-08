namespace ApprovalSystem.Domain.Entities;

public class RefreshToken : EntityBase
{
    public Guid UserId { get; set; }
    public Guid? TenantId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsRevoked => RevokedAt.HasValue;
}
