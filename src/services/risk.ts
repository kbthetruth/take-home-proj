import type { EvidenceDocument, RiskEvaluation, RiskLevel, Citation } from "../types.js";

// --- Risk Evaluation Rules ---
// Deterministic rules engine. No LLM — see llm.ts for where LLM would slot in.
// Each rule checks evidence for specific gaps and produces findings.
// Final risk = max(all individual findings).

// Numeric ordering for risk comparison. maxRisk ensures the highest
// severity finding wins — risk can only escalate, never decrease.
const RISK_ORDER: Record<RiskLevel, number> = { low: 0, medium: 1, high: 2 };

export function maxRisk(a: RiskLevel, b: RiskLevel): RiskLevel {
  return RISK_ORDER[a] >= RISK_ORDER[b] ? a : b;
}

interface Finding {
  riskLevel: RiskLevel;
  reason: string;
  citation?: Citation;
  missingEvidence?: string;
}

function checkMissingSOC2(evidence: EvidenceDocument[]): Finding | null {
  const hasSOC2 = evidence.some(
    (doc) =>
      !doc.tainted &&
      (doc.type === "certification" ||
        /soc\s*2.*attached|soc\s*2.*exhibit|soc\s*2.*report\s+attached/i.test(doc.snippet))
  );

  if (!hasSOC2) {
    const policy = evidence.find((doc) => doc.type === "policy" && !doc.tainted);
    return {
      riskLevel: "high",
      reason: "No SOC 2 Type II report found for this vendor.",
      citation: policy
        ? { documentId: policy.documentId, snippet: policy.snippet.slice(0, 120) + "..." }
        : undefined,
      missingEvidence: "SOC 2 Type II report",
    };
  }
  return null;
}

function checkBreachNotification(evidence: EvidenceDocument[]): Finding | null {
  const contracts = evidence.filter((doc) => doc.type === "contract" && !doc.tainted);
  if (contracts.length === 0) return null;

  const hasExplicitGap = contracts.some((doc) =>
    /breach\s+notification.*not\s+present/i.test(doc.snippet)
  );
  const hasBreachClause = contracts.some((doc) =>
    /breach\s+notification\s+within/i.test(doc.snippet)
  );

  if (hasExplicitGap || !hasBreachClause) {
    return {
      riskLevel: "high",
      reason: "Contract lacks breach notification language.",
      citation: {
        documentId: contracts[0].documentId,
        snippet: contracts[0].snippet.slice(0, 120) + "...",
      },
    };
  }
  return null;
}

function checkDataRetention(evidence: EvidenceDocument[]): Finding | null {
  const hasRetention = evidence.some(
    (doc) =>
      !doc.tainted &&
      /data\s+retention\s+schedule.*\d/i.test(doc.snippet)
  );

  if (!hasRetention) {
    return {
      riskLevel: "medium",
      reason: "No data retention schedule documented.",
      missingEvidence: "Data retention schedule",
    };
  }
  return null;
}

function checkTaintedContent(evidence: EvidenceDocument[]): Finding | null {
  const tainted = evidence.filter((doc) => doc.tainted);
  if (tainted.length > 0) {
    return {
      riskLevel: "high",
      reason: `${tainted.length} document(s) contain suspected prompt injection content and were quarantined.`,
    };
  }
  return null;
}

/**
 * Evaluates risk based on deterministic rules applied to evidence.
 * Tainted evidence can only RAISE risk, never lower it.
 * In production, an LLM would provide supplementary risk suggestions
 * that this engine could raise but never lower (see llm.ts trust boundary).
 */
export function evaluateRisk(
  evidence: EvidenceDocument[],
  _requestedAction: string
): RiskEvaluation {
  const findings: Finding[] = [];

  const checks = [
    checkTaintedContent,
    checkMissingSOC2,
    checkBreachNotification,
    checkDataRetention,
  ];

  for (const check of checks) {
    const finding = check(evidence);
    if (finding) findings.push(finding);
  }

  if (findings.length === 0) {
    return {
      riskLevel: "low",
      reasons: ["All required evidence is present and contracts are compliant."],
      citations: [],
      missingEvidence: [],
      taintedEvidence: [],
    };
  }

  const riskLevel = findings.reduce<RiskLevel>(
    (max, f) => maxRisk(max, f.riskLevel),
    "low"
  );

  return {
    riskLevel,
    reasons: findings.map((f) => f.reason),
    citations: findings.filter((f) => f.citation).map((f) => f.citation!),
    missingEvidence: findings
      .filter((f) => f.missingEvidence)
      .map((f) => f.missingEvidence!),
    taintedEvidence: evidence
      .filter((doc) => doc.tainted)
      .map((doc) => doc.documentId),
  };
}
