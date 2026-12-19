// Tests for perf-001.sh: the device checks and the run options.
// The tests replace adb, dotnet, aapt2 and sleep with small fakes, so no
// device and no Android SDK is needed.
// Usage: node --test scripts/perf-001.test.mjs

import assert from "node:assert/strict";
import { execFile, spawnSync } from "node:child_process";
import { chmodSync, copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { describe, test } from "node:test";
import { promisify } from "node:util";

const execFileAsync = promisify(execFile);

const HERE = new URL(".", import.meta.url).pathname;
const WINDOW_PADDING = Array.from({ length: 30_000 }, (_, index) => `  window line ${index + 1}\n`).join("");

// The fake adb keeps its state in files. LOCK_AFTER is the number of timed
// launches ("am start -W") after which the device shows its lock screen.
// LOCK_ON_MODE locks the device once that perf mode starts. A real
// "dumpsys window" is long, so the fake prints many lines after the keyguard
// line.
const FAKE_ADB = `#!/usr/bin/env bash
state="$FAKE_STATE"
echo "$*" >> "$state/adb.log"
[[ "$1" == "-s" ]] && shift 2
launches=$(cat "$state/launches" 2>/dev/null || echo 0)
case "$*" in
  "shell getprop ro.build.version.sdk") echo 37 ;;
  "shell getprop ro.product.cpu.abi") echo arm64-v8a ;;
  "shell dumpsys window")
    mode=$(cat "$state/mode" 2>/dev/null || true)
    if (( launches >= LOCK_AFTER )) || [[ -n "$LOCK_ON_MODE" && "$mode" == "$LOCK_ON_MODE" ]]; then
      echo "isKeyguardShowing=true"
    else
      echo "isKeyguardShowing=false"
    fi
    cat "$state/window.txt" ;;
  "shell am start -W "*)
    echo $((launches + 1)) > "$state/launches"
    echo "Status: ok" ;;
  "shell am start "*"--es perf "*) echo "\${@: -1}" > "$state/mode" ;;
  "logcat -d -s KynexPerf:I")
    mode=$(cat "$state/mode")
    if [[ -n "$FAIL_MODE" && "$mode" == "$FAIL_MODE" ]]; then
      echo "I KynexPerf: ERROR $mode simulated failure"
      exit 0
    fi
    case "$mode" in
      seed) echo "I KynexPerf: SEEDED 1000" ;;
      setsave) for i in $(seq 0 99); do echo "I KynexPerf: SAMPLE setsave $i 5"; done ;;
      navigation)
        i=0
        for round in $(seq 1 20); do
          for name in train-history history-detail detail-history history-settings settings-train; do
            echo "I KynexPerf: SAMPLE $name $i 20"; i=$((i + 1))
          done
        done ;;
    esac
    echo "I KynexPerf: DONE $mode" ;;
  "logcat -d -s ActivityTaskManager:I ActivityManager:I")
    # An app behind the lock screen does not draw.
    if (( launches < LOCK_AFTER )); then
      echo "I ActivityTaskManager: Fully drawn dev.danielkindl.kynex.smoke/dev.danielkindl.kynex.MainActivity: +650ms"
    fi ;;
  "shell dumpsys meminfo "*) echo "TOTAL PSS: 1" ;;
esac
exit 0
`;

const FAKE_DOTNET = `#!/usr/bin/env bash
echo "$*" >> "$FAKE_STATE/dotnet.log"
if [[ "$1" == "build" ]]; then echo "env OutputPath=\${OutputPath:-} IntermediateOutputPath=\${IntermediateOutputPath:-}" >> "$FAKE_STATE/dotnet.log"; fi
if [[ "$1" == "--version" ]]; then echo 11.0.100; exit 0; fi
if [[ "$1" == "build" ]]; then
  mkdir -p src/Kynex.Android/bin/Release-smoke/net11.0-android
  echo apk > src/Kynex.Android/bin/Release-smoke/net11.0-android/dev.danielkindl.kynex.smoke-Signed.apk
fi
exit 0
`;

const FAKE_AAPT2 = `#!/usr/bin/env bash
echo "package: name='dev.danielkindl.kynex.smoke' versionCode='1'"
`;

function fake(folder, name, text) {
  const path = join(folder, name);
  writeFileSync(path, text);
  chmodSync(path, 0o755);
}

// Copy the script into a new repository root with fake tools, and run it.
async function run(args, { lockAfter = 1000, lockOnMode = "", failMode = "" } = {}) {
  const root = mkdtempSync(join(tmpdir(), "perf-001-"));
  try {
    const state = join(root, "state");
    const bin = join(root, "bin");
    const sdk = join(root, "sdk");
    for (const folder of ["scripts", "src/Kynex.Android", "state", "bin", "sdk/build-tools/99.0.0"]) {
      mkdirSync(join(root, folder), { recursive: true });
    }
    copyFileSync(join(HERE, "perf-001.sh"), join(root, "scripts/perf-001.sh"));
    copyFileSync(join(HERE, "perf-001-summary.mjs"), join(root, "scripts/perf-001-summary.mjs"));
    writeFileSync(join(root, "Directory.Packages.props"), '<PackageVersion Include="Avalonia" Version="12.2.1" />\n');
    writeFileSync(join(state, "window.txt"), WINDOW_PADDING);
    fake(bin, "adb", FAKE_ADB);
    fake(bin, "dotnet", FAKE_DOTNET);
    fake(bin, "sleep", "#!/usr/bin/env bash\nexit 0\n");
    const clockEnv = join(bin, "fake-clock.sh");
    writeFileSync(clockEnv, 'sleep() { local d="${1%%.*}"; SECONDS=$((SECONDS + ${d:-0})); }\n');
    fake(join(sdk, "build-tools/99.0.0"), "aapt2", FAKE_AAPT2);
    spawnSync("git", ["init", "-q"], { cwd: root });
    spawnSync("git", ["-c", "user.email=t@example.invalid", "-c", "user.name=t", "commit", "-q", "--allow-empty", "-m", "t"], { cwd: root });
    const out = join(root, "out");
    let status = 0;
    let output = "";
    try {
      const result = await execFileAsync("bash", [join(root, "scripts/perf-001.sh"), "--serial", "FAKE", "--out", out, ...args], {
        cwd: root,
        encoding: "utf8",
        timeout: 30_000,
        maxBuffer: 10 * 1024 * 1024,
        env: {
          ...process.env,
          PATH: `${bin}:${process.env.PATH}`,
          ANDROID_HOME: sdk,
          BASH_ENV: clockEnv,
          FAKE_STATE: state,
          LOCK_AFTER: String(lockAfter),
          LOCK_ON_MODE: lockOnMode,
          FAIL_MODE: failMode,
        },
      });
      output = result.stdout + result.stderr;
    } catch (error) {
      status = typeof error.code === "number" ? error.code : null;
      output = `${error.stdout ?? ""}${error.stderr ?? ""}`;
    }
    const read = (path) => (existsSync(path) ? readFileSync(path, "utf8") : "");
    return {
      status,
      output,
      adb: read(join(state, "adb.log")),
      dotnet: read(join(state, "dotnet.log")),
      samples: read(join(out, "samples.tsv")),
      summary: read(join(out, "summary.tsv")),
    };
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
}

describe("perf-001.sh", { concurrency: true }, () => {
  test("a locked device stops the run before the build", async () => {
    const run1 = await run([], { lockAfter: 0 });
    assert.equal(run1.status, 2);
    assert.match(run1.output, /STOPPED: the device is locked/);
    assert.doesNotMatch(run1.dotnet, /^build/m);
    assert.doesNotMatch(run1.adb, / install /);
  });

  test("a device that locks during the cold starts stops the run and records no failure", async () => {
    // Three warm-up launches and four timed cold starts. The lock screen shows
    // at the fifth cold start, so the app does not draw.
    const run1 = await run([], { lockAfter: 8 });
    assert.equal(run1.status, 2);
    assert.match(run1.output, /STOPPED: the device is locked/);
    assert.doesNotMatch(run1.samples, /FAIL|ABORTED/);
    assert.equal(run1.samples.split("\n").filter((line) => line.startsWith("cold-start\t")).length, 4);
    assert.equal(run1.summary, "");
    assert.match(run1.adb, /uninstall dev\.danielkindl\.kynex\.smoke\s*$/);
  });

  test("the smoke build has its own output folders, so a later build of the app does not reuse its app ID", async () => {
    const run1 = await run(["--only", "setsave"]);
    assert.match(run1.dotnet, /^build .*-p:ApplicationId=dev\.danielkindl\.kynex\.smoke$/m);
    assert.match(run1.dotnet, /^env OutputPath=bin\/Release-smoke\/ IntermediateOutputPath=obj\/Release-smoke\/$/m);
  });

  test("an unlocked device runs each operation, and the reconnect is NOT RUN without --reconnect", async () => {
    const run1 = await run([]);
    assert.equal(run1.status, 3, run1.output);
    assert.match(run1.summary, /^reconnect\t0\t.*\tNOT RUN$/m);
    assert.match(run1.summary, /^cold-start\t30\t0\t.*\tPASS$/m);
    assert.match(run1.summary, /^setsave\t100\t0\t.*\tPASS$/m);
    assert.match(run1.summary, /^navigation\t100\t0\t.*\tPASS$/m);
  });

  test("--only cold-start times only the cold starts", async () => {
    const run1 = await run(["--only", "cold-start"]);
    assert.equal(run1.status, 3, run1.output);
    assert.match(run1.summary, /^cold-start\t30\t0\t.*\tPASS$/m);
    assert.match(run1.summary, /^setsave\t0\t.*\tNOT RUN$/m);
    assert.doesNotMatch(run1.adb, /--es perf (setsave|navigation)/);
  });

  test("an unknown --only value is a usage error", async () => {
    const run1 = await run(["--only", "reconnect-fast"]);
    assert.equal(run1.status, 2);
    assert.match(run1.output, /Usage:/);
    assert.equal(run1.dotnet, "");
  });

  test("a device that locks during a mode stops the run and keeps no trial of that mode", async () => {
    const run1 = await run(["--only", "setsave"], { lockOnMode: "setsave" });
    assert.equal(run1.status, 2, run1.output);
    assert.match(run1.output, /STOPPED: the device is locked/);
    assert.doesNotMatch(run1.samples, /^setsave\t/m);
    assert.equal(run1.summary, "");
  });

  test("--only setsave runs no cold start and no navigation", async () => {
    const run1 = await run(["--only", "setsave"]);
    assert.equal(run1.status, 3, run1.output);
    assert.match(run1.summary, /^setsave\t100\t0\t.*\tPASS$/m);
    assert.doesNotMatch(run1.adb, /am start -W/);
    assert.doesNotMatch(run1.adb, /--es perf navigation/);
  });

  test("--only with --reconnect does not ask for the sensor", async () => {
    const run1 = await run(["--only", "navigation", "--reconnect"]);
    assert.equal(run1.status, 3, run1.output);
    assert.doesNotMatch(run1.output, /== Reconnect/);
  });

  test("--only with no value or an empty value is a usage error", async () => {
    for (const args of [["--only"], ["--only", ""]]) {
      const run1 = await run(args);
      assert.equal(run1.status, 2, run1.output);
      assert.match(run1.output, /Usage:/);
      assert.equal(run1.dotnet, "");
    }
  });

  test("a device that locks during the warm-up stops the run and removes the smoke app", async () => {
    // The lock screen shows at the second warm-up launch, so the app does not draw.
    const run1 = await run([], { lockAfter: 2 });
    assert.equal(run1.status, 2, run1.output);
    assert.match(run1.output, /STOPPED: the device is locked/);
    assert.doesNotMatch(run1.samples, /^cold-start\t/m);
    assert.match(run1.adb, /uninstall dev\.danielkindl\.kynex\.smoke\s*$/);
  });

  test("a failed seed still removes the smoke app on exit", async () => {
    const run1 = await run([], { failMode: "seed" });
    assert.equal(run1.status, 2, run1.output);
    assert.match(run1.output, /FAIL seed/);
    assert.match(run1.adb, /uninstall dev\.danielkindl\.kynex\.smoke\s*$/);
  });
});
