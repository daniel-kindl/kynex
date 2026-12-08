# Kynex

Kynex is a local-first Android workout logger for people who track strength and cardio training.
The [product specification](docs/specifications/kynex-v0.5.md) describes the planned app.
The current project builds a portable .NET library, a local SQLite store, the workout UI and an Android host. The host shows the workout flow, records heart rate from a standard Bluetooth sensor and runs device smoke checks. An Android app for users is not available yet.

## Build and check

Install the .NET SDK specified in [global.json](global.json). Run these commands from the repository root:

```sh
dotnet restore Kynex.slnx --locked-mode
dotnet build Kynex.slnx --configuration Release --no-restore -warnaserror
dotnet test --solution Kynex.slnx --configuration Release --no-build --no-restore
dotnet format Kynex.slnx --verify-no-changes --no-restore --severity info
```

`Kynex.slnx` contains the portable core, the SQLite store, the workout UI and their tests. It does not need the Android SDK.
The tests use xunit v3 on Microsoft.Testing.Platform. `global.json` selects this test runner for `dotnet test`.

- `src/Kynex.Core` has the workout session lifecycle, the exercise catalog, routines and their commands. It has no database or platform package.
- `src/Kynex.App` has the workout UI in AXAML: Home, Workouts, History, the active workout, the summary and the detail. Its tests render each screen with Avalonia.Headless and write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`.
- `src/Kynex.Infrastructure` has the SQLite store. A command reports success only after a durable commit. Each schema step is a SQL file in `Storage/Schema`, and a failed step keeps the old data.
- [CONTEXT.md](CONTEXT.md) defines the domain terms. Use the Node.js version in [.node-version](.node-version) to run the repository checks.
The [CI workflow](.github/workflows/verify.yml) lists the checks and their arguments.
The writing check reports the approved v0.5 specification's existing findings separately.
This allowance applies only to the approved text with the bootstrap's dash normalization.

## Mutation tests

Mutation tests measure how well the tests find defects. Stryker.NET changes the code of `Kynex.Core`, `Kynex.Infrastructure` and `Kynex.App`, one change at a time, and runs the tests on each change. A change that no test finds is a surviving mutant. The Android host is not in the mutation tests.

Run these commands from the repository root:

```sh
dotnet tool restore
dotnet stryker --output artifacts/mutation
```

`stryker-config.json` sets the solution and the test runner. The run takes about 2 minutes. It writes the report to `artifacts/mutation/reports/mutation-report.html`. Git ignores the report. Do not commit it. A low score does not fail the command, and it does not block a pull request. The [mutation test workflow](.github/workflows/mutation.yml) runs the same command in CI on demand and uploads the report as the `mutation-report` artifact. The [mutation testing evidence](docs/evidence/mutation-testing.md) gives the baseline score.

## Android host

The Android host is in `src/Kynex.Android`. It is not in `Kynex.slnx`, so CI can build the core without the Android SDK.
To build the host, install the .NET `android` workload, the Android SDK platform 37 and JDK 21.
Avalonia sends anonymous build telemetry by default. Set `AVALONIA_TELEMETRY_OPTOUT=1` in your shell to stop it. CI and the smoke script set it.

The host shows the workout app. It opens the store in the app files folder. Its clock counts the time in which the device sleeps.

Connect an Android device with USB debugging on. Then run the smoke checks:

```sh
scripts/android-smoke.sh
```

Answer the permission prompts on the device. Turn on a standard Bluetooth heart rate sensor first.
The script installs the app as `dev.danielkindl.kynex.smoke`, so it never touches a real Kynex install. It starts the harness with the intent extra `smoke`. Only a smoke build runs the harness. Without the extra, or with the real app ID, the app shows the workout flow. The script writes its evidence to `artifacts/android-smoke`. It exits with status 0 only when each check passes.
Use `--grant` to grant the permissions without prompts.
The [Android host compatibility evidence](docs/evidence/android-host-compatibility.md) gives the tested versions and results. The [workout UI evidence](docs/evidence/workout-ui.md) gives the UI and device checks. The [heart rate capture evidence](docs/evidence/heart-rate-capture.md) gives the sensor checks and the result for each named wearable. The [background recording evidence](docs/evidence/background-recording.md) gives the screen-off, notification and recovery checks. The [workout history evidence](docs/evidence/workout-history.md) gives the history, correction and delete checks. The [workout progress evidence](docs/evidence/workout-progress.md) gives the progress, heart rate zone and chart checks. The [brand asset evidence](docs/evidence/brand-assets.md) gives the logo, launcher and notification icon checks. The [update metadata evidence](docs/evidence/update-metadata.md) gives the update check tests and the GitHub contract check. The [weekday reminders evidence](docs/evidence/weekday-reminders.md) gives the schedule and reminder tests, the Android host checks and the device checks. The [offline workout evidence](docs/evidence/offline-workouts.md) gives the airplane mode, restart, large text and keyboard checks. The [Health Connect sync evidence](docs/evidence/health-connect-sync.md) gives the sync tests, the Android host checks and the device checks. The [routine entry paths evidence](docs/evidence/routine-entry-paths.md) gives the repeat, save as routine and routine editor checks. The [update download evidence](docs/evidence/update-download.md) gives the download tests, the update screen captures and the range check of the GitHub asset host. The [backup and restore evidence](docs/evidence/backup-restore.md) gives the file format, the encryption, the restore tests, the system backup rules and the device checks to run. The [update install evidence](docs/evidence/update-install.md) gives the install guard tests, the recovery copy tests, the captures and the device checks to run. The [evidence ledger](docs/evidence/ledger.md) traces each acceptance criterion to its tests, its evidence and its device result. The [release evidence](docs/evidence/release-evidence.md) gives the device matrix, the release audit and the PERF-001 benchmark.

To run the PERF-001 benchmark on an Android 16 or later ARM64 device, run `scripts/perf-001.sh`. It uses the smoke app ID and synthetic data only. To time each PERF-001 navigation step on the workstation, run `scripts/perf-001-headless.sh`. It splits each step into the store read, the activation and the layout, in the headless UI.

## Releases

Kynex finds updates in the public GitHub Releases of this repository. The [update metadata](docs/release/update-metadata.md) document gives the signed formats, the owner steps to publish and revoke a release, and how the app downloads an update. The [release workflow](docs/release/release-workflow.md) document gives the owner setup, the release steps and the recovery of the APK signing key. `tools/Kynex.ReleaseTool` checks a release with the same readers as the app. The [release workflow evidence](docs/evidence/release-workflow.md) gives its checks and the dry run.

## Contribute

Open an issue for the change. Use a short-lived branch and open a pull request.
The pull request title must use the format `type(scope): description`. GitHub merges with squash merge only, and the title becomes the commit title.
The `Verify` CI check must pass before the merge.

Kynex uses [semantic versioning](https://semver.org/).
See the [changelog](CHANGELOG.md) for changes and the [security policy](SECURITY.md) for private vulnerability reporting.
