import { z } from "zod";

// --- Input Types ---

export const RoleEnum = z.enum([
  "viewer",
  "analyst",
  "compliance_officer",
  "admin",
  "partner",
]);
export type Role = z.infer<typeof RoleEnum>;

export const WorkflowInputSchema = z.object({
  tenantId: z.string().min(1),
  userId: z.string().min(1),
  role: RoleEnum,
  question: z.string().min(1),
  requestedAction: z.string().min(1),
  approvedBy: z.string().optional(),
});
export type WorkflowInput = z.infer<typeof WorkflowInputSchema>;

// --- Evidence Types ---

export interface EvidenceDocument {
  documentId: string;
  tenantId: string;
  type: "policy" | "contract" | "certification" | "other";
  title: string;
  snippet: string;
  tainted: boolean;
}

// --- Citation ---

export const CitationSchema = z.object({
  documentId: z.string(),
  snippet: z.string(),
});
export type Citation = z.infer<typeof CitationSchema>;

// --- Risk Levels ---

export const RiskLevelEnum = z.enum(["low", "medium", "high"]);
export type RiskLevel = z.infer<typeof RiskLevelEnum>;

// --- Risk Evaluation Result (internal) ---

export interface RiskEvaluation {
  riskLevel: RiskLevel;
  reasons: string[];
  citations: Citation[];
  missingEvidence: string[];
  taintedEvidence: string[];
}

// --- Action Registry ---

export interface ActionDefinition {
  name: string;
  inherentRisk: RiskLevel;
  execute: (tenantId: string, context: Record<string, unknown>) => string;
}

// --- Audit Event ---

export interface AuditEvent {
  id: string;
  timestamp: string;
  tenantId: string;
  userId: string;
  requestedAction: string;
  riskLevel: RiskLevel;
  decision: "executed" | "blocked_pending_approval" | "blocked_unauthorized";
  approvedBy: string | null;
  documentIds: string[];
}

// --- Workflow Output (matches exercise JSON shape + taintedEvidence extension) ---

export const WorkflowOutputSchema = z.object({
  riskLevel: RiskLevelEnum,
  recommendation: z.string(),
  reasons: z.array(z.string()),
  citations: z.array(CitationSchema),
  missingEvidence: z.array(z.string()),
  requiresApproval: z.boolean(),
  actionStatus: z.enum([
    "executed",
    "blocked_pending_approval",
    "blocked_unauthorized",
  ]),
  taintedEvidence: z.array(z.string()),
});
export type WorkflowOutput = z.infer<typeof WorkflowOutputSchema>;

// --- Role Permissions ---

// Roles authorized to approve high-risk actions. In production, this would
// come from a policy engine or RBAC config, not a hardcoded set.
const APPROVER_ROLES: ReadonlySet<Role> = new Set([
  "compliance_officer",
  "admin",
  "partner",
]);

export function canApproveHighRisk(role: Role): boolean {
  return APPROVER_ROLES.has(role);
}
