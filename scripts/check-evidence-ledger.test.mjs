// Tests for check-evidence-ledger.mjs. Each test breaks one ledger rule.
// Usage: node --test scripts/check-evidence-ledger.test.mjs

import assert from "node:assert/strict";
import { test } from "node:test";
import { checkLedger, testClasses } from "./check-evidence-ledger.mjs";

const HEADER = "| R | Tests | Evidence | Device | Result |\n| --- | --- | --- | --- | --- |\n";

const RUNS = "\n## Device runs\n\n| Build | Branch | Date | Device | Evidence |\n| --- | --- | --- | --- | --- |\n| #1 | b | d | SM-A146P | x |\n| #55 | b | d | SM-A146P | x |\n| `7c918aa` | b | d | SM-A146P | x |\n";

function rows(change = {}) {
  const lines = [];
  for (let n = 1; n <= 24; n++) {
    lines.push(change[n] ?? `| R${n} | \`Alpha${n}Tests\` | none | NONE | PORTABLE PASS |`);
  }
  return HEADER + lines.join("\n") + "\n" + RUNS;
}

function classes(extra = []) {
  const names = new Map(extra.map((name) => [name, new Set()]));
  for (let n = 1; n <= 24; n++) names.set(`Alpha${n}Tests`, new Set([`R${n}`]));
  return names;
}

const pages = new Set(["offline-workouts.md", "workout-ui.md"]);

function check(text, names = classes()) {
  return checkLedger(text, { classes: names, pages }).join("\n");
}

test("a complete ledger passes", () => {
  assert.equal(check(rows()), "");
});

test("a missing requirement fails", () => {
  const text = rows().replace(/^\| R12 .*\n/m, "");
  assert.match(check(text), /R12 has no row/);
});

test("a requirement out of order fails", () => {
  const text = rows({ 2: "| R3 | `Alpha3Tests` | none | NONE | PORTABLE PASS |", 3: "| R2 | `Alpha2Tests` | none | NONE | PORTABLE PASS |" });
  assert.match(check(text), /out of order/);
});

test("a row after R24 fails", () => {
  const text = rows() + "| R25 | `Alpha1Tests` | none | NONE | PORTABLE PASS |\n";
  assert.match(check(text), /R25 is past R24/);
});

test("a citation of R20 to R24 counts, and R25 does not", () => {
  const map = testClasses([["UpdateTests.cs", "class UpdateTests { // R20 R24 R25 }"]]);
  assert.deepEqual([...map.get("UpdateTests")].sort(), ["R20", "R24"]);
});

test("a row with the wrong number of cells fails", () => {
  assert.match(check(rows({ 4: "| R4 | `Alpha4Tests` | none | NONE |" })), /needs five cells/);
});

test("a test class that does not exist fails", () => {
  assert.match(check(rows({ 7: "| R7 | `Alpha7Tests`, `GhostTests` | none | NONE | PORTABLE PASS |" })), /GhostTests does not exist/);
});

test("a missing evidence page fails", () => {
  assert.match(check(rows({ 9: "| R9 | `Alpha9Tests` | [rest](rest-timer.md) | NONE | PORTABLE PASS |" })), /rest-timer.md does not exist/);
});

test("an unknown result fails", () => {
  assert.match(check(rows({ 10: "| R10 | `Alpha10Tests` | none | NONE | DONE |" })), /result DONE/);
});

test("an unknown device result fails", () => {
  assert.match(check(rows({ 11: "| R11 | `Alpha11Tests` | none | MAYBE SM-A146P | PORTABLE PASS |" })), /device result/);
});

test("PASS needs an evidence page or a test, and no open device check", () => {
  const names = classes();
  names.delete("Alpha1Tests");
  assert.match(check(rows({ 1: "| R1 | none | none | PASS SM-A146P | PASS |" }), names), /PASS needs an evidence page or a test/);
  assert.equal(check(rows({ 1: "| R1 | `Alpha1Tests` | none | NONE | PASS |" })), "");
  assert.match(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | NOT RUN | PASS |" })), /PASS needs a passed device check/);
  assert.equal(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P, #1 | PASS |" })), "");
});

test("PORTABLE PASS needs a test", () => {
  assert.match(check(rows({ 13: "| R13 | none | none | NOT RUN | PORTABLE PASS |" })), /PORTABLE PASS needs a test/);
});

test("a FAIL or a NOT RUN needs no test", () => {
  const names = classes();
  names.set("Alpha13Tests", new Set());
  assert.equal(check(rows({ 13: "| R13 | none | none | NOT RUN | NOT RUN |" }), names), "");
  assert.equal(check(rows({ 13: "| R13 | none | none | FAIL SM-A146P, #1 | FAIL |" }), names), "");
});

test("the test classes come from the C# files", () => {
  const names = testClasses([
    ["tests/A/StoreTests.cs", "public sealed class StoreTests\n{\n}\ninternal sealed class Helper { }"],
    ["tests/A/Fixture.cs", "internal static class Fixture { }\npublic sealed record Day(int Week);"],
  ]);
  assert.deepEqual([...names.keys()].sort(), ["Day", "Fixture", "Helper", "StoreTests"]);
});

test("a test class that cites a requirement must be listed in its row", () => {
  const names = classes();
  names.set("BetaTests", new Set(["R14"]));
  assert.match(check(rows(), names), /BetaTests cites R14, so list it in this row/);
  assert.equal(check(rows({ 14: "| R14 | `Alpha14Tests`, `BetaTests` | none | NONE | PORTABLE PASS |" }), names), "");
});

test("a file's citations belong to the class named like the file", () => {
  const names = testClasses([
    ["tests/A/StoreTests.cs", "/// R14 and R3: the store.\ninternal sealed class Helper { }\npublic sealed class StoreTests\n{\n}"],
    ["tests/A/Other.cs", "/// R2 in a window.\npublic sealed class First { }\npublic sealed class Second { }"],
    ["tests/A/Plain.cs", "/// R25 and AR1 and R1x are not requirements.\npublic sealed class Plain { }"],
  ]);
  assert.deepEqual([...names.get("StoreTests")].sort(), ["R14", "R3"]);
  assert.deepEqual([...names.get("Helper")], []);
  assert.deepEqual([...names.get("First")], ["R2"]);
  assert.deepEqual([...names.get("Second")], []);
  assert.deepEqual([...names.get("Plain")], []);
});

test("a passed or partial device result names its build", () => {
  assert.match(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P | PASS |" })), /name its build/);
  assert.match(check(rows({ 2: "| R2 | `Alpha2Tests` | none | PARTIAL SM-A146P | PORTABLE PASS |" })), /name its build/);
  assert.equal(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P, #55 | PASS |" })), "");
  assert.equal(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P, `7c918aa` | PASS |" })), "");
});

test("each build of a device result is in the device runs table", () => {
  assert.match(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P, `6949642` | PASS |" })), /6949642 is not in the device runs table/);
  assert.match(check(rows({ 1: "| R1 | `Alpha1Tests` | [offline](offline-workouts.md) | PASS SM-A146P, #54 | PASS |" })), /#54 is not in the device runs table/);
});

test("a ledger with no device runs table fails", () => {
  assert.match(check(rows().replace(RUNS, "")), /device runs" table/i);
});
