# CLAUDE.md — Regulated AI Action Workflow Engine

## Project
Take-home exercise: a backend workflow orchestrator for vendor risk assessment in regulated environments.
Exercise spec: See exercise PDF provided by interviewer.

## Quick Reference
- **Build**: `dotnet build`
- **Run**: `dotnet run --project src/LiteraWorkflowEngine`
- **Test**: `dotnet test`

Requires .NET 8 SDK.

## Architecture

Console CLI. No ASP.NET, no database, no cloud. Six services + orchestrator + in-memory data.

```
RunWorkflow(input)
  → Validate Input
  → Search Evidence (tenant-scoped, taint-flagged)
  → Evaluate Risk (deterministic rules)
  → Check Approval Gate (role-based)
  → Execute or Block Action
  → Write Audit Event (always)
  → Validate Output
```

### Services

| Service | File | Responsibility |
|---------|------|---------------|
| Evidence | `Services/EvidenceService.cs` | Tenant-scoped retrieval + injection detection |
| Risk | `Services/RiskEvaluator.cs` | Deterministic risk rules (4 checks) |
| Approval | `Services/ApprovalGate.cs` | Role-based gate for high-risk actions |
| Audit | `Services/AuditService.cs` | Append-only log, document IDs only |
| Actions | `Services/ActionRegistry.cs` | Action registry (extensible) |
| LLM | `Services/LlmStub.cs` | Trust boundary stub |

### Key Files
- `Models/` — All records, enums, and validation (WorkflowInput, WorkflowOutput, etc.)
- `Data/TenantData.cs` — In-memory evidence store (2 tenants)
- `Orchestrator.cs` — Core coordinator wiring all services
- `tests/LiteraWorkflowEngine.Tests/WorkflowTests.cs` — All 15 test cases

## Content Trust Levels

All content handled by this system falls into trust tiers:

| Trust Level | What | Treatment |
|-------------|------|-----------|
| **SYSTEM** | Risk rules, approval gate logic, audit writes | Authoritative. Cannot be overridden by lower tiers. |
| **VALIDATED** | Workflow input (after validation) | Trusted for structure, not for content. Role field accepted but not verified against an IdP. |
| **UNTRUSTED** | Evidence documents, LLM output | Can inform decisions but never override system-level rules. Can raise risk, never lower it. |
| **ADVERSARIAL** | Tainted evidence (injection detected) | Quarantined. Flagged in output. Treated as attack content. |

This hierarchy is the trust boundary. The deterministic rules engine (SYSTEM) always has final say. LLM suggestions and evidence content (UNTRUSTED) can only escalate risk, never reduce it.

## Build Cadence

All non-trivial changes follow this sequence. Do not skip steps.

### 1. Plan Before Code
- Draft the approach before writing anything
- Review the plan against the exercise requirements
- Identify gaps, lock in design decisions
- Only then start implementation

### 2. Build
- Models and enums first
- Services in dependency order (evidence → risk → approval → audit → actions)
- Orchestrator wires services together
- CLI entry point last

### 3. Test
- TDD where practical: write the test, confirm it fails, implement, confirm it passes
- Single test file covering all required failure modes
- Tests must pass before any commit

### 4. Review
- Code review every changed file before committing
- Spec compliance check against exercise requirements
- Fix all issues found — no "we'll get to it later"

### 5. Verify
- `dotnet build` — zero warnings, zero errors
- `dotnet run --project src/LiteraWorkflowEngine` — 3 scenarios produce correct JSON
- `dotnet test` — all tests pass
- Output matches exercise spec shape exactly

## Code Standards

### C# / .NET 8
- Records for immutable models
- Enums for RiskLevel (Low=0, Medium=1, High=2) and Role
- `IReadOnlyDictionary` and `IReadOnlyList` at API boundaries
- `System.Text.Json` with `JsonNamingPolicy.CamelCase` for output
- Static `Validate()` methods on input/output records — no framework dependency
- Risk comparison via enum ordering: `(RiskLevel)Math.Max((int)a, (int)b)`

### Security Rules
- Tenant isolation by construction — evidence store partitioned by tenant ID, no cross-tenant query path
- Evidence content is UNTRUSTED — scanned for injection patterns, flagged, never trusted to lower risk
- Audit events log document IDs and metadata only — never raw evidence content (prevents log injection)
- Approval requires authorized role — analyst/viewer cannot approve high-risk actions
- Input validated before processing, output validated before returning

### Architecture
- Each service has a single responsibility
- Detection in search, decision in risk — services don't reach into each other's logic
- Action registry pattern — adding a new action is a one-entry insertion, no orchestrator changes
- Orchestrator coordinates but does not contain business logic
- Comments explain WHY, not what — only where the reasoning isn't obvious from the code

### What NOT to Do
- No over-engineering — this is a 30-minute exercise, not a production system
- No frameworks for things a method handles (no FluentValidation, no DI container, no MediatR)
- No UI, no HTTP server, no database, no cloud deployment
- No real LLM calls — the stub documents the trust boundary, that's sufficient
- No dead code — if something isn't wired in, either wire it or remove it

## Risk Model

```
Final Risk = max(Evidence Risk, Action Inherent Risk)
```

Evidence risk is determined by 4 deterministic rules:
1. Missing SOC 2 certification → HIGH
2. Contract missing breach notification → HIGH
3. Tainted/injection content detected → HIGH
4. Missing data retention schedule → MEDIUM

Action inherent risk provides a floor (markVendorApproved = MEDIUM).

Risk can only go up, never down. This is a design principle for regulated contexts.

## Role Permissions

| Role | Can Execute Actions | Can Approve High-Risk |
|------|--------------------|-----------------------|
| Viewer | No | No |
| Analyst | Low/Medium only | No |
| ComplianceOfficer | All | Yes |
| Admin | All | Yes |
| Partner | All | Yes |

## Extending the System

### Adding a New Action
One entry in the registry dictionary in `Services/ActionRegistry.cs`:
```csharp
["exportPrivilegedSummary"] = new ActionDefinition(
    "exportPrivilegedSummary",
    RiskLevel.High,
    (tenantId, _) => $"Privileged summary exported for {tenantId}."
)
```
The orchestrator, risk engine, approval gate, and audit service handle it automatically.

### Adding a New Risk Rule
One method added to the checks list in `Services/RiskEvaluator.cs`:
```csharp
private static Finding? CheckNewRule(List<EvidenceDocument> evidence)
{
    // return a Finding or null
}
```
Add it to the checks list. MaxRisk aggregation handles the rest.
