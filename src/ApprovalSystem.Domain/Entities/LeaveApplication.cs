using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class LeaveApplication : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ApplicationId { get; set; }
    public LeaveType LeaveType { get; set; } = LeaveType.AnnualPaidLeave;
    public TakeUnit TakeUnit { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public TimeOnly? TimeFrom { get; set; }
    public TimeOnly? TimeTo { get; set; }
    public int TotalMinutes { get; set; }
    public decimal TotalDays { get; set; }
    public string? Reason { get; set; }
    public string? Remarks { get; set; }
}
