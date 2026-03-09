# AgentCompanyEngineer

> **Built: January 23-24, 2026** by NodeNestor (20, self-taught)

**Status: Archived**

---

## What is this?

A persistent, autonomous AI software engineer agent that runs inside a Docker container with a full Linux desktop environment. The agent receives tasks via Redis, executes them using Claude Code with MCP tools, and streams results back to a Blazor web dashboard.

Think of it as giving Claude Code its own computer -- complete with a browser, VNC desktop, multiple programming runtimes, databases, and a suite of custom MCP tools -- then having it work autonomously on multi-stage coding projects.

## Key Features

- **Persistent Docker container** with Ubuntu 24.04, VNC desktop (noVNC web access), Chrome, and full dev tooling
- **Autonomous development loops** -- `/project-loop` breaks complex tasks into analyze/plan/develop/test stages and iterates until done; `/build-test-loop` for simpler single-task cycles
- **Cross-workspace support** -- coordinate changes across multiple repos simultaneously
- **Agent Network** -- multi-agent collaboration via DMs, group chats, and shared filesystem (Redis-backed)
- **Encrypted credential vault** (Fernet/AES) per workspace
- **Custom MCP tool suite**: code structure analyzer, desktop control, git publisher, agent memory, image search, video editor, and integrations with Replicate, Fal.ai, PiAPI, Gemini
- **Blazor Server dashboard** with GitHub OAuth, real-time chat, agent management, and Docker container orchestration

## Tech Stack

| Layer | Technology |
|-------|-----------|
| **Web UI** | ASP.NET Blazor Server (.NET 10), GitHub OAuth |
| **Orchestration** | Docker, Redis pub/sub, Supervisor |
| **Agent Runtime** | Python daemon, Claude Code CLI, MCP protocol |
| **Container** | Ubuntu 24.04, Xvfb + x11vnc + noVNC, Openbox WM |
| **Runtimes** | Node.js 22, .NET 8/9/10, Rust, Python 3 |
| **Databases** | PostgreSQL, MariaDB, SQLite3 (all local to container) |
| **Browser** | Chrome + Playwright for automated testing |
| **MCP Tools** | C# (.NET 8) and Python, stdio transport |

## Architecture

```
User (Browser)
    |
    v
Blazor Dashboard (.NET 10)  <--GitHub OAuth-->  GitHub
    |
    v (Redis pub/sub)
Python Daemon (per container)
    |
    v
Claude Code CLI (with MCP tools)
    |
    +-- code-structure-analyzer (C#)
    +-- desktop-control (Python, xdotool/scrot)
    +-- git-publisher (C#)
    +-- agent-memory (C#)
    +-- agent-network (Python, Redis)
    +-- playwright (browser testing)
    +-- image-search, video-editor, replicate, fal-ai, gemini, piapi
```

## Project Structure

```
AgentCompanyEngineer/
  Program.cs                    # Blazor app entry point
  AgentCompanyEngineer.csproj   # .NET 10 project file
  Components/                   # Razor components (Dashboard, Chat, Layout)
  Models/                       # Agent, Workspace, Credential, ChatMessage models
  Services/                     # Redis, Docker, GitHub, Agent, Credential services
  Dockerfile                    # Full agent container (Ubuntu + all runtimes)
  daemon-entrypoint.sh          # Container entrypoint (Xvfb, VNC, DBs, daemon)
  supervisor.conf               # Process supervision config
  daemon/                       # Python daemon (task loop, workspace manager, cred vault)
  credentials/                  # Encrypted credential vault (Fernet)
  mcp-tools/                    # Custom MCP servers
    CodeStructureAnalyzer/      # Multi-language code parser (C#, JS, TS, Python, Razor)
    AgentMemory/                # Persistent key-value memory
    GitPublisher/               # Git operations via MCP
    agent-network/              # Inter-agent messaging (Python)
    desktop-control/            # Screenshot, mouse, keyboard control
    image-search/               # Unsplash + Pexels search/download
  plugins/
    build-test-loop/            # Claude Code plugin for autonomous dev loops
```

## Setup

1. Copy `.env` and fill in your GitHub OAuth credentials
2. Have Redis running (default: `localhost:6379`)
3. Build and run the Blazor dashboard: `dotnet run`
4. Build the agent container: `docker build -t agent-engineer .`
5. Run with Redis and credential volume mounts

## License

MIT
