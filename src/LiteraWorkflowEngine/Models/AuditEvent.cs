namespace LiteraWorkflowEngine.Models;

public record AuditEvent(
    string Id,
    string Timestamp,
    string TenantId,
    string UserId,
    string RequestedAction,
    RiskLevel RiskLevel,
    string Decision, // "executed", "blocked_pending_approval", "blocked_unauthorized"
    string? ApprovedBy,
    IReadOnlyList<string> DocumentIds
);
