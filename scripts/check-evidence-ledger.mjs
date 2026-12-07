#!/usr/bin/env node
// Check the release evidence ledger, docs/evidence/ledger.md (issue #25).
// The specification asks for an "R -> AC -> test ID -> result -> version/device"
// mapping for all 66 criteria. The check keeps that mapping true:
// - Each criterion AC-001 to AC-066 has exactly one row, in order, and traces
//   to the requirement with the same number.
// - Each listed test class exists in tests/.
// - Each test class that cites a criterion (the text "AC-0NN" in its file)
//   is listed in the row of that criterion.
// - Each linked evidence page exists in docs/evidence/.
// - The device result starts with PASS, PARTIAL, NOT RUN, FAIL or NONE (no
//   device check needed). A PASS or PARTIAL device result names the build
//   that ran it: a pull request (#N) or a commit. The result is PASS,
//   PORTABLE PASS, NOT RUN or FAIL. Each build of a device result is in the
//   first column of the "Device runs" table of the ledger.
// - PASS needs an evidence page or a test, and a device result of PASS or NONE.
//   PORTABLE PASS (the automated checks pass, a device check is still open)
//   needs a test.
// The check does not decide the results. The release owner reads them.
// Usage: node scripts/check-evidence-ledger.mjs [root]
// Exit 0: pass. Exit 1: findings. Exit 2: usage or read error.

import { readdir, readFile } from "node:fs/promises";
import { basename, join, relative, resolve } from "node:path";
import { pathToFileURL } from "node:url";

const LEDGER = "docs/evidence/ledger.md";
const COUNT = 66;
const RESULTS = new Set(["PASS", "PORTABLE PASS", "NOT RUN", "FAIL"]);
const DEVICE = /^(PASS|PARTIAL|NOT RUN|FAIL|NONE)\b/;
const BUILD = /#\d+\b|`[0-9a-f]{7,40}`/;
const BUILDS = new RegExp(BUILD.source, "g");
const ROW = /^\|\s*(AC-\d{3})\s*\|(.*)\|\s*$/;

const id = (n) => `AC-${String(n).padStart(3, "0")}`;

// Map each class or record declared in the C# files to the criteria that its
// file cites. A file's citations belong to the class named like the file, or
// to its first class when no class has the file name.
export function testClasses(files) {
  const map = new Map();
  for (const [path, text] of files) {
    const declared = [...text.matchAll(/\b(?:class|record)\s+([A-Za-z_]\w*)/g)].map((m) => m[1]);
    if (declared.length === 0) continue;
    const cited = new Set(text.match(/\bAC-\d{3}\b/g) ?? []);
    const name = basename(path, ".cs");
    const owner = declared.includes(name) ? name : declared[0];
    for (const cls of declared) {
      if (!map.has(cls)) map.set(cls, new Set());
      if (cls === owner) for (const ac of cited) map.get(cls).add(ac);
    }
  }
  return map;
}

