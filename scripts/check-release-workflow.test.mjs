// Tests for check-release-workflow.mjs. Each test breaks one trust rule in a
// copy of the real workflows and expects the finding for that rule.
// Usage: node --test scripts/check-release-workflow.test.mjs

import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import { checkWorkflows } from "./check-release-workflow.mjs";

const folder = new URL("../.github/workflows/", import.meta.url);
const real = new Map();
for (const name of ["release.yml", "verify.yml", "mutation.yml", "website.yml"]) {
  real.set(name, await readFile(new URL(name, folder), "utf8"));
}

function check(file, from, to) {
  const files = new Map(real);
  const text = files.get(file);
  assert.ok(text.includes(from), `the fixture text is not in ${file}: ${from}`);
  files.set(file, text.replace(from, to));
  return checkWorkflows(files);
}

const SIGN_NEEDS = "    needs: [verify, prepare, build]\n    if: github.ref == 'refs/heads/main'\n";
const RELEASE_IF = "    if: github.ref == 'refs/heads/main' && !inputs.dry_run\n";
const PUSH = 'git push --atomic "$remote" "HEAD:refs/heads/main" "refs/tags/v$VERSION"';
const KEY_ALIAS = "KEY_ALIAS: ${{ secrets.KYNEX_APK_KEY_ALIAS }}";
const READ_LAST = "      - name: Check that the release does not exist\n        env:\n";
const PUSH_IF = "        if: ${{ !inputs.dry_run }}\n        env:\n          DEPLOY_KEY:";
const DEPLOY_KEY = "DEPLOY_KEY: ${{ secrets.KYNEX_RELEASE_DEPLOY_KEY }}";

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

