namespace AgentCompanyEngineer.Models;

/// <summary>
/// Represents a credential stored for a workspace.
/// </summary>
public class Credential
{
    public string Name { get; set; } = string.Empty;
    public string WorkspaceName { get; set; } = string.Empty;
    public string? MaskedValue { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request to set a credential.
/// </summary>
public class SetCredentialRequest
{
    public string WorkspaceName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
