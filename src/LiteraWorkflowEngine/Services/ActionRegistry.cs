using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

// --- Action Registry ---
// Dictionary<string, ActionDefinition> pattern (D6).
// Adding a new action (e.g., exportPrivilegedSummary for live follow-up)
// is a one-liner insertion into this registry.
//
// Each action declares its inherent risk level. The risk evaluator uses this
// alongside evidence-based risk to determine the final risk assessment.

public static class ActionRegistry
{
    private static readonly Dictionary<string, ActionDefinition> Registry = new()
    {
        ["markVendorApproved"] = new ActionDefinition(
            Name: "markVendorApproved",
            // Medium inherent risk: the action itself is significant but not dangerous.
            // Evidence gaps (missing SOC 2, contract issues) are what push it to high.
            InherentRisk: RiskLevel.Medium,
            Execute: (tenantId, context) =>
                $"Vendor approved for tenant {tenantId}. Status updated to APPROVED."
        ),

        // Live follow-up: uncomment to add exportPrivilegedSummary
        // ["exportPrivilegedSummary"] = new ActionDefinition(
        //     Name: "exportPrivilegedSummary",
        //     InherentRisk: RiskLevel.High,
        //     Execute: (tenantId, context) =>
        //         $"Privileged summary exported for tenant {tenantId}."
        // ),
    };

    /// <summary>
    /// Looks up an action by name. Returns null if not found.
    /// </summary>
    public static ActionDefinition? GetAction(string actionName)
    {
        return Registry.TryGetValue(actionName, out var action) ? action : null;
    }

    /// <summary>
    /// Executes a registered action. Throws if action is not found.
    /// In production, this would include idempotency checks (workflow run ID + action dedup key).
    /// </summary>
    public static string ExecuteMockAction(string actionName, string tenantId, Dictionary<string, object>? context = null)
    {
        var action = Registry.GetValueOrDefault(actionName);
        if (action == null)
        {
            throw new InvalidOperationException($"Unknown action: {actionName}");
        }
        return action.Execute(tenantId, context ?? new Dictionary<string, object>());
    }

    /// <summary>
    /// Returns the inherent risk level for an action, or Medium as default for unknown actions.
    /// </summary>
    public static RiskLevel GetActionRisk(string actionName)
    {
        return Registry.TryGetValue(actionName, out var action) ? action.InherentRisk : RiskLevel.Medium;
    }
}
