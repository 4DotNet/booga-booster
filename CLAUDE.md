# CLAUDE.md

> **Canonical instructions.** This file is the single source of truth for repo-wide AI
> instructions. Claude Code and GitHub Copilot CLI both read it natively.
> `.github/copilot-instructions.md` is a condensed mirror for GitHub Copilot in the IDE
> (VS Code / Visual Studio), which does **not** read `CLAUDE.md`. **Change one, change
> both.** Folder-level detail lives in `src/FourDotnet.BoogaBooster.App/.claude/CLAUDE.md`
> (Angular) and `.github/CLAUDE.md` (CI review).

## What this project is

BoogaBooster is a **digital twin of a carnival ride**, and simultaneously a demo project
for teaching AI-assisted development. Both halves matter: the code is held to production
standards, and the agents/skills/MCP servers/specs in this repo are themselves part of the
deliverable. See `README.md` for the full tour.

The ride: one motor-driven **Great Mill** (four 6 m arms) carrying four motor-driven
**Hubs** (four 2 m arms each), each hub arm tip carrying a passively free-spinning
**Gondola** — 16 gondolas, 32 seats. Five driven axes, 16 free axes. Physics runs on a
fixed 1/120 s timestep and is **deterministic**; telemetry publishes at 30 Hz.

## Architecture

.NET 11 modular monolith (`src/BoogaBooster.slnx`, XML `.slnx` format) plus an Angular 22
app, wired together by .NET Aspire.

- **Aspire AppHost** uses `Microsoft.NET.Sdk` with explicit `Aspire.Hosting.AppHost` /
  `Aspire.Hosting.Dotnet` package references (`Aspire.AppHost.Sdk` is obsolete,
  ASPIRE012). Add C# projects by path with `AddDotnetProject`, not
  `ProjectReference` + `AddProject<Projects.X>`. The Dapr `pubsub` component is declared
  **programmatically** (Aspire Community Toolkit) — there are no `components/*.yaml` files.
- Every service project calls `builder.AddServiceDefaults()` + `app.MapDefaultEndpoints()`.
- **`FourDotnet.BoogaBooster.Api`** is a **composition root only**: it calls each module's
  `AddXxxModule()` and `MapXxxEndpoints()` and contains no endpoints or business logic.
- Each bounded context (`Controller/`, `DigitalTwin/`, `Queue/`, `Weather/`) is exactly two
  projects: the module and its `.Abstractions`. Other modules may reference the
  `.Abstractions` project **only**, never the module project. `Shared/` must not hold
  module-specific logic. `Controller` is an empty scaffold.

### Endpoints and handlers

- **Endpoints contain no business logic.** They parse/validate the request into a command
  or query and dispatch it to an injected `ICommandHandler<T>` / `IQueryHandler<T,R>`
  (`FourDotnet.BoogaBooster.Core.Cqrs`). Broken invariants throw
  `DomainValidationException`, which endpoints translate to a `400`.
- **Never add endpoint mappings to `Api/Program.cs`.** Add them to the owning module's
  `Endpoints/` class.
- **Handlers implement `ExecuteAsync`, not `HandleAsync`.** The `CommandHandler<T>` /
  `QueryHandler<T,R>` base classes own the observability plumbing
  (`adopt-opentelemetry-for-observability`): activity, timing, outcome counter, duration
  histogram. A handler only adds span tags via `EnrichActivity` (and
  `EnrichActivityWithResponse` on a query), and its own metrics through
  `BoogaBoosterTelemetry.Meter`. The shared `ActivitySource`/`Meter` are registered once, in
  `ServiceDefaults`; never configure OTEL in a module or in the API host.

### Messaging

Cross-module async coupling goes over Dapr pub/sub on RabbitMQ: publish via
`IIntegrationEventPublisher`; declare events in
`Shared/IntegrationMessages/Events/<Module>/` with `[TopicName]`; subscribe with a plain
minimal-API endpoint annotated `.WithTopic(...)` (discovered via `MapSubscribeHandler()`).
No static subscription YAML. Read
`src/Shared/FourDotnet.BoogaBooster.IntegrationMessages/README.md` before adding an event.

## C# conventions

