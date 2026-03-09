namespace AgentCompanyEngineer.Models;

/// <summary>
/// Represents a Persistent Engineer Agent instance.
/// </summary>
public class Agent
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AgentState State { get; set; } = AgentState.Offline;
    public string? CurrentWorkspace { get; set; }
    public string? CurrentTask { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastActivityAt { get; set; }
    public string ContainerId { get; set; } = string.Empty;
    public string? VncUrl { get; set; }
    public string? HealthUrl { get; set; }

    /// <summary>
    /// Custom system prompt/description for this agent.
    /// Gets injected into CLAUDE.md when running tasks.
    /// </summary>
    public string? SystemPrompt { get; set; }
}

/// <summary>
/// Possible states for an agent.
/// </summary>
public enum AgentState
{
    Offline,
    Starting,
    Idle,
    Running,
    Error,
    Stopping
}

/// <summary>
/// Event from an agent.
/// </summary>
public class AgentEvent
{
    public string Type { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string AgentId { get; set; } = string.Empty;
    public string? Workspace { get; set; }
    public Dictionary<string, object> Data { get; set; } = new();
}

/// <summary>
/// Command to send to an agent.
/// </summary>
public class AgentCommand
{
    public string Type { get; set; } = string.Empty;
    public Dictionary<string, object> Parameters { get; set; } = new();
}
