# Prerequisites

What you need on your machine to take part in the **AI Crash Course**: to build, test and
run the course project. There are two ways to get there:

1. **[The dev container](#option-1-the-dev-container-recommended) (recommended).**
   You install Docker and an editor that supports dev containers. Everything else is
   pinned, installed and configured for you.
2. **[A native install](#option-2-native-install).** You install and configure every
   tool yourself, at the versions the course expects.

> **Use the dev container if you can.** The course project runs several things
> together: the .NET 11 SDK, Node and npm, a Docker engine for RabbitMQ, the Dapr CLI
> and its runtime, and a trusted HTTPS dev certificate. The dev container installs each
> of them at the exact version the course pins and sets them up the same way for
> everyone, so "works on my machine" problems go away. A Codespace needs nothing
> installed at all.

---

## Option 1: the dev container (recommended)

### What you install

| Tool | Notes |
| --- | --- |
| **Docker** | Docker Desktop on Windows/macOS (WSL 2 backend on Windows), Docker Engine on Linux. Podman also works with the Dev Containers extension. |
| **VS Code** + the [**Dev Containers**](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers) extension | Or any other tool that reads `devcontainer.json`, such as the `devcontainer` CLI. |
| **Git** | To clone the course repository. |
| *Optional:* the **.NET SDK** on the host | Only so your host's trusted ASP.NET dev certificate can be shared with the container. Without it the container creates its own, and your browser warns once. |

**Or install nothing:** you can open the course repository in a **GitHub Codespace**
(*Code → Codespaces → Create codespace*). It uses the same configuration.

### What the container provides

- The **.NET SDK** `11.0.101`.
- **Node 24** with **npm** `11.5.2`.
- Its **own Docker engine** (docker-in-docker) for the RabbitMQ container.
- The **Aspire CLI** (`aspire`, `17.0.1`).
- The **Dapr CLI** (`1.18.2`) and a slim **Dapr runtime** (`1.17.4`).
- A **trusted ASP.NET dev certificate**. It imports your host's certificate when one
  is available.
- The **GitHub CLI** (`gh`), **Claude Code** (`claude`) and **Copilot CLI** (`copilot`).
  You sign in with your own accounts; no credentials ship with the container.
- The VS Code extensions: C# Dev Kit, Aspire, Angular Language Service and Prettier.

### Getting started

At the start of the course you will get the repository. Open it with **Dev Containers:
Clone Repository in Container Volume…** in VS Code. On Windows and macOS this is much
faster than **Reopen in Container** on a local clone, because file I/O through a bind
mount slows down package installs and builds. The first build takes a few minutes.

Make sure Docker is installed and running before the course starts.

---

## Option 2: native install

If you can't use a container, install these tools yourself. The versions matter: the
build rejects an SDK older than the one the course pins.

### Required

| Tool | Version | Why |
| --- | --- | --- |
| **.NET SDK** | `11.0.101` or later | The backend targets `net11.0`. |
| **Node.js** | 24 LTS (the version the dev container uses) | The Angular 22 frontend and its tooling. |
| **npm** | `11.5.2` | Installing the frontend packages. Install it with `npm install -g npm@11.5.2`. |
| **Docker** (or Podman) | a current release | Aspire starts RabbitMQ in a container. |
| **Dapr CLI** + runtime | CLI `1.18.x`, runtime `1.17.4` | The API runs with a Dapr sidecar for pub/sub. |
| **Git** | any recent version | Source control. |

### One-time setup

Run these once after installing the tools.

```bash
# 1. Initialise Dapr. Slim mode is enough: the course project only uses pub/sub and
#    declares that component itself.
dapr init --slim --runtime-version 1.17.4

# 2. Trust the ASP.NET development certificate (HTTPS for the API and the dashboard).
dotnet dev-certs https --trust
```

A full `dapr init` (without `--slim`) also works, but it starts Redis, Zipkin and
placement containers that the course doesn't use.

### Check your setup

```bash
dotnet --version      # 11.0.101 or later
node --version        # v24.x
npm --version         # 11.5.2
docker info           # the engine must be running
dapr --version        # CLI 1.18.x, runtime 1.17.4
```

---

## Optional tools (both options)

You only need these for the matching parts of the course:

| Tool | Needed for |
| --- | --- |
| **GitHub CLI** (`gh`), signed in | Pushing branches, opening pull requests and triaging issues. Already in the dev container. |
| **Claude Code** and/or **GitHub Copilot CLI** | The AI-assisted workflow: agents, skills and spec-driven commands. Both are already in the dev container. |
| **Aspire CLI** (`aspire`, `17.0.1`) | Native installs only: running the project with `aspire run` instead of `dotnet run`. Already in the dev container. |
| **Blender** + **`uv`** on `PATH` | The `blender` MCP server, which drives a running Blender. Enable the addon with `uvx mcp-for-blender install-addon`. Not available in the dev container, because Blender runs on your desktop. |
