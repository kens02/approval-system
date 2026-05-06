using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class ApprovalRouteStep : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RouteId { get; set; }
    public int StepOrder { get; set; }
    public StepType StepType { get; set; }
    public Guid AssigneeUserId { get; set; }
}
