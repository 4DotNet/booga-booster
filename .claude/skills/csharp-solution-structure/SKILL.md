---
name: csharp-solution-structure
description: >-
  Mandatory .NET solution, module and project layout
  (modular-monolith-project-structure, modular-solution-structure, plus the
  repo exceptions in CLAUDE.md). Use whenever adding, renaming or moving a .NET project, creating a
  new module or bounded context, editing a .csproj or .slnx, setting a target
  framework, deciding which project a type belongs in, adding a project
  reference, or reviewing cross-module coupling. Every bounded context is
  exactly two projects (the module and its .Abstractions); other modules
  reference the .Abstractions project ONLY; everything lives under src/.
---

# C# Solution and Module Structure

The layout below is **mandatory** — no other layout is permitted in this repo. It
follows `modular-monolith-project-structure`, with the deliberate exceptions listed
in `CLAUDE.md`.
When you find a violation while working on something else, flag it; when a
requested change would create one, put the code in the correct place instead and
say so.

## Non-negotiable

- **`net11.0` in every project**, with the default C# 15 language version, and an
  `11.0.x` SDK pinned in `global.json`. Never target a lower framework and never set
  `<LangVersion>preview</LangVersion>`. (`adopt-dotnet-11`)
- **The whole solution is rooted under `src/`.** (`modular-monolith-project-structure`)
- **One module per bounded context, exactly two projects**: the module project
  and its `.Abstractions` project, both inside a folder named after the module.
  (repo convention — deliberate exception, see CLAUDE.md)
- **Cross-module references point at `.Abstractions` only** — never at another
  module's implementation project. (`modular-monolith-project-structure`)
- **This solution is a Modular Monolith**: one root API project hosting every
  module. Never add a per-module API project. (repo convention — deliberate exception, see CLAUDE.md)
- **`Shared/` holds genuinely cross-cutting plumbing only** — DDD base classes,
  CQRS abstractions, integration messages. Never module-specific logic.
  (`modular-solution-structure`; the `Shared/` folder name is a repo convention)
- **Aspire projects live in `src/Aspire/`.** (`modular-solution-structure`)
- **Test projects live in `src/Tests/`**, one per module library, named
  `<ModuleLibrary>.Tests`. Never inside the module folder, never shared across
  modules. (repo convention — deliberate exception, see CLAUDE.md)

## The layout

```
src/
  BoogaBooster.slnx                          the solution (new .slnx format)
  Aspire/
    FourDotnet.BoogaBooster.Aspire.AppHost/
    FourDotnet.BoogaBooster.Aspire.ServiceDefaults/
  <Module>/                                  one folder per bounded context
    FourDotnet.BoogaBooster.<Module>/            implementation
    FourDotnet.BoogaBooster.<Module>.Abstractions/   public contract
  Shared/
    FourDotnet.BoogaBooster.Core/            DDD + CQRS base classes
    FourDotnet.BoogaBooster.IntegrationMessages/
  Tests/
    FourDotnet.BoogaBooster.<Module>.Tests/
  FourDotnet.BoogaBooster.Api/               single root API host
```

Existing modules: `Controller`, `DigitalTwin`, `Queue`, `Weather`.

## What goes in which project

| Kind of type | Project |
| --- | --- |
| Aggregates, value objects, domain services | module → `Domain/` |
| Application services, stores, background services | module → `Application/` |
| Commands, queries, handlers | module → `Features/<Feature>/` |
| Endpoint mappings | module → `Endpoints/` |
| Public interfaces other modules consume | `.Abstractions` |
| Request/Response DTOs | `.Abstractions/DataTransferObjects/<Feature>/` — see the `dto-organization` skill |
| Integration event definitions | `Shared/…IntegrationMessages/Events/<Module>/` |
| DDD / CQRS base classes | `Shared/…Core/` |

## Violations to catch

- A module without an `.Abstractions` project, or with an API project of its own.
- A `ProjectReference` from one module to another module's **implementation**
  project.
- Module-specific logic that has drifted into `Shared/`.
- A new project not added to `BoogaBooster.slnx`.
- A `<TargetFramework>` below `net11.0`, or a project missing the element.
- A `<LangVersion>` set to `preview` (or pinned below C# 15).
- A test project inside a module folder instead of `src/Tests/`.

## Read further

For rationale, the microservices variant, or a case the rules above do not
settle, use `get_document` on the `hexmaster-coding-standards` MCP server with
`modular-monolith-project-structure` and `modular-solution-structure` (structure),
`adopt-dotnet-11` (target framework) and `adopt-aspire-for-aspnet-web-services`
(Aspire). Where they differ from this skill, the deliberate exceptions in
`CLAUDE.md` win.
