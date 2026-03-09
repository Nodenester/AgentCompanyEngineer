using Docker.DotNet;
using Docker.DotNet.Models;

namespace AgentCompanyEngineer.Services;

/// <summary>
/// Service for Docker operations.
/// </summary>
public class DockerService : IDisposable
{
    private readonly ILogger<DockerService> _logger;
    private readonly DockerClient _client;

    public DockerService(ILogger<DockerService> logger, IConfiguration configuration)
    {
        _logger = logger;

        var dockerUri = configuration["Docker:Uri"];

        // Auto-detect Docker URI
        if (string.IsNullOrEmpty(dockerUri))
        {
            if (OperatingSystem.IsWindows())
            {
                dockerUri = "npipe://./pipe/docker_engine";
            }
            else
            {
                dockerUri = "unix:///var/run/docker.sock";
            }
        }

        _logger.LogInformation("Connecting to Docker at {Uri}", dockerUri);
        _client = new DockerClientConfiguration(new Uri(dockerUri)).CreateClient();
    }

    /// <summary>
    /// Check if Docker is available.
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            await _client.System.PingAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Get Docker version info.
    /// </summary>
    public async Task<VersionResponse> GetVersionAsync()
    {
        return await _client.System.GetVersionAsync();
    }

    /// <summary>
    /// List containers.
    /// </summary>
    public async Task<IList<ContainerListResponse>> ListContainersAsync(bool all = false)
    {
        return await _client.Containers.ListContainersAsync(new ContainersListParameters { All = all });
    }

    /// <summary>
    /// Get container logs.
    /// </summary>
    public async Task<string> GetContainerLogsAsync(string containerId, int tailLines = 100)
    {
        var multiplexedStream = await _client.Containers.GetContainerLogsAsync(containerId, false, new ContainerLogsParameters
        {
            ShowStdout = true,
            ShowStderr = true,
            Tail = tailLines.ToString(),
            Timestamps = true
        });

        // Read from multiplexed stream
        using var memoryStream = new MemoryStream();
        await multiplexedStream.CopyOutputToAsync(null, memoryStream, memoryStream, default);
        memoryStream.Position = 0;
        using var reader = new StreamReader(memoryStream);
        return await reader.ReadToEndAsync();
    }

    /// <summary>
    /// Build image from Dockerfile.
    /// </summary>
    public async Task BuildImageAsync(string contextPath, string dockerfilePath, string imageName, IProgress<string>? progress = null)
    {
        _logger.LogInformation("Building image {Name} from {Path}", imageName, contextPath);

        // Create tar archive of context
        var tarPath = Path.Combine(Path.GetTempPath(), $"docker-context-{Guid.NewGuid()}.tar");

        try
        {
            // Create tar file
            await CreateTarAsync(contextPath, tarPath);

            using var tarStream = File.OpenRead(tarPath);

            var buildParams = new ImageBuildParameters
            {
                Tags = new List<string> { imageName },
                Dockerfile = dockerfilePath,
                Remove = true,
                ForceRemove = true
            };

            var buildProgress = await _client.Images.BuildImageFromDockerfileAsync(tarStream, buildParams);

            using var reader = new StreamReader(buildProgress);
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                progress?.Report(line);
                _logger.LogDebug("Build: {Line}", line);
            }

            _logger.LogInformation("Image {Name} built successfully", imageName);
        }
        finally
        {
            if (File.Exists(tarPath))
            {
                File.Delete(tarPath);
            }
        }
    }

    private async Task CreateTarAsync(string sourceDirectory, string tarPath)
    {
        // Simple tar creation using shell command
        var isWindows = OperatingSystem.IsWindows();

        if (isWindows)
        {
            // On Windows, use PowerShell or tar if available
            using var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "tar",
                    Arguments = $"-cvf \"{tarPath}\" -C \"{sourceDirectory}\" .",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            await process.WaitForExitAsync();
        }
        else
        {
            using var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "tar",
                    Arguments = $"-cvf {tarPath} -C {sourceDirectory} .",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false
                }
            };

            process.Start();
            await process.WaitForExitAsync();
        }
    }

    /// <summary>
    /// Pull an image.
    /// </summary>
    public async Task PullImageAsync(string imageName, IProgress<string>? progress = null)
    {
        _logger.LogInformation("Pulling image {Name}", imageName);

        var pullProgress = new Progress<JSONMessage>(msg =>
        {
            var status = $"{msg.Status} {msg.ProgressMessage}";
            progress?.Report(status);
        });

        await _client.Images.CreateImageAsync(
            new ImagesCreateParameters { FromImage = imageName },
            null,
            pullProgress);

        _logger.LogInformation("Image {Name} pulled successfully", imageName);
    }

    /// <summary>
    /// Create a network if it doesn't exist.
    /// </summary>
    public async Task EnsureNetworkAsync(string networkName)
    {
        var networks = await _client.Networks.ListNetworksAsync();

        if (!networks.Any(n => n.Name == networkName))
        {
            _logger.LogInformation("Creating network {Name}", networkName);

            await _client.Networks.CreateNetworkAsync(new NetworksCreateParameters
            {
                Name = networkName,
                Driver = "bridge"
            });
        }
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}
