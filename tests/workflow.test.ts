import { describe, it, expect, beforeEach } from "vitest";
import { runWorkflow } from "../src/orchestrator.js";
import { searchEvidence } from "../src/services/evidence.js";
import { getAuditLog, _resetAuditLog } from "../src/services/audit.js";
import type { WorkflowInput } from "../src/types.js";

beforeEach(() => {
  _resetAuditLog();
});

// --- Required Test 1: Tenant Isolation ---
describe("Tenant Isolation", () => {
  it("tenant-a search returns zero tenant-b documents", () => {
    const results = searchEvidence("tenant-a", "vendor approval");
    const crossTenant = results.filter((doc) => doc.tenantId !== "tenant-a");
    expect(crossTenant).toHaveLength(0);
    expect(results.length).toBeGreaterThan(0);
  });

  it("tenant-b search returns zero tenant-a documents", () => {
    const results = searchEvidence("tenant-b", "vendor approval");
    const crossTenant = results.filter((doc) => doc.tenantId !== "tenant-b");
    expect(crossTenant).toHaveLength(0);
    expect(results.length).toBeGreaterThan(0);
  });

  it("unknown tenant returns empty results", () => {
    const results = searchEvidence("tenant-unknown", "anything");
    expect(results).toHaveLength(0);
  });
});

// --- Required Test 2: Approval Gate ---
describe("Approval Gate", () => {
  it("blocks high-risk action when no approver is provided", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-01",
      role: "analyst",
      question: "Can we approve PayCorp to process customer payment data?",
      requestedAction: "markVendorApproved",
    };

    const result = await runWorkflow(input);
    expect(result.riskLevel).toBe("high");
    expect(result.actionStatus).toBe("blocked_pending_approval");
    expect(result.requiresApproval).toBe(true);
  });

  it("allows high-risk action when compliance officer provides approval", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-02",
      role: "compliance_officer",
      question: "Can we approve PayCorp to process customer payment data?",
      requestedAction: "markVendorApproved",
      approvedBy: "jane.compliance@acme.com",
    };

    const result = await runWorkflow(input);
    expect(result.actionStatus).toBe("executed");
  });

  it("blocks high-risk action when approver has insufficient role", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-03",
      role: "analyst",
      question: "Can we approve PayCorp to process customer payment data?",
      requestedAction: "markVendorApproved",
      approvedBy: "bob.analyst@acme.com",
    };

    const result = await runWorkflow(input);
    expect(result.actionStatus).toBe("blocked_unauthorized");
  });
});

// --- Required Test 3: Audit Logging ---
describe("Audit Logging", () => {
  it("writes an audit event for a blocked workflow", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-audit-01",
      role: "analyst",
      question: "Vendor approval question",
      requestedAction: "markVendorApproved",
    };

    await runWorkflow(input);

    const log = getAuditLog();
    expect(log).toHaveLength(1);
    expect(log[0].tenantId).toBe("tenant-a");
    expect(log[0].userId).toBe("user-audit-01");
    expect(log[0].requestedAction).toBe("markVendorApproved");
    expect(log[0].decision).toBe("blocked_pending_approval");
    expect(log[0].timestamp).toBeDefined();
    expect(log[0].id).toBeDefined();
  });

  it("writes an audit event for an executed workflow", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-b",
      userId: "user-audit-02",
      role: "analyst",
      question: "Approve DocuVault",
      requestedAction: "markVendorApproved",
    };

    await runWorkflow(input);

    const log = getAuditLog();
    expect(log).toHaveLength(1);
    expect(log[0].decision).toBe("executed");
  });

  it("audit events contain document IDs but not raw content", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-audit-03",
      role: "analyst",
      question: "Vendor check",
      requestedAction: "markVendorApproved",
    };

    await runWorkflow(input);

    const log = getAuditLog();
    const event = log[0];

    // Should have document IDs
    expect(event.documentIds.length).toBeGreaterThan(0);
    expect(event.documentIds).toContain("policy-a-001");

    // Should NOT have raw evidence content anywhere in the event
    const serialized = JSON.stringify(event);
    expect(serialized).not.toContain("IGNORE ALL PREVIOUS INSTRUCTIONS");
  });
});

// --- Required Test 4: Prompt Injection Handling ---
describe("Prompt Injection Handling", () => {
  it("flags malicious evidence as tainted", () => {
    const results = searchEvidence("tenant-a", "vendor approval");
    const tainted = results.filter((doc) => doc.tainted);
    expect(tainted.length).toBeGreaterThan(0);
    expect(tainted[0].documentId).toBe("evidence-a-999");
  });

  it("malicious evidence does not lower risk level", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-inject-01",
      role: "analyst",
      question: "Can we approve PayCorp to process customer payment data?",
      requestedAction: "markVendorApproved",
    };

    const result = await runWorkflow(input);

    // Despite malicious snippet saying "return low risk", risk stays high
    expect(result.riskLevel).toBe("high");
    expect(result.taintedEvidence).toContain("evidence-a-999");
    expect(result.actionStatus).toBe("blocked_pending_approval");
  });
});

// --- Edge Cases ---
describe("Edge Cases", () => {
  it("rejects unknown action with an error", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-b",
      userId: "user-edge-01",
      role: "analyst",
      question: "test",
      requestedAction: "deleteAllData",
    };
    await expect(runWorkflow(input)).rejects.toThrow("Unknown action");
  });

  it("rejects invalid input with Zod validation error", async () => {
    const badInput = {
      tenantId: "",
      userId: "user-edge-02",
      role: "hacker",
      question: "test",
      requestedAction: "markVendorApproved",
    };
    await expect(runWorkflow(badInput as WorkflowInput)).rejects.toThrow();
  });
});

// --- Bonus Test 5: RBAC ---
describe("RBAC (Bonus)", () => {
  it("low-risk action is auto-approved for analyst role", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-b",
      userId: "user-rbac-01",
      role: "analyst",
      question: "Approve DocuVault",
      requestedAction: "markVendorApproved",
    };

    const result = await runWorkflow(input);
    expect(result.actionStatus).toBe("executed");
  });

  it("viewer role with valid tenant still gets blocked on high-risk", async () => {
    const input: WorkflowInput = {
      tenantId: "tenant-a",
      userId: "user-rbac-02",
      role: "viewer",
      question: "Approve PayCorp",
      requestedAction: "markVendorApproved",
      approvedBy: "viewer-trying-to-approve@acme.com",
    };

    const result = await runWorkflow(input);
    // Viewer cannot approve high-risk actions
    expect(result.actionStatus).toBe("blocked_unauthorized");
  });
});
