// Tests for check-release-workflow.mjs. Each test breaks one trust rule in a
// copy of the real workflows and expects the finding for that rule.
// Usage: node --test scripts/check-release-workflow.test.mjs

import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import { checkWorkflows } from "./check-release-workflow.mjs";

const folder = new URL("../.github/workflows/", import.meta.url);
const real = new Map();
for (const name of ["release.yml", "verify.yml", "mutation.yml"]) {
  real.set(name, await readFile(new URL(name, folder), "utf8"));
}

function check(file, from, to) {
  const files = new Map(real);
  const text = files.get(file);
  assert.ok(text.includes(from), `the fixture text is not in ${file}: ${from}`);
  files.set(file, text.replace(from, to));
  return checkWorkflows(files);
}

test("the real workflows pass", () => {
  assert.deepEqual(checkWorkflows(real), []);
});

test("a missing release workflow fails", () => {
  const files = new Map(real);
  files.delete("release.yml");
  assert.match(checkWorkflows(files).join("\n"), /release workflow is missing/);
});

test("a pull request trigger on the release workflow fails", () => {
  const errors = check("release.yml", "on:\n  workflow_dispatch:", "on:\n  pull_request:\n  workflow_dispatch:");
  assert.match(errors.join("\n"), /only by hand/);
});

test("pull_request_target in any workflow fails", () => {
  const errors = check("verify.yml", "  pull_request:\n", "  pull_request_target:\n");
  assert.match(errors.join("\n"), /pull_request_target/);
});

test("a secret in a pull request workflow fails", () => {
  const errors = check("verify.yml", "run: dotnet restore Kynex.slnx --locked-mode", "run: echo ${{ secrets.KYNEX_APK_KEYSTORE_PASSWORD }}");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a secret in the build job fails", () => {
  const errors = check(
    "release.yml",
    "      - name: Build the universal APK\n",
    "      - name: Build the universal APK\n        env:\n          KEY: ${{ secrets.KYNEX_APK_KEYSTORE_BASE64 }}\n",
  );
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a metadata key in the sign job fails", () => {
  const errors = check("release.yml", "KEY_ALIAS: ${{ secrets.KYNEX_APK_KEY_ALIAS }}", "KEY_ALIAS: ${{ secrets.KYNEX_METADATA_KEY }}");
  assert.match(errors.join("\n"), /never have the metadata signing key/);
});

test("a sign job with no environment fails", () => {
  const errors = check("release.yml", "    environment: ${{ inputs.dry_run && 'release-dryrun' || 'release' }}\n", "");
  assert.match(errors.join("\n"), /protected environment/);
});

