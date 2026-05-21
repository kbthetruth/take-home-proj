namespace LiteraWorkflowEngine.Models;

public record ActionDefinition(
    string Name,
    RiskLevel InherentRisk,
    Func<string, Dictionary<string, object>, string> Execute
);
