# Health Connect sync evidence

This record gives the evidence for issue #18, "Reconcile Health Connect records". It covers AC-030 to AC-033 and the HC-001 contract of the Kynex v0.6 specification in issue #5. It covers use cases UC-10 and UC-11. The plan is in [the plan comment on issue #18](https://github.com/daniel-kindl/kynex/issues/18#issuecomment-7449795414).

- Date: 2026-12-06.
- Branch: `feat/18-health-connect-sync`.
- Run by: the agent on the owner's workstation.
- Data: the tests use synthetic workouts, synthetic heart rate and a fake Health Connect only. No device ran the app, so this record keeps no device data.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1856 of 1856 |
| Format check | PASS |
| Android host restore, build with `-warnaserror`, and format check | PASS |
| Repository checks: maps, context, dashes, project writing, links, consumer, ADRs and title | PASS |
| AC-030: a repeated write gives no duplicate Kynex-owned record (`HC`) | PASS with the fake Health Connect. NOT RUN on a device. |
| AC-030: a revoked permission blocks the sync but not the local workouts (`HC`) | PASS with the fake Health Connect. NOT RUN on a device. |
| AC-030: read back the exported exercise and heart rate records (`HC`) | NOT RUN |
| AC-031: a correction and a delete change only the Kynex-owned records (`HC`) | PASS with the fake Health Connect. NOT RUN on a device. |
| AC-032: imports by source identity, refresh, removal only on a confirmed delete, permission loss is not a delete (`IT`) | PASS |
| AC-032: no change to a record of another app (`HC`) | PASS with the fake Health Connect and the source guard. NOT RUN on a device. |
| AC-033: the queue survives a restart, and a retry resolves it once (`IT`) | PASS |
| AC-033: revoke, offline and process end on a device (`HC`) | NOT RUN |
| The status on Home, the imported sessions in History and the privacy screen (`UI`) | PASS in the headless tests |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN as a Stryker run. The agent ran manual mutations of the import and of the review fixes. See [the mutation checks](#mutation-checks). |

AC-030 to AC-033 have device parts. They stay open until the device checks run. The device checks are NOT RUN for these reasons.

- The Pixel 9a is the reference device, and the brief for this work does not allow its use.
- The other available phone runs Android 15 (API 35). The app needs API 36, so the phone cannot install it.
- The owner does not allow the Android emulator, because it makes the workstation slow.

The procedure for the device checks is in [the device checks to run](#device-checks-to-run).

## Design

- The local workout tables stay the authority. A local command writes no sync data. The sync plans from the completed workouts, the tombstones and the ownership mapping.
- Each workout gives one exercise session record and heart rate records of at most 500 samples. The client record IDs come from the workout ID. The version is the revision.
- Before a write, the store keeps the number of heart rate records. A crash after the write and before the commit therefore leaves no record that a later delete cannot find.
- The import reads the exercise sessions of the last 30 days, then the change log. Each page of changes commits with its token. Only a delete in the change log removes a projection (plan decision D9, HC-001 step 3).
- After an expired token, the import reads the last 30 days again. It adds and replaces projections, but a projection that the read does not return stays. History says that older sessions can be missing or out of date.
- The import skips a record of the Kynex package and a record whose client record ID is in the ownership mapping.
- A failed attempt waits 30 seconds, and each next attempt waits twice as long, up to 1 hour. A rejected change stops after its first attempt. A correction or a manual retry tries it again.
- A missing write permission blocks the export and starts no timer. A permission answer, the app coming to the front and Retry each start a run. A store failure or a fault waits 30 seconds after the failure, then twice as long after each next failed run, up to 1 hour. The timer always waits at least 1 second.
- When Android shows no more permission request, Connect and Allow access open the Health Connect home settings, where the user finds App permissions. When Android opens no screen, the line on Home tells the user where to allow the access.
- The heart rate samples go to Health Connect in time order. A sort keeps the ledger order of samples with the same time, so a clock that steps back cannot put a sample outside its record.
- Schema step 18 adds the tables `health_export`, `health_queue`, `health_sync_state` and `health_import`. They keep no heart rate value. Step 18 runs after step 17 of the workout progress work from pull request #59. The migration tests compare the stored version with the version of the last step.

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| A completed workout maps to stable client record IDs with the revision as the version. The session has its times, its offset, a pause segment for each pause and an exercise type. Heart rate has only the valid samples inside the active periods, in time order, in records of at most 500 samples. A clock that steps back does not put a sample outside its record. | AC-030, HC-001 step 4 | `HealthRecordMappingTests` |
| A repeated sync writes each record once for each revision. A correction writes the next version under the same keys and deletes the heart rate records that it no longer needs. A tombstone deletes the session and each heart rate record, and nothing else. A crash before the commit writes no duplicate. | AC-030, AC-031 | `HealthExportTests` |
| A revoked permission blocks the export, keeps the queue and counts no attempt. A grant resolves the queue once. A transient failure waits for its next attempt time. The wait doubles up to 1 hour. A rejected change is terminal, and the other changes go on. | AC-030, AC-033 | `HealthSyncRetryTests` |
| A request returns at once while Health Connect waits. A fault goes to the listener, and the next request runs. A failed attempt starts a timer for its next attempt. | AC-033 | `HealthSyncBackgroundTests` |
| A blocked export with a past attempt time starts no timer. On the system clock, a blocked export runs at most twice in 300 ms. A store failure waits 30 seconds, then 60 seconds, from the time of the failure, and a run that succeeds starts the count again. A fault that repeats does the same, with one fault in 2.5 seconds on the system clock. An attempt time in the past waits at least 1 second. | AC-033, R-033 | `HealthSyncLoopTests` |
| Two apps with the same times give two projections, and the Kynex workout stays. A Kynex record is never imported. An update replaces its projection. Only a change log delete removes a projection. A permission loss keeps the projections as stale. A failed read deletes nothing. An expired token runs one full read, keeps the projections that it does not return and limits the history. A full read that fails on a later page removes nothing. An interrupted read keeps the token of the last committed page. | AC-032, HC-001 steps 1 to 5 | `HealthImportTests` |
| The sync writes each completed workout once, also after a restart. The queue and its retry state survive a restart. The export tables keep no health data. A migration from schema 16 adds empty tables, and the old workouts sync. | AC-030, AC-033 | `HealthSyncStoreTests` |
| An open workout is not exported. A delete through the commands removes only the records of that workout. A command does not wait for a Health Connect that hangs. A store failure is reported once. | AC-030, AC-031, AC-033 | `HealthSyncCommandTests` |
| The projections and the token survive a restart. Imports with the times of a Kynex workout change no workout row. A failed commit keeps the old token. | AC-032 | `HealthImportStoreTests` |
| The log has the permission state, each retry outcome and the failure category. A sync run logs no record ID, workout ID, package or app name. | Observability, AC-036 | `HealthSyncLogTests` |
| Home shows each state with text, a tone with its own icon and one action. The state changes at the next tick with no user input. Connect asks for the permissions, and Retry tries again before the next attempt time. When Android shows no request, Connect and Allow access open the Health Connect settings. When no screen opens, the line says where to allow the access, until the access is allowed. A request that the user denies opens no other screen. History shows the sessions of other apps on their local date with their origin and no action. The privacy screen opens and Back returns. | AC-033, AC-059, HC-001 step 5 | `HealthConnectScreenTests` |
| The Health Connect line, the imported rows and the privacy screen meet the 48 dp target rule, have accessible names, and fit at 320 dp, 411 dp and 200 percent text. An imported row is not a button. | AC-027, AC-060 | `HealthConnectViewTests` |
| The manifest declares only the allowed Health Connect permissions. Health Connect can open the privacy rationale. The adapter deletes only by client record ID and never updates a record. A call keeps its receiver until Health Connect answers, and the receiver can take a late answer. A call that throws at once gives a failure category and releases its receiver. With no prompt, the access opens `HEALTH_HOME_SETTINGS`, never `MANAGE_HEALTH_PERMISSIONS`, and survives a refusal. | AC-032, AC-059, HC-001 step 4 | `HealthConnectManifestTests` |

## Mutation checks

The agent changed the import code by hand and ran `HealthImportTests` after each change. The tests failed for each of these faults.

- The import keeps a record of the Kynex package.
- The import ignores a delete in the change log.
- The import does not mark the history as limited after an expired token.
- The import reads again before the next attempt time.

The agent also changed the code of each review fix by hand. The named tests failed for each fault.

- A blocked run keeps its past attempt time: `ABlockedExportWithAPastAttemptTimeStartsNoTimer` fails.
- The timer has no shortest wait: `AnAttemptTimeInThePastWaitsAtLeastOneSecond` fails.
- A store failure keeps the old attempt time, or the count of store failures does not start again: `AFailingStoreWaitsLongerAfterEachFailureFromTheTimeOfTheFailure` fails.
- The heart rate samples stay in ledger order: two tests of `HealthRecordMappingTests` fail.
- The panel does not open the settings after an answer with no prompt: two tests of `HealthConnectScreenTests` fail.
- The panel shows no hint when no screen opens, or keeps the hint after the access is allowed: `WhenNoScreenOpensTheLineSaysWhereToAllowTheAccessUntilTheAccessIsAllowed` fails.
- A fault keeps the old status, or gets no back-off: both fault tests of `HealthSyncLoopTests` fail.
- The old receiver, the old access and the call that starts before its try block fail the source guards of `HealthConnectManifestTests`.

## Android host

The host uses the framework API in `Android.Health.Connect` of Android 14 and later. This is decision D1. The smoke probe already uses the same API, so the host needs no binding package. The adapter is in `src/Kynex.Android/Platform`.

| Part | Behavior |
| --- | --- |
| `HealthConnectRecordSync` | Writes with `InsertRecords`, with a client record ID and a version in the metadata. Deletes with `DeleteRecords` and `RecordIdFilter.FromClientRecordId` only. |
| `HealthConnectReads` | Gets the change token for exercise sessions, reads the change log, and reads the sessions of a time window page by page. |
| `HealthConnectCall` | Maps the error reasons of Health Connect to the failure categories. A security error with each permission granted counts as transient, because Android refuses the calls of an app in the background. A wait ends after 20 seconds, but the receiver stays alive until Health Connect answers and then releases itself. A late answer completes a task that nothing waits for. A Java exception that the call throws at once also becomes a failure category. |
| `ActivityHealthConnectAccess` | Asks for `WRITE_EXERCISE`, `WRITE_HEART_RATE` and `READ_EXERCISE`. When a permission is still missing and Android gives no rationale for it, the answer is "no prompt". The panel then opens `android.health.connect.action.HEALTH_HOME_SETTINGS`. The SDK has no constant for it, because it is a system API. AOSP HealthFitness `apk/AndroidManifest.xml` exports its activity with no permission on Android 15, 16 and `main`. `MANAGE_HEALTH_PERMISSIONS` needs `GRANT_RUNTIME_PERMISSIONS` there, which no normal app holds. A refusal of Android opens nothing, and the line says where to allow the access. |
| `HealthConnectHost` | Creates the sync, watches the workout commands and starts a sync at launch. The activity starts another sync each time it comes to the front. |

The manifest adds `READ_EXERCISE` and `WRITE_EXERCISE`. It keeps `READ_HEART_RATE` and `WRITE_HEART_RATE` for the sync and the smoke probe. It asks for no background read and no history read. A `queries` entry lets Kynex read the name of an app that offers a Health Connect rationale. The existing alias for `VIEW_PERMISSION_USAGE` opens the privacy screen.

## Device checks to run

Run these checks on an Android 16 or 17 phone with synthetic data only. Record the phone, the Android version and each result.

1. Install the app. Finish a short workout with a synthetic heart rate source. Open Home and select Connect. Grant the three permissions.
2. Open Health Connect. Check that Kynex has one exercise session and its heart rate for the workout.
3. Correct the workout end time. Check that the session moves and that no second session shows.
4. Delete the workout. Check that its session and its heart rate are gone, and that the records of other apps stay.
5. Remove the write permission in Health Connect. Finish a workout. Check that Home asks for access and that the workout saves.
6. Grant the permission again. Check that the waiting workout reaches Health Connect once.
7. Turn on airplane mode, end the process with a waiting change, and open the app again. Check that the change reaches Health Connect once.
8. Write an exercise session with another app. Check that History shows it with the name of the app and that it has no action.
9. Delete that session in the other app. Check that History no longer shows it.
10. Open the Kynex privacy link from the Health Connect permission screen. Check that the privacy screen shows. Select Back, then select Allow access on Home again. Check that the permission request shows.
11. Deny the permission request two times. Select Connect again. Record the screen that opens. Check that the app does not stop, and that App permissions leads to Kynex.
12. Remove the write permission after a failed attempt. Check in the log that the sync stops until the permission changes or the app comes to the front.
13. Close the permission request with Back and no choice. Record whether the Health Connect settings open.

## Known limits

- The framework API has no flag for an expired change token. The adapter reads an invalid argument error of the change log as an expired token. A device check must confirm this.
- When Android does not show an app to Kynex, History says "From another app".
- After the user denies the permission request twice, Android shows no prompt. Kynex then opens the Health Connect home settings. It cannot open the permission screen of Kynex, because Android 15 and later allow only the system to open it. The user selects App permissions, then Kynex. The decision uses the rationale of Android, so a request that the user closes with no choice can also open the settings. Device checks 11 and 13 must confirm this.
- After an expired token, a session that the other app deleted while the token was expired stays in History. Only a delete in the change log is a proof of deletion. History says that older sessions can be missing or out of date.
