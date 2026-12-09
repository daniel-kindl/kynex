# Backup and restore evidence

This record gives the evidence for issue #19, "Restore full local history". It covers BK-001, AC-034, AC-035 and AC-041 of the Kynex v0.6 specification in issue #5, and the decisions D-014 and D-021. The plan is in [the plan comment on issue #19](https://github.com/daniel-kindl/kynex/issues/19#issuecomment-7457758148).

- Date: 2026-12-06.
- Branch: `feat/19-backup-restore`.
- Run by: the agent on the owner's workstation.
- Data: the tests use synthetic workouts, synthetic heart rate, synthetic passwords and a fake Health Connect only.
- Device: the device checks ran on the Pixel 9a on 2026-12-08. See [Device checks](#device-checks). The Health Connect part ran on the SM-A146P on 2026-12-09. See [Health Connect after a restore on a device](#health-connect-after-a-restore-on-a-device).

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 2155 of 2155 at `72a66cd` |
| Format check | PASS |
| Android host restore, build with `-warnaserror`, and format check | PASS |
| Repository checks: maps, context, dashes, project writing, links, consumer, ADRs and title | PASS |
| AC-034: the preview shows the counts, the additions, the identical records, the conflicts and the deletions before any change (`IT`, `UI`) | PASS in the tests. |
| AC-034: each conflict needs a choice, Keep both gives new identifiers, and a cancel changes nothing (`IT`, `UI`) | PASS in the tests. |
| AC-034: Replace names its consequences and needs a confirmation (`UI`) | PASS in the headless tests. |
| AC-034: the restore commits completely or keeps the state from before, also after an interruption at each stage (`IT`) | PASS in the tests. |
| AC-034: a damaged, wrong-password or oversize file changes no data (`IT`) | PASS in the tests. |
| AC-034: heart rate, routines and exercises round-trip completely (`IT`) | PASS in the tests. |
| AC-034: a restore into a fresh install on a phone (`DT`) | PASS on the Pixel 9a, Android 17. See [Device checks](#device-checks). |
| AC-035: the system backup rules copy only the workout store, and the screen states the quota and the fallback (`IT`, `UI`) | PASS in the tests. |
| AC-035: a system restore on a phone (`DT`) | PASS on the Pixel 9a, Android 17, with the local backup transport. See [Device checks](#device-checks). |
| AC-041: no automatic pruning, a wrong password reads nothing, the right password round-trips, and a file without a password is an explicit choice (`IT`, `UI`) | PASS in the tests. |
| Ownership-safe sync after a restore and after a system restore: no duplicate Kynex record and no delete of a record of another app (`IT`) | PASS with the fake Health Connect. PASS on the SM-A146P, Android 15, with a second app as the other app. See [Health Connect after a restore on a device](#health-connect-after-a-restore-on-a-device). The Pixel 9a run had no Health Connect permission. |
| Observability: only outcomes, categories and counts in the log (`IT`) | PASS in the tests. |
| The PBKDF2 time on the Pixel 9a | At most 1.1 s for the whole save of a small file with a password. The PBKDF2 step alone was not timed. |
| Device checks on Android 16 | NOT RUN. No Android 16 device is available. |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

## Design

### The backup file

- A backup file is a ZIP file with three entries: `manifest.json`, `library.json` and `workouts.ndjson`. The last one has one completed workout on each line. A line has the activities, sets, targets, cardio values, active periods, rests, notes, offset and revision. It also has the heart rate ledger and the derived zone views.
- The manifest has the format name `kynex-backup`, the format version 1, the schema version, the creation time and the counts. It also has the size and the SHA-256 of each entry. A newer format or a newer schema is refused with a request to update Kynex.
- `library.json` has the tombstones, the routines with their strength and cardio activities, and the custom exercises, also archived ones. It has the favorites, the rest defaults, the display units and the zone settings. It has the weekly schedule with its skips and the reminder switch. It has the heart rate sensors that the ledgers name.
- The file has no device state. It has no open, draft or discarded workout, no preferred sensor and no reminder decision. It has no Health Connect state and no update state. So a restore never makes Kynex the owner of a session of another app.
- The app suggests the name `kynex-backup-<date>.kynexbackup`. The user picks the place and the name in the Android document picker, so Kynex needs no storage permission.

### Encryption

- A password-protected file starts with the header `KYNEXENC`, the header version, the key derivation, the iteration count, a 16-byte random salt and the chunk size.
- The key comes from PBKDF2-HMAC-SHA256 with 600,000 iterations. A reader accepts 100,000 to 10,000,000 iterations, so a later release can change the count and still read older files.
- The content is AES-256-GCM in chunks of 1 MiB. The nonce is the chunk number. Each chunk authenticates the header and a flag for the last chunk. So a changed header, a changed byte, a cut file, an added chunk or chunks in another order fail. Each file has a new salt and so a new key.
- Kynex checks the whole file before it reads the archive. A wrong password gives "wrong password" and keeps the staged copy for another try.
- A password has at least 8 characters, after Unicode normalization (NFC), and the user types it twice. A file without a password needs an explicit choice, and the screen warns that each person with the file can read the data.
- The encryption uses only the .NET base library. The change adds no package.

### Limits

| Limit | Value |
| --- | --- |
| File size | 512 MiB |
| Size of all entries after decompression | 2 GiB |
| Manifest | 1 MiB |
| Library | 64 MiB |
| One workout line | 64 MiB |
| Compression ratio of each entry | 200 |
| Workouts | 100,000 |
| Heart rate entries in one workout | 1,000,000 |

The reader counts the real bytes, not only the sizes in the manifest. It refuses an entry name that is not one of the three names. It also refuses a duplicate identifier, and a workout and a tombstone with the same identifier. It refuses a reference to a missing routine, exercise or sensor, a value outside its range and an open workout.

### Merge and replace

- Merge adds what the phone does not have and keeps each record on the phone. It never infers a delete.
- A record with the same identifier and the same content is identical. The comparison leaves out the revision of a workout and the names of sensors.
- A record with the same identifier and other content is a conflict. The user chooses Keep local, Use backup or Keep both. Keep both gives the copy from the file new identifiers for the record and its rows. The settings and the weekly schedule are one record each, so they offer only Keep local and Use backup.
- A tombstone in the file deletes the workout on the phone when the phone revision is lower. Else it is a conflict.
- A workout in the file that the phone deleted does not come back. The preview counts it as "deleted on this phone".
- Replace makes the file the complete local history. A completed workout that the file does not have gets a tombstone. The phone loses the routines, custom exercises, settings and schedule that the file does not have. The device state stays. The preview names each record that the restore removes or replaces, and Replace asks first.
- Some workouts get a new revision: a workout that the restore writes over the phone, and a workout whose identifier the phone knows. The phone knows an identifier from a row, a tombstone or the Health Connect mapping. The new revision is above all of them. Health Connect then replaces its record. A new workout keeps its revision.

### A routine deleted on one side

Routines have no tombstone. Pull request #67 deletes a routine with no tombstone. The preview counts each change. Under the counts, it names each record that the restore removes or replaces, and each added record that is not a workout. An added workout has a count only, so a restore on a new phone does not list each workout. So a routine that the phone deleted and an older backup file still has shows as an addition, with its name, in the merge preview. The user can cancel, or restore and delete it again. A routine that the file does not have stays on the phone in a merge, and goes in a replace. The reasons: routines are not health data and do not go to Health Connect. BK-001 asks for tombstones for the deletes that a sync must carry. And this rule never loses data.

### Atomic restore

1. The store holds back all other work on the file.
2. Kynex refuses the restore while a workout is active or paused, or when the phone changed after the preview. A change gives a new preview.
3. Kynex checks the free space: 3 times the store, plus 2 times the uncompressed data of the file.
4. Kynex writes a rollback snapshot and a staging copy.
5. Kynex applies the plan to the staging copy in one transaction, with a restore marker row.
6. Kynex checks the staging copy: integrity, foreign keys and a read of each restored record.
7. Kynex writes a pending marker file. It copies the staging copy into the store with the SQLite backup API, then checks the store.
8. A failed check copies the snapshot back.
9. At the next open of the store, Kynex compares the pending marker file with the marker row. It then keeps the restored store or copies the snapshot back, reports the outcome once and removes the work files.

The work files are in the no-backup folder of the app. Schema step 20 adds the tables `restore_marker` and `store_installation`. Step 20 was the next free number on `main` at the final push.

### Health Connect after a restore

The restore writes no Health Connect record. It asks for a sync and checks the reminders. The sync writes the changed Kynex workouts with their client record IDs, so Health Connect gets no duplicate. It deletes only the Kynex records of the workouts that got a tombstone. The imported sessions of other apps do not change.

### Android system backup

- `allowBackup` is on, with data extraction rules for the cloud backup and the device transfer. Both include only `kynex.db` and `kynex.db-wal` in the files folder. An include rule leaves out each other file, so the update state, the caches and the shared preferences stay on the phone. Android never copies the no-backup folder, which has the pending APK, the restore work files and the installation identifier.
- The cloud backup has `disableIfNoEncryptionCapabilities="true"`, so it runs only with end-to-end encryption. Android needs a screen lock for that.
- The workout store is eligible, because it is the history that D-014 and R-035 protect.
- Android keeps at most 25 MB for each app in the cloud backup. A larger store gets no cloud backup, and Kynex cannot see that. The screen says so and asks the user to save backup files.
- At each first open of the store, Kynex compares the store with the installation identifier in the no-backup folder. A store from another installation gets its Health Connect sync state reset. The ownership mapping keeps its rows with no confirmed revision. The queue, the imported sessions, the change token and the connect time go. The sync then writes each workout again with the same client record IDs, so Health Connect gets no duplicate. A store with no identifier, for example after an update from an older version, takes the identifier of this installation and keeps its sync state.

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| A full history round-trips: the counts and the schema version, each library record, each setting, a strength workout and a cardio workout with its ledger and zone view. An empty store gives a valid file. The file leaves out an open workout. The same history gives the same checksums. | AC-034, BK-001 step 1 | `BackupRoundTripTests`, `BackupWorkoutRoundTripTests` |
| A file that is not a ZIP file, has another entry or has no Kynex manifest is not a backup. A changed entry, wrong counts and a manifest size below the real size are damaged. A newer file, the file, line, workout, ledger and ratio limits, duplicate identifiers, a workout with a tombstone, missing references, values out of range, a set that does not match its form, a missing field and an open workout are refused. | AC-034, BK-001 steps 4 and 5 | `BackupValidationTests` |
| The right password gives the same bytes. A wrong password, a changed byte, a cut file, chunks in another order, a changed header, too few iterations and a newer header fail. The password is normalized. Each file has a new salt. An encrypted file has no readable content and restores with its password. | AC-041, BK-001 step 6 | `BackupEncryptionTests` |
| The planner adds, skips identical records, makes conflicts, keeps a deleted workout deleted, applies a newer tombstone, keeps a local workout in a merge, deletes it in a replace, gives a higher revision to a workout that the sync knows, and refuses a missing choice. Routines, exercises, settings and the schedule follow the rules, and a routine that the phone deleted shows by name. | AC-034, BK-001 steps 1 to 4 | `RestorePlannerTests`, `RestoreLibraryPlanTests` |
| A fresh install gets the same history. A second restore of the same file changes nothing. A merge keeps each local workout and its ledger. Use backup, Keep local and Keep both do what they say, also for the ledger. A deleted workout does not come back, and a newer tombstone deletes the local workout with its ledger. | AC-034, AC-041 | `RestoreMergeTests` |
| A replace makes the history the same as the file, deletes a local workout with a tombstone, removes a local routine and resets the settings and the schedule for an empty file. | AC-034 | `RestoreReplaceTests` |
| An interruption before the copy keeps the state from before. An interruption after the copy keeps the restored state. A failure at each stage keeps the state from before. An open workout and a change after the preview stop the restore. A live store that fails its check after the copy gets the snapshot back at the next launch. | AC-034, BK-001 step 5 | `RestoreAtomicityTests` |
| An encrypted file needs its password, a file above the size limit is not copied, and a cancel deletes the staged copy. | AC-034, AC-041 | `RestoreStagingTests` |
| A restore on a new phone writes no duplicate and deletes no record of another app. A replace deletes only the records of the workouts that it deletes. A workout that the file replaces gets a new version with the same record IDs. | Ownership-safe sync | `RestoreHealthSyncTests` |
| A store from another installation gets its sync state reset, and the new phone gets each workout once and deletes only Kynex records. The same installation and an update from an older version keep the state. | AC-035, ownership-safe sync | `StoreInstallationTests` |
| The free space estimate counts the store 3 times and the data of the file 2 times. The data of the file is the sum of its uncompressed entries. | AC-034 | `RestoreSpaceTests` |
| Schema step 20 keeps each row of schema 19 and adds two empty tables. It runs once. | BK-001 step 5 | `BackupMigrationStoreTests` |
| A merge and a replace remove each stored heart rate summary. A summary is derived data, so a backup has none, and the next Progress read makes it again (#101). | AC-034 | `RestoreHeartRateSummaryTests` |
| The commands give a result or a failure category, keep the staged file after a wrong password, delete it after another failure or a cancel, ask for a sync after a restore and report an interrupted restore at launch. A password has 8 characters, typed twice. | AC-034, AC-041 | `BackupCommandsTests` |
| The log has one event for each outcome. A password, a folder, a note and an identifier never go to the log. | Observability | `BackupLogTests`, `BackupLogPrivacyTests`, `StoreInstallationTests` |
| The export saves an encrypted file and clears the passwords, needs the choice for a file without a password, saves nothing for a short or different password or a cancelled picker, and shows what to do after a failure. | AC-041 | `BackupExportScreenTests` |
| The restore screen adds the workouts on a new phone and asks for a sync, keeps the password step after a wrong password, holds back Restore until each choice, asks before a replace, deletes the copy after a cancel, and shows each failure with what to do. The preview names an added routine, each record that a replace removes or replaces, and each record that a newer tombstone deletes. It gives an added workout as a count only. A change after the preview shows a new preview. | AC-034 | `RestoreScreenTests`, `RestoreFailureScreenTests` |
| The screen, the choice without a password, the password step, the preview with a choice, the preview with names and the replace question meet the 48 dp target rule, have names and headings, and show no clipped text at 320 dp, 411 dp, in landscape and at 200 percent text. | AC-034, AC-035, AC-041 | `BackupViewTests` |
| The manifest allows the backup with the rules, both paths copy only the store, the cloud backup needs encryption, and the work files and the identifier are in the no-backup folder. The launch recovers an interrupted restore, then checks the installation, before the app uses the store. These tests read the source text of the host, because the host is outside the solution. | AC-035 | `BackupRulesTests` |

## Visual checks

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at each backup capture. The first look found two faults. The replace question did not fit at 200 percent text, so it now scrolls. The password step capture showed the top of the screen, so the test now scrolls to the step before the capture.

![The choice without a password, with its warning, at 320 dp](backup-restore/Backup-without-password-320x640-100.png)

![A wrong password at 320 dp](backup-restore/Restore-password-320x640-100.png)

![The preview with a choice at 411 dp](backup-restore/Restore-preview-411x914-100.png)

![The replace question at 320 dp and 200 percent text](backup-restore/Restore-replace-320x640-200.png)

![The preview with names at 320 dp](backup-restore/Restore-named-320x640-100.png)

![The preview with names at 320 dp and 200 percent text](backup-restore/Restore-named-320x640-200.png)

## Android host

- `BackupHost` makes the commands on the workout store, with the work folder in the no-backup folder. It gives the app the document picker of Avalonia, which uses the Android Storage Access Framework.
- At the first open of the store, the host finishes or rolls back an interrupted restore, then runs the installation check. A failed installation check logs the type of the failure and runs again at the next launch.
- The build and the format check of the host passed. The generated manifest has `allowBackup="true"` and `dataExtractionRules="@xml/data_extraction_rules"`, and the build has `res/xml/data_extraction_rules.xml`. No device ran the host.

## Observability

The backup log uses these events. No event has a file name, a path, a password, an identifier or record content.

| Id | Name | Level | When |
| --- | --- | --- | --- |
| 80 | `BackupExported` | Information | A backup was written. It has the encryption flag and the counts. |
| 81 | `BackupExportFailed` | Warning | A backup could not be written. It has the failure category. |
| 82 | `BackupCheckFailed` | Information | A picked file was refused. It has the failure category. |
| 83 | `BackupRestored` | Information | A restore completed. It has the mode and the counts of written and deleted records. |
| 84 | `BackupRestoreFailed` | Warning | A restore failed and the local data did not change. It has the failure category. |
| 85 | `BackupRecovered` | Warning | The launch check found an interrupted restore. It has the outcome. |
| 86 | `BackupInstallationChanged` | Warning | The store came from another installation, and Kynex reset the Health Connect sync state. |
| 87 | `BackupInstallationCheckFailed` | Warning | The installation check failed. It has the exception type only. |

## Decisions made in place of the owner

The owner was not in the session. The agent made these choices. Each one is easy to change.

- The file format, the encryption parameters and the limits above.
- A password has at least 8 characters. A file without a password is allowed after an explicit choice and a warning.
- Merge never infers a delete. A workout that the phone deleted does not come back.
- A routine deleted on one side shows as an addition in a merge, because routines have no tombstone. See [A routine deleted on one side](#a-routine-deleted-on-one-side).
- The system backup includes the workout store. The installation check resets the device-only sync state of a store from another installation.
- The restore failure event has the category but not the stage. The plan named the stage too. The category tells the user what to do, and the stage adds nothing for the user.
- The backup screen opens from a button on Home.

## Device checks

- Date: 2026-12-08, 18:35 to 18:49 in Europe/Prague.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`. The spec asks for API 36 or newer.
- App: a Release build of commit `68f93b3` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`, so that `run-as` can read the store. APK SHA-256 `b0c51dfe2498ce0874b67ba6d0fe3ebf50dd0fdc928ebc864339ef13d78f1bd2`.
- Run by: the agent, with `adb` taps, screenshots, logcat (tag `Kynex`) and the store through `run-as` and `sqlite3`.
- Data: synthetic only. The store had 3 workouts, the routine "Synthetic leg day" and the weight unit pounds. The workouts were a strength workout with a warm-up set, a walking workout with 1.2 km, and a workout recorded in another zone. Step 8 also used the PERF-001 data set: 1,000 workouts and 252,000 heart rate entries.
- The backup files went to the Downloads folder of the phone with the names `synthetic-kynex-smoke-locked`, `-open` and `-large`. The agent deleted them after the run, and removed the smoke app.
- Health Connect was available on the phone, but the smoke app had no Health Connect permission (`HealthAccessChanged available=True granted=None`), and Home said "Health Connect is off". So the Health Connect parts of steps 3, 6 and 7 are NOT RUN on the Pixel 9a. A later run on the SM-A146P covered them. See [Health Connect after a restore on a device](#health-connect-after-a-restore-on-a-device).
- The steps ran in the order 1 to 6, 8a, 8b, 7. Before step 7, the agent cleared the app data and restored the small file with the password again (`written=5`). So step 7 started from the 3 workouts.

Each step compares the store with a copy from before. "The same" means that each row of each data table is the same. The data tables hold the workouts, periods, activities, sets, cardio values, heart rate entries and zone views. They also hold the routines with their activities and targets, and the display setting.

| Step | Result |
| --- | --- |
| 1. Save a backup file with a password through the document picker. The screen says "Kynex saved the backup file with a password. Workouts in the file: 3." The log has event `BackupExported` with `encrypted=True workouts=3 routines=1`. The file starts with `KYNEXENC` and has no readable content. | PASS. The time from the picker to the log event was 1.1 s, with PBKDF2. |
| 2. Select Save without a password. The warning shows, and the password boxes go. The file is a ZIP with readable `workouts.ndjson`. With no password and no choice, Save shows "Type a password, or select Save without a password." | PASS |
| 3. Uninstall the app and install it again. History is empty. Restore the file with the password. The preview gives "Workouts: 3. Routines: 1. Custom exercises: 0." and 5 items added: the workouts, the routine and the settings. The log has `BackupRestored mode=Merge written=5 deleted=0`. Each data table is the same as before the uninstall. History shows the same dates and times, and a new set shows "Weight (lb)". Only the installation row and the restore marker are new. The store had no schedule row, no custom exercise and no tombstone, so the run does not compare them. | PASS. Health Connect NOT RUN. |
| 4. Restore with a wrong password on the fresh install. The screen keeps the password step and says "The password is not correct." The log has `BackupCheckFailed failure=WrongPassword`. The store still has no workout. | PASS |
| 5. Add a note to the walking workout (revision 2), then restore the file with merge. The preview gives 4 items the same and 1 different. Restore stays off until a choice for the workout. With "Use the version in the backup", the log has `written=1`, the note is gone, and the workout has revision 3. | PASS |
| 6. Record a workout that the file does not have, then select Replace. The preview names the workout as removed. Restore asks "Replace the data on this phone?" and names the deletes and Health Connect. The log has `mode=Replace written=0 deleted=1`, and the store has the 3 workouts of the file. The agent force-stopped the app 150 ms after the tap on Replace, to try step 8, but the restore had already ended. | PASS. Health Connect NOT RUN. |
| 7. System backup and restore with the local transport of Android (see below). `bmgr backupnow` measured `files/kynex.db` at 4,608 bytes and `files/kynex.db-wal` at 845,312 bytes, and the backup size was 849,920 bytes, the sum of the two. After an uninstall and an install, Android restored the store before the first launch, and `files` held only these two files. At the launch the log has event 86 `BackupInstallationChanged`. Each data table is the same as before the backup, and the store has the new installation identifier. History shows the 3 workouts. | PASS. Health Connect NOT RUN. |
| 8a. Restore the 1,000-workout file and force-stop the app after 1.5 s. The work folder had the staging store and the rollback copy, and no pending marker. The live store still had the 3 workouts. The next launch deleted the work files. No event 85, because no restore was pending. | PASS: the state from before. |
| 8b. Restore the 1,000-workout file and force-stop the app when the pending marker shows. The next launch logged event 85 `BackupRecovered recovery=Completed`. The store has 1,003 workouts and 252,003 heart rate entries, `PRAGMA integrity_check` gives `ok`, and the work files are gone. | PASS: the complete restore. |

The system backup used the local transport of Android, with the owner's OK, so that no data left the phone. The agent recorded the settings before and after: the transport `com.google.android.gms/.backup.BackupTransportService` and no `backup_local_transport_parameters`. For the run it set `backup_local_transport_parameters` to `is_encrypted=true,fake_encryption_flag=true` and selected `com.android.localtransport/.LocalTransport`. After the run it wiped the local backup of the smoke app, selected the Google transport again and deleted the parameters.

Two observations from step 7:

- `bmgr backupnow` gave "Backup is not allowed" while the app was in the stopped state after `am force-stop` or `pm clear`. After a normal launch, the backup ran. This is how Android treats a stopped app.
- With `is_encrypted=false,fake_encryption_flag=false`, the transport rejected the package. This run does not show if the app rule `disableIfNoEncryptionCapabilities` or the transport caused that.

![A wrong password keeps the password step](backup-restore/device-wrong-password.png)

![The preview of the restore into a fresh install](backup-restore/device-preview.png)

![A conflict needs a choice before Restore](backup-restore/device-conflict-choice.png)

![The question before Replace](backup-restore/device-replace-question.png)

![The warning of a file without a password](backup-restore/device-no-password-warning.png)

![History after the system restore](backup-restore/device-history-after-system-restore.png)

## Health Connect after a restore on a device

This run checks the Health Connect part of steps 3, 6 and 7 of the [device checks](#device-checks). It shows that a restore writes no duplicate Kynex record and deletes no record of another app.

- Date: 2026-12-09, 06:27 to 06:52 in Europe/Prague.
- Device: Samsung SM-A146P, Android 15 (API 35), build `AP3A.240905.015.A2.A146PXXULEZJ3`, no screen lock. The owner gave the OK to use this phone and to change its settings.
- Apps: two Release builds of commit `0fdf583` (`main`) with `AndroidIncludeDebugSymbols=true`, so that `run-as` can read the store.
  - Kynex needs API 36. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. The build gave 0 warnings, so the analyzers found no call that needs API 36.
  - `dev.danielkindl.kynex.smoke` is the app under test. APK SHA-256 `c1a4177afaf8eb3b8859c0a5c40b744b047545423e1b9d7f30c9e9a2a732091d`.
  - `dev.danielkindl.kynexother.smoke` is the other app. Kynex knows its own records by its package name, so the records of this build are records of another app. APK SHA-256 `acf318fc8950ee95de56fff3866e1eeacd9ed04ff79c6111255a191a04a0fe5f`.
- Health Connect: the framework Health Connect of Android 15. At its first import, the other app found no exercise session of another app.
- Data: synthetic only. Each workout is a short cardio activity with no heart rate sensor.
- Run by: the agent, with `adb` taps through the accessibility tree, logcat (tag `Kynex`) and the stores through `run-as`. Each app got its permissions through Connect and the Health Connect request, as a user does.

How the run sees Health Connect: each app imports the sessions of the other app with their Health Connect record IDs. So the store of the other app lists each Kynex record in Health Connect, with its record ID and its last change. A duplicate shows as a new record ID. Health Connect makes the record ID from the package and the client record ID. So a write with the same client record ID keeps its record ID. A new last change shows a write. The Health Connect settings, in Data and access, Exercise, gave the same list at the end.

| Step | Result |
| --- | --- |
| 1. The other app records a walk. Kynex records 3 workouts. | PASS. Health Connect has 4 sessions: 3 of Kynex and 1 of the other app. Kynex shows the walk of the other app in History. |
| 2. Save a backup file with a password. Uninstall Kynex. | PASS. The log has `BackupExported encrypted=True workouts=3`. After the uninstall, the import of the other app still has the 3 Kynex records with their first last change, 05:34 to 05:40 UTC. So Health Connect kept them. The agent read this from the terminal output and saved it later. |
| 3. Install Kynex again, connect Health Connect and restore the file with merge. | PASS. The log has `BackupRestored mode=Merge written=3 deleted=0`. The sync wrote each workout again: the same 3 record IDs got a new last change, 05:44:26 UTC, and no new record ID came. The record of the other app was not deleted. |
| 4. Record a fourth workout, then restore the file with Replace. | PASS. Before the restore, Health Connect had 4 Kynex records. The log has `mode=Replace written=0 deleted=1`. The record of the fourth workout went from Health Connect. The other 3 Kynex records kept their last change. The record of the other app was not deleted. |
| 5. System backup with the local transport, uninstall and install. Open Kynex and connect Health Connect. | PASS. Android restored the store before the first launch. The log has event 86 `BackupInstallationChanged`, and the sync state was reset. The sync wrote the same 3 record IDs again, with no new record ID. The deleted fourth workout did not come back. The record of the other app was not deleted. |
| 6. At the end, read the record of the other app in the import of Kynex. | PASS. Its last change is still 05:30:54 UTC, from before the first restore. So no restore changed it. |

![Health Connect after the three restores: the 3 Kynex workouts and the walk of the other app, with no duplicate](backup-restore/device-health-connect-after-restores.png)

Both apps have the name Kynex, so the Health Connect list and History name the other app as Kynex too. The stores tell the two apps apart by the package name.

The system backup used the local transport, so that no data left the phone. Before the run, the backup manager was off and the Google transport was selected. For the run, the agent turned the backup manager on and selected `com.android.localtransport/.LocalTransport` with `is_encrypted=true,fake_encryption_flag=true`. It also turned on the automatic restore at install. After the run, it wiped the local backup of the smoke app and put back each setting as it was before. The backup manager is off and the Google transport is selected. The transport parameters and the automatic restore setting are not set. `bmgr backupnow` gave `Success` for a backup of 1,389,568 bytes.

## Known risks

- The device checks used the local backup transport, not the Google cloud backup. The cloud path, its 25 MB limit and the device transfer were not run on a phone.
- The Health Connect part of a restore ran only on the SM-A146P with Android 15, in a build with the minimum API lowered to 35.
- In that run, the other app was a second Kynex build. A real app of another vendor did not run.
- The whole save of a small file with a password took at most 1.1 s on the Pixel 9a. The PBKDF2 step alone with 600,000 iterations was not timed. The iteration count is in the header, so a later release can change it.
- On a fresh install, Health Connect can hold a newer version of a Kynex workout than the backup file. The restore cannot see the versions in Health Connect before the first sync. A write with a lower version then has no effect in Health Connect until the next correction.
- The Health Connect revisions are part of the preview. A sync between the preview and the restore gives "changed", and the screen shows the new preview.
- Android copies `kynex.db` and `kynex.db-wal` as two files. Android runs the system backup with the app in a restricted mode, and by default not while a foreground service runs. So Kynex does not write during the copy. On the Pixel 9a, the restored store opened and was the same as before.
- The cloud backup stops above 25 MB, and Kynex cannot see that. The screen tells the user to save backup files.
- The host classes have no unit test, because the host is outside the solution. The source text tests guard their structure only.
