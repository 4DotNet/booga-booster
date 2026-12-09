# Proposal

<!-- github-issue: 29 -->
> GitHub issue: [#29 Replace PrimeNG with Angular Material as the mandated component library](https://github.com/4DotNet/booga-booster/issues/29)

## Why

PrimeNG has moved to a licence that no longer fits this project. It is installed and
mandated but no component uses it yet, so this is the cheapest moment to switch: the
runtime removal costs nothing, and the real work is in the tooling and documentation that
tell people and agents to use PrimeNG. Angular Material (with `@angular/cdk`) is
first-party, MIT-licensed, released in lockstep with Angular, and supports zoneless apps.

## What Changes

- **App dependencies.** Remove `primeng` and `@primeuix/themes` from
  `src/FourDotnet.BoogaBooster.App/package.json`. Add `@angular/material` and
  `@angular/cdk` on the Angular 22 version line. Regenerate `package-lock.json`. The app
  stays zoneless.
- **Theme.** `src/styles.scss` gains a Material 3 theme (light and dark through
  `color-scheme`) that meets WCAG AA. It only defines the Material system tokens; it adds
  no global body font, background or typography class, so the existing hand-rolled panels
  look exactly as before.
- **MCP server.** Drop `primeng` from `.mcp.json` and `src/.mcp.json`. Register the
  Angular CLI MCP server as `angular-cli` (`npx -y @angular/cli mcp`) as the agents'
  Angular and Angular Material documentation source.
- **Agents and skills.** `angular-architect` (repo and plugin copies) and
  `angular-critic` mandate Angular Material and grant the `angular-cli` tools in both
  vocabularies. The `ai-tooling-sync` skill and its tests switch their example server
  away from `primeng`. The generated `.github/agents/` and `.github/skills/` mirrors are
  regenerated. The plugin version is bumped.
- **CI review.** `.github/code-review/review-prompt.md` names Angular Material as the
  mandated component library. This touches the CI review configuration, so the review
  flags the PR as `major` by design.
- **Documentation.** `CLAUDE.md`, `.github/copilot-instructions.md`, `README.md`
  (component-library section, MCP table, agent list, exercise 20) and the plugin
  `README.md` describe Angular Material instead of PrimeNG.
- **In-flight changes.** `passenger-happiness` plans `mat-progress-bar`
  (`MatProgressBarModule`) instead of PrimeNG `ProgressBar`; `code-quality-check/design.md`
  stops naming the `primeng` server.
- **BREAKING** for contributors only: the `primeng` MCP server and the `mcp__primeng__*`
  tools disappear. No runtime, API or UI behaviour changes.

## Non-goals

- Migrating any existing dashboard panel to Angular Material components. That is a
  separate follow-up.
- Building the `passenger-happiness` rider-experience panel. Only its plan is edited.
- Any backend, HTTP/SSE contract or telemetry change.

## Capabilities

### New Capabilities
- `frontend-component-library`: which UI component library the Angular app mandates, how
  it is installed and themed (zoneless, Material 3, WCAG AA, no restyling of existing
  panels), and how the AI tooling, CI review and documentation point contributors and
  agents at it.

### Modified Capabilities
<!-- None. No published capability covers the component library, and the dashboard's
     behaviour is unchanged. -->

## Impact

- **Frontend.** `package.json`, `package-lock.json`, `src/styles.scss`. No component,
  template or provider changes beyond what the theme needs.
- **AI tooling.** `.mcp.json`, `src/.mcp.json`, `.claude/agents/angular-architect.md`,
  `.claude/agents/angular-critic.md`, `plugins/4dotnet-boogabooster/agents/angular-architect.md`,
  `plugins/4dotnet-boogabooster/.claude-plugin/plugin.json` (version),
  `plugins/4dotnet-boogabooster/README.md`, `.claude/skills/ai-tooling-sync/`, and the
  regenerated `.github/agents/` and `.github/skills/` mirrors.
- **CI.** `.github/code-review/review-prompt.md`.
- **Docs.** `CLAUDE.md`, `.github/copilot-instructions.md`, `README.md`.
- **OpenSpec.** `openspec/changes/passenger-happiness/` (proposal, design, tasks) and
  `openspec/changes/code-quality-check/design.md`.
- **Contributors.** Anyone with `primeng` tools in local permission settings loses them,
  and the first use of the `angular-cli` server downloads `@angular/cli` through `npx`.
