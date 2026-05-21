using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

// --- Append-Only Audit Log ---
// Every workflow run writes exactly one event, regardless of outcome.
// Events log document IDs and metadata only -- never raw evidence content (D8).
// GetAuditLog() returns copies to prevent external mutation.

public static class AuditService
{
    private static readonly List<AuditEvent> AuditLog = new();

    /// <summary>
    /// Writes an audit event. Called on every workflow run -- success, blocked, or error.
    /// Returns the event ID for correlation.
    /// </summary>
    public static string WriteAuditEvent(
        string tenantId,
        string userId,
        string requestedAction,
        RiskLevel riskLevel,
        string decision,
        string? approvedBy,
        IReadOnlyList<string> documentIds)
    {
        var auditEvent = new AuditEvent(
            Id: Guid.NewGuid().ToString(),
            Timestamp: DateTime.UtcNow.ToString("o"),
            TenantId: tenantId,
            UserId: userId,
            RequestedAction: requestedAction,
            RiskLevel: riskLevel,
            Decision: decision,
            ApprovedBy: approvedBy,
            DocumentIds: documentIds
        );

        AuditLog.Add(auditEvent);
        return auditEvent.Id;
    }

    /// <summary>
    /// Returns a read-only copy of the audit log.
    /// No external mutation possible.
    /// </summary>
    public static IReadOnlyList<AuditEvent> GetAuditLog()
    {
        return AuditLog.ToList().AsReadOnly();
    }

    /// <summary>
    /// Returns audit events for a specific tenant only (tenant-scoped reads).
    /// </summary>
    public static IReadOnlyList<AuditEvent> GetAuditLogForTenant(string tenantId)
    {
        return AuditLog.Where(e => e.TenantId == tenantId).ToList().AsReadOnly();
    }

    /// <summary>
    /// Clears the audit log. Only for testing -- would not exist in production.
    /// </summary>
    public static void ResetAuditLog()
    {
        AuditLog.Clear();
    }
}
