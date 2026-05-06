using ApprovalSystem.Application.Abstractions;

namespace ApprovalSystem.UnitTests;

public class TestTenantContext : ITenantContext
{
    public Guid? CurrentTenantId { get; set; }
    public Guid? CurrentUserId { get; set; }
}
