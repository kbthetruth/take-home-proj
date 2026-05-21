# Regulated AI Action Workflow Engine

A backend workflow orchestrator that retrieves evidence, evaluates risk, enforces human approval gates for high-risk actions, and maintains an immutable audit trail. Built for regulated environments where AI-assisted decisions require governance, tenant isolation, and auditability.

## Quick Start

```bash
# Build
dotnet build

# Run demo scenarios
dotnet run --project src/LiteraWorkflowEngine

# Run tests
dotnet test
```

**Requires:** .NET 8 SDK

## Architecture

```
RunWorkflow(input)
  |
  v
[1] Validate Input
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
[7] Validate & Return Output
```

Six services with clear boundaries:

| Service | File | Responsibility |
|---------|------|---------------|
| Evidence | `Services/EvidenceService.cs` | Tenant-scoped document retrieval + injection detection |
| Risk | `Services/RiskEvaluator.cs` | Deterministic risk evaluation from evidence |
| Approval | `Services/ApprovalGate.cs` | Role-based approval gate for high-risk actions |
| Audit | `Services/AuditService.cs` | Append-only event log (document IDs only, no raw content) |
| Actions | `Services/ActionRegistry.cs` | Action registry pattern for mock execution |
| LLM (stub) | `Services/LlmStub.cs` | Trust boundary documentation for production LLM integration |

## API

### `Orchestrator.RunWorkflow(input): WorkflowOutput`

**Input:**

```csharp
record WorkflowInput(
    string TenantId,
    string UserId,
    Role Role,
    string Question,
    string RequestedAction,
    string? ApprovedBy
);
```

**Output:**

```json
{
  "riskLevel": "high",
  "recommendation": "Do not approve yet...",
  "reasons": ["..."],
  "citations": [{ "documentId": "...", "snippet": "..." }],
  "missingEvidence": ["..."],
  "requiresApproval": true,
  "actionStatus": "blocked_pending_approval",
  "taintedEvidence": ["..."]
}
```

## Demo Scenarios

Running `dotnet run --project src/LiteraWorkflowEngine` executes three scenarios:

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
dotnet test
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
src/LiteraWorkflowEngine/
  Program.cs                    # CLI entry point (3 demo scenarios)
  Orchestrator.cs               # Core workflow coordinator
  Models/
    WorkflowInput.cs            # Input record + validation
    WorkflowOutput.cs           # Output record (matches exercise JSON)
    EvidenceDocument.cs         # Evidence with tainted flag
    RiskLevel.cs                # Enum (Low, Medium, High)
    Role.cs                     # Enum (Viewer, Analyst, ComplianceOfficer, Admin, Partner)
    AuditEvent.cs               # Audit record
    ActionDefinition.cs         # Action registry entry
    Citation.cs                 # Document citation
    RiskEvaluation.cs           # Internal risk result
  Services/
    EvidenceService.cs          # Tenant-scoped search + taint detection
    RiskEvaluator.cs            # Deterministic risk rules engine
    ApprovalGate.cs             # Role-based approval gate
    AuditService.cs             # Append-only audit log
    ActionRegistry.cs           # Action registry (extensible)
    LlmStub.cs                 # LLM trust boundary stub
  Data/
    TenantData.cs               # In-memory evidence store (2 tenants)
tests/LiteraWorkflowEngine.Tests/
  WorkflowTests.cs              # All test cases
```

## Security Design

- **Tenant isolation by construction** — evidence store is partitioned by tenant ID with no cross-tenant access path
- **Prompt injection defense** — evidence content scanned for injection patterns, tainted docs flagged and quarantined
- **Approval gate** — high-risk actions require an authorized role (ComplianceOfficer, Admin, Partner)
- **Audit trail** — every workflow run logged; document IDs only, never raw evidence content (prevents log injection)
- **Output validation** — input and output validated at system boundaries
- **LLM trust boundary** — documented in `LlmStub.cs`; LLM output treated as untrusted, can only raise risk, never lower it
