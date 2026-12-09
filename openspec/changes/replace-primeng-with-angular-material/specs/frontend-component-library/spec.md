# Spec Delta

## Purpose

Defines which UI component library the Angular operator dashboard mandates, how it is installed and themed, and how the repository's tooling, review and documentation point contributors and agents at it.

## ADDED Requirements

### Requirement: PrimeNG is absent from the live repository
The repository SHALL NOT depend on, configure, mandate or reference PrimeNG (`primeng`, `@primeuix/*`, the `primeng` MCP server) anywhere outside its archived history. Archived OpenSpec changes, this change while in flight, and this capability's spec are the only exceptions.

#### Scenario: Repository-wide search finds no PrimeNG reference
- **WHEN** a case-insensitive search for `primeng` or `primeuix` runs over the tracked files, excluding `openspec/changes/archive/`, `openspec/changes/replace-primeng-with-angular-material/` and `openspec/specs/frontend-component-library/`
- **THEN** it returns no matches

### Requirement: Angular Material and the CDK are installed on the Angular version line
The Angular app SHALL declare `@angular/material` and `@angular/cdk` as dependencies on the same major version as `@angular/core`, with a lockfile that resolves them. Installing them MUST NOT reintroduce `zone.js` or a zone-based change-detection provider.

#### Scenario: Material packages match the Angular major version
- **WHEN** the app's `package.json` and `package-lock.json` are inspected
- **THEN** `@angular/material` and `@angular/cdk` are dependencies whose resolved major version equals that of `@angular/core`

#### Scenario: The app stays zoneless
- **WHEN** the app's dependencies, `angular.json` polyfills and application providers are inspected
- **THEN** none of them references `zone.js` or a zone-based change-detection provider

### Requirement: A Material 3 theme meeting WCAG AA is defined
The app's global stylesheet SHALL define an Angular Material 3 theme with light and dark colour schemes selected through `color-scheme`. Every foreground/background colour pair the theme defines for text MUST meet WCAG AA contrast.

#### Scenario: Theme tokens are available to components
- **WHEN** the built app is loaded in a browser
- **THEN** the Material system tokens (`--mat-sys-*` custom properties) are defined on the document root for both the light and the dark scheme

#### Scenario: Theme passes contrast checks
- **WHEN** the theme's text-on-surface colour pairs are checked against WCAG 2.x AA
- **THEN** every pair meets a contrast ratio of at least 4.5:1

### Requirement: Adopting the library does not change the existing dashboard
Installing and theming the component library SHALL NOT change how the existing dashboard looks or behaves: no global body font, background, typography class or restyling of existing elements is introduced, and no existing panel is migrated to library components.

#### Scenario: Existing panels render unchanged
- **WHEN** the dashboard is rendered after the change
- **THEN** every existing panel keeps its current markup, styles, fonts and colours

#### Scenario: Frontend build and tests stay green
- **WHEN** `npm run build` and `npm test` run in the Angular app
- **THEN** both succeed, including every `*.a11y.spec.ts` axe accessibility spec

### Requirement: Agents use an Angular Material documentation source
The repository SHALL register the Angular CLI MCP server under the name `angular-cli` in its canonical MCP configuration and the Visual Studio mirror. The agents that write or review Angular code MUST grant its tools in both the Claude Code and the Copilot vocabularies.

#### Scenario: MCP configuration lists the replacement server
- **WHEN** the root `.mcp.json` and `src/.mcp.json` are inspected
- **THEN** both contain an `angular-cli` server and neither contains a `primeng` server

#### Scenario: Angular agents grant the server in both vocabularies
- **WHEN** the `tools:` lines of `angular-architect` (repository and plugin copies) and `angular-critic` are inspected
- **THEN** each lists `mcp__angular-cli__<tool>` entries that exist on the live server and an `angular-cli/*` entry

#### Scenario: AI-tooling sync check passes
- **WHEN** the AI-tooling sync script runs after regenerating the mirrors, and the sync skill's tests run
- **THEN** the script reports no errors and every test passes

### Requirement: Tooling, review and documentation mandate Angular Material
Every instruction source that names the mandated component library SHALL name Angular Material: the repository instruction files, the README, the Angular agents, the plugin README, and the CI review prompt.

#### Scenario: Instruction files agree on the library
- **WHEN** `CLAUDE.md`, `.github/copilot-instructions.md`, `README.md`, the plugin `README.md`, the Angular agents and `.github/code-review/review-prompt.md` are read
- **THEN** each one that names a mandated component library names Angular Material, and the agents tell the author to consult the `angular-cli` MCP server before using a Material component

#### Scenario: Plugin version is bumped
- **WHEN** the plugin manifest is compared with its previous version
- **THEN** its version number has increased

### Requirement: In-flight changes plan Angular Material components
Active OpenSpec changes that plan UI components SHALL plan them with Angular Material.

#### Scenario: Rider-experience panel plans a Material progress bar
- **WHEN** the `passenger-happiness` change's proposal, design and tasks are read
- **THEN** they plan `mat-progress-bar` (`MatProgressBarModule`) for the rider-experience panel and no longer mention PrimeNG
