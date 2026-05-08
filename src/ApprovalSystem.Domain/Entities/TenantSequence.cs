namespace ApprovalSystem.Domain.Entities;

// テナント別・年月別の申請番号連番管理テーブル。
// MySQL では INSERT ... ON DUPLICATE KEY UPDATE でアトミックにインクリメントする。
public class TenantSequence
{
    public Guid TenantId { get; set; }
    public string YearMonth { get; set; } = string.Empty; // "yyyy-MM"
    public int LastSeq { get; set; }
}
