using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

/// <summary>
/// LLM Service Stub -- Trust Boundary Documentation
///
/// THIS FILE IS INTENTIONALLY A STUB.
/// The exercise permits mocking AI output: "You may mock the AI/risk output
/// if your design makes the trust boundary clear."
///
/// ========================================================================
/// TRUST BOUNDARY
/// ========================================================================
///
/// In production, an LLM would be called at two points in the workflow:
///
/// 1. EVIDENCE ANALYSIS -- Summarize findings from retrieved documents.
///    The LLM reads evidence snippets and produces a structured summary.
///    This output is UNTRUSTED (same trust level as evidence itself).
///
/// 2. RISK SUGGESTION -- The LLM suggests a risk level based on its analysis.
///    This suggestion is advisory only. The deterministic rules engine in
///    RiskEvaluator.cs makes the final decision. The LLM can only RAISE risk from
///    the rules engine's assessment, never LOWER it.
///
/// 3. RECOMMENDATION TEXT -- Generate the human-readable recommendation string.
///    Currently hardcoded templates in the orchestrator. In production,
///    the LLM would generate context-specific language.
///
/// ========================================================================
/// WHY THIS BOUNDARY MATTERS (Regulated Context)
/// ========================================================================
///
/// In a regulated legal/compliance workflow:
/// - LLM output cannot be the sole basis for approving a high-risk action
/// - Deterministic rules provide an auditable, reproducible decision trail
/// - LLM hallucinations cannot lower risk or bypass approval gates
/// - All LLM-generated content would be logged for audit but never trusted
///   as authoritative evidence
///
/// ========================================================================
/// PRODUCTION INTEGRATION PATTERN
/// ========================================================================
///
/// - Call LLM via structured output (tool use / function calling)
/// - Validate response against schema before processing
/// - Reject raw text responses -- only accept structured JSON
/// - Rate limit and timeout LLM calls (30s max)
/// - Fall back to deterministic-only evaluation if LLM is unavailable
/// - Log LLM input/output for audit trail (sanitized, no PII)
/// </summary>
public static class LlmStub
{
    /// <summary>
    /// STUB: In production, this would call an LLM
    /// with structured output to analyze evidence and suggest a risk level.
    ///
    /// The returned risk level is ADVISORY -- the deterministic rules engine
    /// can only raise it, never lower it.
    /// </summary>
    public static (RiskLevel SuggestedRisk, string Reasoning) SuggestRisk(
        string evidenceSummary,
        string question)
    {
        // Mock: always returns medium as a baseline suggestion.
        // In production, this would be an actual LLM call with structured output.
        return (
            RiskLevel.Medium,
            "LLM stub -- in production, this would provide context-specific risk analysis."
        );
    }

    /// <summary>
    /// STUB: In production, this would generate a human-readable recommendation
    /// string tailored to the specific findings and context.
    /// </summary>
    public static string GenerateRecommendation(RiskLevel riskLevel, IReadOnlyList<string> reasons)
    {
        // Mock: returns empty string. Orchestrator uses template map instead.
        // In production, this would produce nuanced, context-specific language.
        return "";
    }
}
