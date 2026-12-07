#!/usr/bin/env node
// Summarize the PERF-001 samples of scripts/perf-001.sh (AC-039, D-022).
// Each sample line is "operation<TAB>trial<TAB>milliseconds", or FAIL for a
// failed or timed-out trial. A failure stays in the count and ranks after each
// time, so it is never discarded. The percentiles use the nearest rank.
// An operation passes when it has at least the PERF-001 trial count and its
// p95 is at or under its limit. The navigation result covers the six screen
// transitions together. The rows for each transition are for information.
// A line "operation<TAB>-<TAB>ABORTED" marks a mode that stopped with an error
// or a timeout. Each trial that it did not report then counts as a failure.
// Usage: node scripts/perf-001-summary.mjs <samples.tsv>
// Exit 0: each operation passes. Exit 1: an operation fails.
// Exit 2: usage or read error. Exit 3: no failure, but an operation is NOT RUN.

import { readFile } from "node:fs/promises";
import { pathToFileURL } from "node:url";

const OPERATIONS = [
  { name: "cold-start", limit: 3000, trials: 30 },
  { name: "setsave", limit: 200, trials: 100 },
  { name: "navigation", limit: 150, trials: 100 },
  { name: "reconnect", limit: 5000, trials: 30 },
];
const TRANSITIONS = ["home-history", "history-detail", "detail-history", "history-progress", "progress-workouts", "workouts-home"];
const SAMPLE = /^([a-z-]+)\t(\d+)\t(FAIL|\d+(?:\.\d+)?)$/;
const ABORTED = /^(setsave|navigation|reconnect)\t-\tABORTED$/;
const REQUIRED = { setsave: 100, reconnect: 30 };
const PER_TRANSITION = 20;

function rank(times, count, percentile) {
  if (count === 0) return null;
  const position = Math.ceil(percentile * count);
  return position <= times.length ? times[position - 1] : null;
}

function stats(values) {
  const times = values.filter((v) => v !== null).sort((a, b) => a - b);
  return {
    trials: values.length,
    failures: values.length - times.length,
    median: rank(times, values.length, 0.5),
    p95: rank(times, values.length, 0.95),
  };
}

// Return one row for each operation and each navigation transition.
export function summarize(lines) {
  const values = new Map([...OPERATIONS.map((o) => o.name), ...TRANSITIONS].map((name) => [name, []]));
  const aborted = new Set();
  lines.forEach((line, index) => {
    if (line.trim() === "" || line.startsWith("operation\t")) return;
    const stop = ABORTED.exec(line);
    if (stop) {
      aborted.add(stop[1]);
      return;
    }
    const match = SAMPLE.exec(line);
    const name = match?.[1];
    if (!match || !(values.has(name) && name !== "navigation")) {
      throw new Error(`line ${index + 1} is not a PERF-001 sample: ${line}`);
    }
    const value = match[3] === "FAIL" ? null : Number(match[3]);
    values.get(name).push(value);
    if (TRANSITIONS.includes(name)) values.get("navigation").push(value);
  });

  // Fill each trial that an aborted mode did not report with a failure.
  const fill = (name, count) => {
    while (values.get(name).length < count) values.get(name).push(null);
  };
  for (const name of aborted) {
    if (name === "navigation") {
      for (const transition of TRANSITIONS) {
        const missing = PER_TRANSITION - values.get(transition).length;
        fill(transition, PER_TRANSITION);
        for (let i = 0; i < missing; i++) values.get("navigation").push(null);
      }
    } else {
      fill(name, REQUIRED[name]);
    }
  }

  const rows = OPERATIONS.map(({ name, limit, trials }) => {
    const s = stats(values.get(name));
    let result = "NOT RUN";
    if (s.trials > 0) result = s.trials >= trials && s.p95 !== null && s.p95 <= limit ? "PASS" : "FAIL";
    return { operation: name, ...s, limit, required: trials, result };
  });
  for (const name of TRANSITIONS) {
    rows.push({ operation: name, ...stats(values.get(name)), limit: 150, required: 20, result: "INFO" });
  }
  return rows;
}

export function exitCode(rows) {
  const results = rows.filter((r) => r.result !== "INFO").map((r) => r.result);
  if (results.includes("FAIL")) return 1;
  return results.includes("NOT RUN") ? 3 : 0;
}

function cell(value) {
  return value === null ? "-" : String(value);
}

async function main() {
  const args = process.argv.slice(2);
  if (args.length !== 1) {
    console.error("Usage: node scripts/perf-001-summary.mjs <samples.tsv>");
    return 2;
  }
  let rows;
  try {
    rows = summarize((await readFile(args[0], "utf8")).split(/\r?\n/));
  } catch (cause) {
    console.error(cause.message);
    return 2;
  }
  console.log(["operation", "trials", "failures", "median_ms", "p95_ms", "limit_ms", "required", "result"].join("\t"));
  for (const r of rows) {
    console.log([r.operation, r.trials, r.failures, cell(r.median), cell(r.p95), r.limit, r.required, r.result].join("\t"));
  }
  return exitCode(rows);
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = await main();
}
