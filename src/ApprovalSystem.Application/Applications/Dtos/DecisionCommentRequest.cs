namespace ApprovalSystem.Application.Applications.Dtos;

public record DecisionCommentRequest(string? Comment);

public record RejectResponse(Guid NewApplicationId, string NewApplicationNumber);

public record CloseResponse(Guid Id, string Status, DateTime ClosedAt);
