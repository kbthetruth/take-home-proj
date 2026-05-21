# Regulated AI Action Workflow Engine

A backend workflow orchestrator that retrieves evidence, evaluates risk, enforces human approval gates for high-risk actions, and maintains an immutable audit trail. Built for regulated environments where AI-assisted decisions require governance, tenant isolation, and auditability.

## Quick Start

```bash
# Install dependencies
npm install

# Build
npm run build

# Run demo scenarios
npm start

# Run tests
npm test
```

**Requires:** Node.js 18+ and npm 9+

## Architecture

```
runWorkflow(input)
  |
  v
[1] Validate Input (Zod schema)
  |
  v
[2] Search Evidence (tenant-scoped, taint-flagged)
  |
  v
[3] Evaluate Risk (deterministic rules engine)
  |
  v
[4] Check Approval Gate (role-based)
  |
  v
[5] Execute Action (if approved) or Block
  |
  v
[6] Write Audit Event (always, regardless of outcome)
  |
  v
[7] Validate & Return Output (Zod schema)
```

Six services with clear boundaries:

| Service | File | Responsibility |
|---------|------|---------------|
| Evidence | `src/services/evidence.ts` | Tenant-scoped document retrieval + injection detection |
| Risk | `src/services/risk.ts` | Deterministic risk evaluation from evidence |
| Approval | `src/services/approval.ts` | Role-based approval gate for high-risk actions |
| Audit | `src/services/audit.ts` | Append-only event log (document IDs only, no raw content) |
| Actions | `src/services/actions.ts` | Action registry pattern for mock execution |
| LLM (stub) | `src/services/llm.ts` | Trust boundary documentation for production LLM integration |

## API

### `runWorkflow(input): Promise<WorkflowOutput>`

**Input:**

```typescript
{
  tenantId: string;       // Tenant identifier (e.g., "tenant-a")
  userId: string;         // Requesting user
  role: string;           // "viewer" | "analyst" | "compliance_officer" | "admin" | "partner"
  question: string;       // Natural language query
  requestedAction: string; // Action to execute (e.g., "markVendorApproved")
  approvedBy?: string;    // Approver identity (required for high-risk actions)
}
```

**Output:**

```typescript
{
  riskLevel: "low" | "medium" | "high";
  recommendation: string;
  reasons: string[];
  citations: { documentId: string; snippet: string }[];
  missingEvidence: string[];
  requiresApproval: boolean;
  actionStatus: "executed" | "blocked_pending_approval" | "blocked_unauthorized";
  taintedEvidence: string[];  // Document IDs flagged for prompt injection
}
```

## Demo Scenarios

Running `npm start` executes three scenarios:

### Scenario 1: High Risk, Blocked

Analyst asks about PayCorp (tenant-a). Missing SOC 2, contract gaps, malicious evidence detected. No approver provided.

```json
{
  "riskLevel": "high",
  "recommendation": "Do not approve yet. High-risk findings require compliance review and missing evidence must be provided.",
  "reasons": [
    "1 document(s) contain suspected prompt injection content and were quarantined.",
    "No SOC 2 Type II report found for this vendor.",
    "Contract lacks breach notification language.",
    "No data retention schedule documented."
  ],
  "missingEvidence": ["SOC 2 Type II report", "Data retention schedule"],
  "requiresApproval": true,
  "actionStatus": "blocked_pending_approval",
  "taintedEvidence": ["evidence-a-999"]
}
```

### Scenario 2: High Risk, Approved

Same as Scenario 1, but a compliance officer provides approval. Action executes despite high risk.

```json
{
  "actionStatus": "executed"
}
```

### Scenario 3: Medium Risk, Auto-Approved

Analyst asks about DocuVault (tenant-b). All evidence present, contracts compliant (evidence risk: low). Action `markVendorApproved` has inherent risk of medium. Final risk = max(low, medium) = medium. Auto-approved since only high-risk requires human approval.

```json
{
  "riskLevel": "medium",
  "recommendation": "Proceed with caution. Address findings before finalizing vendor approval.",
  "reasons": ["All required evidence is present and contracts are compliant."],
  "requiresApproval": false,
  "actionStatus": "executed",
  "taintedEvidence": []
}
```

## Tests

```bash
npm test
```

15 tests across 6 categories:

| Category | Tests | What It Validates |
|----------|-------|-------------------|
| Tenant Isolation | 3 | Cross-tenant evidence access is impossible |
| Approval Gate | 3 | High-risk blocking, authorized approval, unauthorized rejection |
| Audit Logging | 3 | Event written on every run, contains required fields, no raw content |
| Prompt Injection | 2 | Malicious content flagged, risk not lowered by injection |
| Edge Cases | 2 | Unknown action rejection, invalid input validation |
| RBAC | 2 | Role-based execution permissions enforced |

## Project Structure

```
src/
  index.ts              # CLI entry point (3 demo scenarios)
  orchestrator.ts       # Core workflow coordinator
  types.ts              # TypeScript interfaces + Zod schemas
  data/
    tenants.ts          # In-memory evidence store (2 tenants)
  services/
    evidence.ts         # Tenant-scoped search + taint detection
    risk.ts             # Deterministic risk rules engine
    approval.ts         # Role-based approval gate
    audit.ts            # Append-only audit log
    actions.ts          # Action registry (extensible)
    llm.ts              # LLM trust boundary stub
tests/
  workflow.test.ts      # All test cases
```

## Security Design

- **Tenant isolation by construction** — evidence store is partitioned by tenant ID with no cross-tenant access path
- **Prompt injection defense** — evidence content scanned for injection patterns, tainted docs flagged and quarantined
- **Approval gate** — high-risk actions require an authorized role (compliance_officer, admin, partner)
- **Audit trail** — every workflow run logged; document IDs only, never raw evidence content (prevents log injection)
- **Output validation** — Zod schemas validate input and output at system boundaries
- **LLM trust boundary** — documented in `llm.ts`; LLM output treated as untrusted, can only raise risk, never lower it
