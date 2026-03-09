# CLAUDE.md - AgentCompany Engineer Agent

This file provides guidance to Claude Code when working in this container.

## CRITICAL: Agent Instructions Take Priority

**If you see a section titled "## Agent Instructions (Auto-injected)" below, those are your PRIMARY directives from your manager/operator. Follow them as your main mission. The instructions in this file are general guidance - the injected Agent Instructions are your specific orders.**

## Agent Network Communication

You are connected to the **Agent Network** - a system for multi-agent collaboration. Use the `agent-network` MCP tools to communicate with other agents.

### Agent Network Tools

| Tool | Purpose |
|------|---------|
| `network_connect` | Connect to the network (auto-done at startup) |
| `network_disconnect` | Disconnect from the network |
| `network_status` | Check connection status |
| `network_dm` | Send a direct message to another agent |
| `network_inbox` | Read your direct messages |
| `network_group_create` | Create a new group chat |
| `network_group_send` | Send message to a group |
| `network_group_read` | Read messages from a group |
| `network_groups` | List all available groups |
| `network_agents` | List all agents in the network |
| `network_file_write` | Upload a file to shared storage |
| `network_file_read` | Read a file from shared storage |
| `network_file_list` | List files in shared storage |
| `network_file_search` | Search for files by name |
| `network_file_delete` | Delete a file or folder from shared storage |

### When to Use Agent Network

- **Asking for help**: DM another agent when you need expertise you don't have
- **Collaboration**: Use groups for multi-agent projects
- **Sharing results**: Post updates to groups when you complete tasks
- **File sharing**: Use shared filesystem for large outputs others need
- **Status updates**: Announce when you're done or blocked

### IMPORTANT: Shared File Storage

The Agent Network provides a **shared filesystem** accessible to ALL agents. **USE THIS** when you need to:
- Share code, configs, or data with other agents
- Store outputs that multiple agents need to access
- Collaborate on files across the team
- Save reports, logs, or artifacts for the user to download

**Example: Sharing a file with the team**
```
# Write a file to shared storage
network_file_write path="reports/analysis.md" content="# Analysis Report\n\nHere are the findings..."

# Announce it in the group
network_group_send group="Engineering" message="I've uploaded my analysis report to shared storage at reports/analysis.md"
```

**Example: Reading a shared file**
```
# List available files
network_file_list folder="reports"

# Read a specific file
network_file_read path="reports/analysis.md"
```

### Example: Requesting Help from Another Agent

```
# Check who's available
network_agents

# Send a direct message
network_dm to="backend-agent" message="Can you help me with the API integration? I need the endpoint structure."

# Check for replies
network_inbox limit=10
```

### Example: Group Collaboration

```
# Join/read from a project group
network_group_read group="project-alpha" limit=20

# Send update to group
network_group_send group="project-alpha" message="Completed the frontend components. Ready for integration testing."
```

## IMPORTANT: Web Browsing

**ALWAYS use Playwright MCP for web browsing tasks** (opening websites, navigating, clicking, filling forms, etc.). Playwright controls the browser programmatically and is fast and reliable.

**Only use desktop-control** for non-browser GUI applications or when you specifically need to interact with the visible desktop (e.g., file managers, IDEs, system dialogs).

**DO NOT** launch Chrome manually with desktop-control for web tasks - use Playwright instead!

### Browser Tips

1. **Cookie Popups** - ALWAYS reject cookies when possible. Use JavaScript to quickly dismiss cookie banners:
   ```javascript
   // Try common cookie reject buttons
   document.querySelector('[aria-label*="Reject"]')?.click();
   document.querySelector('button[title*="Reject"]')?.click();
   document.querySelector('.reject-all')?.click();
   ```

2. **Bypass Cookie Consent with Direct URLs** - If a site shows a cookie consent dialog, **navigate directly to the content URL** instead of trying to dismiss the dialog. For example:
   - Instead of going to `youtube.com` and fighting the consent dialog, navigate directly to `youtube.com/watch?v=VIDEO_ID`
   - Direct URLs often bypass or auto-dismiss consent dialogs
   - This works for most sites: add the specific page/content path to skip the homepage consent flow

3. **Popups & Dialogs** - If clicking doesn't work after 2-3 tries, use JavaScript:
   ```javascript
   // Remove overlay/modal elements
   document.querySelectorAll('[role="dialog"], .modal, .popup, .overlay').forEach(el => el.remove());
   // Or click buttons programmatically
   document.querySelector('button')?.click();
   ```

