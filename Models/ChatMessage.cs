namespace AgentCompanyEngineer.Models;

/// <summary>
/// Represents a message in the chat interface.
/// </summary>
public class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public MessageType Type { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? AgentId { get; set; }
    public bool IsStreaming { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
}

/// <summary>
/// Type of chat message.
/// </summary>
public enum MessageType
{
    UserInput,
    AgentOutput,
    SystemMessage,
    Error,
    Screenshot
}
