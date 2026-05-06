namespace ApprovalSystem.Domain.Entities;

public class LeaveBalance : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public int BalanceYear { get; set; }
    public int BalanceMonth { get; set; }
    public decimal CarryOverDays { get; set; }
    public decimal GrantedDays { get; set; }
    public int UsedMinutes { get; set; }
}
