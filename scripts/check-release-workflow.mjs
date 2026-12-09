#!/usr/bin/env node
// Check the publisher trust rules of the GitHub Actions workflows (AC-051, AC-052, C-015).
// - No workflow uses the pull_request_target or workflow_run trigger.
// - Only the "sign" job of release.yml reads a secret or uses an environment.
//   Any use of "secrets" counts, also "secrets: inherit", toJSON(secrets) and
//   secrets['NAME']. The sign job names each secret as secrets.NAME. The only
//   metadata signing key that it can read is KYNEX_METADATA_KEY, because the
//   owner decided on 2026-12-09 that CI signs the metadata after the approval.
//   The sign job reads only the release secrets: the four APK signing
//   secrets, KYNEX_METADATA_KEY and the deploy key KYNEX_RELEASE_DEPLOY_KEY.
//   It reads the deploy key only in a step that does not run in a dry run.
// - The sign job uses only the release environment, or the dry-run choice
//   between release-dryrun and release. An empty environment has no approval.
// - release.yml starts only by hand (workflow_dispatch). Each job condition
//   starts with the main guard and has no "||", so no other condition can skip
//   it. A job condition has no status function (always, cancelled, failure),
//   so a job never runs after a job that it needs failed. The default
//   permissions are "contents: read". GitHub ignores the case of context
//   names, so the secret rules ignore it too.
// - The sign job needs the reusable Verify workflow, the prepare job and the
//   build. Only the sign job can push, with the deploy key, and only in a step
//   whose condition excludes a dry run. No job of release.yml force-pushes or
//   forces a tag.
// - Only the "release" job can write. It needs the sign job, it never runs in
//   a dry run, and it never pushes. It creates the release with --verify-tag,
//   from the tag that the sign job pushed, and makes a stable release, not a
//   draft or a pre-release.
// - No workflow weakens SSH host key checking: each StrictHostKeyChecking
//   option has the value yes (not no, off, false, ask or accept-new).
// - No "run" block of release.yml expands an expression. Inputs go through env.
// - verify.yml can be called by release.yml (workflow_call).
// Usage: node scripts/check-release-workflow.mjs [root]
// Exit 0: pass. Exit 1: findings. Exit 2: usage or read error.

import { readdir, readFile } from "node:fs/promises";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";