test("workflow_run in any workflow fails", () => {
  const errors = check("mutation.yml", "on:\n", "on:\n  workflow_run:\n    workflows: [Verify]\n");
  assert.match(errors.join("\n"), /workflow_run/);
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

test("a secret in the release job fails", () => {
  const errors = check("release.yml", "          GH_TOKEN: ${{ github.token }}\n        run: |\n          assets=", "          GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}\n        run: |\n          assets=");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a signing key of the update metadata in the sign job fails", () => {
  const errors = check("release.yml", KEY_ALIAS, "KEY_ALIAS: ${{ secrets.KYNEX_METADATA_KEY }}");
  assert.match(errors.join("\n"), /the sign job can read only the release secrets/);
});

test("a sign job with no environment fails", () => {
  const errors = check("release.yml", "    environment: ${{ inputs.dry_run && 'release-dryrun' || 'release' }}\n", "");
  assert.match(errors.join("\n"), /protected environment/);
});

test("an environment in another job fails", () => {
  const errors = check("release.yml", "    name: Build the APK\n", "    name: Build the APK\n    environment: release\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
});

test("an environment in the release job fails", () => {
  const errors = check("release.yml", "    name: Publish the release\n", "    name: Publish the release\n    environment: release\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
});

const PAGES = "    environment: github-pages\n";

for (const other of ["release", "release-dryrun", "github-pages-2", "${{ github.ref_name }}"]) {
  test(`the environment ${other} in the website deploy fails`, () => {
    const errors = check("website.yml", PAGES, `    environment: ${other}\n`);
    assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
  });
}

test("an environment on more lines in the website deploy fails", () => {
  const errors = check("website.yml", PAGES, "    environment:\n      name: release\n");
  assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
});

test("the github-pages environment in another job of the website fails", () => {
  const errors = check("website.yml", "    name: Website checks\n", `    name: Website checks\n${PAGES}`);
  assert.match(errors.join("\n"), /only the sign job of release.yml can use an environment/);
});

test("the github-pages environment in another workflow fails", () => {
  const files = new Map(real);
  files.set("other.yml", real.get("website.yml"));
  assert.match(checkWorkflows(files).join("\n"), /other.yml:\d+: only the sign job of release.yml can use an environment/);
});

test("a secret in the website deploy fails", () => {
  const errors = check("website.yml", PAGES, `${PAGES}    env:\n      TOKEN: \${{ secrets.KYNEX_APK_KEY_ALIAS }}\n`);
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

for (const required of ["verify", "prepare", "build"]) {
  test(`a sign job that does not need the ${required} job fails`, () => {
    const needs = ["verify", "prepare", "build"].filter((name) => name !== required).join(", ");
    const errors = check("release.yml", "needs: [verify, prepare, build]", `needs: [${needs}]`);
    assert.match(errors.join("\n"), new RegExp(`the sign job must need the ${required} job`));
  });
}

test("a job that can run on another branch fails", () => {
  const errors = check("release.yml", "    needs: [prepare]\n    if: github.ref == 'refs/heads/main'\n", "    needs: [prepare]\n    if: inputs.bump == 'auto'\n");
  assert.match(errors.join("\n"), /the job build must run only on main/);
});

test("a job with no condition fails", () => {
  const errors = check("release.yml", "    name: Prepare the release\n    if: github.ref == 'refs/heads/main'\n", "    name: Prepare the release\n");
  assert.match(errors.join("\n"), /the job prepare must run only on main/);
});

test("a main guard that another condition can skip fails", () => {
  const errors = check("release.yml", "    needs: [prepare]\n    if: github.ref == 'refs/heads/main'\n", "    needs: [prepare]\n    if: github.ref == 'refs/heads/main' || true\n");
  assert.match(errors.join("\n"), /the job build must run only on main/);
});

for (const status of ["always()", "!cancelled()", "failure()"]) {
  test(`a sign job that runs after a failed check (${status}) fails`, () => {
    const errors = check("release.yml", SIGN_NEEDS, `    needs: [verify, prepare, build]\n    if: github.ref == 'refs/heads/main' && ${status}\n`);
    assert.match(errors.join("\n"), /status function/);
  });
}

test("write permissions outside the release job fail", () => {
  const errors = check("release.yml", "    name: Sign the release\n", "    name: Sign the release\n    permissions:\n      contents: write\n");
  assert.match(errors.join("\n"), /only the release job can have write permissions/);
});

test("write permissions in the prepare job fail", () => {
  const errors = check("release.yml", "    name: Prepare the release\n", "    name: Prepare the release\n    permissions:\n      contents: write\n");
  assert.match(errors.join("\n"), /only the release job can have write permissions/);
});

test("wider default permissions fail", () => {
  const errors = check("release.yml", "permissions:\n  contents: read\n\nconcurrency", "permissions:\n  contents: write\n\nconcurrency");
  assert.match(errors.join("\n"), /default permissions/);
});

test("an expression in a run step fails", () => {
  const errors = check("release.yml", '--bump "$BUMP"', '--bump "${{ inputs.bump }}"');
  assert.match(errors.join("\n"), /must not expand an expression/);
});

test("an expression in a one-line run step fails", () => {
  const errors = check("release.yml", "run: dotnet workload install android --version 11.0.100.1", "run: echo ${{ inputs.bump }}");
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
  const errors = check("release.yml", READ_LAST, `${READ_LAST}          ALL: \${{ toJSON(secrets) }}\n`);
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("all secrets as JSON in the sign job fails", () => {
  const errors = check("release.yml", KEY_ALIAS, "KEY_ALIAS: ${{ toJSON(secrets) }}");
  assert.match(errors.join("\n"), /name each secret/);
});

test("a secret by index in another job fails", () => {
  const errors = check("release.yml", READ_LAST, `${READ_LAST}          KEY: \${{ secrets['KYNEX_APK_KEY_ALIAS'] }}\n`);
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("a secret by index in the sign job fails", () => {
  const errors = check("release.yml", KEY_ALIAS, "KEY_ALIAS: ${{ secrets['KYNEX_APK_KEY_ALIAS'] }}");
  assert.match(errors.join("\n"), /name each secret/);
});

test("a secret in another case in another job fails", () => {
  const errors = check("release.yml", READ_LAST, `${READ_LAST}          ALL: \${{ toJSON(SECRETS) }}\n`);
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("an environment that can be empty fails", () => {
  const errors = check(
    "release.yml",
    "environment: ${{ inputs.dry_run && 'release-dryrun' || 'release' }}",
    "environment: ${{ inputs.dry_run && 'release-dryrun' || '' }}",
  );
  assert.match(errors.join("\n"), /protected environment/);
});

test("a release job that runs in a dry run fails", () => {
  const errors = check("release.yml", RELEASE_IF, "    if: github.ref == 'refs/heads/main'\n");
  assert.match(errors.join("\n"), /the release job must not run in a dry run/);
});

test("a release job that runs in a dry run by another condition fails", () => {
  const errors = check("release.yml", RELEASE_IF, "    if: github.ref == 'refs/heads/main' && inputs.bump != 'none'\n");
  assert.match(errors.join("\n"), /the release job must not run in a dry run/);
});

test("a missing release job fails", () => {
  const text = real.get("release.yml");
  const files = new Map(real);
  files.set("release.yml", text.slice(0, text.indexOf("  release:\n")));
  assert.match(checkWorkflows(files).join("\n"), /the release workflow must have a release job/);
});

test("a release job that does not need sign fails", () => {
  const errors = check("release.yml", "    needs: [prepare, sign]\n", "    needs: [prepare]\n");
  assert.match(errors.join("\n"), /the release job must need the sign job/);
});

for (const force of ["--force", "-f", "--force-with-lease", "+HEAD:refs/heads/main"]) {
  test(`a forced push in the sign job (${force}) fails`, () => {
    const to = force.startsWith("+")
      ? 'git push --atomic "$remote" "+HEAD:refs/heads/main" "refs/tags/v$VERSION"'
      : `git push ${force} --atomic "$remote" "HEAD:refs/heads/main" "refs/tags/v$VERSION"`;
    const errors = check("release.yml", PUSH, to);
    assert.match(errors.join("\n"), /must never force-push/);
  });
}

test("a host key read with ssh-keyscan fails", () => {
  const errors = check("release.yml", `printf '%s\\n' "$GITHUB_HOST_KEY" > "$known"`, 'ssh-keyscan github.com > "$known"');
  assert.match(errors.join("\n"), /pinned GitHub host key/);
});

test("a changed pinned host key fails", () => {
  const errors = check("release.yml", "AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl", "AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJm");
  assert.match(errors.join("\n"), /pinned GitHub host key/);
});

test("a push without --atomic fails", () => {
  const errors = check("release.yml", PUSH, PUSH.replace("--atomic ", ""));
  assert.match(errors.join("\n"), /must be atomic/);
});

const PUSH_LINE = '          git push --atomic "$remote" "HEAD:refs/heads/main" "refs/tags/v$VERSION"';
for (const [name, to] of [
  ["a + refspec with no colon", '          git push --atomic origin HEAD:refs/heads/main "+refs/tags/v$VERSION"'],
  ["a + refspec on a continuation line", '          git push --atomic origin \\\n            "+HEAD:refs/heads/main" "refs/tags/v$VERSION"'],
  ["--mirror", "          git push --mirror origin"],
  ["--delete", "          git push origin --delete main"],
  ["-fu", '          git push -fu --atomic origin "HEAD:refs/heads/main"'],
  ["an empty source refspec", "          git push origin :refs/tags/v1"],
  ["--prune", "          git push --prune origin"],
  ["git -C", '          git -C . push -f origin "HEAD:refs/heads/main"'],
]) {
  test(`a forced push in the sign job (${name}) fails`, () => {
    const errors = check("release.yml", PUSH_LINE, to);
    assert.match(errors.join("\n"), /must never force-push/);
  });
}

for (const tag of ['git tag -f "v$VERSION"', 'git tag --force "v$VERSION"', 'git tag -fa "v$VERSION"', 'git -C . tag -f "v$VERSION"']) {
  test(`a forced tag in the sign job (${tag}) fails`, () => {
    const errors = check("release.yml", '          git tag "v$VERSION"', `          ${tag}`);
    assert.match(errors.join("\n"), /must never force-push/);
  });
}

test("a push in another job fails", () => {
  const errors = check("release.yml", "          cp src/Kynex.Android/Kynex.Android.csproj CHANGELOG.md \"$RUNNER_TEMP/meta/\"", "          git push origin HEAD:main\n          cp src/Kynex.Android/Kynex.Android.csproj CHANGELOG.md \"$RUNNER_TEMP/meta/\"");
  assert.match(errors.join("\n"), /only the sign job of release.yml can push/);
});

test("a draft or a pre-release in the release job fails", () => {
  for (const flag of ["--draft", "--prerelease"]) {
    const errors = check("release.yml", 'gh release create "v$VERSION"', `gh release create "v$VERSION" ${flag}`);
    assert.match(errors.join("\n"), /must publish a stable release/);
  }
});

for (const weak of ["StrictHostKeyChecking=no", "StrictHostKeyChecking=accept-new", "StrictHostKeyChecking no", "stricthostkeychecking=OFF", "StrictHostKeyChecking=false", "StrictHostKeyChecking=ask", "StrictHostKeyChecking"]) {
  test(`weak host key checking (${weak}) fails`, () => {
    const errors = check("release.yml", "run: dotnet workload install android --version 11.0.100.1", `run: ssh -o ${weak} git@github.com`);
    assert.match(errors.join("\n"), /must not turn off host key checking/);
  });
}

test("weak host key checking in another workflow fails", () => {
  const errors = check("verify.yml", "run: dotnet restore Kynex.slnx --locked-mode", "run: GIT_SSH_COMMAND='ssh -o StrictHostKeyChecking=no' git fetch");
  assert.match(errors.join("\n"), /must not turn off host key checking/);
});

test("another secret in the sign job fails", () => {
  const errors = check("release.yml", KEY_ALIAS, "KEY_ALIAS: ${{ secrets.KYNEX_OTHER_TOKEN }}");
  assert.match(errors.join("\n"), /the sign job can read only the release secrets/);
});

test("a release without --verify-tag fails", () => {
  const errors = check("release.yml", 'gh release create "v$VERSION" --repo "$GITHUB_REPOSITORY" --verify-tag', 'gh release create "v$VERSION" --repo "$GITHUB_REPOSITORY"');
  assert.match(errors.join("\n"), /must create the release with --verify-tag/);
});

test("a release job with no gh release create fails", () => {
  const errors = check("release.yml", 'gh release create "v$VERSION" --repo "$GITHUB_REPOSITORY" --verify-tag', 'gh release view "v$VERSION" --repo "$GITHUB_REPOSITORY"');
  assert.match(errors.join("\n"), /must create the release with --verify-tag/);
});

test("a draft on a continuation line of the release job fails", () => {
  const errors = check("release.yml", '--title "Kynex $VERSION"', '--draft --title "Kynex $VERSION"');
  assert.match(errors.join("\n"), /must publish a stable release/);
});

test("a push in the release job fails", () => {
  const errors = check("release.yml", '          assets="$RUNNER_TEMP/assets"\n', '          assets="$RUNNER_TEMP/assets"\n          git push origin HEAD:refs/heads/main\n');
  assert.match(errors.join("\n"), /only the sign job of release.yml can push/);
});

test("the deploy key in the push step of the sign job passes", () => {
  assert.ok(real.get("release.yml").includes(DEPLOY_KEY));
  assert.deepEqual(checkWorkflows(real), []);
});

for (const [name, to] of [
  ["no condition", "        env:\n          DEPLOY_KEY:"],
  ["the dry run only", "        if: ${{ inputs.dry_run }}\n        env:\n          DEPLOY_KEY:"],
  ["another condition", "        if: ${{ inputs.bump != 'none' }}\n        env:\n          DEPLOY_KEY:"],
  ["an or", "        if: ${{ !inputs.dry_run || true }}\n        env:\n          DEPLOY_KEY:"],
  ["a status function", "        if: ${{ always() && !inputs.dry_run }}\n        env:\n          DEPLOY_KEY:"],
]) {
  test(`a push step with ${name} fails`, () => {
    const errors = check("release.yml", PUSH_IF, to);
    assert.match(errors.join("\n"), /only in a step that does not run in a dry run/);
  });
}

test("the deploy key in another step of the sign job fails", () => {
  const errors = check("release.yml", KEY_ALIAS, "KEY_ALIAS: ${{ secrets.KYNEX_RELEASE_DEPLOY_KEY }}");
  assert.match(errors.join("\n"), /only in a step that does not run in a dry run/);
});

test("the deploy key in the release job fails", () => {
  const errors = check("release.yml", "          GH_TOKEN: ${{ github.token }}\n        run: |\n          assets=", "          KEY: ${{ secrets.KYNEX_RELEASE_DEPLOY_KEY }}\n        run: |\n          assets=");
  assert.match(errors.join("\n"), /only the sign job of release.yml can read a secret/);
});

test("the deploy key in a job-level key after the steps of the sign job fails", () => {
  // The guarded push step is the last step before this key.
  const summary = "      - name: Write the summary\n";
  const errors = check("release.yml", summary, `    outputs:\n      key: \${{ secrets.KYNEX_RELEASE_DEPLOY_KEY }}\n${summary}`);
  assert.match(errors.join("\n"), /only in a step that does not run in a dry run/);
});
