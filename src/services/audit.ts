import { randomUUID } from "crypto";
import type { AuditEvent, RiskLevel } from "../types.js";

// --- Append-Only Audit Log ---
// Every workflow run writes exactly one event, regardless of outcome.
// Events log document IDs and metadata only — never raw evidence content (D8).
// getAuditLog() returns frozen copies to prevent external mutation.

const auditLog: AuditEvent[] = [];

export interface AuditInput {
  tenantId: string;
  userId: string;
  requestedAction: string;
  riskLevel: RiskLevel;
  decision: AuditEvent["decision"];
  approvedBy: string | null;
  documentIds: string[];
}

/**
 * Writes an audit event. Called on every workflow run — success, blocked, or error.
 * Returns the event ID for correlation.
 */
export function writeAuditEvent(input: AuditInput): string {
  const event: AuditEvent = {
    id: randomUUID(),
    timestamp: new Date().toISOString(),
    ...input,
  };

  auditLog.push(event);
  return event.id;
}

/**
 * Returns a frozen copy of the audit log.
 * No external mutation possible.
 */
export function getAuditLog(): readonly Readonly<AuditEvent>[] {
  return auditLog.map((event) => Object.freeze({ ...event }));
}

/**
 * Returns audit events for a specific tenant only (tenant-scoped reads).
 */
export function getAuditLogForTenant(
  tenantId: string
): readonly Readonly<AuditEvent>[] {
  return auditLog
    .filter((event) => event.tenantId === tenantId)
    .map((event) => Object.freeze({ ...event }));
}

/**
 * Clears the audit log. Only for testing — would not exist in production.
 */
export function _resetAuditLog(): void {
  auditLog.length = 0;
}