test("an environment in another job fails", () => {
  const errors = check("release.yml", "    name: Build the APK\n", "    name: Build the APK\n    environment: release\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
});

test("a sign job that does not need the verify checks fails", () => {
  const errors = check("release.yml", "needs: [verify, plan, build]", "needs: [plan, build]");
  assert.match(errors.join("\n"), /must need the verify job/);
});

test("a job that can run on another branch fails", () => {
  const errors = check(
    "release.yml",
    "    name: Build the APK\n    needs: [plan]\n    if: github.ref == 'refs/heads/main' && inputs.mode == 'build'",
    "    name: Build the APK\n    needs: [plan]\n    if: inputs.mode == 'build'",
  );
  assert.match(errors.join("\n"), /the job build must run only on main/);
});

test("write permissions outside the sign and check jobs fail", () => {
  const errors = check("release.yml", "    name: Plan the release\n", "    name: Plan the release\n    permissions:\n      contents: write\n");
  assert.match(errors.join("\n"), /only the sign and check jobs can have write permissions/);
});

test("wider default permissions fail", () => {
  const errors = check("release.yml", "permissions:\n  contents: read\n\nconcurrency", "permissions:\n  contents: write\n\nconcurrency");
  assert.match(errors.join("\n"), /default permissions/);
});

test("an expression in a run step fails", () => {
  const errors = check("release.yml", 'args=(next --version "$VERSION"', 'args=(next --version "${{ inputs.version }}"');
  assert.match(errors.join("\n"), /must not expand an expression/);
});

test("a verify job that does not call verify.yml fails", () => {
  const errors = check("release.yml", "uses: ./.github/workflows/verify.yml", "uses: ./.github/workflows/mutation.yml");
  assert.match(errors.join("\n"), /must call/);
});

test("a verify workflow that cannot be called fails", () => {
  const errors = check("verify.yml", "  workflow_call:\n", "");
  assert.match(errors.join("\n"), /workflow_call/);
});

test("secrets: inherit on the verify call fails", () => {
  const errors = check("release.yml", "    uses: ./.github/workflows/verify.yml\n", "    uses: ./.github/workflows/verify.yml\n    secrets: inherit\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("all secrets as JSON in another job fails", () => {
  const errors = check("release.yml", "      - name: Read the last stable release\n        env:\n", "      - name: Read the last stable release\n        env:\n          ALL: ${{ toJSON(secrets) }}\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("all secrets as JSON in the sign job fails", () => {
  const errors = check("release.yml", "KEY_ALIAS: ${{ secrets.KYNEX_APK_KEY_ALIAS }}", "KEY_ALIAS: ${{ toJSON(secrets) }}");
  assert.match(errors.join("\n"), /name each secret/);
});

test("a secret by index in another job fails", () => {
  const errors = check("release.yml", "      - name: Read the last stable release\n        env:\n", "      - name: Read the last stable release\n        env:\n          KEY: ${{ secrets['KYNEX_APK_KEY_ALIAS'] }}\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a metadata key by index in the sign job fails", () => {
  const errors = check("release.yml", "KEY_ALIAS: ${{ secrets.KYNEX_APK_KEY_ALIAS }}", "KEY_ALIAS: ${{ secrets['KYNEX_METADATA_KEY'] }}");
  assert.match(errors.join("\n"), /name each secret|never have the metadata signing key/);
});

test("a main guard that another condition can skip fails", () => {
  const errors = check(
    "release.yml",
    "    name: Build the APK\n    needs: [plan]\n    if: github.ref == 'refs/heads/main' && inputs.mode == 'build'",
    "    name: Build the APK\n    needs: [plan]\n    if: github.ref == 'refs/heads/main' || true",
  );
  assert.match(errors.join("\n"), /the job build must run only on main/);
});

test("an environment that can be empty fails", () => {
  const errors = check(
    "release.yml",
    "environment: ${{ inputs.dry_run && 'release-dryrun' || 'release' }}",
    "environment: ${{ inputs.dry_run && 'release-dryrun' || '' }}",
  );
  assert.match(errors.join("\n"), /protected environment/);
});


for (const status of ["always()", "!cancelled()", "failure()"]) {
  test(`a sign job that runs after a failed check (${status}) fails`, () => {
    const errors = check(
      "release.yml",
      "    needs: [verify, plan, build]\n    if: github.ref == 'refs/heads/main' && inputs.mode == 'build'",
      `    needs: [verify, plan, build]\n    if: github.ref == 'refs/heads/main' && inputs.mode == 'build' && ${status}`,
    );
    assert.match(errors.join("\n"), /status function/);
  });
}

test("a secret in another case in another job fails", () => {
  const errors = check("release.yml", "      - name: Read the last stable release\n        env:\n", "      - name: Read the last stable release\n        env:\n          ALL: ${{ toJSON(SECRETS) }}\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a metadata key in another case in the sign job fails", () => {
  const errors = check("release.yml", "KEY_ALIAS: ${{ secrets.KYNEX_APK_KEY_ALIAS }}", "KEY_ALIAS: ${{ Secrets.KYNEX_METADATA_KEY }}");
  assert.match(errors.join("\n"), /never have the metadata signing key/);
});
