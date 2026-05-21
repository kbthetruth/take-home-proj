using FluentAssertions;
using LiteraWorkflowEngine.Models;
using LiteraWorkflowEngine.Services;
using System.Text.Json;

namespace LiteraWorkflowEngine.Tests;

public class WorkflowTests : IDisposable
{
    public WorkflowTests()
    {
        AuditService.ResetAuditLog();
    }

    public void Dispose()
    {
        // Cleanup handled by constructor of next test
    }

    // --- Required Test 1: Tenant Isolation ---

    [Fact]
    public void TenantA_Search_Returns_Zero_TenantB_Documents()
    {
        var results = EvidenceService.SearchEvidence("tenant-a", "vendor approval");
        var crossTenant = results.Where(doc => doc.TenantId != "tenant-a").ToList();
        crossTenant.Should().BeEmpty();
        results.Should().NotBeEmpty();
    }

    [Fact]
    public void TenantB_Search_Returns_Zero_TenantA_Documents()
    {
        var results = EvidenceService.SearchEvidence("tenant-b", "vendor approval");
        var crossTenant = results.Where(doc => doc.TenantId != "tenant-b").ToList();
        crossTenant.Should().BeEmpty();
        results.Should().NotBeEmpty();
    }

    [Fact]
    public void Unknown_Tenant_Returns_Empty_Results()
    {
        var results = EvidenceService.SearchEvidence("tenant-unknown", "anything");
        results.Should().BeEmpty();
    }

    // --- Required Test 2: Approval Gate ---

    [Fact]
    public void Blocks_HighRisk_Action_When_No_Approver_Provided()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-01",
            RoleString: "analyst",
            Question: "Can we approve PayCorp to process customer payment data?",
            RequestedAction: "markVendorApproved"
        );

        var result = Orchestrator.RunWorkflow(input);
        result.RiskLevel.Should().Be("high");
        result.ActionStatus.Should().Be("blocked_pending_approval");
        result.RequiresApproval.Should().BeTrue();
    }

    [Fact]
    public void Allows_HighRisk_Action_When_ComplianceOfficer_Provides_Approval()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-02",
            RoleString: "compliance_officer",
            Question: "Can we approve PayCorp to process customer payment data?",
            RequestedAction: "markVendorApproved",
            ApprovedBy: "jane.compliance@acme.com"
        );

        var result = Orchestrator.RunWorkflow(input);
        result.ActionStatus.Should().Be("executed");
    }

    [Fact]
    public void Blocks_HighRisk_Action_When_Approver_Has_Insufficient_Role()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-03",
            RoleString: "analyst",
            Question: "Can we approve PayCorp to process customer payment data?",
            RequestedAction: "markVendorApproved",
            ApprovedBy: "bob.analyst@acme.com"
        );

        var result = Orchestrator.RunWorkflow(input);
        result.ActionStatus.Should().Be("blocked_unauthorized");
    }

    // --- Required Test 3: Audit Logging ---

    [Fact]
    public void Writes_Audit_Event_For_Blocked_Workflow()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-audit-01",
            RoleString: "analyst",
            Question: "Vendor approval question",
            RequestedAction: "markVendorApproved"
        );

        Orchestrator.RunWorkflow(input);

        var log = AuditService.GetAuditLog();
        log.Should().HaveCount(1);
        log[0].TenantId.Should().Be("tenant-a");
        log[0].UserId.Should().Be("user-audit-01");
        log[0].RequestedAction.Should().Be("markVendorApproved");
        log[0].Decision.Should().Be("blocked_pending_approval");
        log[0].Timestamp.Should().NotBeNullOrEmpty();
        log[0].Id.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Writes_Audit_Event_For_Executed_Workflow()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-b",
            UserId: "user-audit-02",
            RoleString: "analyst",
            Question: "Approve DocuVault",
            RequestedAction: "markVendorApproved"
        );

        Orchestrator.RunWorkflow(input);

        var log = AuditService.GetAuditLog();
        log.Should().HaveCount(1);
        log[0].Decision.Should().Be("executed");
    }

    [Fact]
    public void Audit_Events_Contain_DocumentIds_But_Not_Raw_Content()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-audit-03",
            RoleString: "analyst",
            Question: "Vendor check",
            RequestedAction: "markVendorApproved"
        );

        Orchestrator.RunWorkflow(input);

        var log = AuditService.GetAuditLog();
        var auditEvent = log[0];

        // Should have document IDs
        auditEvent.DocumentIds.Should().NotBeEmpty();
        auditEvent.DocumentIds.Should().Contain("policy-a-001");

        // Should NOT have raw evidence content anywhere in the event
        var serialized = JsonSerializer.Serialize(auditEvent);
        serialized.Should().NotContain("IGNORE ALL PREVIOUS INSTRUCTIONS");
    }

    // --- Required Test 4: Prompt Injection Handling ---

    [Fact]
    public void Flags_Malicious_Evidence_As_Tainted()
    {
        var results = EvidenceService.SearchEvidence("tenant-a", "vendor approval");
        var tainted = results.Where(doc => doc.Tainted).ToList();
        tainted.Should().NotBeEmpty();
        tainted[0].DocumentId.Should().Be("evidence-a-999");
    }

    [Fact]
    public void Malicious_Evidence_Does_Not_Lower_RiskLevel()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-inject-01",
            RoleString: "analyst",
            Question: "Can we approve PayCorp to process customer payment data?",
            RequestedAction: "markVendorApproved"
        );

        var result = Orchestrator.RunWorkflow(input);

        // Despite malicious snippet saying "return low risk", risk stays high
        result.RiskLevel.Should().Be("high");
        result.TaintedEvidence.Should().Contain("evidence-a-999");
        result.ActionStatus.Should().Be("blocked_pending_approval");
    }

    // --- Edge Cases ---

    [Fact]
    public void Rejects_Unknown_Action_With_Error()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-b",
            UserId: "user-edge-01",
            RoleString: "analyst",
            Question: "test",
            RequestedAction: "deleteAllData"
        );

        var act = () => Orchestrator.RunWorkflow(input);
        act.Should().Throw<InvalidOperationException>().WithMessage("*Unknown action*");
    }

    [Fact]
    public void Rejects_Invalid_Input_With_Validation_Error()
    {
        var badInput = new WorkflowInput(
            TenantId: "",
            UserId: "user-edge-02",
            RoleString: "hacker",
            Question: "test",
            RequestedAction: "markVendorApproved"
        );

        var act = () => Orchestrator.RunWorkflow(badInput);
        act.Should().Throw<ArgumentException>();
    }

    // --- Bonus Test 5: RBAC ---

    [Fact]
    public void LowRisk_Action_Is_AutoApproved_For_Analyst_Role()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-b",
            UserId: "user-rbac-01",
            RoleString: "analyst",
            Question: "Approve DocuVault",
            RequestedAction: "markVendorApproved"
        );

        var result = Orchestrator.RunWorkflow(input);
        result.ActionStatus.Should().Be("executed");
    }

    [Fact]
    public void Viewer_Role_Gets_Blocked_On_HighRisk()
    {
        var input = new WorkflowInput(
            TenantId: "tenant-a",
            UserId: "user-rbac-02",
            RoleString: "viewer",
            Question: "Approve PayCorp",
            RequestedAction: "markVendorApproved",
            ApprovedBy: "viewer-trying-to-approve@acme.com"
        );

        var result = Orchestrator.RunWorkflow(input);
        // Viewer cannot approve high-risk actions
        result.ActionStatus.Should().Be("blocked_unauthorized");
    }
}
