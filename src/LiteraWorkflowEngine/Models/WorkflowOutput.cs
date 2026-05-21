using System.Text.Json.Serialization;

namespace LiteraWorkflowEngine.Models;

public record WorkflowOutput(
    string RiskLevel,
    string Recommendation,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<Citation> Citations,
    IReadOnlyList<string> MissingEvidence,
    bool RequiresApproval,
    string ActionStatus,
    IReadOnlyList<string> TaintedEvidence
)
{
    // --- Output validation ---
    // Matches the Zod output schema validation from the TypeScript version.
    // Validate our own pipeline output -- defense in depth.

    private static readonly HashSet<string> ValidRiskLevels = new() { "low", "medium", "high" };
    private static readonly HashSet<string> ValidActionStatuses = new()
    {
        "executed", "blocked_pending_approval", "blocked_unauthorized"
    };

    public static void Validate(WorkflowOutput output)
    {
        var errors = new List<string>();

        if (!ValidRiskLevels.Contains(output.RiskLevel))
            errors.Add($"Invalid riskLevel: '{output.RiskLevel}'");
        if (string.IsNullOrWhiteSpace(output.Recommendation))
            errors.Add("recommendation must not be empty");
        if (!ValidActionStatuses.Contains(output.ActionStatus))
            errors.Add($"Invalid actionStatus: '{output.ActionStatus}'");

        if (errors.Count > 0)
            throw new InvalidOperationException($"Output validation failed: {string.Join("; ", errors)}");
    }
}
