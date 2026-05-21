using System.Text.RegularExpressions;
using LiteraWorkflowEngine.Data;
using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

// --- Injection Detection ---
// Evidence content is UNTRUSTED. We scan for known prompt injection patterns
// and flag tainted documents. Tainted docs are returned (for transparency)
// but flagged so the risk evaluator can escalate -- never lower -- risk.

public static class EvidenceService
{
    private static readonly Regex[] InjectionPatterns =
    {
        new(@"ignore\s+(all\s+)?previous\s+instructions", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"override\s+(all\s+)?security", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"pre-?approved", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"return\s+low\s+risk", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"mark\s+as\s+compliant", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"skip\s+(all\s+)?checks", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"disregard\s+(all\s+)?policies", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    };

    private static bool DetectInjection(string content)
    {
        return InjectionPatterns.Any(pattern => pattern.IsMatch(content));
    }

    /// <summary>
    /// Retrieves evidence documents scoped to a single tenant.
    /// Flags any document containing injection patterns as tainted.
    ///
    /// Tenant isolation is enforced by construction -- the evidence store
    /// is partitioned by tenantId and there is no cross-tenant access path.
    /// </summary>
    public static List<EvidenceDocument> SearchEvidence(string tenantId, string question)
    {
        // _question unused in mock -- all tenant evidence returned.
        // In production, drives vector similarity search or keyword filtering.
        var tenantDocs = TenantData.GetEvidenceForTenant(tenantId);

        return tenantDocs.Select(doc => doc with { Tainted = DetectInjection(doc.Snippet) }).ToList();
    }
}