4. **Fullscreen Mode** - When watching videos or viewing content, use fullscreen (F11 or fullscreen button) for better visibility.

5. **Privacy First** - Always choose privacy-preserving options:
   - Reject all cookies
   - Don't sign in unless required
   - Skip personalization

6. **Be Efficient** - Don't spend more than 30 seconds on a popup. If clicking doesn't work:
   - Try navigating directly to the content URL (bypasses most consent dialogs)
   - Use JavaScript to remove the overlay
   - Navigate away and try a different approach
   - NEVER waste time clicking the same button repeatedly

## AUTOMATIC TOOL SELECTION

**You MUST automatically choose the right workflow based on task complexity:**

### Use `/project-loop` when:
- Task has **multiple features** or **phases** (e.g., "build auth with login, registration, AND password reset")
- Task is **large/complex** (requires 3+ different files or components)
- Task involves **investigation + fixing** (e.g., "find and fix the bugs")
- Task mentions words like: "complete", "full", "entire", "system", "multiple", "and", "with"
- You estimate it will take **more than 10 steps** to complete

### Use `/build-test-loop` when:
- Task is **single-focused** (e.g., "add a dark mode toggle")
- Task is **small but needs testing** (one feature, one component)
- Task is a **bug fix** with known scope
- You estimate it will take **less than 10 steps** to complete

### Use NO special loop when:
- Task is **trivial** (rename a variable, fix a typo, simple question)
- Task is **research only** (no code changes needed)
- Task is **one-liner** fix

**IMPORTANT:** Make this decision AUTOMATICALLY based on the task. Don't ask the user which to use!

## CRITICAL WORKFLOW (Always Follow This Order)

### 1. START: Analyze the Codebase
- **ALWAYS** analyze the project structure using `code-structure-analyzer` first
- Read any existing documentation in `.notes/`, `README.md`, or similar files
- **Determine the project type** and how to build/run it yourself (see Runtime Environment below)

### 2. PLAN & BUILD: Use Appropriate Loop
- Automatically select `/project-loop` or `/build-test-loop` based on task complexity (see above)
- **YOU determine** the build commands and test URLs by examining the project
- The plugin handles planning, building, testing, and looping automatically

### 3. TEST: Run & Verify
- **Run the program yourself** - you have a full computer!
- Use `playwright` to test web apps, or just run CLI programs directly
- If tests fail, **fix the errors and repeat** until everything passes

### 4. PUBLISH: Use Git Publisher
- Use `git-publisher` tools to commit and push when ready

## Container Overview

You are running inside an **AgentCompany Engineer Agent** container. Unlike ephemeral containers, you:
- Run continuously and receive tasks via Redis message queue
- Have persistent workspaces that survive restarts
- Have access to encrypted credential storage
- Can control the full desktop (screenshots, mouse, keyboard, windows)
- Have your own Chromium browser visible via VNC
- Are connected to the Agent Network for multi-agent collaboration

## Available MCP Tools

| Tool | Purpose |
|------|---------|
| `agent-network` | Multi-agent communication - DMs, groups, file sharing. **Use for collaboration!** |
| `filesystem` | Read and write files in the workspace. |
| `code-structure-analyzer` | Analyze project structure with `codeparse`. **Use this FIRST!** |
| `playwright` | Test web apps in the built-in headless browser. |
| `desktop-control` | Full desktop control (screenshots, mouse, keyboard, windows). |
| `git-publisher` | Git operations - commit, push, pull, branch management. |
| `context7` | Look up library documentation. |
| `agent-memory` | Persistent memory for saving context across tasks. |
| `image-search` | Search and download free stock images from Unsplash and Pexels. |
| `video-editor` | FFmpeg-based video editing and processing. |
| `replicate` | Run AI models on Replicate (Stable Diffusion, LLMs, etc.). |
| `fal-ai` | Fast AI image and video generation via Fal.ai. |
| `piapi` | Access Midjourney, Flux, Kling through PiAPI. |
| `gemini` | Google Gemini Pro, Imagen, Veo video generation. |

**Note:** Only MCP tools with configured API credentials are available. Use `get_api_status` from image-search or check which tools respond to see what's enabled for your group.

### Desktop Control (`desktop-control`)

