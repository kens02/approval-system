using ApprovalSystem.Domain.Entities;

namespace ApprovalSystem.Application.Applications.Services;

public interface IApprovalRouteResolver
{
    // 申請者IDから適用するルートとステップ列を返す。未登録なら null。
    Task<RouteWithSteps?> ResolveAsync(Guid tenantId, Guid applicantUserId, CancellationToken ct = default);
}

public record RouteWithSteps(ApprovalRoute Route, IReadOnlyList<ApprovalRouteStep> Steps);
