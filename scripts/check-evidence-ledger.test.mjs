// Tests for check-evidence-ledger.mjs. Each test breaks one ledger rule.
// Usage: node --test scripts/check-evidence-ledger.test.mjs

import assert from "node:assert/strict";
import { test } from "node:test";
import { checkLedger, testClasses } from "./check-evidence-ledger.mjs";

const HEADER = "| AC | R | Tests | Evidence | Device | Result |\n| --- | --- | --- | --- | --- | --- |\n";

const RUNS = "\n## Device runs\n\n| Build | Branch | Date | Device | Evidence |\n| --- | --- | --- | --- | --- |\n| #1 | b | d | Pixel 9a | x |\n| #55 | b | d | Pixel 9a | x |\n| `8c69cee` | main | d | Pixel 9a | x |\n";

function rows(change = {}) {
  const lines = [];
  for (let n = 1; n <= 66; n++) {
    const id = String(n).padStart(3, "0");
    lines.push(change[n] ?? `| AC-${id} | R-${id} | \`Alpha${id}Tests\` | none | NONE | PORTABLE PASS |`);
  }
  return HEADER + lines.join("\n") + "\n" + RUNS;
}

function classes(extra = {}) {
  const map = new Map();
  for (let n = 1; n <= 66; n++) {
    const id = String(n).padStart(3, "0");
    map.set(`Alpha${id}Tests`, new Set([`AC-${id}`]));
  }
  for (const [name, cited] of Object.entries(extra)) map.set(name, new Set(cited));
  return map;
}

const pages = new Set(["offline-workouts.md", "workout-ui.md"]);

function check(text, map = classes()) {
  return checkLedger(text, { classes: map, pages }).join("\n");
}

test("a complete ledger passes", () => {
  assert.equal(check(rows()), "");
});

test("a missing criterion fails", () => {
  const text = rows().replace(/^\| AC-040 .*\n/m, "");
  assert.match(check(text), /AC-040 has no row/);
});

test("a criterion out of order fails", () => {
  const text = rows({ 2: "| AC-003 | R-003 | `Alpha003Tests` | none | NONE | PORTABLE PASS |", 3: "| AC-002 | R-002 | `Alpha002Tests` | none | NONE | PORTABLE PASS |" });
  assert.match(check(text), /out of order/);
});

test("a requirement that does not match its criterion fails", () => {
  assert.match(check(rows({ 5: "| AC-005 | R-006 | `Alpha005Tests` | none | NONE | PORTABLE PASS |" })), /AC-005 must trace to R-005/);
});

test("a test class that does not exist fails", () => {
  assert.match(check(rows({ 7: "| AC-007 | R-007 | `Alpha007Tests`, `GhostTests` | none | NONE | PORTABLE PASS |" })), /GhostTests does not exist/);
});

test("a test class that cites a criterion must be in its row", () => {
  assert.match(check(rows(), classes({ BetaTests: ["AC-012"] })), /BetaTests cites AC-012/);
});

test("a missing evidence page fails", () => {
  assert.match(check(rows({ 9: "| AC-009 | R-009 | `Alpha009Tests` | [rest](rest-timer.md) | NONE | PORTABLE PASS |" })), /rest-timer.md does not exist/);
});

test("an unknown result fails", () => {
  assert.match(check(rows({ 10: "| AC-010 | R-010 | `Alpha010Tests` | none | NONE | DONE |" })), /result DONE/);
});

test("an unknown device result fails", () => {
  assert.match(check(rows({ 11: "| AC-011 | R-011 | `Alpha011Tests` | none | MAYBE Pixel 9a | PORTABLE PASS |" })), /device result/);
});

test("PASS needs an evidence page or a test, and no open device check", () => {
  const map = classes();
  map.delete("Alpha001Tests");
  assert.match(check(rows({ 1: "| AC-001 | R-001 | none | none | PASS Pixel 9a | PASS |" }), map), /PASS needs an evidence page or a test/);
  assert.equal(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | none | NONE | PASS |" })), "");
  assert.match(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | NOT RUN | PASS |" })), /PASS needs a passed device check/);
  assert.equal(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a, #1 | PASS |" })), "");
});

test("PORTABLE PASS needs a test", () => {
  assert.match(check(rows({ 39: "| AC-039 | R-039 | none | none | NOT RUN | PORTABLE PASS |" })), /PORTABLE PASS needs a test/);
});

test("a FAIL or a NOT RUN needs no test", () => {
  const map = classes();
  map.delete("Alpha039Tests");
  assert.equal(check(rows({ 39: "| AC-039 | R-039 | none | none | NOT RUN | NOT RUN |" }), map), "");
});

test("the test classes and their citations come from the C# files", () => {
  const map = testClasses([
    ["tests/A/StoreTests.cs", "/// <summary>AC-003 and AC-029.</summary>\npublic sealed class StoreTests\n{\n}\ninternal sealed class Helper { }"],
    ["tests/A/Fixture.cs", "internal static class Fixture { } // AC-001"],
  ]);
  assert.deepEqual([...map.get("StoreTests")].sort(), ["AC-003", "AC-029"]);
  assert.deepEqual([...map.get("Helper")], []);
  assert.deepEqual([...map.get("Fixture")], ["AC-001"]);
});

test("a passed or partial device result names its build", () => {
  assert.match(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a | PASS |" })), /name its build/);
  assert.match(check(rows({ 2: "| AC-002 | R-002 | `Alpha002Tests` | none | PARTIAL Pixel 9a | PORTABLE PASS |" })), /name its build/);
  assert.equal(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a, #55 | PASS |" })), "");
  assert.equal(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a, `8c69cee` | PASS |" })), "");
});

test("each build of a device result is in the device runs table", () => {
  assert.match(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a, `89d0be2` | PASS |" })), /89d0be2 is not in the device runs table/);
  assert.match(check(rows({ 1: "| AC-001 | R-001 | `Alpha001Tests` | [offline](offline-workouts.md) | PASS Pixel 9a, #54 | PASS |" })), /#54 is not in the device runs table/);
});

test("a ledger with no device runs table fails", () => {
  assert.match(check(rows().replace(RUNS, "")), /device runs" table/i);
});
