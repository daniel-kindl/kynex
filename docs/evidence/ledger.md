# Evidence ledger

This ledger traces each requirement R1 to R24 of the [Kynex specification](../specifications/kynex.md) to its tests, its evidence pages and its device result. The repository check `node scripts/check-evidence-ledger.mjs` keeps the mapping true. CI runs it with its tests. The check cannot decide the results. The release owner reads them.

- Date: 2026-12-17.
- Tests: the full portable test run on commit `fe68a74` passed: 1,714 tests, of which 1,713 passed and 1 was skipped (an explicit benchmark). A pull request must pass the `Verify` check, which runs the tests again.
- Device: the SM-A146P on Android 15 (API 35) is the reference device. Its two runs are in [Device runs](#device-runs). A row says NONE where its acceptance criterion needs only tests. Each other device check is NOT RUN, because no run covers the current build.
- Journeys: the device checks of the journeys J1 to J10 in section 4 of the specification have not run on the current build. A PASS row means that its tests pass and its own acceptance criterion is met, not that a journey was timed on a device.
- The evidence pages are dated records of device runs on earlier builds, mostly on the Pixel 9a, under the earlier specification. They use the criterion numbers of that specification, such as AC-001. They are not device results for the current build. A page that records a removed feature was deleted or cut.
- Sections 8 to 10 of the specification (UI, privacy, constraints) have no row. `ReleaseAuditTests`, `TargetAudit` and `TokenContrastTests` check parts of them.

## Results

| Result | Meaning |
| --- | --- |
| PASS | The tests pass, and each device, manual or review check that the requirement needs passed. |
| PORTABLE PASS | The tests pass. A device, manual or review check is still open. |
| NOT RUN | The check that the requirement needs did not run. |
| FAIL | A check failed. |

The device column starts with PASS, PARTIAL, NOT RUN, FAIL or NONE. NONE means that the requirement needs no device check, for example a unit test (`UT`) or an integration test (`IT`) requirement.

A release needs PASS for each requirement. This ledger has 19 PASS, 5 PORTABLE PASS and 0 NOT RUN. The 5 PORTABLE PASS rows need a device check of the current build: R3, R13, R15, R16 and R24.

## Requirements

| R | Tests | Evidence | Device | Result |
| --- | --- | --- | --- | --- |
| R1 | `WorkoutSessionPersistenceTests`, `WorkoutSessionTests` | none | PASS SM-A146P, Android 15: the one open workout of the old build was carried over by the upgrade, and the app offered to recover it (build `6949642`) | PASS |
| R2 | `StoredSessionStateTests`, `WorkoutSessionPersistenceTests`, `WorkoutSessionTests`, `WorkoutDetailTests` | none | NONE (`UT`) | PASS |
| R3 | `StoredSetTests`, `WorkoutSessionPersistenceTests` | [offline workouts](offline-workouts.md) | PARTIAL: the sets of the old build survived the upgrade on the SM-A146P, Android 15 (build `6949642`). A process kill in a workout of the current build is NOT RUN | PORTABLE PASS |
| R4 | `DurationTests`, `RepetitionsTests`, `SetMeasurementTests`, `StoredMeasurementTests`, `WarmUpSetTests`, `WeightTests`, `HeartRateZonesViewTests` | none | NONE (`UT`) | PASS |
| R5 | `SetCarryForwardTests`, `ActiveCarryForwardTests`, `ActiveStrengthTests`, `LastTimeScreenTests`, `LastTimeTests`, `ActiveSetLogTests`, `ActiveSetLogViewTests`, `ActiveSetLogFocusViewTests` | none | PASS SM-A146P, Android 15: the starting values and Last time of an exercise came from the last workout (build `7c918aa`) | PASS |
| R6 | `MonotonicClockTests`, `RestDefaultTests`, `RestTimerTests`, `StoredRestTests`, `ActiveRestStripTests`, `TimerCueSchedulerTests`, `TimerAlertPlanTests`, `TimerPulseTests`, `ReleaseAuditTests` | [workout UI](workout-ui.md) | NONE (`UT`, `IT`) | PASS |
| R7 | `ActiveCardioTests`, `ActiveCardioActionTests`, `ActiveCardioValuesSafetyTests`, `ActiveCardioViewTests`, `ActiveCardioActionViewTests`, `CardioActivityTests`, `CardioEntryTests`, `StoredCardioTests` | [offline workouts](offline-workouts.md) | NONE (`IT`) | PASS |
| R8 | `HeartRateLedgerTests`, `StoredActivityEditTests`, `WorkoutSessionCommandsTests`, `WorkoutSessionEditTests`, `ActiveStrengthTests`, `ActiveSetLogTests`, `ActiveSetLogViewTests`, `ActiveSetLogFocusViewTests` | none | NONE (`IT`) | PASS |
| R9 | `WorkoutCorrectionRowTests`, `WorkoutCorrectionScreenTests`, `WorkoutCorrectionStoreTests`, `WorkoutCorrectionTests`, `WorkoutCorrectionViewTests`, `WorkoutTimeStoreTests` | [workout history](workout-history.md) | NONE (`IT`) | PASS |
| R10 | `RestoreMergeTests`, `RestoreReplaceTests`, `WorkoutDeletionScreenTests`, `WorkoutDeletionStoreTests` | [workout history](workout-history.md) | NONE (`IT`) | PASS |
| R11 | `BuiltInExercisesTests`, `DatabaseTests`, `ExerciseQueryTests`, `StoredExerciseTests`, `ExerciseNameTests`, `ExerciseNameResourceTests`, `StringAuditTests`, `ExerciseHistoryTests`, `ExerciseSetQueryTests`, `ExerciseScreenTests`, `ExerciseViewTests`, `MuscleWeekTests`, `SetCountQueryTests`, `MuscleNameResourceTests`, `MuscleSetsScreenTests`, `MuscleSetsViewTests`, `CardioHistoryTests`, `CardioQueryTests`, `CardioScreenTests`, `CardioViewTests`, `ChartTimeScaleTests`, `HistoryCalendarTests`, `HistoryCalendarViewTests` | none | NONE (`UT`, `IT`) | PASS |
| R12 | `RoutineDeletionTests`, `RoutineEditorTests`, `RoutineStartTests`, `RoutineTests`, `SaveAsRoutineTests`, `StoredRoutineTests`, `RoutineEditorCardioTests`, `RoutineListTests`, `RoutineViewTests` | [routine entry paths](routine-entry-paths.md) | NONE (`IT`) | PASS |
| R13 | `HeartRateCaptureStoreTests`, `HeartRateCaptureTests`, `HeartRateMeasurementTests`, `HeartRateSensorTests`, `ReleaseAuditTests`, `HeartRateScreenTests` | [heart rate capture](heart-rate-capture.md) | NOT RUN: a workout that connects and reconnects within 5 s on the current build | PORTABLE PASS |
| R14 | `HeartRateCaptureStoreTests`, `HeartRateEntryTests`, `HeartRateInterruptionTests`, `HeartRateLedgerTests`, `RecoveryScreenTests`, `RecoveryViewTests`, `HeartRateWindowTests` | [heart rate capture](heart-rate-capture.md) | NONE (`IT`) | PASS |
| R15 | `HeartRateCaptureTests`, `HeartRatePanelTests`, `HeartRateScreenTests`, `WorkoutHeartRateTests`, `HeartRateViewTests`, `HeartRateZonesViewTests`, `HeartRateMetricsTests`, `LiveHeartRateTests`, `HeartRateChartTests`, `HeartRateVisualsViewTests`, `ActiveZoneStripTests` | [offline workouts](offline-workouts.md), [heart rate capture](heart-rate-capture.md) | NOT RUN: a workout with the Bluetooth permission denied on the current build | PORTABLE PASS |
| R16 | `NotificationManifestTests`, `WorkoutRecordingTests`, `ReleaseAuditTests`, `SessionChangedTests`, `TimerPulseTests` | [background recording](background-recording.md) | PARTIAL: a 15 s timed set with the screen off ran on the SM-A146P (build `d9d0d14` plus the fix commit after it, see Device runs). A 30-minute screen-off workout with a sensor is NOT RUN | PORTABLE PASS |
| R17 | `BackupEncryptionTests`, `BackupRoundTripTests`, `BackupValidationTests`, `BackupWorkoutRoundTripTests`, `RestoreAtomicityTests`, `RestoreMergeTests`, `RestoreReplaceTests`, `RestoreStagingTests`, `ScheduleEraBackupTests`, `BackupExportScreenTests`, `RestoreFailureScreenTests`, `RestoreScreenTests`, `BackupViewTests`, `RestoreHeartRateSummaryTests` | [backup and restore](backup-restore.md) | NONE (`IT`) | PASS |
| R18 | `DatabaseExportScreenTests`, `DatabaseExportTests`, `DatabaseTests` | none | PASS SM-A146P, Android 15: the exported file passed `integrity_check` and had schema 25 (build `7c918aa`) | PASS |
| R19 | `AnalysisTests` | none | PASS SM-A146P, Android 15: the example queries ran on the exported file (build `7c918aa`) | PASS |
| R20 | `UpdateOfferTests`, `UpdaterTests`, `GitHubReleaseFeedTests`, `UpdateScreenTests`, `UpdateViewTests`, `WorkoutAppReadyTests`, `ReleaseAuditTests` | [in-app updater](in-app-updater.md) | PASS SM-A146P, Android 15: the launch check found the GitHub release 0.2.0 and showed the dot (build `9c6becf`) | PASS |
| R21 | `GitHubApkDownloadTests`, `ReleaseAuditTests` | [in-app updater](in-app-updater.md) | PASS SM-A146P, Android 15: the release APK downloaded with progress, through the GitHub redirect, and passed the size and digest checks (build `414fcdc`) | PASS |
| R22 | `ApkCheckTests`, `UpdaterTests`, `UpdateScreenTests`, `UpdateViewTests`, `ReleaseAuditTests` | [in-app updater](in-app-updater.md) | PASS SM-A146P, Android 15: a wrong package was refused, and the installer handoff, its cancel and the update ran with a local source (build `9c6becf`) | PASS |
| R23 | `GitHubReleaseFeedTests`, `GitHubApkDownloadTests`, `ReleaseAuditTests` | none | NONE (`UT`) | PASS |
| R24 | `TimedSetTimerTests`, `TimerCueSchedulerTests`, `TimerAlertPlanTests`, `TimerPulseTests`, `ReleaseAuditTests`, `TimedSetStoreTests`, `TimedSetMigrationTests`, `TimerAlertStoreTests`, `SettingsTimerAlertTests`, `ActiveTimedSetTests`, `ActiveTimedSetScreenTests`, `ActiveTimedSetViewTests`, `RoutineEditorTimerViewTests` | none | PARTIAL: a 15 s timed set with the screen off, its cues, its save and its Stop in the notification ran on the SM-A146P (build `d9d0d14` plus the fix commit after it, see Device runs). A pause and a killed process are NOT RUN | PORTABLE PASS |

## Device runs

Each build is a commit of a branch that is not on `main`. A page records a run when the row links one. Otherwise the facts are here.

| Build | Branch | On `main` | Date | Device | Evidence |
| --- | --- | --- | --- | --- | --- |
| `6949642` | `refactor/simplify-kynex` | no | 2026-12-17 | SM-A146P, Android 15 | An upgrade from the old `main` build with data. The migrations ran, the sets stayed, and the open workout was offered for recovery. |
| `7c918aa` | `refactor/simplify-kynex` | no | 2026-12-17 | SM-A146P, Android 15 | The tabs Train, History and Settings, the last-time starting values and Export database. The exported file passed `integrity_check` and had schema 25, and the example SQL ran on it. |
| `9c6becf` | `feat/in-app-updater` | no | 2026-12-18 | SM-A146P, Android 15 | The in-app updater: a check and a download against the real GitHub release, and the installer handoff with a local source. See [in-app updater](in-app-updater.md). |
| `414fcdc` | `feat/in-app-updater` | no | 2026-12-18 | SM-A146P, Android 15 | The download with the redirects followed by hand, against the real GitHub release. See [in-app updater](in-app-updater.md). |
| `d9d0d14` plus the fix commit after it | `feat/timer-alerts` | no | 2026-12-19 | SM-A146P, Android 15 | Smoke build `dev.danielkindl.kynex.smoke`. `timer.notification` and `timer.cues` PASS. A 15 s timed set with the screen off (wakefulness Dozing, on USB power): the cues lead3, lead2, lead1, count3, count2, count1 and finished came within 90 ms of their time, the set saved, and the rest started. The notification showed the countdown with Stop set. Tapping Stop set saved the real time with no end alert. The `ble.*` checks need a heart rate sensor and Bluetooth, which were off. With the Bluetooth permissions revoked (`pm revoke`), the service started with the type specialUse (`types=0x40000000`), a 15 s timed set with the screen off (Dozing) gave count3, count2, count1 and finished on time on the main thread, and the set saved. |
