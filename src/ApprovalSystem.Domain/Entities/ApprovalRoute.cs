namespace ApprovalSystem.Domain.Entities;

public class ApprovalRoute : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid ApplicantUserId { get; set; }
}
