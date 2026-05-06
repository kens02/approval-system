using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class Application : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public string ApplicationNumber { get; set; } = string.Empty;
    public Guid ApplicantUserId { get; set; }
    public ApplicationType ApplicationType { get; set; } = ApplicationType.LeaveAnnualPaid;
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public int CurrentStepOrder { get; set; }
    public Guid? ParentApplicationId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedByUserId { get; set; }
}
