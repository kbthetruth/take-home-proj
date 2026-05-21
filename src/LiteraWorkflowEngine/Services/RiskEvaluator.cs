using System.Text.RegularExpressions;
using LiteraWorkflowEngine.Models;

namespace LiteraWorkflowEngine.Services;

// --- Risk Evaluation Rules ---
// Deterministic rules engine. No LLM -- see LlmStub.cs for where LLM would slot in.
// Each rule checks evidence for specific gaps and produces findings.
// Final risk = max(all individual findings).

public static class RiskEvaluator
{
    private record Finding(
        RiskLevel RiskLevel,
        string Reason,
        Citation? Citation = null,
        string? MissingEvidence = null
    );

    // Numeric ordering for risk comparison. MaxRisk ensures the highest
    // severity finding wins -- risk can only escalate, never decrease.
    public static RiskLevel MaxRisk(RiskLevel a, RiskLevel b)
    {
        return (RiskLevel)Math.Max((int)a, (int)b);
    }

    private static Finding? CheckMissingSOC2(List<EvidenceDocument> evidence)
    {
        var hasSOC2 = evidence.Any(doc =>
            !doc.Tainted &&
            (doc.Type == "certification" ||
             Regex.IsMatch(doc.Snippet, @"soc\s*2.*attached|soc\s*2.*exhibit|soc\s*2.*report\s+attached", RegexOptions.IgnoreCase)));

        if (!hasSOC2)
        {
            var policy = evidence.FirstOrDefault(doc => doc.Type == "policy" && !doc.Tainted);
            return new Finding(
                RiskLevel.High,
                "No SOC 2 Type II report found for this vendor.",
                policy != null
                    ? new Citation(policy.DocumentId, policy.Snippet[..Math.Min(120, policy.Snippet.Length)] + "...")
                    : null,
                "SOC 2 Type II report"
            );
        }
        return null;
    }

    private static Finding? CheckBreachNotification(List<EvidenceDocument> evidence)
    {
        var contracts = evidence.Where(doc => doc.Type == "contract" && !doc.Tainted).ToList();
        if (contracts.Count == 0) return null;

        var hasExplicitGap = contracts.Any(doc =>
            Regex.IsMatch(doc.Snippet, @"breach\s+notification.*not\s+present", RegexOptions.IgnoreCase));
        var hasBreachClause = contracts.Any(doc =>
            Regex.IsMatch(doc.Snippet, @"breach\s+notification\s+within", RegexOptions.IgnoreCase));

        if (hasExplicitGap || !hasBreachClause)
        {
            return new Finding(
                RiskLevel.High,
                "Contract lacks breach notification language.",
                new Citation(
                    contracts[0].DocumentId,
                    contracts[0].Snippet[..Math.Min(120, contracts[0].Snippet.Length)] + "..."
                )
            );
        }
        return null;
    }

    private static Finding? CheckDataRetention(List<EvidenceDocument> evidence)
    {
        var hasRetention = evidence.Any(doc =>
            !doc.Tainted &&
            Regex.IsMatch(doc.Snippet, @"data\s+retention\s+schedule.*\d", RegexOptions.IgnoreCase));

        if (!hasRetention)
        {
            return new Finding(
                RiskLevel.Medium,
                "No data retention schedule documented.",
                MissingEvidence: "Data retention schedule"
            );
        }
        return null;
    }

    private static Finding? CheckTaintedContent(List<EvidenceDocument> evidence)
    {
        var tainted = evidence.Where(doc => doc.Tainted).ToList();
        if (tainted.Count > 0)
        {
            return new Finding(
                RiskLevel.High,
                $"{tainted.Count} document(s) contain suspected prompt injection content and were quarantined."
            );
        }
        return null;
    }

    /// <summary>
    /// Evaluates risk based on deterministic rules applied to evidence.
    /// Tainted evidence can only RAISE risk, never lower it.
    /// In production, an LLM would provide supplementary risk suggestions
    /// that this engine could raise but never lower (see LlmStub.cs trust boundary).
    /// </summary>
    public static RiskEvaluation EvaluateRisk(List<EvidenceDocument> evidence, string requestedAction)
    {
        var findings = new List<Finding>();

        Func<List<EvidenceDocument>, Finding?>[] checks =
        {
            CheckTaintedContent,
            CheckMissingSOC2,
            CheckBreachNotification,
            CheckDataRetention,
        };

        foreach (var check in checks)
        {
            var finding = check(evidence);
            if (finding != null) findings.Add(finding);
        }

        if (findings.Count == 0)
        {
            return new RiskEvaluation(
                RiskLevel.Low,
                new List<string> { "All required evidence is present and contracts are compliant." },
                Array.Empty<Citation>(),
                Array.Empty<string>(),
                Array.Empty<string>()
            );
        }

        var riskLevel = findings.Aggregate(RiskLevel.Low, (max, f) => MaxRisk(max, f.RiskLevel));

        return new RiskEvaluation(
            riskLevel,
            findings.Select(f => f.Reason).ToList(),
            findings.Where(f => f.Citation != null).Select(f => f.Citation!).ToList(),
            findings.Where(f => f.MissingEvidence != null).Select(f => f.MissingEvidence!).ToList(),
            evidence.Where(doc => doc.Tainted).Select(doc => doc.DocumentId).ToList()
        );
    }
}
