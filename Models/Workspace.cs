namespace AgentCompanyEngineer.Models;

/// <summary>
/// Represents a workspace (git repository clone) for an agent.
/// </summary>
public class Workspace
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string RepoUrl { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// Request to create a new workspace.
/// </summary>
public class CreateWorkspaceRequest
{
    public string Name { get; set; } = string.Empty;
    public string RepoUrl { get; set; } = string.Empty;
    public string Branch { get; set; } = "main";
}