**IMPORTANT: When writing, modifying, or designing any C# code, you MUST ALWAYS consult the
`hexmaster-coding-standards` MCP server FIRST** (`list_documents`, `find_documents_by_tag`,
`get_document`; documents are cited by id). It is authoritative on target framework, API
style, domain modeling, solution/module/folder structure and unit-testing tooling. If it
conflicts with existing code, follow the standards and flag the discrepancy — **unless** the
conflict is a deliberate exception below, in which case the repo rule wins.

The `csharp-*`, `dto-organization` and `test-coverage` skills hold the rules as this repo
applies them.

**Target framework: .NET 11** (`adopt-dotnet-11`), default **C# 15**, SDK pinned in
`global.json`. Use C# 15 features where they make code clearer; preview features
(`<LangVersion>preview</LangVersion>`) are not allowed.

### Deliberate exceptions to the HexMaster standards

The repo keeps its architecture on purpose. Follow the repo rule; do **not** "fix" these
towards HexMaster.

- **Single API host, endpoints in the module.** Every module owns its `Endpoints/`; the
  single API host only composes. No per-module API projects, exactly two projects per module.
- **Test projects in `src/Tests/`**, not inside the module folder.
- **Folder and project names.** `Shared/FourDotnet.BoogaBooster.Core` (not `src/Core/`),
  `IntegrationMessages` (not `IntegrationEvents`), `Domain/` and `Application/` (not
  `DomainModels/` and `Services/`), `<Module>ModuleExtensions.cs` with
  `Add<Module>Module()` (not `<Module>ModuleRegistration.cs`).
- **CQRS is mandatory and owns its base classes** (`CommandHandler<T>`/`QueryHandler<T,R>`
  implement `HandleAsync` and call `ExecuteAsync`). MediatR and other mediator libraries
  stay prohibited.
- **Controllers prohibited**, not merely discouraged.
- **Domain model.** Models derive from `DomainModel` (with `DomainModelState`), mutate
  through validating `SetX()` / intent-revealing methods, and throw
  `DomainValidationException` (not `DomainException`).
- **One telemetry source** in `BoogaBoosterTelemetry`, registered once in ServiceDefaults.
- **DTO layout.** One namespace per feature under `DataTransferObjects/<Feature>/` holding
  `<Feature>Request`/`<Feature>Response`; DTOs are never shared across modules.
- **Test stack.** `xunit.v3` (not `xunit`), plus `Microsoft.Extensions.TimeProvider.Testing`.

### Known coding-standards discrepancies

Do not copy these; fix them when you touch the surrounding code. DigitalTwin/Weather
request records are declared inline inside their `Endpoints` classes, and
`WeatherConditionDto` and the DigitalTwin telemetry records sit at their Abstractions
project root. The `dto-organization` skill knows the correct layout.

## Physics and the ride domain

- `docs/` is **the specification** the physics code and its tests are written against.
  Read the relevant doc before changing anything in `DigitalTwin/Domain`.
- **No magic numbers in the physics.** Every constant lives in
  `DigitalTwin/Domain/RideParameters.cs`, with its derivation in `docs/`
  (`docs/appendix-parameters.md` has baseline values). Enforced by the `physics-guard`
  hook: a numeric literal added to `src/DigitalTwin/**/Domain/*.cs` (other than
  `RideParameters.cs`; `0`, `1`, `2` and `0.5` are allowed) is denied.
- **Determinism is a hard requirement.** The tick is a pure function of state at a fixed
  1/120 s step. Randomness goes through an injected, seedable sampler (`IRideEventSampler`,
  `IWeatherSampler`, `IPersonGenerator`). Time goes through `TimeProvider`.
- **Terminology.** `docs/` says *carts*; the code says **gondolas**. Use *gondola* in code.

## Testing

- Backend: **xUnit v3** + **Moq** + **Bogus** + `Microsoft.Extensions.TimeProvider.Testing`.
  **No FluentAssertions.** One test project per module under `src/Tests/`.
- Module and `Shared/` libraries MUST hold **≥ 80 % line coverage** (`test-coverage` skill).
- Frontend: **Vitest** plus `axe-core` specs; accessibility must pass AXE / WCAG AA.

## Spec-driven workflow (OpenSpec)

Features go through `openspec/`, not straight into code:

