#!/usr/bin/env node
// physics-guard — a pre-tool-use hook shared by Claude Code and GitHub Copilot.
//
// Rule it enforces (CLAUDE.md, "Physics and the ride domain"):
//   No magic numbers in the physics. Every constant lives in
//   DigitalTwin/Domain/RideParameters.cs, with its derivation in docs/.
//
// CLAUDE.md can only *ask* an agent to follow that rule. This hook makes it a law: an
// edit that introduces a new numeric literal into src/DigitalTwin/**/Domain/*.cs (other
// than RideParameters.cs itself) is denied before it reaches the disk, and the agent is
// told why and what to do instead.
//
// One script for every host. They differ only in how the edit arrives:
//
//   Claude Code              .claude/settings.json   { tool_name, tool_input:{file_path,…} }
//   Copilot CLI / VS Code    .claude/settings.json   the same Claude-style payload (they read
//                            .github/hooks/*.json    it too) and { toolName, toolArgs }
//   Copilot cloud agent      .github/hooks/*.json    { toolName, toolArgs } only
//
// A denial is signalled the one way every host understands: exit code 2, the reason on
// stderr (Claude Code), and a decision object on stdout carrying both Copilot's
// top-level permissionDecision and Claude's hookSpecificOutput.
// Anything this script does not understand is allowed: a guard must never break editing.
//
// Run `node .claude/hooks/physics-guard.test.mjs` for its tests.

import { readFileSync, existsSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

/** Files the rule protects: the DigitalTwin domain, minus the one place constants belong. */
const GUARDED = /(^|\/)src\/DigitalTwin\/[^/]+\/Domain\/(?:.+\/)?[^/]+\.cs$/;
const EXEMPT = /(^|\/)RideParameters\.cs$/;

/**
 * Identity values that are mathematics, not physics: zero, one, minus one, halves and
 * squares. Everything else is a tuning value and belongs in RideParameters.
 */
const ALLOWED = new Set([0, 1, 2, 0.5]);

/** Strips comments, strings and chars so `// 60 rpm` or `"v2"` never count as literals. */
export function stripNonCode(source) {
  return source
    .replace(/\/\*[\s\S]*?\*\//g, " ")
    .replace(/\/\/[^\n]*/g, " ")
    .replace(/@"(?:[^"]|"")*"/g, '""')
    .replace(/\$?"(?:[^"\\\n]|\\.)*"/g, '""')
    .replace(/'(?:[^'\\\n]|\\.)'/g, "''");
}

/** Numeric literals in C# source, as written (e.g. "0.8d", "1e-3", "60"). */
export function numericLiterals(source) {
  const code = stripNonCode(source);
  const pattern = /(?<![\w.])(?:\d[\d_]*\.?[\d_]*|\.\d[\d_]*)(?:[eE][+-]?\d+)?[dDfFmMuUlL]{0,2}(?![\w.])/g;
  return [...code.matchAll(pattern)]
    .map((m) => m[0])
    .filter((literal) => /\d/.test(literal) && !/^0[xXbB]/.test(literal));
}

function valueOf(literal) {
  return Number(literal.replace(/_/g, "").replace(/[dDfFmMuUlL]+$/, ""));
}

/** Literals that are in `after` but not in `before` (counted, so a second 60d is new). */
export function introducedLiterals(before, after) {
  const remaining = new Map();
  for (const lit of numericLiterals(before)) remaining.set(valueOf(lit), (remaining.get(valueOf(lit)) ?? 0) + 1);
  const introduced = [];
  for (const lit of numericLiterals(after)) {
    const value = valueOf(lit);
    if ((remaining.get(value) ?? 0) > 0) {
      remaining.set(value, remaining.get(value) - 1);
    } else if (!ALLOWED.has(value)) {
      introduced.push(lit);
    }
  }
  return [...new Set(introduced)];
}

function parseMaybeJson(value) {
  if (typeof value !== "string") return value ?? {};
  try {
    return JSON.parse(value);
  } catch {
    return {};
  }
}

const first = (obj, ...keys) => keys.map((k) => obj?.[k]).find((v) => typeof v === "string");

/**
 * Normalises any host's payload to a list of { file, before, after } edits.
 * Claude Code: Edit / MultiEdit / Write. Copilot: edit / create / str_replace style tools.
 * VS Code: its file-edit tools. Field names are matched loosely on purpose.
 */
