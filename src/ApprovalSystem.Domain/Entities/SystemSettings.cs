namespace ApprovalSystem.Domain.Entities;

public class SystemSettings : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public decimal MonthlyGrantDays { get; set; } = 2.00m;
    public decimal MaxCarryoverDays { get; set; } = 30.00m;
    public int WorkMinutesPerDay { get; set; } = 465;
    public int FiscalYearStartMonth { get; set; } = 4;
}