// Return the problems of the ledger text. context.classes maps each test class
// to the criteria that it cites. context.pages holds the evidence page names.
export function checkLedger(text, { classes, pages }) {
  const errors = [];
  const rows = [];
  text.split(/\r?\n/).forEach((line, index) => {
    const match = ROW.exec(line);
    if (!match) return;
    const cells = match[2].split("|").map((c) => c.trim());
    if (cells.length !== 5) {
      errors.push(`${LEDGER}:${index + 1}: a row needs six cells`);
      return;
    }
    const [r, tests, evidence, device, result] = cells;
    rows.push({ ac: match[1], r, tests, evidence, device, result, line: index + 1 });
  });

  // The builds in the first column of the "Device runs" table.
  const section = /^## Device runs\s*$([\s\S]*?)(?=^## |(?![\s\S]))/m.exec(text);
  const runs = new Set();
  if (!section) {
    errors.push(`${LEDGER}: the ledger needs a "## Device runs" table`);
  } else {
    for (const line of section[1].split(/\r?\n/)) {
      const first = /^\|([^|]*)\|/.exec(line)?.[1] ?? "";
      for (const m of first.matchAll(BUILDS)) runs.add(m[0].replaceAll("`", ""));
    }
  }

  const seen = new Map(rows.map((row) => [row.ac, row]));
  for (let n = 1; n <= COUNT; n++) {
    if (!seen.has(id(n))) errors.push(`${LEDGER}: ${id(n)} has no row`);
  }
  rows.forEach((row, index) => {
    const where = `${LEDGER}:${row.line}`;
    if (row.ac !== id(index + 1)) errors.push(`${where}: ${row.ac} is out of order or repeated`);
    if (row.r !== row.ac.replace("AC", "R")) errors.push(`${where}: ${row.ac} must trace to ${row.ac.replace("AC", "R")}`);

    const listed = [...row.tests.matchAll(/`([A-Za-z_]\w*)`/g)].map((m) => m[1]);
    for (const name of listed) {
      if (!classes.has(name)) errors.push(`${where}: the test class ${name} does not exist`);
    }
    for (const [name, cited] of classes) {
      if (cited.has(row.ac) && !listed.includes(name)) errors.push(`${where}: ${name} cites ${row.ac}, so list it in this row`);
    }

    const links = [...row.evidence.matchAll(/\]\(([^)#]+)(?:#[^)]*)?\)/g)].map((m) => m[1]);
    for (const page of links) {
      if (!pages.has(page)) errors.push(`${where}: the evidence page ${page} does not exist`);
    }

    if (!DEVICE.test(row.device)) errors.push(`${where}: the device result must start with PASS, PARTIAL, NOT RUN, FAIL or NONE`);
    if (/^(PASS|PARTIAL)\b/.test(row.device) && !BUILD.test(row.device)) {
      errors.push(`${where}: a PASS or PARTIAL device result must name its build: a pull request (#N) or a commit`);
    }
    if (section) {
      for (const m of row.device.matchAll(BUILDS)) {
        const build = m[0].replaceAll("`", "");
        if (!runs.has(build)) errors.push(`${where}: the build ${build} is not in the device runs table`);
      }
    }
    if (!RESULTS.has(row.result)) {
      errors.push(`${where}: the result ${row.result} is not PASS, PORTABLE PASS, NOT RUN or FAIL`);
    } else if (row.result === "PASS") {
      if (links.length === 0 && listed.length === 0) errors.push(`${where}: PASS needs an evidence page or a test`);
      if (!/^(PASS|NONE)\b/.test(row.device)) errors.push(`${where}: PASS needs a passed device check, or NONE`);
    } else if (row.result === "PORTABLE PASS" && listed.length === 0) {
      errors.push(`${where}: PORTABLE PASS needs a test`);
    }
  });
  return errors;
}

async function csharpFiles(folder) {
  const found = [];
  for (const entry of await readdir(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) {
      if (entry.name !== "bin" && entry.name !== "obj") found.push(...(await csharpFiles(path)));
    } else if (entry.name.endsWith(".cs")) {
      found.push(path);
    }
  }
  return found;
}

async function main() {
  const args = process.argv.slice(2);
  if (args.length > 1) {
    console.error("Usage: node scripts/check-evidence-ledger.mjs [root]");
    return 2;
  }
  const root = resolve(args[0] ?? ".");
  let text;
  let classes;
  let pages;
  try {
    text = await readFile(join(root, LEDGER), "utf8");
    const files = [];
    for (const path of await csharpFiles(join(root, "tests"))) {
      files.push([relative(root, path), await readFile(path, "utf8")]);
    }
    classes = testClasses(files);
    pages = new Set((await readdir(join(root, "docs/evidence"))).filter((n) => n.endsWith(".md")));
  } catch (cause) {
    console.error(`Cannot read the ledger or the tests: ${cause.message}`);
    return 2;
  }
  const errors = checkLedger(text, { classes, pages });
  for (const message of errors) console.error(message);
  if (errors.length > 0) return 1;
  console.log(`The evidence ledger traces all ${COUNT} criteria.`);
  return 0;
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = await main();
}
