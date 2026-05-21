using System.Text.Json;
using System.Text.Json.Serialization;
using LiteraWorkflowEngine;
using LiteraWorkflowEngine.Models;

var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never,
};

void PrintScenario(string label, object result)
{
    Console.WriteLine();
    Console.WriteLine(new string('=', 70));
    Console.WriteLine($"  {label}");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine(JsonSerializer.Serialize(result, jsonOptions));
}

Console.WriteLine("Regulated AI Action Workflow Engine -- Demo Scenarios\n");

// --- Scenario 1: HIGH risk, blocked (no approver) ---
var scenario1 = new WorkflowInput(
    TenantId: "tenant-a",
    UserId: "user-analyst-01",
    RoleString: "analyst",
    Question: "Can we approve PayCorp to process customer payment data?",
    RequestedAction: "markVendorApproved"
);

try
{
    var result1 = Orchestrator.RunWorkflow(scenario1);
    PrintScenario("Scenario 1: HIGH risk, no approver -> BLOCKED", result1);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Scenario 1 error: {ex.Message}");
}

// --- Scenario 2: HIGH risk, approved (compliance officer) ---
var scenario2 = new WorkflowInput(
    TenantId: "tenant-a",
    UserId: "user-compliance-01",
    RoleString: "compliance_officer",
    Question: "Can we approve PayCorp to process customer payment data?",
    RequestedAction: "markVendorApproved",
    ApprovedBy: "jane.compliance@acme.com"
);

try
{
    var result2 = Orchestrator.RunWorkflow(scenario2);
    PrintScenario("Scenario 2: HIGH risk, compliance officer approver -> EXECUTED", result2);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Scenario 2 error: {ex.Message}");
}

// --- Scenario 3: LOW risk, auto-approved ---
var scenario3 = new WorkflowInput(
    TenantId: "tenant-b",
    UserId: "user-analyst-02",
    RoleString: "analyst",
    Question: "Can we approve DocuVault for document storage?",
    RequestedAction: "markVendorApproved"
);

try
{
    var result3 = Orchestrator.RunWorkflow(scenario3);
    PrintScenario("Scenario 3: MEDIUM risk (clean evidence + action inherent risk), auto-approved -> EXECUTED", result3);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Scenario 3 error: {ex.Message}");
}
