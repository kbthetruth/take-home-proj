using LiteraWorkflowEngine.Models;
using LiteraWorkflowEngine.Services;

namespace LiteraWorkflowEngine;

// --- Recommendation Templates ---
// In production, the LLM would generate these (see LlmStub.cs trust boundary).
// For the exercise, deterministic templates keyed by risk level.

/// <summary>
/// Core workflow orchestrator.
///
/// Coordinates: evidence retrieval -> risk evaluation -> approval gate ->
/// action execution -> audit logging.
///
/// Every run produces an audit event regardless of outcome.
/// Output is validated before returning.
/// </summary>
public static class Orchestrator
{
    private static readonly Dictionary<RiskLevel, string> Recommendations = new()
    {
        [RiskLevel.High] = "Do not approve yet. High-risk findings require compliance review and missing evidence must be provided.",
        [RiskLevel.Medium] = "Proceed with caution. Address findings before finalizing vendor approval.",
        [RiskLevel.Low] = "Evidence supports approval. Proceed with standard review process.",
    };

    public static WorkflowOutput RunWorkflow(WorkflowInput input)
    {
        // Validate at the system boundary -- defense in depth. Input validation catches
        // bad callers; output validation (step 8) catches bugs in our own pipeline.
        WorkflowInput.Validate(input);

        var riskLevel = RiskLevel.Low;
        var actionStatus = "blocked_pending_approval";

        try
        {
            // Step 2: Search evidence (tenant-scoped, with taint flagging)
            var evidence = EvidenceService.SearchEvidence(input.TenantId, input.Question);

            // Step 3: Evaluate risk (deterministic rules engine)
            var riskResult = RiskEvaluator.EvaluateRisk(evidence, input.RequestedAction);

            // Final risk = max(evidence-based risk, action's inherent risk).
            // This ensures high-risk actions like markVendorApproved are never
            // downgraded to low even when evidence looks clean.
            riskLevel = RiskEvaluator.MaxRisk(riskResult.RiskLevel, ActionRegistry.GetActionRisk(input.RequestedAction));

            // Step 4: Generate recommendation (template for now, LLM in production)
            var recommendation = Recommendations[riskLevel];

            // Step 5: Check approval gate
            var approvalDecision = ApprovalGate.RequestOrVerifyApproval(
                riskLevel,
                input.ApprovedBy,
                input.Role
            );

            var requiresApproval = riskLevel == RiskLevel.High;

            // Step 6: Execute action if approved
            if (approvalDecision == "approved")
            {
                ActionRegistry.ExecuteMockAction(input.RequestedAction, input.TenantId);
                actionStatus = "executed";
            }
            else
            {
                actionStatus = approvalDecision == "blocked_pending_approval"
                    ? "blocked_pending_approval"
                    : "blocked_unauthorized";
            }

            // Step 7: Write audit event (always, even on block)
            AuditService.WriteAuditEvent(
                tenantId: input.TenantId,
                userId: input.UserId,
                requestedAction: input.RequestedAction,
                riskLevel: riskLevel,
                decision: actionStatus,
                approvedBy: input.ApprovedBy,
                documentIds: evidence.Select(doc => doc.DocumentId).ToList()
            );

            // Step 8: Validate and return output
            var riskLevelString = riskLevel switch
            {
                RiskLevel.Low => "low",
                RiskLevel.Medium => "medium",
                RiskLevel.High => "high",
                _ => throw new InvalidOperationException($"Unknown risk level: {riskLevel}")
            };

            var output = new WorkflowOutput(
                RiskLevel: riskLevelString,
                Recommendation: recommendation,
                Reasons: riskResult.Reasons,
                Citations: riskResult.Citations,
                MissingEvidence: riskResult.MissingEvidence,
                RequiresApproval: requiresApproval,
                ActionStatus: actionStatus,
                TaintedEvidence: riskResult.TaintedEvidence
            );

            WorkflowOutput.Validate(output);
            return output;
        }
        catch (Exception)
        {
            // Audit on unexpected errors (e.g., unknown action, output validation failure).
            // If the error occurs after the happy-path audit write, this creates a second
            // event. Acceptable for the exercise; in production, use idempotency keys.
            var riskLevelString = riskLevel switch
            {
                RiskLevel.Low => "low",
                RiskLevel.Medium => "medium",
                RiskLevel.High => "high",
                _ => "low"
            };

            AuditService.WriteAuditEvent(
                tenantId: input.TenantId,
                userId: input.UserId,
                requestedAction: input.RequestedAction,
                riskLevel: riskLevel,
                decision: "blocked_pending_approval",
                approvedBy: input.ApprovedBy,
                documentIds: Array.Empty<string>()
            );

            throw;
        }
    }
}
