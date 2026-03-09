using System.Text.Json;
using AgentCompanyEngineer.Models;
using StackExchange.Redis;

namespace AgentCompanyEngineer.Services;

/// <summary>
/// Service for Redis pub/sub messaging with agents.
/// </summary>
public class RedisService : IDisposable
{
    private readonly ILogger<RedisService> _logger;
    private readonly IConfiguration _configuration;
    private ConnectionMultiplexer? _redis;
    private ISubscriber? _subscriber;
    private readonly Dictionary<string, List<Action<AgentEvent>>> _eventHandlers = new();
    private bool _isConnected;

    // Use camelCase for JSON to match Python expectations
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public RedisService(ILogger<RedisService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Returns true if connected to Redis.
    /// </summary>
    public bool IsConnected => _isConnected;

    /// <summary>
    /// Connect to Redis server. Returns true if connection succeeded.
    /// </summary>
    public async Task<bool> ConnectAsync()
    {
        if (_isConnected) return true;
        if (_connectionAttempted) return false; // Don't retry if already failed

        _connectionAttempted = true;
        var redisUrl = _configuration["Redis:ConnectionString"] ?? "localhost:6379";
        _logger.LogInformation("Connecting to Redis at {Url}", redisUrl);

        try
        {
            var options = ConfigurationOptions.Parse(redisUrl);
            options.ConnectTimeout = 500; // 500ms timeout
            options.SyncTimeout = 500;
            options.ConnectRetry = 0; // No retries
            options.AbortOnConnectFail = true;

            _redis = await ConnectionMultiplexer.ConnectAsync(options);
            _subscriber = _redis.GetSubscriber();
            _isConnected = true;
            _logger.LogInformation("Connected to Redis");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Redis unavailable - agent communication disabled");
            return false;
        }
    }

    private bool _connectionAttempted;

    /// <summary>
    /// Send a command to an agent.
    /// </summary>
    public async Task SendCommandAsync(string agentId, AgentCommand command)
    {
        if (!_isConnected || _subscriber == null)
        {
            throw new InvalidOperationException("Not connected to Redis");
        }

        var channel = $"agent:{agentId}:commands";
        var message = JsonSerializer.Serialize(command, _jsonOptions);

        _logger.LogDebug("Sending command to {Channel}: {Type}", channel, command.Type);
        _logger.LogDebug("Command JSON: {Message}", message);
        await _subscriber.PublishAsync(RedisChannel.Literal(channel), message);
    }

    /// <summary>
    /// Subscribe to events from an agent.
    /// </summary>
    public async Task SubscribeToEventsAsync(string agentId, Action<AgentEvent> handler)
    {
        if (!_isConnected || _subscriber == null)
        {
            throw new InvalidOperationException("Not connected to Redis");
        }

        var channel = $"agent:{agentId}:events";

        // Track handlers
        if (!_eventHandlers.ContainsKey(channel))
        {
            _eventHandlers[channel] = new List<Action<AgentEvent>>();

            // Subscribe to channel
            await _subscriber.SubscribeAsync(RedisChannel.Literal(channel), (ch, message) =>
            {
                try
                {
                    if (message.HasValue)
                    {
                        _logger.LogDebug("Received event: {Message}", message.ToString());
                        var agentEvent = JsonSerializer.Deserialize<AgentEvent>(message.ToString(), _jsonOptions);
                        if (agentEvent != null)
                        {
                            _logger.LogDebug("Parsed event type: {Type}", agentEvent.Type);
                            foreach (var h in _eventHandlers[channel])
                            {
                                h(agentEvent);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing event from {Channel}", channel);
                }
            });

            _logger.LogInformation("Subscribed to {Channel}", channel);
        }

        _eventHandlers[channel].Add(handler);
    }

    /// <summary>
    /// Unsubscribe from events.
    /// </summary>
    public async Task UnsubscribeFromEventsAsync(string agentId, Action<AgentEvent> handler)
    {
        var channel = $"agent:{agentId}:events";

        if (_eventHandlers.ContainsKey(channel))
        {
            _eventHandlers[channel].Remove(handler);

            if (_eventHandlers[channel].Count == 0 && _subscriber != null)
            {
                await _subscriber.UnsubscribeAsync(RedisChannel.Literal(channel));
                _eventHandlers.Remove(channel);
                _logger.LogInformation("Unsubscribed from {Channel}", channel);
            }
        }
    }

    /// <summary>
    /// Get the current state of an agent.
    /// </summary>
    public async Task<AgentEvent?> GetAgentStateAsync(string agentId)
    {
        if (!_isConnected || _redis == null)
        {
            return null;
        }

        var db = _redis.GetDatabase();
        var key = $"agent:{agentId}:state";
        var value = await db.StringGetAsync(key);

        if (value.HasValue)
        {
            return JsonSerializer.Deserialize<AgentEvent>(value.ToString(), _jsonOptions);
        }

        return null;
    }

    /// <summary>
    /// Send a task to an agent.
    /// </summary>
    public async Task SendTaskAsync(string agentId, string task)
    {
        var command = new AgentCommand
        {
            Type = "task",
            Parameters = new Dictionary<string, object> { { "task", task } }
        };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Send a cross-workspace task to an agent.
    /// </summary>
    public async Task SendCrossWorkspaceTaskAsync(string agentId, string task, IEnumerable<string> workspaces)
    {
        // Format: /cross-workspace-loop workspace1,workspace2 "task"
        var workspaceList = string.Join(",", workspaces);
        var formattedTask = $"/cross-workspace-loop {workspaceList} \"{task}\"";
        await SendTaskAsync(agentId, formattedTask);
    }

    /// <summary>
    /// Request a screenshot from an agent.
    /// </summary>
    public async Task RequestScreenshotAsync(string agentId)
    {
        var command = new AgentCommand { Type = "screenshot" };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Stop the current task on an agent.
    /// </summary>
    public async Task StopTaskAsync(string agentId)
    {
        var command = new AgentCommand { Type = "stop" };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Request status from an agent.
    /// </summary>
    public async Task RequestStatusAsync(string agentId)
    {
        var command = new AgentCommand { Type = "status" };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Create a workspace on an agent.
    /// </summary>
    public async Task CreateWorkspaceAsync(string agentId, string name, string repoUrl, string? branch = null, string? githubToken = null)
    {
        var parameters = new Dictionary<string, object>
        {
            { "name", name },
            { "repo_url", repoUrl }
        };

        if (!string.IsNullOrEmpty(branch))
        {
            parameters["branch"] = branch;
        }

        if (!string.IsNullOrEmpty(githubToken))
        {
            parameters["github_token"] = githubToken;
        }

        var command = new AgentCommand
        {
            Type = "workspace_create",
            Parameters = parameters
        };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Switch workspace on an agent.
    /// </summary>
    public async Task SwitchWorkspaceAsync(string agentId, string name)
    {
        var command = new AgentCommand
        {
            Type = "workspace_switch",
            Parameters = new Dictionary<string, object> { { "name", name } }
        };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Delete a workspace on an agent.
    /// </summary>
    public async Task DeleteWorkspaceAsync(string agentId, string name)
    {
        var command = new AgentCommand
        {
            Type = "workspace_delete",
            Parameters = new Dictionary<string, object> { { "name", name } }
        };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Ping an agent to check if it's alive.
    /// </summary>
    public async Task PingAsync(string agentId)
    {
        var command = new AgentCommand { Type = "ping" };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Set the system prompt for an agent.
    /// </summary>
    public async Task SetSystemPromptAsync(string agentId, string? systemPrompt)
    {
        if (!_isConnected || _redis == null)
        {
            throw new InvalidOperationException("Not connected to Redis");
        }

        var db = _redis.GetDatabase();
        var key = $"agent:{agentId}:system_prompt";

        if (string.IsNullOrWhiteSpace(systemPrompt))
        {
            await db.KeyDeleteAsync(key);
        }
        else
        {
            await db.StringSetAsync(key, systemPrompt);
        }

        _logger.LogInformation("Updated system prompt for agent {AgentId}", agentId);

        // Notify the agent to reload the system prompt
        var command = new AgentCommand
        {
            Type = "reload_system_prompt",
            Parameters = new Dictionary<string, object> { { "system_prompt", systemPrompt ?? "" } }
        };
        await SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Get the system prompt for an agent.
    /// </summary>
    public async Task<string?> GetSystemPromptAsync(string agentId)
    {
        if (!_isConnected || _redis == null)
        {
            return null;
        }

        var db = _redis.GetDatabase();
        var key = $"agent:{agentId}:system_prompt";
        var value = await db.StringGetAsync(key);

        return value.HasValue ? value.ToString() : null;
    }

    public void Dispose()
    {
        _redis?.Dispose();
    }
}