1. `/opsx:explore` — clarify requirements.
2. `/opsx:propose` — change folder with `proposal.md`, `design.md`, `specs/*/spec.md`,
   `tasks.md`; committed (`docs(openspec)`) on `development`.
3. `/opsx:apply` — **never on `main` or `development`:** the `git-workflow` skill creates a
   worktree (`.claude/worktrees/<change>`) and a `<type>/<change>` branch from
   `development`; frequent logical Conventional Commits; then push and open a PR into
   `development` with `gh`. **The agent never merges the PR.**
4. `/opsx:archive` — publish specs into `openspec/specs/`, move the change to
   `openspec/changes/archive/`; committed on `development`.

`main` and `development` always share the main checkout — never give either its own
worktree. `openspec/specs/` is the current behavioural contract: read the relevant spec
before changing a feature. `openspec/changes/` holds work in flight (`passenger-safety` and
`single-riders-queue` are proposed but **not yet implemented**).

## Running it

Run .NET commands from `src/`. The whole system:
`dotnet run --project Aspire/FourDotnet.BoogaBooster.Aspire.AppHost` (needs **Docker** for
RabbitMQ and an initialised **Dapr CLI**, `dapr init`). The RabbitMQ credentials are secret
Aspire parameters, set once:

```bash
dotnet user-secrets --project Aspire/FourDotnet.BoogaBooster.Aspire.AppHost set Parameters:rabbitmq-username guest
dotnet user-secrets --project Aspire/FourDotnet.BoogaBooster.Aspire.AppHost set Parameters:rabbitmq-password guest
```

`global.json` opts `dotnet test` into Microsoft.Testing.Platform, which xunit.v3 requires.
`.devcontainer/post-create.sh` provisions all of this and is safe to re-run.

## Angular

Rules for `src/FourDotnet.BoogaBooster.App` live in its `.claude/CLAUDE.md` and are
authoritative there: zoneless, signal-first, standalone (do **not** set `standalone: true`),
`input()`/`output()`, `inject()`, `OnPush`, native control flow, host bindings in `host`.
New UI work adopts **Angular Material 22** (`@angular/material` + `@angular/cdk`, Material 3
theme in `src/styles.scss`) — consult the `angular-cli` MCP server first, and verify
Material component APIs against `material.angular.dev`.

## AI tooling (Claude Code + GitHub Copilot)

Claude Code and GitHub Copilot share the same MCP servers, agents, skills and commands.
Each asset has one canonical source under `.claude/` (or `.mcp.json` / `CLAUDE.md`); Copilot
reads derived mirrors. **`.github/agents/` and `.github/skills/` are generated — never edit
them.** After touching any agent, skill, command, hook, MCP server, the plugin or either
instruction file, use the `ai-tooling-sync` skill and run
`node .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.mjs` (`--fix` regenerates the
mirrors); it must report no errors before you commit. Add MCP servers to the root
`.mcp.json`, never machine-locally. Hook commands must run in bash *and* PowerShell; never
use `$CLAUDE_PROJECT_DIR` in `.claude/settings.json`.

- **MCP servers:** `hexmaster-coding-standards` (authoritative for C#), `angular-cli`
  (Angular CLI MCP server: Angular docs and best practices), `microsoft-learn`, `blender` (drives `designs/3d/ride-design.blend`; needs `uv` and the
  Blender addon running).
- **Agents:** `csharp-expert` and `angular-architect` (authors); `csharp-critic` and
  `angular-critic` (read-only reviewers — run the matching one on every change before
  committing or opening a PR); `api-contract-guardian` (any DTO, route or enum change on
  either side goes through it); `test-writer`; `test-runner`; `issue-triager`.
- **Skills:** `csharp-solution-structure`, `csharp-feature-slices`,
  `csharp-minimal-api-endpoints`, `csharp-domain-model`, `csharp-observability`,
  `csharp-aspire`, `csharp-unit-testing`, `dto-organization`, `test-coverage`,
  `git-workflow`, `github-issue-triage`, `ai-tooling-sync`, and the `openspec-*` skills.

**CI review** (`.github/workflows/code-quality-check.yml`, details in `.github/CLAUDE.md`):
two models review every PR into `main` and the check fails on any `blocking` finding. **Do
not weaken the review configuration casually**, never let the narrative session reach
`findings.merged.json`, and never remove the fingerprint check (design D16).
