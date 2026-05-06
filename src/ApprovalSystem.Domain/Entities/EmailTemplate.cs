using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class EmailTemplate : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid? RouteId { get; set; }
    public EventType EventType { get; set; }
    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
    public bool IsHtml { get; set; }
}
