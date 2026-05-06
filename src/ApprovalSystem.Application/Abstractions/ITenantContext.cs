namespace ApprovalSystem.Application.Abstractions;

public interface ITenantContext
{
    // 現在のテナントID。SystemAdmin の場合は null（フィルタを適用しない）
    Guid? CurrentTenantId { get; }
    Guid? CurrentUserId { get; }
}
