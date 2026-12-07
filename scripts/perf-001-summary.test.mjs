// Tests for perf-001-summary.mjs: the PERF-001 statistics and the pass rules (AC-039).
// Usage: node --test scripts/perf-001-summary.test.mjs

import assert from "node:assert/strict";
import { test } from "node:test";
import { exitCode, summarize } from "./perf-001-summary.mjs";

const NAVIGATION = ["home-history", "history-detail", "detail-history", "history-progress", "progress-workouts", "workouts-home"];

function samples(operation, values) {
  return values.map((value, trial) => `${operation}\t${trial}\t${value}`);
}

function ms(count, from = 1) {
  return Array.from({ length: count }, (_, index) => String(from + index));
}

function full() {
  return [
    ...samples("cold-start", ms(30, 1000)),
    ...samples("setsave", ms(100)),
    ...NAVIGATION.flatMap((name) => samples(name, ms(20))),
    ...samples("reconnect", ms(30)),
  ];
}

function row(rows, operation) {
  return rows.find((r) => r.operation === operation);
}

test("the percentiles use the nearest rank", () => {
  const setsave = row(summarize(full()), "setsave");
  assert.equal(setsave.trials, 100);
  assert.equal(setsave.median, 50);
  assert.equal(setsave.p95, 95);
  assert.equal(setsave.result, "PASS");
});

test("a failed trial stays in the count and ranks last", () => {
  const values = [...ms(98), "FAIL", "FAIL"];
  const setsave = row(summarize(samples("setsave", values)), "setsave");
  assert.equal(setsave.trials, 100);
  assert.equal(setsave.failures, 2);
  assert.equal(setsave.p95, 95);
});

test("a p95 that falls on a failure fails", () => {
  const values = [...ms(94), ...Array(6).fill("FAIL")];
  const setsave = row(summarize(samples("setsave", values)), "setsave");
  assert.equal(setsave.p95, null);
  assert.equal(setsave.result, "FAIL");
});

test("the limit is inclusive", () => {
  const atLimit = row(summarize(samples("setsave", Array(100).fill("200"))), "setsave");
  const over = row(summarize(samples("setsave", Array(100).fill("200.01"))), "setsave");
  assert.equal(atLimit.result, "PASS");
  assert.equal(over.result, "FAIL");
});

test("fewer trials than PERF-001 asks fail", () => {
  const cold = row(summarize(samples("cold-start", ms(29))), "cold-start");
  assert.equal(cold.result, "FAIL");
});

test("the navigation result covers each transition together", () => {
  const rows = summarize(full());
  assert.equal(row(rows, "navigation").trials, 120);
  for (const name of NAVIGATION) assert.equal(row(rows, name).trials, 20);
  assert.equal(row(rows, "home-history").result, "INFO");
});

test("an operation with no samples is NOT RUN", () => {
  const rows = summarize(full().filter((line) => !line.startsWith("reconnect")));
  assert.equal(row(rows, "reconnect").result, "NOT RUN");
  assert.equal(exitCode(rows), 3);
});

test("all four operations pass", () => {
  assert.equal(exitCode(summarize(full())), 0);
});

test("one failed operation fails the run", () => {
  const lines = full().map((line) => (line.startsWith("cold-start\t0\t") ? "cold-start\t0\tFAIL" : line));
  const slow = lines.map((line) => line.replace(/^setsave\t(\d+)\t\d+$/, "setsave\t$1\t500"));
  assert.equal(exitCode(summarize(slow)), 1);
});

test("a line that is not a sample is an error", () => {
  assert.throws(() => summarize(["setsave\tone\t12"]), /line 1/);
  assert.throws(() => summarize(["unknown\t0\t12"]), /line 1/);
});

test("the header line is ignored", () => {
  const rows = summarize(["operation\ttrial\tmilliseconds", ...samples("setsave", ms(100))]);
  assert.equal(row(rows, "setsave").trials, 100);
});

test("an aborted mode with no samples fails and counts each missing trial", () => {
  const rows = summarize(["setsave\t-\tABORTED"]);
  const setsave = row(rows, "setsave");
  assert.equal(setsave.trials, 100);
  assert.equal(setsave.failures, 100);
  assert.equal(setsave.result, "FAIL");
  assert.equal(exitCode(rows), 1);
});

test("an aborted mode keeps its samples and adds the missing trials as failures", () => {
  const setsave = row(summarize([...samples("setsave", ms(40)), "setsave\t-\tABORTED"]), "setsave");
  assert.equal(setsave.trials, 100);
  assert.equal(setsave.failures, 60);
  assert.equal(setsave.p95, null);
  assert.equal(setsave.result, "FAIL");
});

test("an aborted navigation run fills each transition with failures", () => {
  const rows = summarize(["navigation\t-\tABORTED"]);
  assert.equal(row(rows, "navigation").trials, 120);
  assert.equal(row(rows, "navigation").result, "FAIL");
  for (const name of NAVIGATION) assert.equal(row(rows, name).failures, 20);
});
