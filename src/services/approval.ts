import type { RiskLevel, Role } from "../types.js";
import { canApproveHighRisk } from "../types.js";

export type ApprovalDecision =
  | "approved"
  | "blocked_pending_approval"
  | "blocked_unauthorized";

/**
 * Determines whether an action can proceed based on risk level and caller's role.
 *
 * - LOW/MEDIUM risk: approved automatically (no approver needed)
 * - HIGH risk + no approvedBy: blocked pending approval
 * - HIGH risk + approvedBy + authorized role: approved
 *   (In production, approver identity would be resolved separately from the
 *   requesting user to enforce separation of duties — see THREAT_NOTES.md)
 * - HIGH risk + approvedBy + unauthorized role: blocked
 */
export function requestOrVerifyApproval(
  riskLevel: RiskLevel,
  approvedBy: string | undefined,
  role: Role
): ApprovalDecision {
  if (riskLevel !== "high") {
    return "approved";
  }

  // High-risk path
  if (!approvedBy) {
    return "blocked_pending_approval";
  }

  if (canApproveHighRisk(role)) {
    return "approved";
  }

  return "blocked_unauthorized";
}
