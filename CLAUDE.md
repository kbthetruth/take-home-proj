# CLAUDE.md — Regulated AI Action Workflow Engine

## Project
Take-home exercise: a backend workflow orchestrator for vendor risk assessment in regulated environments.
Exercise spec: See exercise PDF provided by interviewer.

## Quick Reference
- **Install**: `npm install`
- **Build**: `npm run build`
- **Run**: `npm start`
- **Dev (no build)**: `npm run dev`
- **Test**: `npm test`

Requires Node.js 18+.

## Architecture

Console CLI. No HTTP server, no database, no cloud. Six services + orchestrator + in-memory data.

```
RunWorkflow(input)
  → Validate Input (Zod)
  → Search Evidence (tenant-scoped, taint-flagged)
  → Evaluate Risk (deterministic rules)
  → Check Approval Gate (role-based)
  → Execute or Block Action
  → Write Audit Event (always)
  → Validate Output (Zod)
```

### Services

| Service | File | Responsibility |
|---------|------|---------------|
| Evidence | `src/services/evidence.ts` | Tenant-scoped retrieval + injection detection |
| Risk | `src/services/risk.ts` | Deterministic risk rules (4 checks) |
| Approval | `src/services/approval.ts` | Role-based gate for high-risk actions |
| Audit | `src/services/audit.ts` | Append-only log, document IDs only |
| Actions | `src/services/actions.ts` | Action registry (extensible) |
| LLM | `src/services/llm.ts` | Trust boundary stub |

### Key Files
- `src/types.ts` — All interfaces + Zod schemas (input/output validation)
- `src/data/tenants.ts` — In-memory evidence store (2 tenants)
- `src/orchestrator.ts` — Core coordinator wiring all services
- `tests/workflow.test.ts` — All 15 test cases

## Content Trust Levels

All content handled by this system falls into trust tiers:

| Trust Level | What | Treatment |
|-------------|------|-----------|
| **SYSTEM** | Risk rules, approval gate logic, audit writes | Authoritative. Cannot be overridden by lower tiers. |
| **VALIDATED** | Workflow input (after Zod parse) | Trusted for structure, not for content. Role field accepted but not verified against an IdP. |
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
- Types and data models first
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
- `npm run build` — zero TypeScript errors
- `npm start` — 3 scenarios produce correct JSON
- `npm test` — all tests pass
- Output matches exercise spec shape exactly

## Code Standards

### TypeScript
- Strict mode enabled
- No `any` types
- Zod schemas for validation at system boundaries (input and output)
- `readonly` and `ReadonlyMap` for immutable data structures
- `Object.freeze` on data returned from audit reads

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
- No frameworks for things a function handles (no FluentValidation, no DI container, no policy engine)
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
| viewer | No | No |
| analyst | Low/Medium only | No |
| compliance_officer | All | Yes |
| admin | All | Yes |
| partner | All | Yes |

## Extending the System

### Adding a New Action
One entry in the registry in `src/services/actions.ts`:
```typescript
newAction: {
  name: "newAction",
  inherentRisk: "high",
  execute: (tenantId, _context) => `Action completed for ${tenantId}.`,
},
```
The orchestrator, risk engine, approval gate, and audit service handle it automatically.

### Adding a New Risk Rule
One function added to the checks array in `src/services/risk.ts`:
```typescript
function checkNewRule(evidence: EvidenceDocument[]): Finding | null {
  // return a Finding or null
}
```
Add it to the `checks` array. maxRisk aggregation handles the rest.
