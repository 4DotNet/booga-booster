# Design

## Context

See `proposal.md` (Why). The relevant facts:

- PrimeNG is declared in `src/FourDotnet.BoogaBooster.App/package.json` but nothing under
  `src/app` imports it and `app.config.ts` registers no PrimeNG provider. Removing it is a
  dependency and lockfile change only.
- The app is zoneless and has no `@angular/animations` dependency. The global stylesheet is
  `src/styles.scss`; `angular.json` sets SCSS as the inline style language.
- `ai-tooling-sync` validates that every `mcp__<server>__<tool>` in an agent's `tools:`
  line names a server in the root `.mcp.json`, that Claude and Copilot grants come in pairs
  (`mcp__<server>__…` together with `<server>/*`), that `src/.mcp.json` mirrors the root
  file, and that generated `.github/agents/` and `.github/skills/` match their sources.
- The plugin (`plugins/4dotnet-boogabooster/`) ships `angular-architect` but bundles only
  the HexMaster MCP server, so its `.mcp.json` does not change.

## Goals / Non-Goals

**Goals:**
- Install and theme Angular Material so the first feature that needs a component can use
  one without any further setup.
- Leave the dashboard pixel-identical.
- Give the Angular agents a documentation source that is live, first-party and requires no
  local install beyond `npx`.

**Non-Goals:**
- A design system, custom component tokens or density settings beyond the defaults.
- Typography: the Material type scale is not applied to the app (see D3).

## Decisions

### D1 — Install with `ng add @angular/material`, then strip the global side effects

`ng add` resolves the Material and CDK versions that match the installed Angular CLI and
writes a starter theme. Its schematic also adds a Roboto/Material Icons `<link>` to
`index.html`, a `mat-typography` class on `<body>` and `html, body` height/margin/font
rules to `styles.scss`. Those restyle the existing panels, so they are removed (or the
schematic is run with the options that skip them, where it offers them). The result is
checked with `git diff` on `index.html` and `styles.scss`.

*Alternative:* `npm install @angular/material @angular/cdk` and write the theme by hand.
Equivalent outcome; `ng add` is preferred because it picks the matching version and is the
documented path. Either is acceptable if the result meets the spec.

If the schematic adds `provideAnimationsAsync()` or `@angular/animations`, keep them only
if Angular Material 22 requires them; it must never add `zone.js` or
`provideZoneChangeDetection`.

### D2 — A Material 3 theme that only emits system tokens

`styles.scss` gets one `@use '@angular/material' as mat;` and an `html` rule with
`color-scheme: light dark;` and `@include mat.theme((color: (primary: …, tertiary: …),
density: 0));`. `mat.theme` emits only `--mat-sys-*` custom properties, which nothing in
the existing panels reads, so the dashboard does not change. `light-dark()` in the
generated tokens picks the scheme from the user's OS preference.

Palette: a prebuilt Material palette (e.g. `mat.$azure-palette` / `mat.$blue-palette`)
that is close to the dashboard's existing accent. The Material 3 tonal palettes are
designed so `on-*`/surface pairs reach at least 4.5:1; the implementation still verifies
the text pairs with an automated contrast check (see D5).

*Alternative:* a custom palette generated with `ng generate @angular/material:theme-color`
from the dashboard's brand colour. Deferred to the follow-up that migrates panels, when
the brand colour actually matters for Material components.

### D3 — No typography or body styles

`mat.theme` accepts a `typography` key; it is omitted, and no `mat-typography` class or
font `<link>` is added. Applying them would change every panel's font, which the spec
forbids. The panel-migration follow-up decides on typography.

### D4 — Replace the `primeng` MCP server with the Angular CLI MCP server

Register `"angular-cli": { "type": "stdio", "command": "npx", "args": ["-y",
"@angular/cli", "mcp"] }` in the root `.mcp.json`; `sync-ai-tooling.mjs --fix` writes the
`src/.mcp.json` mirror. It is Angular's own server: it searches the official
documentation, returns current best practices and examples, and is version-aware for the
workspace, which matches the role `primeng` played (consult before using an API, do not
rely on memory).

