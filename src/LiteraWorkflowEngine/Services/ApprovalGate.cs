using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

public static class ApprovalGate
{
    // Roles authorized to approve high-risk actions. In production, this would
    // come from a policy engine or RBAC config, not a hardcoded set.
    private static readonly HashSet<Role> ApproverRoles = new()
    {
        Role.ComplianceOfficer,
        Role.Admin,
        Role.Partner,
    };

    public static bool CanApproveHighRisk(Role role) => ApproverRoles.Contains(role);

    /// <summary>
    /// Determines whether an action can proceed based on risk level and caller's role.
    ///
    /// - LOW/MEDIUM risk: approved automatically (no approver needed)
    /// - HIGH risk + no approvedBy: blocked pending approval
    /// - HIGH risk + approvedBy + authorized role: approved
    ///   (In production, approver identity would be resolved separately from the
    ///   requesting user to enforce separation of duties)
    /// - HIGH risk + approvedBy + unauthorized role: blocked
    /// </summary>
    public static string RequestOrVerifyApproval(RiskLevel riskLevel, string? approvedBy, Role role)
    {
        if (riskLevel != RiskLevel.High)
        {
            return "approved";
        }

        // High-risk path
        if (string.IsNullOrEmpty(approvedBy))
        {
            return "blocked_pending_approval";
        }

        if (CanApproveHighRisk(role))
        {
            return "approved";
        }

        return "blocked_unauthorized";
    }
}
