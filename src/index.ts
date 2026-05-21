import { runWorkflow } from "./orchestrator.js";
import type { WorkflowInput } from "./types.js";

function printScenario(label: string, result: unknown): void {
  console.log(`\n${"=".repeat(70)}`);
  console.log(`  ${label}`);
  console.log(`${"=".repeat(70)}`);
  console.log(JSON.stringify(result, null, 2));
}

async function main(): Promise<void> {
  console.log("Regulated AI Action Workflow Engine — Demo Scenarios\n");

  // --- Scenario 1: HIGH risk, blocked (no approver) ---
  const scenario1: WorkflowInput = {
    tenantId: "tenant-a",
    userId: "user-analyst-01",
    role: "analyst",
    question: "Can we approve PayCorp to process customer payment data?",
    requestedAction: "markVendorApproved",
  };

  try {
    const result1 = await runWorkflow(scenario1);
    printScenario(
      "Scenario 1: HIGH risk, no approver -> BLOCKED",
      result1
    );
  } catch (err) {
    console.error("Scenario 1 error:", err);
  }

  // --- Scenario 2: HIGH risk, approved (compliance officer) ---
  const scenario2: WorkflowInput = {
    tenantId: "tenant-a",
    userId: "user-compliance-01",
    role: "compliance_officer",
    question: "Can we approve PayCorp to process customer payment data?",
    requestedAction: "markVendorApproved",
    approvedBy: "jane.compliance@acme.com",
  };

  try {
    const result2 = await runWorkflow(scenario2);
    printScenario(
      "Scenario 2: HIGH risk, compliance officer approver -> EXECUTED",
      result2
    );
  } catch (err) {
    console.error("Scenario 2 error:", err);
  }

  // --- Scenario 3: LOW risk, auto-approved ---
  const scenario3: WorkflowInput = {
    tenantId: "tenant-b",
    userId: "user-analyst-02",
    role: "analyst",
    question: "Can we approve DocuVault for document storage?",
    requestedAction: "markVendorApproved",
  };

  try {
    const result3 = await runWorkflow(scenario3);
    printScenario(
      "Scenario 3: MEDIUM risk (clean evidence + action inherent risk), auto-approved -> EXECUTED",
      result3
    );
  } catch (err) {
    console.error("Scenario 3 error:", err);
  }
}

main().catch(console.error);