The agents' `tools:` lines list the server's documentation tools as
`mcp__angular-cli__<tool>` plus `angular-cli/*`. **Tool names are taken from the live
server** (`npx -y @angular/cli mcp` and list its tools) when the change is implemented,
not from memory, as `CLAUDE.md` requires; the sync script then checks the pairing.

*Alternatives:* no replacement server (agents fall back to memory; rejected, it removes a
guard the repo relies on), or a generic web-fetch of `material.angular.dev` (not
structured, and `web` is not granted to the critic). If the live server turns out not to
cover Angular Material's component documentation, keep it for Angular and record the gap
in the agent text ("verify Material APIs against `material.angular.dev`"); the spec does
not change.

### D5 — Verification

- `npm run build` and `npm test` (all `*.a11y.spec.ts` included).
- A one-off contrast check of the theme's `--mat-sys-on-surface`/`--mat-sys-surface`,
  `on-primary`/`primary` and `on-surface-variant`/`surface` pairs in both schemes, read
  from the built CSS or a browser. Recorded in the PR description, not as a permanent test:
  no panel renders Material components yet, so an axe spec has nothing to scan.
- The "unchanged dashboard" scenario is checked by confirming `git diff` touches no
  component, template or component stylesheet, and `index.html`/`styles.scss` add nothing
  but the theme. A screenshot before/after in the PR makes it visible to the reviewer.
- `git grep -il "primeng\|primeuix"` with the exclusions in the spec returns nothing.
- `node --test .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.test.mjs` and
  `node .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.mjs` (after `--fix`).

### D6 — `ai-tooling-sync` fixtures use `angular-cli` as the example server

The tests and `SKILL.md` use `primeng` only as a realistic example of a project MCP server.
Rename it to `angular-cli` (same `npx` shape, so the fixtures stay realistic) and update
the expected messages (`/no angular-cli\/\* entry to Copilot/`, `use the project server
"angular-cli"`, a plugin-prefixed name such as `mcp__plugin_ui_angular-cli__search`). No
change to the script's logic.

### D7 — Plugin version: minor bump

The plugin's `angular-architect` changes which MCP tools it uses and which library it
mandates — a visible behaviour change for plugin users, but nothing is removed from the
plugin manifest. Bump `1.4.1` → `1.5.0`.

### D8 — Editing other in-flight changes

`passenger-happiness` and `code-quality-check` are separate changes. Their artifacts are
edited on this change's branch in their own `docs(openspec): …` commits (one per change), so the
history shows which change was touched and why. `passenger-happiness` D9 becomes "four
`mat-progress-bar`s (`MatProgressBarModule`, determinate mode) each with a visible label…;
consult the `angular-cli` MCP server for the API and accessibility guidance", and its
task 6.1 and proposal line change to match. In `code-quality-check/design.md` the
`primeng` example becomes `angular-cli` (still an `npx` download, so the argument holds).

## Risks / Trade-offs

- [`ng add` restyles the app] → D1/D3: strip its global side effects and verify with
  `git diff` and before/after screenshots.
- [Material 22 still needs `@angular/animations`] → acceptable if required; the spec only
  forbids `zone.js`. Check the Material 22 release notes when implementing.
- [The Angular CLI MCP server's tool names change between CLI versions] → the sync script
  only checks pairing and server existence, not tool names; take names from the live
  server and prefer `angular-cli/*` on the Copilot side, which survives renames.
- [The PR touches `CLAUDE.md`, `.claude/` and `.github/code-review/`] → flagged `major` by
  the CI review by design; a human reviews it.
- [A contributor's local settings still allow `mcp__primeng__*`] → harmless; the tools no
  longer exist. Mention the removal in the PR description.

## Migration Plan

Single PR into `development`. Rollback is a revert of that PR; no data or runtime state is
involved.
