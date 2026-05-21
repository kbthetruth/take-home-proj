namespace LiteraWorkflowEngine.Models;

public record WorkflowInput(
    string TenantId,
    string UserId,
    string RoleString,
    string Question,
    string RequestedAction,
    string? ApprovedBy = null
)
{
    // --- Input validation ---
    // Replaces Zod schema validation from the TypeScript version.
    // Validate at the system boundary -- defense in depth.

    private static readonly HashSet<string> ValidRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "viewer", "analyst", "compliance_officer", "admin", "partner"
    };

    public Role Role => ParseRole(RoleString);

    public static void Validate(WorkflowInput input)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(input.TenantId))
            errors.Add("tenantId must not be empty");
        if (string.IsNullOrWhiteSpace(input.UserId))
            errors.Add("userId must not be empty");
        if (string.IsNullOrWhiteSpace(input.Question))
            errors.Add("question must not be empty");
        if (string.IsNullOrWhiteSpace(input.RequestedAction))
            errors.Add("requestedAction must not be empty");
        if (!ValidRoles.Contains(input.RoleString))
            errors.Add($"Invalid role: '{input.RoleString}'. Must be one of: {string.Join(", ", ValidRoles)}");

        if (errors.Count > 0)
            throw new ArgumentException(string.Join("; ", errors));
    }

    private static Role ParseRole(string role) => role.ToLowerInvariant() switch
    {
        "viewer" => Role.Viewer,
        "analyst" => Role.Analyst,
        "compliance_officer" => Role.ComplianceOfficer,
        "admin" => Role.Admin,
        "partner" => Role.Partner,
        _ => throw new ArgumentException($"Invalid role: '{role}'"),
    };
}