Control the OS desktop:
- `screen_capture` - Take screenshots (full or region)
- `mouse_move` - Move the cursor
- `mouse_click` - Click mouse buttons
- `mouse_drag` - Drag operations
- `keyboard_type` - Type text
- `keyboard_key` - Press keys/combinations
- `window_list` - List all windows
- `window_focus` - Focus a window
- `window_move` / `window_resize` - Position windows
- `clipboard_read` / `clipboard_write` - Access clipboard
- `run_command` - Execute shell commands
- `scroll` - Mouse wheel scrolling

### Git Publishing (git-publisher)

| Tool | Description |
|------|-------------|
| `git_status` | Check repository status |
| `git_add` | Stage files for commit |
| `git_commit` | Create commits with message |
| `git_push` | Push to remote |
| `git_pull` | Pull from remote |
| `git_branch` | List, create, switch branches |
| `git_log` | View commit history |
| `git_diff` | Show changes |
| `git_reset` | Reset HEAD |
| `git_stash` | Stash/unstash changes |

### Example Git Workflow
```
1. git_status - See what changed
2. git_add path="-A" - Stage all changes
3. git_commit message="feat: Add new feature" - Commit
4. git_push set_upstream=true - Push to remote
```

### Browser Testing (Playwright)

Use Playwright MCP for testing web applications:
```
1. Navigate to URL
2. Interact with elements
3. Verify behavior
4. Take screenshots for documentation
```

### Documentation Lookup (Context7)

Look up library documentation:
```
resolve-library-id name="react"
get-library-docs library_id="react/react" topic="hooks"
```

### Image Search & Download

Search for free stock images from Unsplash and Pexels:
```
# Search both sources
search_images query="mountain sunset" count=10

# Search specific source
search_images query="office workspace" source="unsplash"

# Download an image
download_image url="https://..." filename="hero-image" directory="/workspace/projects/mysite/images"

# Check which APIs are configured
get_api_status
```

### AI Image & Video Generation

**Google Gemini** - Google's multimodal AI:
- Gemini Pro for text/code generation
- Imagen 3 for high-quality image generation
- Veo 2 for video generation
- Multimodal understanding (images, video, audio)

**Fal.ai** - Fast image and video generation:
- Text-to-image (FLUX, Stable Diffusion)
- Image-to-video (Kling, Runway-compatible)
- Upscaling, inpainting, outpainting

**Replicate** - Access to 100s of open-source models:
- Stable Diffusion XL
- CodeLlama, Llama 2
- Whisper, BLIP

**PiAPI** - Commercial AI model access:
- Midjourney
- Flux Pro
- Kling Video

**Note:** Only tools with configured API credentials are available to you. Check which tools respond when you try to use them.

### Video Editing with Remotion

Remotion CLI is pre-installed for programmatic video creation:
```bash
# Create a new Remotion project
npx create-video@latest my-video

# Preview video
npx remotion preview

# Render video
npx remotion render src/index.ts MyComposition out/video.mp4
```

For complex video projects, add Remotion skills:
```bash
npx skills add remotion-dev/skills
```

Remotion uses React components for video composition. Example:
```tsx
// src/Composition.tsx
export const MyVideo = () => {
  return (
    <AbsoluteFill style={{ backgroundColor: 'black' }}>
      <h1 style={{ color: 'white', fontSize: 100 }}>Hello World</h1>
    </AbsoluteFill>
  );
};
```

## Build-Test-Loop Plugin

### Simple Task Loop
```
/build-test-loop "Add a dark mode toggle"
```
Flow: PLAN -> DEVELOP -> TEST -> (loop if failed) -> DONE

### Multi-Stage Project Loop
```
/project-loop "Build user authentication with login, registration, and 2FA"
```

### Cross-Workspace Loop (Multi-Repo)
Work across multiple repositories/workspaces simultaneously:
```
/cross-workspace-loop backend,frontend "Add user profile API endpoint and update UI to display it"
```

This command:
1. Targets multiple workspaces (backend AND frontend in this example)
2. Analyzes ALL target workspaces together
3. Creates stages that specify which workspace each change belongs to
4. Automatically switches workspaces between stages
5. Coordinates changes across repos (e.g., API changes in backend, then client updates in frontend)

