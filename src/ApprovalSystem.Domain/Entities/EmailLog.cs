using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Domain.Entities;

public class EmailLog : EntityBase, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid? ApplicationId { get; set; }
    public EventType EventType { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public EmailSendStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
}
