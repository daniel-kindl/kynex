# Evidence ledger

This ledger traces each acceptance criterion of the Kynex v0.6 specification in issue #5. Each row gives the requirement, the tests, the evidence pages and the device result. The specification asks for this mapping for all 66 criteria. The repository check `node scripts/check-evidence-ledger.mjs` keeps the mapping true. CI runs it with its tests.

- Date: 2026-12-07.
- Version: the commit that changes this page. The tests ran on that commit.
- Devices: the Pixel 9a on Android 17 (API 37) and the SM-A146P on Android 15 (API 35). No Android 16 (API 36) device was available. The [release evidence](release-evidence.md) gives the device matrix.
- Device builds: each PASS or PARTIAL device result names the build that ran it. See [Device runs](#device-runs). No device result comes from the commit of this page, so a release needs a new device run on the release commit.

## Results

| Result | Meaning |
| --- | --- |
| PASS | The tests pass, and each device, manual or review check that the criterion needs passed. |
| PORTABLE PASS | The tests pass. A device, manual or review check is still open. |
| NOT RUN | The check that the criterion needs did not run. |
| FAIL | A check failed. |

The device column starts with PASS, PARTIAL, NOT RUN, FAIL or NONE. NONE means that the criterion needs no device check, for example a unit test (`UT`) or an integration test (`IT`) criterion.

A release needs PASS for each criterion. This ledger has 38 PASS, 26 PORTABLE PASS and 2 NOT RUN, so the release is blocked. The [release evidence](release-evidence.md) lists the open checks.

## Criteria

| AC | R | Tests | Evidence | Device | Result |
| --- | --- | --- | --- | --- | --- |
| AC-001 | R-001 | `ActiveCardioTests`, `ActiveStrengthTests`, `StoredCardioTests`, `WorkoutSessionPersistenceTests` | [offline workouts](offline-workouts.md) | PASS Pixel 9a, Android 17 (build `89d0be2`, `8c69cee`) | PASS |
| AC-002 | R-002 | `StoredSessionStateTests`, `WorkoutSessionTests` | none | NONE (`UT`) | PASS |
| AC-003 | R-003 | `WorkoutSessionPersistenceTests`, `WorkoutSessionTests` | [offline workouts](offline-workouts.md) | PASS Pixel 9a, Android 17: an acknowledged set survives a process end (build `89d0be2`, `8c69cee`) | PASS |
| AC-004 | R-004 | `DurationTests`, `RepetitionsTests`, `SetMeasurementTests`, `StoredMeasurementTests`, `WeightTests` | none | NONE (`UT`, `UI`) | PASS |
| AC-005 | R-005 | `BuiltInExercisesTests`, `ExercisePickerTests`, `ExerciseQueryTests`, `StoredExerciseTests` | [offline workouts](offline-workouts.md) | NONE (`IT`, `UI`) | PASS |
| AC-006 | R-006 | `RepeatAndSaveTests`, `RepeatAndSaveViewTests`, `RoutineEditorTests`, `RoutineEditorViewTests`, `RoutineListTests`, `RoutineViewTests` | [offline workouts](offline-workouts.md), [routine entry paths](routine-entry-paths.md) | PASS Pixel 9a, Android 17, in the second pass (build `8c69cee`) | PASS |
| AC-007 | R-007 | `ActiveCardioTests`, `ActiveStrengthTests`, `HeartRateLedgerTests`, `RoutineEditorTests`, `RoutineViewTests`, `WorkoutDetailTests` | [workout UI](workout-ui.md) | PASS SM-A146P (build `53048ce`) | PASS |
| AC-008 | R-008 | `HeartRateZonesViewTests`, `ProgressScreenTests`, `StrengthMetricsTests`, `WarmUpSetTests`, `WorkoutProgressStoreTests` | [workout progress](workout-progress.md) | PASS: Progress on the Pixel 9a, Android 17 (build `8c69cee`). The warm-up toggle on the SM-A146P, Android 15 (build `0fdf583`) | PASS |
| AC-009 | R-009 | `MonotonicClockTests`, `RestDefaultTests`, `RestTimerTests`, `StoredRestTests` | [workout UI](workout-ui.md) | PARTIAL SM-A146P: the rest with the screen locked PASS, device sleep NOT RUN (build `53048ce`) | PORTABLE PASS |
| AC-010 | R-010 | `CardioActivityTests`, `CardioEntryTests`, `StoredCardioTests` | [offline workouts](offline-workouts.md) | PASS Pixel 9a, Android 17: cardio with the Bluetooth permission denied (build `89d0be2`, `8c69cee`) | PASS |
| AC-011 | R-011 | `WorkoutCorrectionRowTests`, `WorkoutCorrectionScreenTests`, `WorkoutCorrectionStoreTests`, `WorkoutCorrectionTests`, `WorkoutCorrectionViewTests`, `WorkoutDetailTests` | [workout history](workout-history.md) | PASS Pixel 9a, Android 17 (build `89d0be2`) | PASS |
| AC-012 | R-012 | `HeartRateWindowTests`, `WorkoutTimeStoreTests` | [workout history](workout-history.md) | PASS Pixel 9a, Android 17: the heart rate ledger stays the same (build `89d0be2`) | PASS |
| AC-013 | R-013 | `RoutineListTests`, `WorkoutCorrectionScreenTests`, `WorkoutDeletionScreenTests`, `WorkoutDeletionStoreTests` | [workout history](workout-history.md), [routine entry paths](routine-entry-paths.md) | PASS Pixel 9a, Android 17 (build `89d0be2`) | PASS |
| AC-014 | R-014 | `HeartRateCaptureStoreTests`, `HeartRateCaptureTests`, `HeartRateScreenTests` | [heart rate capture](heart-rate-capture.md) | PARTIAL: PASS Pixel 9a, Android 17 PASS, Android 16 NOT RUN (build #51) | PORTABLE PASS |
| AC-015 | R-015 | `HeartRateCaptureTests`, `HeartRateLedgerTests`, `HeartRateScreenTests` | [heart rate capture](heart-rate-capture.md) | PARTIAL: the preferred sensor after a restart PASS, the manual override and Android 16 NOT RUN (build #51) | PORTABLE PASS |
| AC-016 | R-016 | `HeartRateCaptureStoreTests`, `HeartRateLedgerTests` | [heart rate capture](heart-rate-capture.md) | PASS Pixel 9a, Android 17 (build #51) | PASS |
| AC-017 | R-017 | `HeartRateCaptureTests`, `HeartRatePanelTests`, `HeartRateViewTests` | [heart rate capture](heart-rate-capture.md) | PASS Pixel 9a, Android 17: Bluetooth off, a stale value and a reconnect (build #51) | PASS |
| AC-018 | R-018 | `WorkoutRecordingTests` | [background recording](background-recording.md) | PASS by owner decision: the recorder side of a 60-minute run PASS. The transmitter side and Android 16 are NOT RUN, and the owner accepted that on 2026-12-09 (build #52) | PASS |
| AC-019 | R-019 | `RecoveryScreenTests`, `SessionChangedTests`, `WorkoutRecordingTests` | [background recording](background-recording.md) | PASS Pixel 9a, Android 17 (build `37f499b`, `94e8efe`, `89d0be2`) | PASS |
| AC-020 | R-020 | `HeartRateInterruptionTests`, `RecoveryScreenTests`, `RecoveryViewTests`, `WorkoutRecordingTests` | [background recording](background-recording.md) | PASS Pixel 9a, Android 17 (build `37f499b`, `94e8efe`, `89d0be2`) | PASS |
| AC-021 | R-021 | `HeartRateMetricsTests`, `HeartRateZonesViewTests`, `ProgressScreenTests`, `WorkoutHeartRateTests`, `ZoneRecalculationStoreTests`, `ZoneSettingsTests`, `ZoneSnapshotStoreTests` | [workout progress](workout-progress.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-022 | R-022 | `ReminderDecisionTests`, `ScheduleCommandsTests`, `ScheduleScreenTests`, `ScheduleViewTests`, `WeeklyScheduleTests` | [weekday reminders](weekday-reminders.md) | NONE (`IT`, `UI`) | PASS |
| AC-023 | R-023 | `ReminderCoordinatorTests`, `ReminderDecisionTests`, `ReminderManifestTests`, `ReminderPlannerTests`, `ScheduleChangeArmingTests`, `ScheduleCommandsTests`, `ScheduleScreenTests`, `WeeklyScheduleTests`, `WorkoutAppReminderTests` | [weekday reminders](weekday-reminders.md) | PASS: five device checks on the Pixel 9a, Android 17 (build `89d0be2`). A done occurrence, a reboot, a time zone change and a clock change on the SM-A146P, Android 15 (build `0fdf583`) | PASS |
| AC-024 | R-024 | `HistoryScreenTests`, `HistoryViewTests`, `WorkoutCalendarTests`, `WorkoutCorrectionZoneTests`, `WorkoutSummaryStoreTests`, `WorkoutSummaryTests`, `WorkoutTimeStoreTests`, `WorkoutZoneTests` | [workout history](workout-history.md) | PASS Pixel 9a, Android 17 (build `89d0be2`, `68f93b3`) | PASS |
| AC-025 | R-025 | `ProgressScreenTests`, `ProgressViewTests`, `StrengthMetricsTests`, `WorkoutProgressStoreTests` | [workout progress](workout-progress.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-026 | R-026 | `HeartRateMetricsTests`, `HeartRateZonesScreenTests` | [workout progress](workout-progress.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-027 | R-027 | `ActiveWorkoutViewTests`, `HealthConnectViewTests`, `HeartRateViewTests`, `HistoryViewTests`, `RecoveryViewTests`, `RepeatAndSaveViewTests`, `RoutineViewTests`, `ScheduleViewTests`, `SharedControlTests`, `StoreErrorViewTests`, `TargetAudit`, `UpdateViewTests`, `WorkoutCorrectionViewTests` | [workout UI](workout-ui.md), [offline workouts](offline-workouts.md) | PASS SM-A146P and Pixel 9a: 320 dp, landscape, font scale 2.0 (build `53048ce`, `89d0be2`, `8c69cee`) | PASS |
| AC-028 | R-028 | `CardioActivityTests`, `ReleaseAuditTests`, `StoredCardioTests` | [offline workouts](offline-workouts.md) | PASS Pixel 9a, Android 17: airplane mode and permissions denied (build `89d0be2`, `8c69cee`) | PASS |
| AC-029 | R-029 | `MigrationSnapshotTests`, `StoreConnectionTests`, `StoredSetTests`, `StoreMigrationTests`, `WorkoutSessionPersistenceTests` | none | NONE (`IT`) | PASS |
| AC-030 | R-030 | `HealthExportTests`, `HealthRecordMappingTests`, `HealthSyncRetryTests`, `HealthSyncStoreTests` | [Health Connect sync](health-connect-sync.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-031 | R-031 | `HealthExportTests`, `HealthRecordMappingTests`, `HealthSyncCommandTests` | [Health Connect sync](health-connect-sync.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-032 | R-032 | `HealthConnectManifestTests`, `HealthImportStoreTests`, `HealthImportTests` | [Health Connect sync](health-connect-sync.md) | PASS: sessions of other apps on the Pixel 9a, Android 17 (build `8c69cee`). A new write and a delete by another app on the SM-A146P, Android 15 (build `0fdf583`) | PASS |
| AC-033 | R-033 | `HealthConnectScreenTests`, `HealthConnectViewTests`, `HealthSyncRetryTests`, `HealthSyncStoreTests` | [Health Connect sync](health-connect-sync.md) | PASS Pixel 9a, Android 17 (build `8c69cee`) | PASS |
| AC-034 | R-034 | `BackupEncryptionTests`, `BackupRoundTripTests`, `BackupValidationTests`, `BackupViewTests`, `BackupWorkoutRoundTripTests`, `RestoreAtomicityTests`, `RestoreFailureScreenTests`, `RestoreHeartRateSummaryTests`, `RestoreLibraryPlanTests`, `RestoreMergeTests`, `RestorePlannerTests`, `RestoreReplaceTests`, `RestoreScreenTests`, `RestoreStagingTests` | [backup and restore](backup-restore.md) | PASS Pixel 9a, Android 17 (build `68f93b3`). Health Connect after a restore PASS SM-A146P, Android 15 (build `0fdf583`) | PASS |
| AC-035 | R-035 | `BackupRulesTests`, `BackupViewTests`, `StoreInstallationTests` | [backup and restore](backup-restore.md) | PASS Pixel 9a, Android 17, local backup transport (build `68f93b3`). Health Connect after a system restore PASS SM-A146P, Android 15 (build `0fdf583`) | PASS |
| AC-036 | R-036 | `BackupLogPrivacyTests`, `BackupLogTests`, `HealthSyncLogTests`, `HeartRateCaptureLogTests`, `RecordingLogTests`, `ReleaseAuditTests`, `ReminderLogTests`, `UpdateCheckLogTests`, `UpdateDownloadLogTests` | [release evidence](release-evidence.md) | NOT RUN: the logcat and the merged manifest of a release build on Android 16 | PORTABLE PASS |
| AC-037 | R-037 | `PortableDependencyTests` | [Android host](android-host-compatibility.md) | PASS Pixel 9a, Android 17: 18 of 18 host checks (build `f47905e`) | PASS |
| AC-038 | R-038 | `PortableDependencyTests` | [Android host](android-host-compatibility.md), [release evidence](release-evidence.md) | NONE (`IT`, `SEC`) | PASS |
| AC-039 | R-039 | `HeartRateCaptureTests`, `HeartRateSummaryStoreTests`, `LongHistoryViewTests`, `LongProgressFocusTests`, `NavigationBenchmarkTests`, `NavigationStageMeasurement`, `PerfWorkloadTests`, `ProgressExerciseChoiceTests`, `ProgressExerciseChoiceViewTests`, `ProgressReadStoreTests`, `ProgressReadTests`, `SetSaveBenchmarkTests`, `TrialSummaryTests`, `WorkoutAppReadyTests`, `WorkoutSummaryStoreTests` | [release evidence](release-evidence.md), [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md) | FAIL on the Pixel 9a, Android 17 (build `6db2898`, `5fae9db`, `c187217`, `5378db9`): History passes but for a few slow trials, Progress is too slow. Build `a505d33`: the navigation p95 passes, but the first open of Progress after the launch is above 150 ms. NOT RUN on Android 16 | NOT RUN |
| AC-040 | R-040 | `ExerciseNameResourceTests`, `ExerciseNameTests`, `StringAuditTests` | [offline workouts](offline-workouts.md), [workout history](workout-history.md), [workout UI](workout-ui.md) | PARTIAL: PASS Pixel 9a, Android 17 PASS, a name in another language NOT RUN (build `89d0be2`, `8c69cee`) | PORTABLE PASS |
| AC-041 | R-041 | `BackupCommandsTests`, `BackupEncryptionTests`, `BackupExportScreenTests`, `BackupViewTests`, `RestoreStagingTests` | [backup and restore](backup-restore.md) | PASS Pixel 9a, Android 17 (build `68f93b3`) | PASS |
| AC-042 | R-042 | `GitHubAssetTests`, `GitHubFailureTests`, `GitHubReleaseListTests`, `ReleaseCatalogTests` | [update metadata](update-metadata.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-043 | R-043 | `FileUpdateDownloadStoreTests`, `UpdateInstallTests` | [update install](update-install.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-044 | R-044 | `GitHubFailureTests`, `SqliteUpdateStateStoreTests`, `UpdateCheckEndToEndTests`, `UpdateCheckerTests` | [update metadata](update-metadata.md), [update download](update-download.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-045 | R-045 | `UpdateCenterBannerTests`, `UpdateCenterTests`, `UpdateDownloadEndToEndTests`, `UpdateScreenTests`, `UpdateViewTests` | [update download](update-download.md) | NOT RUN: the notification on a device | PORTABLE PASS |
| AC-046 | R-046 | `UpdateCenterRecoveryTests`, `UpdateDownloadEndToEndTests`, `UpdateDownloaderCleanupTests`, `UpdateDownloaderRecoveryTests`, `UpdateDownloaderTests`, `UpdateScreenTests` | [update download](update-download.md) | NOT RUN: the download job on Android 16 | PORTABLE PASS |
| AC-047 | R-047 | `CanonicalJsonTests`, `Ed25519MetadataVerifierTests`, `ReleaseCatalogTests`, `RevocationLedgerTests`, `RevocationTrackerTests`, `UpdateCheckerTests`, `UpdateManifestTests`, `UpdateTrustTests` | [update metadata](update-metadata.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-048 | R-048 | `UpdateInstallTests` | [update install](update-install.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-049 | R-049 | `UpdateInstallTests` | [update install](update-install.md) | NOT RUN: UPD-F06 on Android 16 | PORTABLE PASS |
| AC-050 | R-050 | `MigrationSnapshotTests`, `StoreErrorViewTests`, `StoreRecoveryTests` | [update install](update-install.md) | NOT RUN: an update from an older APK on Android 16 | PORTABLE PASS |
| AC-051 | R-051 | `ApkToolOutputTests`, `ReleaseCheckTests`, `ReleaseManifestTests` | [release workflow](release-workflow.md) | NOT RUN: a run of the release workflow on GitHub | PORTABLE PASS |
| AC-052 | R-052 | `ApkToolOutputTests`, `ReleaseManifestTests`, `ReleaseTrustTests` | [release workflow](release-workflow.md) | NOT RUN: the GitHub run and the yearly key recovery check | PORTABLE PASS |
| AC-053 | R-053 | `RevocationTrackerTests`, `UpdateCheckEndToEndTests`, `UpdateCheckerTests`, `UpdateDownloaderCleanupTests` | [update metadata](update-metadata.md) | NOT RUN: no production key is pinned | PORTABLE PASS |
| AC-054 | R-054 | `FileUpdateDownloadStoreTests`, `GitHubApkSourceTests`, `UpdateDownloaderCleanupTests`, `UpdateDownloaderRecoveryTests`, `UpdateDownloadLogTests` | [update download](update-download.md) | NOT RUN: the download job on Android 16 | PORTABLE PASS |
| AC-055 | R-055 | `TokenAuditTests`, `TokenContrastTests` | [workout UI](workout-ui.md) | NOT RUN: the owner review of the rendered tokens | PORTABLE PASS |
| AC-056 | R-056 | `ActiveStrengthTests`, `ActiveWorkoutViewTests`, `KeyboardSpaceTests`, `ScheduleViewTests`, `SharedControlTests`, `TargetAudit` | [workout UI](workout-ui.md), [routine entry paths](routine-entry-paths.md), [workout history](workout-history.md) | PASS SM-A146P: Complete set stays above the keyboard (build `53048ce`) | PASS |
| AC-057 | R-057 | `ActiveCardioTests`, `ActiveStrengthTests`, `ActiveWorkoutViewTests` | [workout UI](workout-ui.md) | NOT RUN: no device check is recorded | PORTABLE PASS |
| AC-058 | R-058 | `ListQueryTests`, `NavigatorTests`, `RoutineListTests`, `RoutineViewTests`, `ShellViewTests`, `TopLevelScreenTests`, `WorkoutDetailTests` | [workout UI](workout-ui.md), [routine entry paths](routine-entry-paths.md) | PASS SM-A146P: Android back (build `53048ce`) | PASS |
| AC-059 | R-059 | `HealthConnectScreenTests`, `HealthConnectViewTests`, `UpdateViewTests` | [Health Connect sync](health-connect-sync.md), [update download](update-download.md), [update install](update-install.md), [workout history](workout-history.md) | PARTIAL: the Home status PASS on the Pixel 9a, the update states and TalkBack NOT RUN (build `8c69cee`) | PORTABLE PASS |
| AC-060 | R-060 | `FocusOrderTests`, `HealthConnectViewTests`, `HeartRateViewTests`, `HistoryViewTests`, `LongHistoryFocusTests`, `LongHistoryViewTests`, `LongProgressFocusTests`, `ProgressChoiceTests`, `ProgressExerciseChoiceViewTests`, `RecoveryViewTests`, `RepeatAndSaveViewTests`, `RoutineEditorViewTests`, `RoutineViewTests`, `ScheduleViewTests`, `StoreErrorViewTests`, `TargetAudit`, `TextScaleTests`, `TokenContrastTests`, `UiTree`, `UpdateViewTests`, `WorkoutCorrectionViewTests` | [workout UI](workout-ui.md), [offline workouts](offline-workouts.md), [routine entry paths](routine-entry-paths.md), [workout history](workout-history.md), [weekday reminders](weekday-reminders.md), [Health Connect sync](health-connect-sync.md), [update download](update-download.md), [update install](update-install.md) | PARTIAL: font scale 2.0 and the accessibility tree PASS, TalkBack NOT RUN (build `53048ce`, `89d0be2`, `8c69cee`) | PORTABLE PASS |
| AC-061 | R-061 | `SharedControlTests`, `TargetAudit` | [workout UI](workout-ui.md), [workout history](workout-history.md) | NOT RUN: the icon review on a device | PORTABLE PASS |
| AC-062 | R-062 | `RoutineEditorViewTests`, `TopLevelScreenTests` | [routine entry paths](routine-entry-paths.md) | NOT RUN: no device check is recorded | PORTABLE PASS |
| AC-063 | R-063 | `ActiveStrengthTests`, `ActiveWorkoutViewTests`, `RepeatAndSaveViewTests`, `RoutineListTests`, `RoutineViewTests` | [workout UI](workout-ui.md), [routine entry paths](routine-entry-paths.md), [workout history](workout-history.md) | NOT RUN: no device check is recorded | PORTABLE PASS |
| AC-064 | R-064 | `ProgressFullViewTests`, `ProgressScreenTests`, `ProgressViewTests` | [workout progress](workout-progress.md) | PASS by owner decision: the charts PASS on the Pixel 9a (build `8c69cee`). TalkBack spoke the period buttons on the SM-A146P (build `0fdf583`). The chart speech is NOT RUN, and the owner decided on 2026-12-09 not to run TalkBack device checks | PASS |
| AC-065 | R-065 | `LauncherIconTests`, `LogoTests`, `NotificationIconTests` | [brand assets](brand-assets.md) | PARTIAL: the launcher and notification icons PASS, the themed icon, the owner review and Android 16 NOT RUN (build `89d0be2`) | PORTABLE PASS |
| AC-066 | R-066 | none | [release evidence](release-evidence.md) | NOT RUN: the screen matrix on Android 16 | NOT RUN |

## Device runs

Each build is the commit that the evidence page records for its device run. The heart rate page and the REC-001 run record no commit. For them the table gives the pull request.

| Build | Branch | On `main` | Date | Device | Evidence |
| --- | --- | --- | --- | --- | --- |
| `f47905e` | `test/android-host-compat` | no | 2026-12-04 | Pixel 9a, Android 17 | [Android host](android-host-compatibility.md) |
| `53048ce` | `feat/11-workout-flow` | no | 2026-12-05 | SM-A146P, Android 15 | [workout UI](workout-ui.md) |
| #51 | `feat/ble-heart-rate` | merged as `d9277bd` | 2026-12-05 | Pixel 9a, Android 17 | [heart rate capture](heart-rate-capture.md). The page records "a Release build of the review fixes" and no commit. |
| `37f499b` | `feat/recover-recording-sessions` | no | 2026-12-05 | Pixel 9a, Android 17 | [background recording](background-recording.md#device-checks) |
| #52 | `feat/recover-recording-sessions` | merged as `9991eb3` | 2026-12-05 | Pixel 9a, Android 17 | [background recording](background-recording.md#rec-001-run). The REC-001 run records no commit. |
| `94e8efe` | `feat/recover-recording-sessions` | no | 2026-12-05 | Pixel 9a, Android 17 | [background recording](background-recording.md#device-checks-of-the-fixes) |
| `89d0be2` | `main` | yes | 2026-12-06 | Pixel 9a, Android 17 | [offline workouts](offline-workouts.md) first pass, [workout history](workout-history.md), [weekday reminders](weekday-reminders.md), [brand assets](brand-assets.md), [background recording](background-recording.md#device-checks-on-main) |
| `8c69cee` | `main` | yes | 2026-12-06 | Pixel 9a, Android 17 | [offline workouts](offline-workouts.md) second pass, also for [routine entry paths](routine-entry-paths.md), [workout progress](workout-progress.md), [Health Connect sync](health-connect-sync.md) |
| `6db2898` | `main` | yes | 2026-12-07 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md) |
| `5fae9db` | `perf/history-progress-speed` | no | 2026-12-08 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md#navigation-after-the-history-and-progress-fix) |
| `68f93b3` | `main` | yes | 2026-12-08 | Pixel 9a, Android 17 | [workout history](workout-history.md#zone-change-on-a-device), [backup and restore](backup-restore.md#device-checks) |
| `c187217` | `perf/86-progress-speed` | no | 2026-12-08 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md#navigation-after-the-progress-view-change) |
| `5378db9` | `perf/86-progress-speed` | no | 2026-12-08 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md#navigation-after-the-progress-view-change) |
| `803ce72` | `perf/86-progress-on-screen` | no | 2026-12-09 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md#navigation-after-progress-builds-only-the-sections-on-the-screen) |
| `a505d33` | `perf/86-progress-on-screen` | no | 2026-12-09 | Pixel 9a, Android 17 | [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md#navigation-after-progress-builds-only-the-sections-on-the-screen) |
| `0fdf583` | `main` | yes | 2026-12-09 | SM-A146P, Android 15 | [backup and restore](backup-restore.md#health-connect-after-a-restore-on-a-device), [Health Connect sync](health-connect-sync.md#sessions-of-another-app-on-a-device), [weekday reminders](weekday-reminders.md#device-checks-on-the-sm-a146p), [workout progress](workout-progress.md#device-checks-on-the-sm-a146p). The build lowered the minimum API to 35. |
| `3b9a70b` | `feat/landscape-active-workout` | no | 2026-12-09 | SM-A146P, Android 15 | [workout UI](workout-ui.md#two-panes-and-inter-on-the-sm-a146p) |
| `d43443c` | `fix/110-keyboard-space` | no | 2026-12-09 | Pixel 9a, Android 17 | [workout UI](workout-ui.md#the-keyboard-space-after-the-back-button) |