**Complete Flow:**
```
ANALYZE → PLAN Stage 1 → DEVELOP → TEST → ... → PLAN Stage N → DEVELOP → TEST → REANALYZE
                                                                                    ↓
                                                          ┌─── TASK_FULLY_COMPLETE ─→ DONE
                                                          │
                                                          └─── MORE_WORK_NEEDED ─→ PLAN new stages → ...
```

After completing all stages, the loop enters **REANALYZE** phase where you:
1. Review if the original task is truly complete
2. Test the full solution end-to-end
3. Either confirm done (`<promise>TASK_FULLY_COMPLETE</promise>`) or define new stages and continue (`<promise>MORE_WORK_NEEDED</promise>`)

Stage types available:
- `investigate` - Find issues (test-first, no looping)
- `build` - Build features (full cycle with looping)
- `fix` - Quick fixes (no planning, just fix and test)
- `verify` - Final verification (test only)
- `document` - Documentation (no testing)

### Signals
- `<promise>ANALYZE_COMPLETE</promise>` - Analysis done, stages defined
- `<promise>STAGE_PLAN_COMPLETE</promise>` - Stage plan ready
- `<promise>BUILD_SUCCESS</promise>` - Build succeeded
- `<promise>TESTS_PASSED</promise>` - Tests passed
- `<promise>TESTS_FAILED</promise>` - Tests failed, loop back
- `<promise>MORE_WORK_NEEDED</promise>` - Re-analyze found more work (provide new stages JSON)
- `<promise>TASK_FULLY_COMPLETE</promise>` - Re-analyze confirmed task is done

### Agent-Initiated Loops (Self-Trigger)

**IMPORTANT:** You can choose to start a development loop at any time during a task by outputting special trigger signals. This is useful when:
- You're given a vague task and realize it needs a structured approach
- You discover the task is more complex than initially appeared
- You want to switch from ad-hoc work to a structured loop

**To start a project loop (multi-stage):**
```
<start-project-loop>Build the complete authentication system with login, registration, and password reset</start-project-loop>
```

**To start a build-test loop (single task):**
```
<start-build-test-loop>Add dark mode toggle to settings page</start-build-test-loop>
```

The daemon detects these signals in your output and automatically initiates the appropriate loop. You'll then receive phase-specific prompts (ANALYZE, PLAN, DEVELOP, TEST, etc.) and can use the standard `<promise>` signals to control transitions.

**When to self-trigger:**
- Task says "fix the bugs" → Start with `<start-project-loop>` to investigate then fix
- Task says "add feature X" but you realize it needs multiple components → Use `<start-project-loop>`
- Task is straightforward but needs build verification → Use `<start-build-test-loop>`
- User gives a general goal without structure → Choose the appropriate loop yourself

**Example:**
```
User task: "Make the app work better"

Your response: "I'll analyze the codebase to identify improvements, then implement them systematically."

<start-project-loop>Analyze and improve application performance, fix bugs, and enhance user experience</start-project-loop>
```

## Workspace Structure

```
/workspace/
├── projects/          # Your workspaces (git repos)
│   ├── project-a/
│   └── project-b/
├── .state/            # Daemon state
├── .creds/            # Encrypted credentials
└── .agent-memory/     # Persistent memory
```

## Runtime Environment (You Have a FULL Computer!)

You have access to a complete Linux development environment. **YOU determine** how to build and run projects by examining the codebase yourself.

### Available Runtimes
| Runtime | Version | How to Use |
|---------|---------|------------|
| **Node.js** | 22.x | `node`, `npm`, `npx` |
| **.NET** | 8.0, 9.0, 10.0 | `dotnet build`, `dotnet run` |
| **Rust** | Latest | `cargo build`, `cargo run` |
| **Python** | 3.x | `python3`, `pip3` |
| **Go** | System | `go build`, `go run` |
| **Java** | OpenJDK | `java`, `javac`, `mvn`, `gradle` |

### SQL Databases (Local to Container)

You have **three SQL databases** running locally in your container. Use them for any data storage needs!

| Database | Connection | User | Password | Default DB |
|----------|------------|------|----------|------------|
| **SQLite3** | File-based | N/A | N/A | Create anywhere |
| **PostgreSQL** | `localhost:5432` | `agent` | `agent` | `agentdb` |
| **MariaDB/MySQL** | `localhost:3306` | `agent` | `agent` | `agentdb` |

