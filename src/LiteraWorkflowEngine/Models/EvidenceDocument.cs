namespace LiteraWorkflowEngine.Models;

public record EvidenceDocument(
    string DocumentId,
    string TenantId,
    string Type, // "policy", "contract", "certification", "other"
    string Title,
    string Snippet,
    bool Tainted
);
