import { WorkflowInputSchema, WorkflowOutputSchema } from "./types.js";
import type { WorkflowInput, WorkflowOutput, RiskLevel } from "./types.js";
import { searchEvidence } from "./services/evidence.js";
import { evaluateRisk, maxRisk } from "./services/risk.js";
import { requestOrVerifyApproval } from "./services/approval.js";
import { writeAuditEvent } from "./services/audit.js";
import { executeMockAction, getActionRisk } from "./services/actions.js";

// --- Recommendation Templates ---
// In production, the LLM would generate these (see llm.ts trust boundary).
// For the exercise, deterministic templates keyed by risk level.

const RECOMMENDATIONS: Record<RiskLevel, string> = {
  high: "Do not approve yet. High-risk findings require compliance review and missing evidence must be provided.",
  medium: "Proceed with caution. Address findings before finalizing vendor approval.",
  low: "Evidence supports approval. Proceed with standard review process.",
};

/**
 * Core workflow orchestrator.
 *
 * Coordinates: evidence retrieval -> risk evaluation -> approval gate ->
 * action execution -> audit logging.
 *
 * Every run produces an audit event regardless of outcome.
 * Output is validated against the Zod schema before returning.
 */
// Async signature: evidence search and LLM calls would be async in production
export async function runWorkflow(input: WorkflowInput): Promise<WorkflowOutput> {
  // Validate at the system boundary — defense in depth. Input validation catches
  // bad callers; output validation (step 8) catches bugs in our own pipeline.
  const validated = WorkflowInputSchema.parse(input);

  let riskLevel: RiskLevel = "low";
  let actionStatus: WorkflowOutput["actionStatus"] = "blocked_pending_approval";

  try {
    // Step 2: Search evidence (tenant-scoped, with taint flagging)
    const evidence = searchEvidence(validated.tenantId, validated.question);

    // Step 3: Evaluate risk (deterministic rules engine)
    const riskResult = evaluateRisk(evidence, validated.requestedAction);

    // Final risk = max(evidence-based risk, action's inherent risk).
    // This ensures high-risk actions like markVendorApproved are never
    // downgraded to low even when evidence looks clean.
    riskLevel = maxRisk(riskResult.riskLevel, getActionRisk(validated.requestedAction));

    // Step 4: Generate recommendation (template for now, LLM in production)
    const recommendation = RECOMMENDATIONS[riskLevel];

    // Step 5: Check approval gate
    const approvalDecision = requestOrVerifyApproval(
      riskLevel,
      validated.approvedBy,
      validated.role
    );

    const requiresApproval = riskLevel === "high";

    // Step 6: Execute action if approved
    if (approvalDecision === "approved") {
      executeMockAction(validated.requestedAction, validated.tenantId);
      actionStatus = "executed";
    } else {
      actionStatus = approvalDecision === "blocked_pending_approval"
        ? "blocked_pending_approval"
        : "blocked_unauthorized";
    }

    // Step 7: Write audit event (always, even on block)
    writeAuditEvent({
      tenantId: validated.tenantId,
      userId: validated.userId,
      requestedAction: validated.requestedAction,
      riskLevel,
      decision: actionStatus,
      approvedBy: validated.approvedBy ?? null,
      documentIds: evidence.map((doc) => doc.documentId),
    });

    // Step 8: Validate and return output
    const output: WorkflowOutput = {
      riskLevel,
      recommendation,
      reasons: riskResult.reasons,
      citations: riskResult.citations,
      missingEvidence: riskResult.missingEvidence,
      requiresApproval,
      actionStatus,
      taintedEvidence: riskResult.taintedEvidence,
    };

    return WorkflowOutputSchema.parse(output);
  } catch (error) {
    // Audit on unexpected errors (e.g., unknown action, output validation failure).
    // If the error occurs after the happy-path audit write, this creates a second
    // event. Acceptable for the exercise; in production, use idempotency keys.
    writeAuditEvent({
      tenantId: validated.tenantId,
      userId: validated.userId,
      requestedAction: validated.requestedAction,
      riskLevel,
      decision: "blocked_pending_approval",
      approvedBy: validated.approvedBy ?? null,
      documentIds: [],
    });

    throw error;
  }
}
