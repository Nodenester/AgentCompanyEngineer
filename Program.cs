using AgentCompanyEngineer.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// Load environment variables from .env file
DotNetEnv.Env.Load();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpContextAccessor();

// Add Redis service
builder.Services.AddSingleton<RedisService>();

// Add Agent Network service for inter-agent communication
builder.Services.AddSingleton<AgentNetworkService>();

// Add Agent service
builder.Services.AddSingleton<AgentService>();

// Add Credential service
builder.Services.AddScoped<CredentialService>();

// Add Docker service
builder.Services.AddSingleton<DockerService>();

// Add GitHub service
builder.Services.AddScoped<GitHubService>();

// Add HTTP client for health checks
builder.Services.AddHttpClient();

// Configure authentication (GitHub OAuth is optional)
var githubClientId = Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID");
var githubClientSecret = Environment.GetEnvironmentVariable("GITHUB_CLIENT_SECRET");
var githubOAuthEnabled = !string.IsNullOrEmpty(githubClientId) && !string.IsNullOrEmpty(githubClientSecret);

var authBuilder = builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    if (githubOAuthEnabled)
    {
        options.DefaultChallengeScheme = "GitHub";
    }
})
.AddCookie(options =>
{
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
});

// Only add GitHub OAuth if credentials are configured
if (githubOAuthEnabled)
{
    authBuilder.AddGitHub(options =>
    {
        options.ClientId = githubClientId!;
        options.ClientSecret = githubClientSecret!;
        options.Scope.Add("read:user");
        options.Scope.Add("repo");
        options.SaveTokens = true;
        options.Events.OnCreatingTicket = context =>
        {
            // Save the access token to claims so we can use it later
            if (context.AccessToken != null)
            {
                context.Identity?.AddClaim(new Claim("access_token", context.AccessToken));
            }
            return Task.CompletedTask;
        };
    });
}

builder.Services.AddAuthorization();

// Store GitHub OAuth status for use in components
builder.Services.AddSingleton(new GitHubOAuthConfig { IsEnabled = githubOAuthEnabled });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

// Auth endpoints
app.MapGet("/login", async context =>
{
    var oauthConfig = context.RequestServices.GetRequiredService<GitHubOAuthConfig>();
    if (!oauthConfig.IsEnabled)
    {
        context.Response.Redirect("/?error=oauth_not_configured");
        return;
    }
    await context.ChallengeAsync("GitHub", new AuthenticationProperties
    {
        RedirectUri = "/"
    });
});

app.MapGet("/logout", async context =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    context.Response.Redirect("/");
});

app.MapRazorComponents<AgentCompanyEngineer.Components.App>()
    .AddInteractiveServerRenderMode();

app.Run();

// Configuration class for GitHub OAuth status
public class GitHubOAuthConfig
{
    public bool IsEnabled { get; set; }
}
