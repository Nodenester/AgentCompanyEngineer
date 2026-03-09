using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgentCompanyEngineer.Models;

namespace AgentCompanyEngineer.Services;

/// <summary>
/// Service for connecting to the Agent Network for inter-agent communication.
/// Enables agents to talk to each other, share files, and coordinate tasks.
/// </summary>
public class AgentNetworkService : IDisposable
{
    private readonly HttpClient _http;
    private readonly ILogger<AgentNetworkService> _logger;
    private readonly string _networkUrl;
    private string? _agentName;
    private bool _isConnected;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public bool IsConnected => _isConnected;
    public string? AgentName => _agentName;

    public AgentNetworkService(IConfiguration config, ILogger<AgentNetworkService> logger)
    {
        _logger = logger;
        _networkUrl = config["AgentNetwork:Url"] ?? "http://localhost:3210";
        _http = new HttpClient
        {
            BaseAddress = new Uri(_networkUrl),
            Timeout = TimeSpan.FromSeconds(5) // Fast fail if Agent Network isn't available
        };
    }

    /// <summary>
    /// Connect to the Agent Network with a given agent name.
    /// </summary>
    public async Task<bool> ConnectAsync(string agentName)
    {
        try
        {
            _agentName = agentName;
            var response = await _http.PostAsJsonAsync("/api/network/connect", new
            {
                AgentName = agentName
            });

            if (response.IsSuccessStatusCode)
            {
                _isConnected = true;
                _logger.LogInformation("Connected to Agent Network as '{AgentName}'", agentName);
                return true;
            }

            _logger.LogWarning("Failed to connect to Agent Network: {Status}", response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error connecting to Agent Network");
            return false;
        }
    }

    /// <summary>
    /// Disconnect from the Agent Network.
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (!_isConnected) return;

        try
        {
            await _http.PostAsJsonAsync("/api/network/disconnect", new { AgentName = _agentName });
            _isConnected = false;
            _logger.LogInformation("Disconnected from Agent Network");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error disconnecting from Agent Network");
        }
    }

