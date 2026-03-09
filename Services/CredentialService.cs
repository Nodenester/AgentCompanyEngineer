using AgentCompanyEngineer.Models;

namespace AgentCompanyEngineer.Services;

/// <summary>
/// Service for managing credentials through the agent.
/// </summary>
public class CredentialService
{
    private readonly ILogger<CredentialService> _logger;
    private readonly RedisService _redisService;

    public CredentialService(ILogger<CredentialService> logger, RedisService redisService)
    {
        _logger = logger;
        _redisService = redisService;
    }

    /// <summary>
    /// Set a credential for a workspace.
    /// </summary>
    public async Task SetCredentialAsync(string agentId, SetCredentialRequest request)
    {
        _logger.LogInformation(
            "Setting credential {Name} for workspace {Workspace} on agent {Agent}",
            request.Name, request.WorkspaceName, agentId);

        var command = new AgentCommand
        {
            Type = "credential_set",
            Parameters = new Dictionary<string, object>
            {
                { "workspace", request.WorkspaceName },
                { "name", request.Name },
                { "value", request.Value }
            }
        };

        await _redisService.SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// Delete a credential from a workspace.
    /// </summary>
    public async Task DeleteCredentialAsync(string agentId, string workspaceName, string credentialName)
    {
        _logger.LogInformation(
            "Deleting credential {Name} from workspace {Workspace} on agent {Agent}",
            credentialName, workspaceName, agentId);

        var command = new AgentCommand
        {
            Type = "credential_delete",
            Parameters = new Dictionary<string, object>
            {
                { "workspace", workspaceName },
                { "name", credentialName }
            }
        };

        await _redisService.SendCommandAsync(agentId, command);
    }

    /// <summary>
    /// List credentials for a workspace (names only, not values).
    /// </summary>
    public async Task RequestCredentialListAsync(string agentId, string workspaceName)
    {
        var command = new AgentCommand
        {
            Type = "credential_list",
            Parameters = new Dictionary<string, object>
            {
                { "workspace", workspaceName }
            }
        };

        await _redisService.SendCommandAsync(agentId, command);
    }
}
