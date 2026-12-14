// Tests for physics-guard.mjs. Run: node --test .claude/hooks/physics-guard.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { evaluate, introducedLiterals, isGuarded, numericLiterals } from "./physics-guard.mjs";

const SCRIPT = fileURLToPath(new URL("./physics-guard.mjs", import.meta.url));
const GONDOLA = "src/DigitalTwin/FourDotnet.BoogaBooster.DigitalTwin/Domain/Gondola.cs";
const PARAMS = "src/DigitalTwin/FourDotnet.BoogaBooster.DigitalTwin/Domain/RideParameters.cs";
const noDisk = () => "";

test("guards the DigitalTwin domain, but not RideParameters or other code", () => {
  assert.equal(isGuarded(GONDOLA), true);
  assert.equal(isGuarded(`D:\\repo\\${GONDOLA.replace(/\//g, "\\")}`), true);
  assert.equal(isGuarded(PARAMS), false);
  assert.equal(isGuarded("src/DigitalTwin/FourDotnet.BoogaBooster.DigitalTwin/Application/RideStore.cs"), false);
  assert.equal(isGuarded("src/Tests/FourDotnet.BoogaBooster.DigitalTwin.Tests/Domain/GondolaTests.cs"), false);
  assert.equal(isGuarded("src/Weather/FourDotnet.BoogaBooster.Weather/Domain/Weather.cs"), false);
});

test("finds literals in code, ignoring comments, strings and identifiers", () => {
  const source = [
    "var x = 0.8d * y + 1e-3; // 60 rpm",
    "/* 42 */ var s = \"v2 9.81\"; var vector2 = Arm2;",
    "var z = .25f + 1_000;",
  ].join("\n");
  assert.deepEqual(numericLiterals(source), ["0.8d", "1e-3", ".25f", "1_000"]);
});

test("only literals the edit introduces count, and identity values are allowed", () => {
  assert.deepEqual(introducedLiterals("a * 60d", "a * 60d * 0.5d + 1"), []);
  assert.deepEqual(introducedLiterals("a * 60d", "a * 60d * 0.8d"), ["0.8d"]);
  assert.deepEqual(introducedLiterals("a * 60d", "a * 60d * 60d"), ["60d"]);
  assert.deepEqual(introducedLiterals("", "x * 2d - 1 + 0"), []);
});

test("Claude Code Edit that hardcodes a value is denied", () => {
  const reason = evaluate({
    hook_event_name: "PreToolUse",
    tool_name: "Edit",
    tool_input: {
      file_path: GONDOLA,
      old_string: "var damping = RideParameters.PivotDamping;",
      new_string: "var damping = 0.8d;",
    },
  }, ".", noDisk);
  assert.match(reason, /0\.8d/);
  assert.match(reason, /RideParameters/);
});

test("Claude Code Edit that uses RideParameters is allowed", () => {
  assert.equal(evaluate({
    tool_name: "Edit",
    tool_input: { file_path: GONDOLA, old_string: "var damping = 0.8d;", new_string: "var damping = RideParameters.PivotDamping;" },
  }, ".", noDisk), null);
});

test("Claude Code Edit to RideParameters itself is allowed", () => {
  assert.equal(evaluate({
    tool_name: "Edit",
    tool_input: { file_path: PARAMS, old_string: "", new_string: "public const double PivotDamping = 0.8d;" },
  }, ".", noDisk), null);
});

test("Claude Code MultiEdit is checked per edit", () => {
  const reason = evaluate({
    tool_name: "MultiEdit",
    tool_input: {
      file_path: GONDOLA,
      edits: [
        { old_string: "a", new_string: "b" },
        { old_string: "c", new_string: "c * 9.81" },
      ],
    },
  }, ".", noDisk);
  assert.match(reason, /9\.81/);
});

test("a full Write keeps existing literals but flags new ones", () => {
  const onDisk = () => "var rpm = omega * 60d;";
  const write = (content) => evaluate({ tool_name: "Write", tool_input: { file_path: GONDOLA, content } }, ".", onDisk);
  assert.equal(write("var rpm = omega * 60d; // reformatted"), null);
  assert.match(write("var rpm = omega * 60d * 1.15d;"), /1\.15d/);
});

test("Copilot CLI payload (toolArgs as a JSON string) is understood", () => {
  const reason = evaluate({
    timestamp: 1765000000000,
    cwd: ".",
    toolName: "edit",
    toolArgs: JSON.stringify({ path: GONDOLA, old_str: "x", new_str: "x * 0.8d" }),
  }, ".", noDisk);
  assert.match(reason, /0\.8d/);
});

test("Copilot CLI create payload is understood", () => {
  const reason = evaluate({
    toolName: "create",
    toolArgs: { path: GONDOLA, file_text: "class G { double d = 3.7; }" },
  }, ".", noDisk);
  assert.match(reason, /3\.7/);
});

test("Copilot apply_patch payload is understood", () => {
  const patch = [
    "*** Begin Patch",
    `*** Update File: ${GONDOLA}`,
    "@@",
    "-var damping = RideParameters.PivotDamping;",
    "+var damping = 0.8d;",
    "*** End Patch",
  ].join("\n");
  assert.match(evaluate({ toolName: "apply_patch", toolArgs: patch }, ".", noDisk), /0\.8d/);
  assert.match(evaluate({ toolName: "apply_patch", toolArgs: { input: patch } }, ".", noDisk), /0\.8d/);
  assert.equal(evaluate({ toolName: "apply_patch", toolArgs: patch.replace(GONDOLA, PARAMS) }, ".", noDisk), null);
});

test("non-edit tools and unknown payloads are allowed", () => {
  assert.equal(evaluate({ tool_name: "Bash", tool_input: { command: "echo 0.8" } }, ".", noDisk), null);
  assert.equal(evaluate({ toolName: "shell", toolArgs: "not json" }, ".", noDisk), null);
  assert.equal(evaluate({}, ".", noDisk), null);
});

// ---------------------------------------------------------------- end-to-end, as a host runs it

function runHook(payload) {
  return spawnSync(process.execPath, [SCRIPT], {
    input: typeof payload === "string" ? payload : JSON.stringify(payload),
    encoding: "utf8",
    cwd: path.resolve(path.dirname(SCRIPT), "../.."),
  });
}

test("Claude-style host: deny is exit code 2 with the reason on stderr", () => {
  const result = runHook({
    hook_event_name: "PreToolUse",
    tool_name: "Edit",
    tool_input: { file_path: GONDOLA, old_string: "zzz-not-in-file", new_string: "x * 0.8d" },
  });
  assert.equal(result.status, 2);
  assert.match(result.stderr, /Physics guard/);
  assert.equal(JSON.parse(result.stdout).hookSpecificOutput.permissionDecision, "deny");
});

test("Copilot host: deny is a permissionDecision on stdout with exit code 2", () => {
  const result = runHook({ toolName: "edit", toolArgs: JSON.stringify({ path: GONDOLA, old_str: "q", new_str: "q * 0.8d" }) });
  assert.equal(result.status, 2);
  const decision = JSON.parse(result.stdout);
  assert.equal(decision.permissionDecision, "deny");
  assert.match(decision.permissionDecisionReason, /RideParameters/);
});

test("allowed and malformed input exit 0 silently", () => {
  for (const payload of [{ tool_name: "Read", tool_input: { file_path: GONDOLA } }, "{not json"]) {
    const result = runHook(payload);
    assert.equal(result.status, 0);
    assert.equal(result.stdout, "");
  }
});
