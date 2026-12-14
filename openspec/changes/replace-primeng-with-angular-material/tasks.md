# Tasks

## 1. Swap the dependencies

- [x] 1.1 Remove `primeng` and `@primeuix/themes` from `src/FourDotnet.BoogaBooster.App/package.json` (`npm uninstall`), and verify `package-lock.json` no longer contains either package and `npm run build` still succeeds
- [x] 1.2 Run `ng add @angular/material` (design D1), and verify `@angular/material` and `@angular/cdk` resolve to the same major version as `@angular/core` in `package-lock.json`, and that no `zone.js` dependency, polyfill or `provideZoneChangeDetection` was added
- [x] 1.3 Revert the schematic's global side effects (font `<link>`s in `index.html`, `mat-typography` on `<body>`, `html, body` rules in `styles.scss`) per design D1/D3, and verify with `git diff` that `index.html` is unchanged and no component, template or component stylesheet changed

## 2. Theme

- [x] 2.1 Define the Material 3 theme in `src/styles.scss` (`color-scheme: light dark`, `mat.theme` with a prebuilt palette, no typography; design D2), and verify the built app defines `--mat-sys-*` custom properties on the root in both schemes (browser devtools with light and dark OS preference)
- [x] 2.2 Check the text colour pairs (`on-surface`/`surface`, `on-primary`/`primary`, `on-surface-variant`/`surface`) in both schemes against WCAG AA (≥ 4.5:1, design D5), adjust the palette if any pair fails, and record the measured ratios for the PR description
- [ ] 2.3 Run `npm run build` and `npm test` (all `*.a11y.spec.ts` included), and take before/after screenshots of the dashboard to verify the panels render unchanged

## 3. MCP server

- [x] 3.1 Start the Angular CLI MCP server (`npx -y @angular/cli mcp`) and list its tools, and record the documentation tool names to grant (design D4); verify whether it answers Angular Material component questions and note the result for 4.1
- [x] 3.2 Replace `primeng` with `angular-cli` in the root `.mcp.json`, run `node .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.mjs --fix`, and verify `src/.mcp.json` mirrors it and the plugin `.mcp.json` is unchanged

## 4. Agents, skills and plugin

- [x] 4.1 Rewrite `.claude/agents/angular-architect.md` for Angular Material: description, project facts, section 4 ("Angular Material via the angular-cli MCP server"), the workflow and report steps, and the `tools:` line (`mcp__angular-cli__<tool>` entries from 3.1 plus `angular-cli/*`); verify no PrimeNG reference remains in the file
- [x] 4.2 Make the same change to `.claude/agents/angular-critic.md` (library facts, the MCP consultation step, the "Angular Material" review category replacing "PrimeNG", the rule and report lines, `tools:`), and verify no PrimeNG reference remains
- [x] 4.3 Copy the new `angular-architect` into `plugins/4dotnet-boogabooster/agents/angular-architect.md`, update `plugins/4dotnet-boogabooster/README.md`, and bump `plugin.json` `1.4.1` → `1.5.0` (design D7); verify the plugin agent is identical to the repo agent
- [x] 4.4 Replace the `primeng` example server in `.claude/skills/ai-tooling-sync/SKILL.md` and `scripts/sync-ai-tooling.test.mjs` with `angular-cli` (design D6), and verify `node --test .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.test.mjs` passes
- [x] 4.5 Run `node .claude/skills/ai-tooling-sync/scripts/sync-ai-tooling.mjs --fix` and then without `--fix`, and verify it reports no errors and `.github/agents/angular-*.agent.md` and `.github/skills/ai-tooling-sync/` were regenerated

## 5. CI review prompt and documentation

- [x] 5.1 Change `.github/code-review/review-prompt.md` to name Angular Material as the mandated component library, and verify `node --test .github/code-review/publish-review.test.mjs .github/code-review/compare-reviews.test.mjs` still passes
- [x] 5.2 Update `CLAUDE.md` (Angular frontend section, MCP server table, agent description) and `.github/copilot-instructions.md` identically in meaning, and verify the sync script still reports no errors
- [x] 5.3 Update `README.md`: the component-library section, the MCP table (`angular-cli` replaces `primeng`), the agent list, and exercise 20 rewritten as "Adopt Angular Material for real"; verify every command or path it mentions exists

## 6. In-flight OpenSpec changes

- [x] 6.1 Edit `openspec/changes/passenger-happiness/` (proposal line, design D9, task 6.1) to plan `mat-progress-bar` (`MatProgressBarModule`) and the `angular-cli` MCP server (design D8), commit it as its own `docs(openspec)` commit, and verify `openspec validate passenger-happiness` passes — **N/A:** `passenger-happiness` was removed from the repo (commit `cca63fa`) before this change was applied; nothing to edit
- [x] 6.2 Replace the `primeng` example in `openspec/changes/code-quality-check/design.md` with `angular-cli`, commit it separately, and verify `openspec validate code-quality-check` passes — **N/A:** `code-quality-check` is archived (`archive/2026-12-09-code-quality-check`), which the spec excludes; archived history is left untouched

## 7. Integration check

- [ ] 7.1 Run `git grep -il "primeng\|primeuix" -- . ':!openspec/changes/archive' ':!openspec/changes/replace-primeng-with-angular-material' ':!openspec/specs/frontend-component-library'` and verify it prints nothing
- [ ] 7.2 Run `npm run build`, `npm test`, the sync script and the `node --test` suites one final time, and run the `angular-critic` agent on the diff; verify no `blocking` findings

## Workflow follow-up

- Open the PR into `development` with the contrast ratios and before/after screenshots; expect a `major` CI review flag for the `.claude/`, `CLAUDE.md` and `.github/code-review/` changes.
- Archive the change after merge; this publishes `openspec/specs/frontend-component-library/`.
