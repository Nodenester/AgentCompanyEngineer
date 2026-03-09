using AgentCompanyEngineer.Models;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace AgentCompanyEngineer.Services;

/// <summary>
/// Service for managing Persistent Engineer Agent containers.
/// Now with Agent Network support for inter-agent communication.
/// </summary>
public class AgentService : IDisposable
{
    private readonly ILogger<AgentService> _logger;
    private readonly IConfiguration _configuration;
    private readonly RedisService _redisService;
    private readonly AgentNetworkService _networkService;
    private readonly DockerClient _dockerClient;
    private readonly Dictionary<string, Agent> _agents = new();

    private const string AgentImageName = "agentcompany-engineer:latest";
    private const string NetworkName = "agent-network";
    private const string RedisContainerName = "agentcompany-redis";
    private const string RedisImageName = "redis:7-alpine";
    private const string ContainerPrefix = "agentcompany-";

    public AgentService(
        ILogger<AgentService> logger,
        IConfiguration configuration,
        RedisService redisService,
        AgentNetworkService networkService)
    {
        _logger = logger;
        _configuration = configuration;
        _redisService = redisService;
        _networkService = networkService;

        // Connect to Docker
        var dockerUri = configuration["Docker:Uri"];
        if (string.IsNullOrEmpty(dockerUri))
        {
            // Auto-detect based on OS
            dockerUri = OperatingSystem.IsWindows()
                ? "npipe://./pipe/docker_engine"
                : "unix:///var/run/docker.sock";
        }
        _dockerClient = new DockerClientConfiguration(new Uri(dockerUri)).CreateClient();
    }

    /// <summary>
    /// Get all agents.
    /// </summary>
    public IEnumerable<Agent> GetAgents()
    {
        return _agents.Values;
    }

    /// <summary>
    /// Get an agent by ID.
    /// </summary>
    public Agent? GetAgent(string agentId)
    {
        return _agents.TryGetValue(agentId, out var agent) ? agent : null;
    }

    /// <summary>
    /// Check if a Docker container is running by its container ID.
    /// Returns the agent info if found and running, or null if not.
    /// </summary>
    public async Task<Agent?> GetAgentByContainerIdAsync(string containerId)
    {
        try
        {
            var containerInfo = await _dockerClient.Containers.InspectContainerAsync(containerId);
            if (containerInfo == null || containerInfo.State?.Running != true)
                return null;

            // Extract agent ID from container name (agentcompany-{agentId})
            var name = containerInfo.Name.TrimStart('/');
            var agentId = name.Replace(ContainerPrefix, "");

            // Check if already in our cache
            if (_agents.TryGetValue(agentId, out var cachedAgent))
                return cachedAgent;

            // Reconstruct agent from container info
            var agent = new Agent
            {
                Id = agentId,
                Name = name,
                State = AgentState.Idle,
                ContainerId = containerInfo.ID,
                CreatedAt = containerInfo.Created,
                LastActivityAt = DateTime.UtcNow
            };

            // Extract port mappings
            if (containerInfo.NetworkSettings?.Ports != null)
            {
                if (containerInfo.NetworkSettings.Ports.TryGetValue("6080/tcp", out var vncPorts) && vncPorts?.Count > 0)
                {
                    agent.VncUrl = $"http://localhost:{vncPorts[0].HostPort}/vnc.html?autoconnect=true&password=agentpwd&resize=scale&view_only=false";
                }
                if (containerInfo.NetworkSettings.Ports.TryGetValue("8080/tcp", out var healthPorts) && healthPorts?.Count > 0)
                {
                    agent.HealthUrl = $"http://localhost:{healthPorts[0].HostPort}/health";
                }
            }

            // Cache it
            _agents[agentId] = agent;

            return agent;
        }
        catch (Docker.DotNet.DockerContainerNotFoundException)
        {
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error checking container {ContainerId}", containerId);
            return null;
        }
    }

