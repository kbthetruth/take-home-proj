# Production Notes

How this design would evolve for production deployment.

## Authentication & Authorization

- Replace simple `role` field with JWT claims from an identity provider (Entra ID, Auth0, Okta)
- Server-side role resolution — never trust client-supplied roles
- Scoped API keys for service-to-service calls
- Session management with token refresh and revocation

## Tenant Isolation

- Database-level: row-level security (RLS) in SQL Server/PostgreSQL, or schema-per-tenant for strict isolation
- Application-level: tenant context injected from JWT, propagated through all service calls via middleware
- Network-level: tenant-scoped API endpoints or header-based routing
- Audit: tenant ID attached to every log line and trace span

## Audit & Compliance

- Append-only audit table with write-only service account (application cannot UPDATE or DELETE)
- Event stream (Kafka, Azure Event Hubs, EventBridge) for real-time compliance monitoring
- Cryptographic hash chaining for tamper detection (each event hashes the previous event's hash)
- Retention policy: 7+ years for financial/legal compliance (SOC 2, GDPR)
- Separate audit service with independent access controls — not co-located with business logic

## Observability

- Structured JSON logging with correlation IDs (trace ID, span ID, workflow run ID) via Serilog or Microsoft.Extensions.Logging
- OpenTelemetry instrumentation across all services
- Metrics: workflow duration, risk level distribution, approval rate, action block rate
- Alerts: spike in high-risk evaluations, audit write failures, tenant isolation violations
- Dashboard: per-tenant workflow volume, approval latency, evidence coverage gaps

## Idempotency

- Workflow run ID (GUID) generated at request entry, propagated to all downstream calls
- Dedup table: `UNIQUE(workflow_run_id, action_name)` prevents double-execution
- Idempotency key in request header for client-side retry safety
- Check-before-execute pattern: verify action hasn't already been executed before proceeding

## Rate Limiting

- Per-tenant rate limits (token bucket) to prevent noisy-neighbor effects
- Per-user rate limits within each tenant
- Separate limits for read (evidence search) vs write (action execution) operations
- 429 responses with Retry-After header
- ASP.NET Core rate limiting middleware in production

## LLM Integration

- Structured output via tool use / function calling — reject raw text responses
- Schema validation on LLM response before processing
- Timeout: 30s max per LLM call
- Fallback: deterministic-only evaluation if LLM is unavailable or times out
- Cost tracking: per-tenant LLM token usage metering
- Content filtering: sanitize LLM input/output, no PII in prompts

## Error Handling

- Circuit breaker on external service calls (LLM, evidence store) via Polly
- Graceful degradation: if evidence search fails, return error with audit event (not silent failure)
- Dead letter queue for failed audit writes (audit events must never be lost)
- Structured error responses with correlation IDs for debugging
