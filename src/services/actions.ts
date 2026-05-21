import type { ActionDefinition, RiskLevel } from "../types.js";

// --- Action Registry ---
// Record<string, ActionDefinition> pattern (D6).
// Adding a new action (e.g., exportPrivilegedSummary for live follow-up)
// is a one-liner insertion into this registry.
//
// Each action declares its inherent risk level. The risk evaluator uses this
// alongside evidence-based risk to determine the final risk assessment.

const actionRegistry: Record<string, ActionDefinition> = {
  markVendorApproved: {
    name: "markVendorApproved",
    // Medium inherent risk: the action itself is significant but not dangerous.
    // Evidence gaps (missing SOC 2, contract issues) are what push it to high.
    inherentRisk: "medium",
    execute: (tenantId: string, _context: Record<string, unknown>): string => {
      // Mock action — in production this would update a vendor record in the database
      return `Vendor approved for tenant ${tenantId}. Status updated to APPROVED.`;
    },
  },

  // Live follow-up: uncomment to add exportPrivilegedSummary
  // exportPrivilegedSummary: {
  //   name: "exportPrivilegedSummary",
  //   inherentRisk: "high",
  //   execute: (tenantId, _context) => {
  //     return `Privileged summary exported for tenant ${tenantId}.`;
  //   },
  // },
};

/**
 * Looks up an action by name. Returns undefined if not found.
 */
export function getAction(actionName: string): ActionDefinition | undefined {
  return actionRegistry[actionName];
}

/**
 * Executes a registered action. Throws if action is not found.
 * In production, this would include idempotency checks (workflow run ID + action dedup key).
 */
export function executeMockAction(
  actionName: string,
  tenantId: string,
  context: Record<string, unknown> = {}
): string {
  const action = actionRegistry[actionName];
  if (!action) {
    throw new Error(`Unknown action: ${actionName}`);
  }
  return action.execute(tenantId, context);
}

/**
 * Returns the inherent risk level for an action, or "medium" as default for unknown actions.
 */
export function getActionRisk(actionName: string): RiskLevel {
  return actionRegistry[actionName]?.inherentRisk ?? "medium";
}
