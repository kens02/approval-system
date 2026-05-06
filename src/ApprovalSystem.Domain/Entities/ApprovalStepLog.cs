using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class ApprovalStepLog : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ApplicationId { get; set; }
    public int StepOrder { get; set; }
    public StepType StepType { get; set; }
    public Guid AssigneeUserId { get; set; }
    public StepAction Action { get; set; }
    public bool IsProxy { get; set; }
    public DateTime ActionAt { get; set; }
    public string? Comment { get; set; }
    public bool IsCompleted { get; set; }
}
