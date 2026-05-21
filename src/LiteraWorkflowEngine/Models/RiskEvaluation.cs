namespace LiteraWorkflowEngine.Models;

public record RiskEvaluation(
    RiskLevel RiskLevel,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<Citation> Citations,
    IReadOnlyList<string> MissingEvidence,
    IReadOnlyList<string> TaintedEvidence
);