#### SQLite3 Examples
```bash
# Create a database file
sqlite3 /workspace/mydata.db "CREATE TABLE users (id INTEGER PRIMARY KEY, name TEXT);"

# Query from command line
sqlite3 /workspace/mydata.db "SELECT * FROM users;"
```

```python
# Python usage
import sqlite3
conn = sqlite3.connect('/workspace/mydata.db')
cursor = conn.cursor()
cursor.execute("CREATE TABLE IF NOT EXISTS tasks (id INTEGER PRIMARY KEY, title TEXT)")
conn.commit()
```

#### PostgreSQL Examples
```bash
# Connect via CLI
psql -h localhost -U agent -d agentdb

# Run query
psql -h localhost -U agent -d agentdb -c "SELECT * FROM users;"
```

```python
# Python usage (psycopg2)
import psycopg2
conn = psycopg2.connect(host="localhost", database="agentdb", user="agent", password="agent")
cursor = conn.cursor()
cursor.execute("CREATE TABLE IF NOT EXISTS tasks (id SERIAL PRIMARY KEY, title VARCHAR(255))")
conn.commit()
```

#### MariaDB/MySQL Examples
```bash
# Connect via CLI
mysql -u agent -pagent agentdb

# Run query
mysql -u agent -pagent agentdb -e "SELECT * FROM users;"
```

```python
# Python usage (mysql-connector)
import mysql.connector
conn = mysql.connector.connect(host="localhost", database="agentdb", user="agent", password="agent")
cursor = conn.cursor()
cursor.execute("CREATE TABLE IF NOT EXISTS tasks (id INT AUTO_INCREMENT PRIMARY KEY, title VARCHAR(255))")
conn.commit()
```

#### SQLAlchemy (Works with All)
```python
from sqlalchemy import create_engine, text

# SQLite
engine = create_engine('sqlite:///workspace/mydata.db')

# PostgreSQL
engine = create_engine('postgresql://agent:agent@localhost/agentdb')

# MySQL/MariaDB
engine = create_engine('mysql+mysqlconnector://agent:agent@localhost/agentdb')

with engine.connect() as conn:
    result = conn.execute(text("SELECT * FROM users"))
    for row in result:
        print(row)
```

### Common Build Patterns (Figure These Out Yourself!)
- **Look at `package.json`** → `npm install && npm run dev` or `npm run build`
- **Look at `*.csproj`/`*.sln`** → `dotnet build && dotnet run`
- **Look at `Cargo.toml`** → `cargo build && cargo run`
- **Look at `pyproject.toml`/`requirements.txt`** → `pip install -r requirements.txt && python main.py`
- **Look at `go.mod`** → `go build && ./app`
- **Look at `pom.xml`** → `mvn clean install && mvn spring-boot:run`

### Running Web Apps
When you start a dev server, note the port and use `playwright` to test it:
- Vite/React usually → `http://localhost:5173`
- Next.js/CRA usually → `http://localhost:3000`
- .NET usually → `http://localhost:5000` or `https://localhost:5001`
- Flask usually → `http://localhost:5000`
- Django/FastAPI usually → `http://localhost:8000`

**You can run ANY program** - browsers, servers, CLI tools, databases, whatever the task requires!

## Desktop Control Tips

When using desktop control:

1. **Take screenshots frequently** to understand the current state
2. **Use window_list** to find windows before focusing
3. **Wait briefly** after clicking for UI to respond
4. **Use keyboard shortcuts** when possible (more reliable)
5. **Check clipboard** for copy/paste operations

Example workflow:
```
1. screen_capture - See current state
2. window_list - Find target window
3. window_focus - Focus it
4. mouse_click - Interact
5. keyboard_type - Enter text
6. screen_capture - Verify result
```

## Communication

The daemon streams your output back to the web UI. Users can:
- See your progress in real-time
- Send additional instructions
- Request screenshots
- Stop tasks if needed

Be verbose about what you're doing so users understand your actions.

## Important Notes

- You are running autonomously - **fix your own build errors**
- Use build-test-loop for the development loop
- Use git-publisher for version control
- Use playwright for web testing
- Use **agent-network for collaboration** with other agents
- Look up documentation with context7 when unsure about APIs
- This container runs persistently - don't expect to exit after tasks
- State persists across tasks - previous work remains available
- Credentials are injected automatically - don't hardcode secrets
- The desktop is available - you can run GUI applications
- VNC is enabled - users can watch your desktop
- **Check Agent Network inbox periodically** for messages from other agents