    /// <summary>
    /// Ensure Docker network and Redis container are running.
    /// </summary>
    public async Task EnsureInfrastructureAsync()
    {
        _logger.LogInformation("Ensuring infrastructure is ready...");

        // Ensure network exists
        var networks = await _dockerClient.Networks.ListNetworksAsync();
        if (!networks.Any(n => n.Name == NetworkName))
        {
            _logger.LogInformation("Creating network {Name}", NetworkName);
            await _dockerClient.Networks.CreateNetworkAsync(new NetworksCreateParameters
            {
                Name = NetworkName,
                Driver = "bridge"
            });
        }

        // Ensure Redis container is running
        var containers = await _dockerClient.Containers.ListContainersAsync(new ContainersListParameters
        {
            All = true,
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                { "name", new Dictionary<string, bool> { { RedisContainerName, true } } }
            }
        });

        var redisContainer = containers.FirstOrDefault();

        if (redisContainer == null)
        {
            _logger.LogInformation("Creating Redis container");

            // Pull Redis image if needed
            try
            {
                await _dockerClient.Images.CreateImageAsync(
                    new ImagesCreateParameters { FromImage = RedisImageName },
                    null,
                    new Progress<JSONMessage>());
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Could not pull Redis image: {Error}", ex.Message);
            }

            var createResponse = await _dockerClient.Containers.CreateContainerAsync(new CreateContainerParameters
            {
                Name = RedisContainerName,
                Image = RedisImageName,
                Cmd = new List<string> { "redis-server", "--appendonly", "yes" },
                HostConfig = new HostConfig
                {
                    NetworkMode = NetworkName,
                    PortBindings = new Dictionary<string, IList<PortBinding>>
                    {
                        { "6379/tcp", new List<PortBinding> { new() { HostPort = "6379" } } }
                    },
                    RestartPolicy = new RestartPolicy { Name = RestartPolicyKind.UnlessStopped }
                }
            });

            await _dockerClient.Containers.StartContainerAsync(createResponse.ID, null);
            _logger.LogInformation("Redis container started");

            // Wait for Redis to be ready
            await Task.Delay(2000);
        }
        else if (redisContainer.State != "running")
        {
            _logger.LogInformation("Starting existing Redis container");
            await _dockerClient.Containers.StartContainerAsync(redisContainer.ID, null);
            await Task.Delay(2000);
        }
    }

    /// <summary>
    /// Create and start a new agent (legacy signature for backward compatibility).
    /// </summary>
    public async Task<Agent> CreateAgentAsync(string name, string? anthropicApiKey = null, string? githubToken = null)
    {
        var credentials = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(anthropicApiKey))
            credentials["anthropic"] = anthropicApiKey;
        if (!string.IsNullOrEmpty(githubToken))
            credentials["github"] = githubToken;

        return await CreateAgentAsync(name, credentials);
    }

    /// <summary>
    /// Create and start a new agent with all credentials.
    /// </summary>
    /// <param name="name">Agent name</param>
    /// <param name="credentials">Dictionary of credential type -> value (e.g., "github" -> token, "anthropic" -> key)</param>
    public async Task<Agent> CreateAgentAsync(string name, Dictionary<string, string> credentials)
    {
        // Ensure infrastructure first
        await EnsureInfrastructureAsync();

        var agentId = Guid.NewGuid().ToString("N")[..8];

        _logger.LogInformation("Creating agent {Name} with ID {Id}", name, agentId);

        // Get Agent Network URL from config (for container to connect back)
        var agentNetworkUrl = _configuration["AgentNetwork:Url"] ?? "http://host.docker.internal:5050";

        // Create container
        var createParams = new CreateContainerParameters
        {
            Name = $"{ContainerPrefix}{agentId}",
            Image = AgentImageName,
            Env = new List<string>
            {
                $"AGENT_ID={agentId}",
                $"AGENT_NAME={name}",
                $"REDIS_URL=redis://{RedisContainerName}:6379",
                $"AGENT_NETWORK_URL={agentNetworkUrl.Replace("localhost", "host.docker.internal")}",
                "VNC_RESOLUTION=1920x1080x24",
                "VNC_PASSWORD=agentpwd",
                "MAX_CODING_ITERATIONS=500"
            },
            ExposedPorts = new Dictionary<string, EmptyStruct>
            {
                { "5900/tcp", default },
                { "6080/tcp", default },
                { "8080/tcp", default }
            },
            HostConfig = new HostConfig
            {
                NetworkMode = NetworkName,
                PortBindings = new Dictionary<string, IList<PortBinding>>
                {
                    { "5900/tcp", new List<PortBinding> { new() { HostPort = "0" } } },
                    { "6080/tcp", new List<PortBinding> { new() { HostPort = "0" } } },
                    { "8080/tcp", new List<PortBinding> { new() { HostPort = "0" } } }
                },
                Binds = GetVolumeMounts(agentId),
                RestartPolicy = new RestartPolicy { Name = RestartPolicyKind.UnlessStopped }
            }
        };

        // Add all credentials as environment variables
        foreach (var (credType, value) in credentials)
        {
            if (string.IsNullOrEmpty(value)) continue;

            var envVarName = GetEnvVarNameForCredential(credType);
            if (envVarName != null)
            {
                createParams.Env.Add($"{envVarName}={value}");
                _logger.LogDebug("Added credential {Type} as {EnvVar}", credType, envVarName);
            }
        }

        var response = await _dockerClient.Containers.CreateContainerAsync(createParams);

        // Start container
        await _dockerClient.Containers.StartContainerAsync(response.ID, null);

        // Get container info for ports
        var containerInfo = await _dockerClient.Containers.InspectContainerAsync(response.ID);

        var agent = new Agent
        {
            Id = agentId,
            Name = name,
            State = AgentState.Starting,
            ContainerId = response.ID,
            CreatedAt = DateTime.UtcNow,
            LastActivityAt = DateTime.UtcNow
        };

        // Extract port mappings
        if (containerInfo.NetworkSettings?.Ports != null)
        {
            if (containerInfo.NetworkSettings.Ports.TryGetValue("6080/tcp", out var vncPorts) && vncPorts.Count > 0)
            {
                agent.VncUrl = $"http://localhost:{vncPorts[0].HostPort}/vnc.html?autoconnect=true&password=agentpwd&resize=scale&view_only=false";
            }
            if (containerInfo.NetworkSettings.Ports.TryGetValue("8080/tcp", out var healthPorts) && healthPorts.Count > 0)
            {
                agent.HealthUrl = $"http://localhost:{healthPorts[0].HostPort}/health";
            }
        }

        _agents[agentId] = agent;

        // Subscribe to agent events for status updates
        await SubscribeToAgentEventsAsync(agentId);

        _logger.LogInformation("Agent {Name} ({Id}) created with container {ContainerId}", name, agentId, response.ID);

        return agent;
    }

    /// <summary>
    /// Subscribe to Redis events for a specific agent.
    /// </summary>
    private async Task SubscribeToAgentEventsAsync(string agentId)
    {
        try
        {
            await _redisService.SubscribeToEventsAsync(agentId, agentEvent =>
            {
                try
                {
                    switch (agentEvent.Type)
                    {
                        case "daemon_started":
                            UpdateAgentState(agentId, AgentState.Idle);
                            _logger.LogInformation("Agent {Id} is now online", agentId);
                            break;

                        case "state_change":
                            var state = agentEvent.Data.GetValueOrDefault("state")?.ToString();
                            if (state == "idle")
                            {
                                UpdateAgentState(agentId, AgentState.Idle);
                            }
                            else if (state == "running")
                            {
                                UpdateAgentState(agentId, AgentState.Running);
                            }
                            break;

                        case "task_started":
                            UpdateAgentState(agentId, AgentState.Running);
                            break;

                        case "task_completed":
                        case "task_stopped":
                            UpdateAgentState(agentId, AgentState.Idle);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error processing agent event for {AgentId}", agentId);
                }
            });
            _logger.LogDebug("Subscribed to events for agent {AgentId}", agentId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to subscribe to events for agent {AgentId}", agentId);
        }
    }

    /// <summary>
    /// Stop and remove an agent.
    /// </summary>
    public async Task RemoveAgentAsync(string agentId)
    {
        if (!_agents.TryGetValue(agentId, out var agent))
        {
            throw new ArgumentException($"Agent not found: {agentId}");
        }

        _logger.LogInformation("Removing agent {Id}", agentId);

        agent.State = AgentState.Stopping;

        // Stop container (ignore errors if already stopped)
        try
        {
            await _dockerClient.Containers.StopContainerAsync(agent.ContainerId, new ContainerStopParameters
            {
                WaitBeforeKillSeconds = 5 // Reduced from 30 for faster deletion
            });
        }
        catch (Docker.DotNet.DockerContainerNotFoundException)
        {
            _logger.LogWarning("Container {ContainerId} not found during stop, may already be removed", agent.ContainerId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to stop container {ContainerId}, attempting removal anyway", agent.ContainerId);
        }

        // Remove container
        try
        {
            await _dockerClient.Containers.RemoveContainerAsync(agent.ContainerId, new ContainerRemoveParameters
            {
                Force = true,
                RemoveVolumes = false // Keep workspace data
            });
            _logger.LogInformation("Container {ContainerId} removed successfully", agent.ContainerId);
        }
        catch (Docker.DotNet.DockerContainerNotFoundException)
        {
            _logger.LogWarning("Container {ContainerId} not found during removal, may already be removed", agent.ContainerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove container {ContainerId}", agent.ContainerId);
            throw; // Re-throw so UI shows error
        }

        _agents.Remove(agentId);

        _logger.LogInformation("Agent {Id} removed", agentId);
    }

    /// <summary>
    /// Restart an agent container.
    /// </summary>
    public async Task RestartAgentAsync(string agentId)
    {
        if (!_agents.TryGetValue(agentId, out var agent))
        {
            throw new ArgumentException($"Agent not found: {agentId}");
        }

        _logger.LogInformation("Restarting agent {Id}", agentId);

        await _dockerClient.Containers.RestartContainerAsync(agent.ContainerId, new ContainerRestartParameters());

        agent.State = AgentState.Starting;
        agent.LastActivityAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Refresh agent list from Docker.
    /// </summary>
    public async Task RefreshAgentsAsync()
    {
        var containers = await _dockerClient.Containers.ListContainersAsync(new ContainersListParameters
        {
            All = true,
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                { "name", new Dictionary<string, bool> { { ContainerPrefix, true } } }
            }
        });

        foreach (var container in containers)
        {
            // Extract agent ID from container name (exclude redis and other infrastructure)
            var name = container.Names.FirstOrDefault()?.TrimStart('/') ?? "";
            if (name.StartsWith(ContainerPrefix) && !name.Contains("redis"))
            {
                var agentId = name.Replace(ContainerPrefix, "");

                if (!_agents.ContainsKey(agentId))
                {
                    // Discovered an existing agent
                    var state = container.State switch
                    {
                        "running" => AgentState.Idle,
                        "exited" => AgentState.Offline,
                        "paused" => AgentState.Offline,
                        _ => AgentState.Offline
                    };

                    var agent = new Agent
                    {
                        Id = agentId,
                        Name = name,
                        State = state,
                        ContainerId = container.ID,
                        CreatedAt = container.Created,
                        LastActivityAt = DateTime.UtcNow
                    };

                    // Get port mappings for VNC
                    try
                    {
                        var containerInfo = await _dockerClient.Containers.InspectContainerAsync(container.ID);
                        if (containerInfo.NetworkSettings?.Ports?.TryGetValue("6080/tcp", out var vncPorts) == true && vncPorts?.Count > 0)
                        {
                            agent.VncUrl = $"http://localhost:{vncPorts[0].HostPort}/vnc.html?autoconnect=true&password=agentpwd&resize=scale&view_only=false";
                        }
                    }
                    catch { /* Ignore errors getting ports */ }

                    // Read actual state from Redis if available
                    try
                    {
                        var redisState = await _redisService.GetAgentStateAsync(agentId);
                        if (redisState != null && redisState.Data.TryGetValue("state", out var stateObj))
                        {
                            var stateStr = stateObj?.ToString();
                            agent.State = stateStr switch
                            {
                                "idle" => AgentState.Idle,
                                "running" => AgentState.Running,
                                _ => state
                            };
                            _logger.LogInformation("Agent {Id} state from Redis: {State}", agentId, stateStr);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Could not read state from Redis for agent {Id}", agentId);
                    }

                    _agents[agentId] = agent;

                    // Subscribe to events for discovered agent
                    _ = SubscribeToAgentEventsAsync(agentId);

                    _logger.LogInformation("Discovered existing agent {Id}", agentId);
                }
                else
                {
                    // Update state of known agent
                    var agent = _agents[agentId];

                    if (container.State == "running")
                    {
                        // Read actual state from Redis
                        try
                        {
                            var redisState = await _redisService.GetAgentStateAsync(agentId);
                            if (redisState != null && redisState.Data.TryGetValue("state", out var stateObj))
                            {
                                var stateStr = stateObj?.ToString();
                                agent.State = stateStr switch
                                {
                                    "idle" => AgentState.Idle,
                                    "running" => AgentState.Running,
                                    _ => agent.State == AgentState.Starting ? AgentState.Starting : AgentState.Idle
                                };
                            }
                            else if (agent.State == AgentState.Starting)
                            {
                                // No Redis state yet, keep as Starting
                            }
                            else
                            {
                                agent.State = AgentState.Idle;
                            }
                        }
                        catch
                        {
                            // Can't read Redis, assume idle if running
                            if (agent.State != AgentState.Starting)
                            {
                                agent.State = AgentState.Idle;
                            }
                        }
                    }
                    else
                    {
                        agent.State = AgentState.Offline;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Check health of an agent.
    /// </summary>
    public async Task<bool> CheckHealthAsync(string agentId)
    {
        if (!_agents.TryGetValue(agentId, out var agent) || string.IsNullOrEmpty(agent.HealthUrl))
        {
            return false;
        }

        try
        {
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await httpClient.GetAsync(agent.HealthUrl);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Update agent state from Redis event.
    /// </summary>
    public void UpdateAgentState(string agentId, AgentState state, string? workspace = null, string? task = null)
    {
        if (_agents.TryGetValue(agentId, out var agent))
        {
            agent.State = state;
            agent.CurrentWorkspace = workspace ?? agent.CurrentWorkspace;
            agent.CurrentTask = task ?? agent.CurrentTask;
            agent.LastActivityAt = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Get volume mounts for the agent container.
    /// </summary>
    private List<string> GetVolumeMounts(string agentId)
    {
        var mounts = new List<string>
        {
            $"{ContainerPrefix}{agentId}-workspace:/workspace"
        };

        // Mount local Claude credentials if available (same as CoderAgentz)
        var claudeDir = GetClaudeCredentialsPath();
        if (!string.IsNullOrEmpty(claudeDir) && Directory.Exists(claudeDir))
        {
            // Mount to /claude-credentials, entrypoint will copy to /home/agent/.claude
            mounts.Add($"{claudeDir}:/claude-credentials:ro");
            _logger.LogInformation("Mounting Claude credentials from {Path}", claudeDir);
        }
        else
        {
            _logger.LogWarning("No Claude credentials found at {Path}", claudeDir ?? "unknown");
        }

        return mounts;
    }

    /// <summary>
    /// Get the path to Claude Code credentials.
    /// </summary>
    private static string? GetClaudeCredentialsPath()
    {
        if (OperatingSystem.IsWindows())
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(userProfile, ".claude");
        }
        else
        {
            var home = Environment.GetEnvironmentVariable("HOME");
            return string.IsNullOrEmpty(home) ? null : Path.Combine(home, ".claude");
        }
    }

    /// <summary>
    /// Connect an agent to the Agent Network for inter-agent communication.
    /// </summary>
    public async Task<bool> ConnectAgentToNetworkAsync(string agentId)
    {
        if (!_agents.TryGetValue(agentId, out var agent))
        {
            return false;
        }

        var success = await _networkService.ConnectAsync(agent.Name);
        if (success)
        {
            _logger.LogInformation("Agent {Name} ({Id}) connected to Agent Network", agent.Name, agentId);

            // Broadcast that we're online
            await _networkService.BroadcastStatusAsync("online");
        }
        return success;
    }

    /// <summary>
    /// Request another agent to perform a task via the Agent Network.
    /// </summary>
    public async Task<bool> RequestTaskFromAgentAsync(string fromAgentId, string targetAgentName, string taskDescription)
    {
        if (!_agents.TryGetValue(fromAgentId, out var agent))
        {
            return false;
        }

        return await _networkService.RequestTaskAsync(targetAgentName, taskDescription, new Dictionary<string, object>
        {
            { "requestedBy", agent.Name },
            { "agentId", fromAgentId }
        });
    }

    /// <summary>
    /// Get list of all agents visible in the Agent Network.
    /// </summary>
    public async Task<List<NetworkAgent>> GetNetworkAgentsAsync()
    {
        return await _networkService.GetAgentsAsync();
    }

    /// <summary>
    /// Send a message to a group in the Agent Network.
    /// </summary>
    public async Task<bool> SendGroupMessageAsync(string groupName, string message)
    {
        return await _networkService.SendGroupMessageAsync(groupName, message);
    }

    /// <summary>
    /// Send a command to an agent via Redis.
    /// </summary>
    public async Task SendCommandAsync(string agentId, string commandType, Dictionary<string, object>? parameters = null)
    {
        if (!_redisService.IsConnected)
        {
            _logger.LogWarning("Cannot send command - Redis not connected");
            return;
        }

        var command = new AgentCommand
        {
            Type = commandType,
            Parameters = parameters ?? new Dictionary<string, object>()
        };

        try
        {
            await _redisService.SendCommandAsync(agentId, command);
            _logger.LogInformation("Sent {Command} command to agent {AgentId}", commandType, agentId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send {Command} command to agent {AgentId}", commandType, agentId);
        }
    }

    /// <summary>
    /// Tell an agent to join a group for receiving messages.
    /// </summary>
    public async Task JoinAgentToGroupAsync(string agentId, string groupName)
    {
        await SendCommandAsync(agentId, "join_group", new Dictionary<string, object>
        {
            { "group_name", groupName }
        });
    }

    /// <summary>
    /// Tell an agent to leave a group.
    /// </summary>
    public async Task RemoveAgentFromGroupAsync(string agentId, string groupName)
    {
        await SendCommandAsync(agentId, "leave_group", new Dictionary<string, object>
        {
            { "group_name", groupName }
        });
    }

    /// <summary>
    /// Map credential types to their environment variable names.
    /// </summary>
    private static string? GetEnvVarNameForCredential(string credentialType)
    {
        return credentialType.ToLowerInvariant() switch
        {
            "github" => "GITHUB_TOKEN",
            "anthropic" => "ANTHROPIC_API_KEY",
            "runway" => "RUNWAY_API_KEY",
            "replicate" => "REPLICATE_API_TOKEN",
            "unsplash" => "UNSPLASH_ACCESS_KEY",
            "pexels" => "PEXELS_API_KEY",
            "openai" => "OPENAI_API_KEY",
            "fal" => "FAL_KEY",
            "piapi" => "PIAPI_API_KEY",
            "gemini" => "GEMINI_API_KEY",
            _ => null
        };
    }

    public void Dispose()
    {
        _dockerClient.Dispose();
        _networkService.Dispose();
    }
}
