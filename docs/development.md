# Development

How to build, test and change Kynex. The [architecture](architecture.md) explains the projects. [CONTEXT.md](../CONTEXT.md) defines the domain terms. [AGENTS.md](../AGENTS.md#verification) lists the fast and focused checks.

## Build and check

Install the .NET SDK in [global.json](../global.json) and the Node.js version in [.node-version](../.node-version). Run from the repository root:

```sh
scripts/verify.sh
```

It runs the same checks as the [CI workflow](../.github/workflows/verify.yml): a locked restore, a Release build with `-warnaserror`, all tests, `dotnet format` and the repository checks. Run it before you open a pull request. `scripts/verify.sh --repo` runs only the repository checks. Logs go to `artifacts/verify/`.

The .NET steps one by one:

```sh
dotnet restore Kynex.slnx --locked-mode
dotnet build Kynex.slnx --configuration Release --no-restore -warnaserror
dotnet test --solution Kynex.slnx --configuration Release --no-build --no-restore
dotnet format Kynex.slnx --verify-no-changes --no-restore --severity info
```

`Kynex.slnx` holds the portable projects, the release tool and their tests. It does not need the Android SDK. The tests use xunit v3 on Microsoft.Testing.Platform, which `global.json` selects. The UI tests render each screen with Avalonia.Headless. Set `KYNEX_SAVE_CAPTURES=1` to save PNG captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`.

The analyzers are strict: each enabled diagnostic is a build error. [AGENTS.md](../AGENTS.md#code-rules) gives the code rules.

## Android host

`src/Kynex.Android` is not in `Kynex.slnx`, so CI can build the portable code without the Android SDK. To build it, install the .NET `android` workload, the Android SDK platform 37 and JDK 21. `scripts/verify.sh --android` builds and checks it. The host opens the store in the app files folder. Its clock counts the time in which the device sleeps. Avalonia sends anonymous build telemetry by default. Set `AVALONIA_TELEMETRY_OPTOUT=1` to stop it. CI and the scripts set it.

### Smoke checks on a phone

Connect an Android phone with USB debugging on, turn on a standard Bluetooth heart rate sensor, and run:

```sh
scripts/android-smoke.sh
```

Answer the permission prompts on the phone, or use `--grant` to grant them without prompts. The script installs the app as `dev.danielkindl.kynex.smoke`, so it never touches a real Kynex install. Only a smoke build started with the intent extra `smoke` runs the harness. The script writes its evidence to `artifacts/android-smoke` and exits with 0 only when each check passes.

### PERF-001 benchmark

`scripts/perf-001.sh` runs the benchmark on an Android 15 or later ARM64 phone, with the smoke app ID and synthetic data only. `scripts/perf-001-headless.sh` times each navigation step on the workstation and splits it into the store read, the activation and the layout.

## Website

`website/` is the public page at `https://daniel-kindl.github.io/kynex/`, a static Astro site. It is separate from the app and from the `Verify` check. The [website design](../website/DESIGN.md) gives its look.

```sh
cd website
npm ci
npx playwright install chromium-headless-shell
npm run check
```

`npm run check` runs the type check, the lint, the format check, the build and the tests. The tests open the built page in Chromium, or in the browser that `CHROME` names. `npm run dev` serves the page while you change it.

The page describes the latest release. When a release changes a screen or a feature on it, update `website/src/assets/screens/` and the text after that release. The screens come from the headless captures of the app at 1440 pixels wide, with demo data.

The [website workflow](../.github/workflows/website.yml) checks each pull request that changes `website/`. A merge to `main` deploys it to GitHub Pages. To deploy `main` again, start the workflow by hand. To roll back, merge a revert. The repository setting Pages, Source must be GitHub Actions.

## Mutation tests

Stryker.NET changes the code of `Kynex.Core`, `Kynex.Infrastructure` and `Kynex.App` one change at a time and runs the tests. A change that no test finds is a surviving mutant. The Android host is not included.

```sh
dotnet tool restore
dotnet stryker --output artifacts/mutation
```

The run takes about 2 minutes and writes `artifacts/mutation/reports/mutation-report.html`. Git ignores the report. A low score fails nothing. The [mutation test workflow](../.github/workflows/mutation.yml) runs on demand in CI and uploads the report as the `mutation-report` artifact. The [mutation testing evidence](evidence/mutation-testing.md) gives the baseline score.

## Evidence

The [evidence ledger](evidence/ledger.md) traces each requirement of the specification to its tests and device results. The [release evidence](evidence/release-evidence.md) gives the release audit and PERF-001. The other pages in [docs/evidence](evidence/) are dated records of device checks. Examples: [Android host compatibility](evidence/android-host-compatibility.md), [heart rate capture](evidence/heart-rate-capture.md), [background recording](evidence/background-recording.md), [backup and restore](evidence/backup-restore.md) and the [release workflow](evidence/release-workflow.md).

## Releases

Only the owner releases. The [release workflow](release/release-workflow.md) gives the setup, the steps and the recovery of the signing key. `tools/Kynex.ReleaseTool` prepares the version and checks the signed APK. Kynex uses [semantic versioning](https://semver.org/).

## Contribute

1. Open an issue for the change.
2. Work on a short-lived branch and open a pull request.
3. Title the pull request `type(scope): description`. GitHub merges with squash merge only, so the title becomes the commit title.
4. The `Verify` CI check must pass before the merge.

Report a vulnerability privately, as the [security policy](../SECURITY.md) says.
