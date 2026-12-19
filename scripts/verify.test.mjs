// Tests for verify.sh: failure propagation inside run_step for multi-command functions.
// Usage: node --test scripts/verify.test.mjs

import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { chmodSync, copyFileSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { test } from "node:test";

const HERE = new URL(".", import.meta.url).pathname;

function stub(dir, name, body) {
  const path = join(dir, name);
  writeFileSync(path, body);
  chmodSync(path, 0o755);
}

test("verify.sh --fast fails when the first repository checker fails inside run_step", () => {
  const root = mkdtempSync(join(tmpdir(), "verify-sh-"));
  try {
    const scripts = join(root, "scripts");
    const bin = join(root, "bin");
    mkdirSync(scripts, { recursive: true });
    mkdirSync(bin, { recursive: true });
    copyFileSync(join(HERE, "verify.sh"), join(scripts, "verify.sh"));

    // First checker fails; every subsequent checker and node --test succeeds.
    writeFileSync(join(scripts, "check-maps.mjs"), 'console.error("simulated map failure"); process.exit(1);\n');
    for (const ok of [
      "check-context.mjs",
      "check-dashes.mjs",
      "check-project-writing.mjs",
      "check-links.mjs",
      "check-consumer.mjs",
      "check-release-workflow.mjs",
      "check-evidence-ledger.mjs",
    ]) {
      writeFileSync(join(scripts, ok), "process.exit(0);\n");
    }
    for (const testFile of [
      "check-release-workflow.test.mjs",
      "perf-001-summary.test.mjs",
      "perf-001.test.mjs",
      "check-evidence-ledger.test.mjs",
      "verify.test.mjs",
    ]) {
      writeFileSync(join(scripts, testFile), 'import { test } from "node:test"; test("ok", () => {});\n');
    }
    stub(bin, "dotnet", "#!/usr/bin/env bash\nexit 0\n");

    const result = spawnSync("bash", [join(scripts, "verify.sh"), "--fast"], {
      cwd: root,
      encoding: "utf8",
      timeout: 15_000,
      env: { ...process.env, PATH: `${bin}:${process.env.PATH}` },
    });

    const output = result.stdout + result.stderr;
    assert.notEqual(result.status, 0, `expected non-zero exit, got 0:\n${output}`);
    assert.match(output, /FAIL repo-checks/);
    assert.match(output, /simulated map failure/);
    assert.match(output, /Log:\s+.*repo-checks\.log/);
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
});