const FOLDER = ".github/workflows";
const RELEASE = "release.yml";
const VERIFY = "verify.yml";
const SIGN = "sign";
const PUBLISH = "release";
const METADATA_SECRET = "KYNEX_METADATA_KEY";
const DEPLOY_SECRET = "KYNEX_RELEASE_DEPLOY_KEY";
const SIGN_SECRETS = new Set([
  "KYNEX_APK_KEYSTORE_BASE64",
  "KYNEX_APK_KEYSTORE_PASSWORD",
  "KYNEX_APK_KEY_ALIAS",
  "KYNEX_APK_KEY_PASSWORD",
  METADATA_SECRET,
  DEPLOY_SECRET,
]);
const MAIN_GUARD = "github.ref == 'refs/heads/main'";
const GUARDED = /^github\.ref == 'refs\/heads\/main'( && [^|]+)?$/;
const ENVIRONMENTS = new Set(["release", "${{ inputs.dry_run && 'release-dryrun' || 'release' }}"]);
const PUBLISH_GUARD = `${MAIN_GUARD} && !inputs.dry_run`;
// "git", its global options (such as -C <path>), then the verb.
const PUSH = /\bgit\s+(?:-\S+\s+(?:[^-\s]\S*\s+)?)*push\b/;
// A forced or destructive push or tag: a force flag, a "+" refspec, an empty source refspec, a mirror, a prune or a delete.
const FORCED = /(--force\b|--force-with-lease|--mirror\b|--delete\b|--prune\b|\s-[a-zA-Z]*[fd][a-zA-Z]*\b|\s["']?[+:][A-Za-z0-9_/.${}-])/;
const TAG = /\bgit\s+(?:-\S+\s+(?:[^-\s]\S*\s+)?)*tag\b/;
// Each StrictHostKeyChecking option must have the value yes.
const HOST_KEY_OPTION = /StrictHostKeyChecking/gi;
const STRICT_HOST_KEY = /^StrictHostKeyChecking\s*[= ]\s*["']?yes\b/i;
const RELEASE_CREATE = /\bgh\s+release\s+create\b/;
const STEP_START = /^\s{6}-\s/;

const indentOf = (line) => line.length - line.trimStart().length;
// The command that starts on a line, with each continuation line (a backslash at the end) joined to it.
const command = (lines, index) => {
  let text = lines[index];
  for (let next = index + 1; text.trimEnd().endsWith("\\") && next < lines.length; next++) {
    text = `${text.trimEnd().slice(0, -1)} ${lines[next].trim()}`;
  }
  return text;
};
const isContent = (line) => line.trim() !== "" && !line.trimStart().startsWith("#");

// Split a workflow into its top-level keys and its jobs. Each entry keeps the
// line numbers, so a finding can name the line.
export function parseWorkflow(text) {
  const lines = text.split(/\r?\n/);
  const top = new Map();
  const jobs = new Map();
  let key = null;
  let job = null;
  lines.forEach((line, index) => {
    if (!isContent(line)) return;
    const indent = indentOf(line);
    const name = /^\s*([A-Za-z0-9_-]+):/.exec(line)?.[1] ?? null;
    if (indent === 0 && name) {
      key = name;
      job = null;
      top.set(key, []);
      return;
    }
    if (key === null) return;
    top.get(key).push({ line, index, indent });
    if (key !== "jobs") return;
    if (indent === 2 && name) {
      job = name;
      jobs.set(job, []);
      return;
    }
    if (job !== null) jobs.get(job).push({ line, index, indent });
  });
  return { lines, top, jobs };
}

// Return the job-level value of a key, for example "environment" or "if".
function jobValue(entries, key) {
  const entry = entries.find((e) => e.indent === 4 && e.line.trimStart().startsWith(`${key}:`));
  return entry ? entry.line.trimStart().slice(key.length + 1).trim() : null;
}

// Return the names under a top-level or job-level key, for example the triggers under "on".
function childNames(entries, parentIndent) {
  return entries
    .filter((e) => e.indent === parentIndent + 2)
    .map((e) => /^\s*([A-Za-z0-9_-]+):?/.exec(e.line)?.[1])
    .filter(Boolean);
}

// Return the condition of the step that holds a line of a job, or null.
function stepCondition(entries, index) {
  const at = entries.findIndex((e) => e.index === index);
  let start = at;
  while (start >= 0 && !STEP_START.test(entries[start].line)) {
    // A job-level key (indent 4) ends the steps, so the line is in no step.
    if (entries[start].indent <= 4) return null;
    start--;
  }
  if (start < 0) return null;
  for (let i = start; i < entries.length && (i === start || !STEP_START.test(entries[i].line)); i++) {
    const { line, indent } = entries[i];
    const match = /^\s*(?:-\s+)?if:\s*(.*)$/.exec(line);
    if (match && (i === start || indent === 8)) return match[1].trim();
  }
  return null;
}

// True when a step condition excludes a dry run: one "&&" term is !inputs.dry_run,
// it has no "||", and it has no status function that runs it after a failed step.
function excludesDryRun(condition) {
  if (condition === null) return false;
  const text = condition.replace(/^\$\{\{\s*(.*?)\s*\}\}$/, "$1").trim();
  if (text.includes("||") || /\b(always|cancelled|failure|success)\s*\(/i.test(text)) return false;
  return text.split("&&").some((term) => term.trim() === "!inputs.dry_run");
}

function jobOf(workflow, index) {
  for (const [name, entries] of workflow.jobs) {
    if (entries.some((e) => e.index === index)) return name;
  }
  return null;
}

// Return the problems of the workflows, as "path:line: message".
// files maps each file name in .github/workflows to its text.
// GitHub's published ed25519 SSH host key. The release push trusts only this key.
const GITHUB_HOST_KEY = "github.com ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl";

// The push of the sign job trusts only the pinned host key, never a key read at run time, and the push is atomic.
function checkPushTrust(file, workflow, error) {
  let pinned = false;
  workflow.lines.forEach((line, index) => {
    if (!isContent(line)) return;
    if (/\bssh-keyscan\b/.test(line)) error(file, index, "the release push must trust only the pinned GitHub host key");
    if (/^\s*GITHUB_HOST_KEY:/.test(line)) {
      if (line.trim() === `GITHUB_HOST_KEY: ${GITHUB_HOST_KEY}`) pinned = true;
      else error(file, index, "the release push must trust only the pinned GitHub host key");
    }
    if (PUSH.test(line) && !/--atomic\b/.test(command(workflow.lines, index))) {
      error(file, index, "the release push must be atomic (--atomic)");
    }
  });
  if (!pinned) error(file, 0, "the release push must trust only the pinned GitHub host key");
}

export function checkWorkflows(files) {
  const errors = [];
  const error = (file, index, message) => errors.push(`${FOLDER}/${file}:${index + 1}: ${message}`);

  for (const [file, text] of files) {
    const workflow = parseWorkflow(text);
    const isRelease = file === RELEASE;
    workflow.lines.forEach((line, index) => {
      if (!isContent(line)) return;
      if (/\b(pull_request_target|workflow_run)\b/.test(line)) {
        error(file, index, "a workflow must not use pull_request_target or workflow_run");
      }
      if ([...line.matchAll(HOST_KEY_OPTION)].some((m) => !STRICT_HOST_KEY.test(line.slice(m.index)))) {
        error(file, index, "a workflow must not turn off host key checking (StrictHostKeyChecking)");
      }
      const job = jobOf(workflow, index);
      const inSign = isRelease && job === SIGN;
      const guarded = inSign && excludesDryRun(stepCondition(workflow.jobs.get(SIGN), index));
      if (/\bsecrets\b/i.test(line)) {
        if (!inSign) {
          error(file, index, `only the sign job of ${RELEASE} can read a secret`);
        } else {
          const named = [...line.matchAll(/\bsecrets\.([A-Za-z0-9_]+)/gi)];
          const uses = [...line.matchAll(/\bsecrets\b/gi)];
          if (named.length !== uses.length) error(file, index, "the sign job must name each secret as secrets.NAME");
          for (const match of named) {
            const name = match[1].toUpperCase();
            if (/METADATA|ED25519/i.test(name) && name !== METADATA_SECRET) {
              error(file, index, `the sign job can read only the metadata key ${METADATA_SECRET}`);
            } else if (!SIGN_SECRETS.has(name)) {
              error(file, index, `the sign job can read only the release secrets: ${[...SIGN_SECRETS].join(", ")}`);
            } else if (name === DEPLOY_SECRET && !guarded) {
              error(file, index, `the sign job can read ${DEPLOY_SECRET} only in a step that does not run in a dry run`);
            }
          }
        }
      }
      if (/^\s*environment:/.test(line) && !inSign) {
        error(file, index, `only the sign job of ${RELEASE} can use an environment`);
      }
      const inPublish = isRelease && job === PUBLISH;
      if (isRelease && /:\s*write\b/.test(line) && !inPublish) {
        error(file, index, `only the ${PUBLISH} job can have write permissions`);
      }
      if (PUSH.test(line)) {
        if (!inSign) {
          error(file, index, `only the ${SIGN} job of ${RELEASE} can push`);
        } else if (!guarded) {
          error(file, index, `the ${SIGN} job can push only in a step that does not run in a dry run (if: \${{ !inputs.dry_run }})`);
        }
      }
      if (isRelease && (/--force\b/.test(line) || ((PUSH.test(line) || TAG.test(line)) && FORCED.test(command(workflow.lines, index))))) {
        error(file, index, `a job of ${RELEASE} must never force-push or force a tag`);
      }
      if (inPublish && RELEASE_CREATE.test(line)) {
        const create = command(workflow.lines, index);
        if (/--draft\b|--prerelease\b/.test(create)) {
          error(file, index, `the ${PUBLISH} job must publish a stable release, not a draft or a pre-release`);
        }
        if (!/--verify-tag\b/.test(create)) {
          error(file, index, `the ${PUBLISH} job must create the release with --verify-tag`);
        }
      }
    });
    if (isRelease) {
      checkRelease(file, workflow, error);
      checkPushTrust(file, workflow, error);
    }
    if (file === VERIFY) {
      const on = workflow.top.get("on") ?? [];
      if (!childNames(on, 0).includes("workflow_call")) {
        error(file, 0, `${VERIFY} must have the workflow_call trigger, so that ${RELEASE} runs the same checks`);
      }
    }
  }

  if (!files.has(RELEASE)) errors.push(`${FOLDER}/${RELEASE}: the release workflow is missing`);
  return errors;
}

function checkRelease(file, workflow, error) {
  const triggers = childNames(workflow.top.get("on") ?? [], 0);
  if (triggers.length !== 1 || triggers[0] !== "workflow_dispatch") {
    error(file, 0, "the release workflow must start only by hand (workflow_dispatch)");
  }

  const permissions = (workflow.top.get("permissions") ?? []).map((e) => e.line.trim());
  if (permissions.length !== 1 || permissions[0] !== "contents: read") {
    error(file, 0, 'the default permissions must be only "contents: read"');
  }

  for (const [name, entries] of workflow.jobs) {
    const condition = jobValue(entries, "if");
    if (condition === null || !GUARDED.test(condition)) {
      error(file, entries[0]?.index ?? 0, `the job ${name} must run only on main (${MAIN_GUARD})`);
    } else if (/\b(always|cancelled|failure)\s*\(/i.test(condition)) {
      error(file, entries[0]?.index ?? 0, `the job ${name} must not use a status function, so it never runs after a failed job`);
    }
  }

  const sign = workflow.jobs.get(SIGN);
  if (!sign) {
    error(file, 0, "the release workflow must have a sign job");
  } else {
    if (!ENVIRONMENTS.has(jobValue(sign, "environment"))) {
      error(file, sign[0].index, "the sign job must use the protected environment release, or release-dryrun in a dry run");
    }
    const needs = jobValue(sign, "needs") ?? "";
    for (const required of ["verify", "prepare", "build"]) {
      if (!new RegExp(`\\b${required}\\b`).test(needs)) {
        error(file, sign[0].index, `the sign job must need the ${required} job`);
      }
    }
  }

  const publish = workflow.jobs.get(PUBLISH);
  if (!publish) {
    error(file, 0, `the release workflow must have a ${PUBLISH} job`);
  } else {
    if (jobValue(publish, "if") !== PUBLISH_GUARD) {
      error(file, publish[0].index, `the ${PUBLISH} job must not run in a dry run (${PUBLISH_GUARD})`);
    }
    if (!/\bsign\b/.test(jobValue(publish, "needs") ?? "")) {
      error(file, publish[0].index, `the ${PUBLISH} job must need the sign job`);
    }
    if (!publish.some((e) => isContent(e.line) && RELEASE_CREATE.test(e.line))) {
      error(file, publish[0].index, `the ${PUBLISH} job must create the release with --verify-tag`);
    }
  }

  const verify = workflow.jobs.get("verify");
  if (!verify || jobValue(verify, "uses") !== `./${FOLDER}/${VERIFY}`) {
    error(file, verify?.[0]?.index ?? 0, `the verify job must call ./${FOLDER}/${VERIFY}`);
  }

  let run = null;
  workflow.lines.forEach((line, index) => {
    if (!isContent(line)) return;
    const indent = indentOf(line);
    if (run !== null && indent <= run) run = null;
    const start = /^\s*(-\s+)?run:\s*(.*)$/.exec(line);
    if (start) {
      if (start[2].includes("${{")) error(file, index, "a run step must not expand an expression; pass it through env");
      run = indent + (start[1] ? start[1].length : 0);
      return;
    }
    if (run !== null && line.includes("${{")) {
      error(file, index, "a run step must not expand an expression; pass it through env");
    }
  });
}

async function main() {
  const args = process.argv.slice(2);
  if (args.length > 1) {
    console.error("Usage: node scripts/check-release-workflow.mjs [root]");
    return 2;
  }
  const root = resolve(args[0] ?? ".");
  const folder = join(root, FOLDER);
  const files = new Map();
  try {
    for (const name of (await readdir(folder)).filter((n) => /\.ya?ml$/.test(n)).sort()) {
      files.set(name, await readFile(join(folder, name), "utf8"));
    }
  } catch (cause) {
    console.error(`Cannot read ${FOLDER}: ${cause.message}`);
    return 2;
  }
  const errors = checkWorkflows(files);
  for (const message of errors) console.error(message);
  if (errors.length > 0) return 1;
  console.log(`${files.size} workflow(s) keep the release trust rules.`);
  return 0;
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = await main();
}