export function extractEdits(payload, cwd, readFile = defaultReadFile) {
  const tool = String(payload.tool_name ?? payload.toolName ?? "");
  const raw = payload.tool_input ?? payload.toolArgs ?? payload.toolInput ?? payload.input;
  const input = parseMaybeJson(raw);
  const root = payload.cwd ?? cwd;

  // Patch-style tools (Copilot's apply_patch): the edit is a patch text, raw or in a field.
  const candidates = [raw, ...(input && typeof input === "object" ? Object.values(input) : [])];
  const patch = candidates.find((v) => typeof v === "string" && looksLikePatch(v));
  if (patch) return editsFromPatch(patch);
  const fileOf = (obj) => first(obj, "file_path", "filePath", "path", "file", "target_file");

  if (Array.isArray(input?.edits)) {
    // Claude MultiEdit ({file_path, edits:[{old_string,new_string}]}) or a batched host edit.
    return input.edits.map((e) => ({
      file: fileOf(e) ?? fileOf(input),
      before: first(e, "old_string", "oldString", "old_str") ?? "",
      after: first(e, "new_string", "newString", "new_str") ?? "",
    }));
  }

  const file = fileOf(input);
  if (!file) return [];

  const replacement = first(input, "new_string", "newString", "new_str");
  if (replacement !== undefined) {
    return [{ file, before: first(input, "old_string", "oldString", "old_str") ?? "", after: replacement }];
  }

  const whole = first(input, "content", "file_text", "fileText", "text", "code");
  if (whole !== undefined) {
    // A full write: compare against what is on disk, so rewriting a file keeps old literals.
    return [{ file, before: readFile(path.resolve(root, file)), after: whole }];
  }

  if (/edit|write|create|replace|insert/i.test(tool)) {
    return [{ file, before: "", after: "" }];
  }
  return [];
}

function looksLikePatch(text) {
  return /^\*\*\* (?:Begin Patch|Update File:|Add File:)/m.test(text) || /^\+\+\+ /m.test(text);
}

/** Splits a patch ("*** Update File:" or unified-diff style) into per-file removed/added text. */
export function editsFromPatch(text) {
  const edits = [];
  let current = null;
  for (const line of text.split(/\r?\n/)) {
    const header = line.match(/^\*\*\* (?:Update|Add) File: (.+)$/) ?? line.match(/^\+\+\+ (?:b\/)?(.+)$/);
    if (header) {
      current = { file: header[1].trim(), before: "", after: "" };
      edits.push(current);
    } else if (!current || line.startsWith("---") || line.startsWith("***")) {
      continue;
    } else if (line.startsWith("+")) {
      current.after += `${line.slice(1)}\n`;
    } else if (line.startsWith("-")) {
      current.before += `${line.slice(1)}\n`;
    }
  }
  return edits;
}

function defaultReadFile(absolute) {
  try {
    return existsSync(absolute) ? readFileSync(absolute, "utf8") : "";
  } catch {
    return "";
  }
}

const normalise = (file) => file.replace(/\\/g, "/");

export function isGuarded(file) {
  const f = normalise(file);
  return GUARDED.test(f) && !EXEMPT.test(f);
}

/** The decision for one payload: null to allow, or the reason to deny. */
export function evaluate(payload, cwd = process.cwd(), readFile = defaultReadFile) {
  const violations = [];
  for (const edit of extractEdits(payload, cwd, readFile)) {
    if (!edit.file || !isGuarded(edit.file)) continue;
    const literals = introducedLiterals(edit.before, edit.after);
    if (literals.length) violations.push({ file: normalise(edit.file).replace(/^.*?(src\/)/, "$1"), literals });
  }
  if (!violations.length) return null;

  const found = violations.map((v) => `${v.file}: ${v.literals.join(", ")}`).join("; ");
  return [
    `Physics guard: magic number(s) in the DigitalTwin domain — ${found}.`,
    "CLAUDE.md: no magic numbers in the physics. Every constant lives in",
    "src/DigitalTwin/FourDotnet.BoogaBooster.DigitalTwin/Domain/RideParameters.cs.",
    "Fix: add a named, unit-suffixed constant with an XML doc comment to RideParameters,",
    "record its value and rationale in docs/appendix-parameters.md, and reference",
    "RideParameters.<Name> here instead of the literal. Then retry the edit.",
  ].join(" ");
}

async function readStdin() {
  const chunks = [];
  for await (const chunk of process.stdin) chunks.push(chunk);
  return Buffer.concat(chunks).toString("utf8");
}

async function main() {
  let payload;
  try {
    payload = JSON.parse((await readStdin()) || "{}");
  } catch {
    return; // Unreadable input: allow rather than break the host.
  }

  const reason = evaluate(payload);
  if (!reason) return;

  // One decision object every host reads: Copilot uses the top-level fields, Claude Code
  // the hookSpecificOutput. Exit code 2 is "deny" in both, and Claude Code feeds stderr
  // back to the model.
  process.stdout.write(`${JSON.stringify({
    permissionDecision: "deny",
    permissionDecisionReason: reason,
    hookSpecificOutput: {
      hookEventName: "PreToolUse",
      permissionDecision: "deny",
      permissionDecisionReason: reason,
    },
  })}\n`);
  process.stderr.write(`${reason}\n`);
  process.exitCode = 2;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main();
}
