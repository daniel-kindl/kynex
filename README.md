# Kynex

[![CI](https://img.shields.io/github/actions/workflow/status/daniel-kindl/kynex/verify.yml?branch=main&label=CI)](https://github.com/daniel-kindl/kynex/actions/workflows/verify.yml)
[![Release](https://img.shields.io/github/v/release/daniel-kindl/kynex)](https://github.com/daniel-kindl/kynex/releases/latest)
[![Android 15+](https://img.shields.io/badge/Android-15%2B-3DDC84?logo=android&logoColor=white)](#install)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)](global.json)
[![Avalonia](https://img.shields.io/badge/UI-Avalonia-8B44AC)](https://avaloniaui.net/)
[![SQLite](https://img.shields.io/badge/data-SQLite-003B57?logo=sqlite&logoColor=white)](docs/database.md)

The workout logger that you barely notice using. Kynex is a local-first Android app for strength and cardio training. You log a set in a second or two and put the phone away. Years later, you can open the database with ordinary tools and answer questions that nobody planned for.

No account, no server, no telemetry. Kynex goes online only to check GitHub for an update and to download it.

See the [website](https://daniel-kindl.github.io/kynex/) for a quick look.

## Features

- **Fast logging.** Each set starts from the last time or the routine. One tap on Complete set saves it and starts the rest timer.
- **Routines and repeats.** Start a saved routine, a free workout or a repeat of an earlier workout.
- **Heart rate.** One standard Bluetooth LE sensor records with the screen off. A missing sensor never stops logging.
- **History.** Look at each workout and correct it later. A calendar shows the days with a workout.
- **Exercise progress.** Tap an exercise in a workout to see its estimated one-rep maximum, top weight and volume over time. The page also has the best weight for each rep count.
- **Cardio progress.** Tap a cardio activity in a workout to see its pace or time, distance and heart rate over time.
- **Sets per muscle.** See how many working sets each muscle got in a week.
- **Your data.** Backups with an optional password, and Export database saves a plain [SQLite file](docs/database.md) with [example queries](docs/sql/).
- **Timed sets and timer alerts.** A timed set counts down and saves itself at its target. A rest and a timed set end with a tone and a vibration by default, also with the screen off.

## Install

You need Android 15 (API 35) or later.

1. Download `kynex-X.Y.Z.apk` from the [latest release](https://github.com/daniel-kindl/kynex/releases/latest).
2. Optional: check that the APK is genuine with `apksigner verify --print-certs kynex-X.Y.Z.apk`. The certificate SHA-256 digest must equal the [pinned certificate](docs/release/release-workflow.md#pin-the-certificate).
3. Open the APK on the phone, allow the install of unknown apps when Android asks, and confirm.

Kynex then checks for updates by itself, at launch and in Settings, Updates. Before an install, it checks that the APK is this app, at that version, with the same signing key. Android then asks you to confirm. It never installs during a workout. See the [security policy](SECURITY.md#releases).

## First use

Kynex opens on Train. Tap Start free workout, or make a routine first. When the first workout starts, Android asks to allow notifications. Without them, you pause and resume the workout in the app only. For heart rate, open Settings, Heart rate sensor, tap Allow Bluetooth and allow it in the Android prompt.

The [core journeys](docs/specifications/kynex.md#4-core-journeys) list each workflow with its taps.

## Limits

- Android only. No watch app and no GPS.
- English only.
- One heart rate sensor at a time.
- No cloud sync. Backup and restore are manual.
- The reference phone is the Galaxy A14 5G (SM-A146P) on Android 15. With 1,000 workouts on it, the 95th percentile for a move between screens is about 145 ms, close to the 150 ms limit ([PERF-001](docs/evidence/perf-001-sm-a146p.md)).

## Docs

| Page | For |
| --- | --- |
| [Specification](docs/specifications/kynex.md) | What Kynex does and does not do |
| [Architecture](docs/architecture.md) | Projects, boundaries and the main flows |
| [Development](docs/development.md) | Build, test, the Android host and contributing |
| [Database guide](docs/database.md) | Each table, for your own queries |
| [Release workflow](docs/release/release-workflow.md) | How the owner builds and signs a release |
| [Changelog](CHANGELOG.md) | What changed in each release |
| [Security policy](SECURITY.md) | Private vulnerability reports, backups and updates |

## License

Kynex is licensed under the [Apache License 2.0](LICENSE). The icon paths are from Tabler Icons under the MIT License: see [Icons.LICENSE](src/Kynex.App/Theme/Icons.LICENSE).
