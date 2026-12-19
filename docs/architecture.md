# Architecture

Kynex is one Android app with no server. The code is split so that most of it builds and tests without Android. The [specification](specifications/kynex.md) gives the required behavior. The [development guide](development.md) gives the build and test commands.

## Projects

```mermaid
flowchart TD
    Android["Kynex.Android<br/>Android host"] --> App["Kynex.App<br/>UI in AXAML"]
    Android --> Infra["Kynex.Infrastructure<br/>SQLite store, GitHub feed"]
    Android --> Core["Kynex.Core<br/>domain and commands"]
    App --> Core
    Infra --> Core
    Tool["Kynex.ReleaseTool<br/>release checks"]
```

| Project | Holds | Depends on |
| --- | --- | --- |
| `src/Kynex.Core` | Workouts, sets, routines, the exercise catalog, rest and timed sets, heart rate capture, backup and restore planning, update checks. Interfaces for storage and the device. | Nothing: no database, UI or platform package |
| `src/Kynex.App` | The screens in AXAML with compiled bindings: Train, History, Settings, the active workout, the summary and the detail. | Core, Avalonia |
| `src/Kynex.Infrastructure` | `SqliteWorkoutStore`, the schema steps in `Storage/Schema`, backup files, the GitHub release feed. | Core, Microsoft.Data.Sqlite |
| `src/Kynex.Android` | The activity, the recording service, Bluetooth LE, notifications, timer alerts, the updater handoff. It wires the other projects together in `Platform/AppHost.cs`. | App, Core, Infrastructure, Avalonia.Android |
| `tools/Kynex.ReleaseTool` | Prepares the version and checks the signed APK for the [release workflow](release/release-workflow.md). | Nothing |

`Kynex.slnx` holds every project except `Kynex.Android`, so CI builds and tests the portable code without the Android SDK.

## Runtime

```mermaid
flowchart LR
    User((User)) --> UI["Kynex.App UI"]
    UI --> Commands["Core commands"]
    Service["Recording service<br/>foreground"] --> Commands
    Commands --> Store[("SQLite database<br/>app files folder")]
    Sensor["Bluetooth LE<br/>heart rate sensor"] --> Service
    Service --> Notification["Workout notification"]
    Store --> Export["Backup and<br/>Export database files"]
    Feed["GitHub Releases"] -. "update check and APK" .-> Updater["Updater"]
    UI --> Updater
    Updater --> Installer["Android installer"]
```

- The UI and the recording service use the same Core commands, so a workout behaves the same from the app and from the notification.
- The recording service keeps a workout, its timers and the heart rate going with the screen off.
- SQLite is the only authority. The [database guide](database.md) documents each table. A schema step that fails keeps the old data.
- The only network use is the update check and the APK download from GitHub. Android asks the user to confirm each install.

## Saving a set

Kynex says that a set is saved only after the database commit.

```mermaid
sequenceDiagram
    actor User
    participant UI as Kynex.App
    participant Core as WorkoutSessionCommands
    participant Store as SqliteWorkoutStore
    User->>UI: Complete set
    UI->>UI: "Saving set N"
    UI->>Core: RecordSetAsync
    Core->>Store: one transaction: the set and its rest
    Store-->>Core: committed
    Core-->>UI: result
    UI->>UI: show the set row and the rest timer
```

A set that does not commit is never shown as saved (R3 in the specification).