    /// <summary>
    /// Disconnect a specific agent from the Agent Network.
    /// </summary>
    public async Task DisconnectAsync(string agentName)
    {
        try
        {
            await _http.PostAsJsonAsync("/api/network/disconnect", new { AgentName = agentName });
            _logger.LogInformation("Disconnected agent '{AgentName}' from Agent Network", agentName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error disconnecting agent '{AgentName}' from Agent Network", agentName);
        }
    }

    /// <summary>
    /// Send a direct message to another agent.
    /// </summary>
    public async Task<bool> SendDirectMessageAsync(string toAgent, string message)
    {
        if (!_isConnected)
        {
            _logger.LogWarning("Cannot send message - not connected to Agent Network");
            return false;
        }

        try
        {
            var response = await _http.PostAsJsonAsync("/api/network/dm", new
            {
                From = _agentName,
                To = toAgent,
                Message = message
            });

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending direct message to {Agent}", toAgent);
            return false;
        }
    }

    /// <summary>
    /// Read messages from inbox.
    /// </summary>
    public async Task<List<NetworkMessage>> GetInboxAsync(int limit = 50)
    {
        if (!_isConnected || string.IsNullOrEmpty(_agentName)) return new List<NetworkMessage>();

        try
        {
            var url = $"/api/network/inbox?agentName={Uri.EscapeDataString(_agentName)}&limit={limit}";
            var response = await _http.GetFromJsonAsync<InboxResponse>(url, _jsonOptions);
            return response?.Messages ?? new List<NetworkMessage>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading inbox");
            return new List<NetworkMessage>();
        }
    }

    /// <summary>
    /// Get conversation history with another agent (both sent and received).
    /// </summary>
    public async Task<List<NetworkMessage>> GetConversationAsync(string withAgent, int limit = 50)
    {
        if (!_isConnected || string.IsNullOrEmpty(_agentName)) return new List<NetworkMessage>();

        try
        {
            var url = $"/api/network/conversation?agentName={Uri.EscapeDataString(_agentName)}&withAgent={Uri.EscapeDataString(withAgent)}&limit={limit}";
            var response = await _http.GetFromJsonAsync<InboxResponse>(url, _jsonOptions);
            return response?.Messages ?? new List<NetworkMessage>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting conversation with {Agent}", withAgent);
            return new List<NetworkMessage>();
        }
    }

    /// <summary>
    /// Create a new group for team communication.
    /// </summary>
    public async Task<bool> CreateGroupAsync(string groupName)
    {
        if (!_isConnected) return false;

        try
        {
            var response = await _http.PostAsJsonAsync("/api/network/group/create", new
            {
                Name = groupName
            });

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating group {Group}", groupName);
            return false;
        }
    }

    /// <summary>
    /// Send a message to a group.
    /// </summary>
    public async Task<bool> SendGroupMessageAsync(string groupName, string message)
    {
        if (!_isConnected) return false;

        try
        {
            var response = await _http.PostAsJsonAsync("/api/network/group/send", new
            {
                From = _agentName,
                Group = groupName,
                Message = message
            });

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message to group {Group}", groupName);
            return false;
        }
    }

    /// <summary>
    /// Read messages from a group.
    /// </summary>
    public async Task<List<NetworkMessage>> GetGroupMessagesAsync(string groupName, int limit = 50)
    {
        if (!_isConnected) return new List<NetworkMessage>();

        try
        {
            var response = await _http.GetFromJsonAsync<GroupMessagesResponse>(
                $"/api/network/group/read?group={Uri.EscapeDataString(groupName)}&limit={limit}", _jsonOptions);
            return response?.Messages ?? new List<NetworkMessage>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading group messages from {Group}", groupName);
            return new List<NetworkMessage>();
        }
    }

    /// <summary>
    /// Get list of all available groups.
    /// </summary>
    public async Task<List<string>> GetGroupsAsync()
    {
        if (!_isConnected) return new List<string>();

        try
        {
            var response = await _http.GetFromJsonAsync<GroupsResponse>("/api/network/groups", _jsonOptions);
            return response?.Groups ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting groups list");
            return new List<string>();
        }
    }

    /// <summary>
    /// Get list of all agents in the network.
    /// </summary>
    public async Task<List<NetworkAgent>> GetAgentsAsync()
    {
        if (!_isConnected) return new List<NetworkAgent>();

        try
        {
            var response = await _http.GetFromJsonAsync<AgentsResponse>("/api/network/agents", _jsonOptions);
            return response?.Agents ?? new List<NetworkAgent>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting agents list");
            return new List<NetworkAgent>();
        }
    }

    /// <summary>
    /// Write a file to the shared filesystem.
    /// </summary>
    public async Task<bool> WriteFileAsync(string path, string content)
    {
        if (!_isConnected) return false;

        try
        {
            var response = await _http.PostAsJsonAsync("/api/network/file/write", new
            {
                Path = path,
                Content = content
            });

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error writing file {Path}", path);
            return false;
        }
    }

    /// <summary>
    /// Read a file from the shared filesystem.
    /// </summary>
    public async Task<string?> ReadFileAsync(string path)
    {
        if (!_isConnected) return null;

        try
        {
            var response = await _http.GetFromJsonAsync<FileReadResponse>(
                $"/api/network/file/read?path={Uri.EscapeDataString(path)}", _jsonOptions);
            return response?.Content;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading file {Path}", path);
            return null;
        }
    }

    /// <summary>
    /// List files in shared filesystem.
    /// </summary>
    public async Task<List<SharedFile>> ListFilesAsync(string? folder = null)
    {
        if (!_isConnected) return new List<SharedFile>();

        try
        {
            var url = "/api/network/file/list";
            if (!string.IsNullOrEmpty(folder))
            {
                url += $"?folder={Uri.EscapeDataString(folder)}";
            }

            var response = await _http.GetFromJsonAsync<FileListResponse>(url, _jsonOptions);
            return response?.Files ?? new List<SharedFile>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing files");
            return new List<SharedFile>();
        }
    }

    /// <summary>
    /// Delete a file or folder from shared filesystem.
    /// </summary>
    public async Task<bool> DeleteFileAsync(string path)
    {
        if (!_isConnected) return false;

        try
        {
            var response = await _http.DeleteAsync($"/api/network/file/delete?path={Uri.EscapeDataString(path)}");
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file {Path}", path);
            return false;
        }
    }

    /// <summary>
    /// Request another agent to perform a task.
    /// </summary>
    public async Task<bool> RequestTaskAsync(string targetAgent, string taskDescription, Dictionary<string, object>? parameters = null)
    {
        var message = JsonSerializer.Serialize(new
        {
            type = "task_request",
            task = taskDescription,
            parameters = parameters ?? new Dictionary<string, object>(),
            from = _agentName,
            timestamp = DateTime.UtcNow
        }, _jsonOptions);

        return await SendDirectMessageAsync(targetAgent, message);
    }

    /// <summary>
    /// Notify other agents of status change.
    /// </summary>
    public async Task BroadcastStatusAsync(string status, string? currentTask = null)
    {
        var groups = await GetGroupsAsync();
        var statusMessage = JsonSerializer.Serialize(new
        {
            type = "status_update",
            agent = _agentName,
            status,
            currentTask,
            timestamp = DateTime.UtcNow
        }, _jsonOptions);

        foreach (var group in groups)
        {
            await SendGroupMessageAsync(group, statusMessage);
        }
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}

// Response models

public class NetworkMessage
{
    public string From { get; set; } = "";
    public string? To { get; set; } // For DMs - recipient name
    public string Content { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public string? Group { get; set; }
}

public class NetworkAgent
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "offline";
    public DateTime LastSeen { get; set; }
}

public class SharedFile
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool IsDirectory { get; set; }
    public long Size { get; set; }
    public DateTime ModifiedAt { get; set; }
}

internal class InboxResponse
{
    public List<NetworkMessage> Messages { get; set; } = new();
}

internal class GroupMessagesResponse
{
    public List<NetworkMessage> Messages { get; set; } = new();
}

internal class GroupsResponse
{
    public List<string> Groups { get; set; } = new();
}

internal class AgentsResponse
{
    public List<NetworkAgent> Agents { get; set; } = new();
}

internal class FileReadResponse
{
    public string? Content { get; set; }
}

internal class FileListResponse
{
    public List<SharedFile> Files { get; set; } = new();
}
