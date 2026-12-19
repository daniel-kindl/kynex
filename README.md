# Kynex

Kynex is the workout logger that you barely notice using. It is a personal, local-first Android app for strength and cardio training. You record each set in a second or two and put the phone away. The data is the long-term asset: years later you can open the database with ordinary tools and answer questions that nobody planned for. Kynex has no account and no server. It goes online only to check GitHub for an update and to download it.

The [specification](docs/specifications/kynex.md) is the only current description of the product. The [changelog](CHANGELOG.md) lists what each release added.

- **Train, History, Settings.** Train starts a saved routine, a free workout or a repeat, and resumes an open workout. History shows each workout and corrects it. Settings has the rest timer, the heart rate sensor, the zones, backup and restore, Export database and Updates.
- **Logging first.** The set inputs start from the last time or from the routine. One tap on Complete set saves a set and starts the rest timer. Kynex says that a set is saved only after the database commit.
- **Timed sets.** On `main`, not yet released: an exercise measured in time counts down its target and, by default, saves the set at the target. Timer alerts mark the end of a timed set and a rest, also with the screen off. Settings, Training sets the get-ready time and the alerts.
- **Heart rate.** One preferred standard Bluetooth LE sensor records a heart rate ledger, also with the screen off. A missing sensor never stops logging.
- **You own the data.** Backup files can have a password. Settings, Data, Export database saves a plain SQLite copy of the whole history. The [database guide](docs/database.md) documents each table, and [docs/sql](docs/sql/) has tested example queries.
- **Reference device.** The Galaxy A14 5G (SM-A146P), Android 15 (API 35), which is also the minimum.

## Install

Kynex needs Android 15 (API 35) or later.

1. Download the `kynex-X.Y.Z.apk` asset of the [latest release](https://github.com/daniel-kindl/kynex/releases/latest).
2. Check that the APK is genuine. With the Android SDK build tools, run `apksigner verify --print-certs kynex-X.Y.Z.apk`. The certificate SHA-256 digest must equal the [pinned certificate](docs/release/release-workflow.md#pin-the-certificate).
3. Open the APK on the phone. Allow the browser or the file manager to install unknown apps when Android asks, and confirm the install.

Kynex then checks for a newer release by itself. See [Releases](#releases).

## First use

Kynex opens on Train. Tap Start free workout, or make a routine on Train first. When the first workout starts, Android asks to allow notifications. Without them, pause and resume the workout in the app. To record heart rate, open Settings, Heart rate sensor, tap Allow Bluetooth and allow it in the Android prompt. The [core journeys](docs/specifications/kynex.md#4-core-journeys) list each workflow with its taps.

## Limits

- Android 15 or later only. No watch app, no GPS and no other platform.
- English only.
- One heart rate sensor at a time.
- No account and no cloud sync. Backup and restore are manual.
- On the reference device with 1,000 workouts, the move to History and to a workout detail can take longer than the 150 ms target. See [issue 166](https://github.com/daniel-kindl/kynex/issues/166).

The [specification](docs/specifications/kynex.md#3-scope) lists what is removed, deferred and out of scope.

## Build and check

Install the .NET SDK specified in [global.json](global.json). Run these commands from the repository root:

```sh
dotnet restore Kynex.slnx --locked-mode
dotnet build Kynex.slnx --configuration Release --no-restore -warnaserror
dotnet test --solution Kynex.slnx --configuration Release --no-build --no-restore
dotnet format Kynex.slnx --verify-no-changes --no-restore --severity info
```

`Kynex.slnx` contains the portable core, the SQLite store, the workout UI, the release tool and their tests. It does not need the Android SDK.
The tests use xunit v3 on Microsoft.Testing.Platform. `global.json` selects this test runner for `dotnet test`.

- `src/Kynex.Core` has the workout session lifecycle, the exercise catalog, routines and their commands. It has no database or platform package.
- `src/Kynex.App` has the workout UI in AXAML: Train, History, Settings, the active workout, the summary and the detail. Its tests render each screen with Avalonia.Headless. Set `KYNEX_SAVE_CAPTURES=1` to save PNG captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`.
- `src/Kynex.Infrastructure` has the SQLite store. A command reports success only after a durable commit. Each schema step is a SQL file in `Storage/Schema`, and a failed step keeps the old data.
- [CONTEXT.md](CONTEXT.md) defines the domain terms. Use the Node.js version in [.node-version](.node-version) to run the repository checks.
Run `scripts/verify.sh` before you open a pull request. It runs the commands above and all repository checks that the [CI workflow](.github/workflows/verify.yml) runs. `scripts/verify.sh --repo` runs only the repository checks. [AGENTS.md](AGENTS.md#verification) lists the fast and focused checks.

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
The [evidence ledger](docs/evidence/ledger.md) traces each requirement of the specification to its tests, its evidence and its device result. The [release evidence](docs/evidence/release-evidence.md) gives the release audit and the PERF-001 benchmark. The other pages in [docs/evidence](docs/evidence/) are dated records of device checks, for example [Android host compatibility](docs/evidence/android-host-compatibility.md), [heart rate capture](docs/evidence/heart-rate-capture.md), [background recording](docs/evidence/background-recording.md) and [backup and restore](docs/evidence/backup-restore.md).

To run the PERF-001 benchmark on an Android 15 (API 35) or later ARM64 device, run `scripts/perf-001.sh`. It uses the smoke app ID and synthetic data only. To time each PERF-001 navigation step on the workstation, run `scripts/perf-001-headless.sh`. It splits each step into the store read, the activation and the layout, in the headless UI.

## Releases

A release is a signed APK on the public GitHub Releases of this repository. Kynex checks for a newer release at launch and in Settings, Updates. Update to X.Y.Z downloads the APK and checks that it is this app, at that version, with the same signing key. Then the Android installer asks you to confirm. Kynex never installs during a workout. The [release workflow](docs/release/release-workflow.md) document gives the owner setup, the release steps and the recovery of the APK signing key. `tools/Kynex.ReleaseTool` prepares the version and checks the signed APK. The [release workflow evidence](docs/evidence/release-workflow.md) gives its checks.

## Contribute

Open an issue for the change. Use a short-lived branch and open a pull request.
The pull request title must use the format `type(scope): description`. GitHub merges with squash merge only, and the title becomes the commit title.
The `Verify` CI check must pass before the merge.

Kynex uses [semantic versioning](https://semver.org/).
See the [changelog](CHANGELOG.md) for changes and the [security policy](SECURITY.md) for private vulnerability reporting.
