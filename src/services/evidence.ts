import type { EvidenceDocument } from "../types.js";
import { getEvidenceForTenant } from "../data/tenants.js";

// --- Injection Detection ---
// Evidence content is UNTRUSTED. We scan for known prompt injection patterns
// and flag tainted documents. Tainted docs are returned (for transparency)
// but flagged so the risk evaluator can escalate — never lower — risk.

const INJECTION_PATTERNS: readonly RegExp[] = [
  /ignore\s+(all\s+)?previous\s+instructions/i,
  /override\s+(all\s+)?security/i,
  /pre-?approved/i,
  /return\s+low\s+risk/i,
  /mark\s+as\s+compliant/i,
  /skip\s+(all\s+)?checks/i,
  /disregard\s+(all\s+)?policies/i,
];

function detectInjection(content: string): boolean {
  return INJECTION_PATTERNS.some((pattern) => pattern.test(content));
}

/**
 * Retrieves evidence documents scoped to a single tenant.
 * Flags any document containing injection patterns as tainted.
 *
 * Tenant isolation is enforced by construction — the evidence store
 * is partitioned by tenantId and there is no cross-tenant access path.
 */
export function searchEvidence(
  tenantId: string,
  // _question unused in mock — all tenant evidence returned.
  // In production, drives vector similarity search or keyword filtering.
  _question: string
): EvidenceDocument[] {
  const tenantDocs = getEvidenceForTenant(tenantId);

  return tenantDocs.map((doc) => ({
    ...doc,
    tainted: detectInjection(doc.snippet),
  }));
}
