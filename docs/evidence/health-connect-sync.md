# Health Connect sync evidence

This record gives the evidence for issue #18, "Reconcile Health Connect records". It covers AC-030 to AC-033 and the HC-001 contract of the Kynex v0.6 specification in issue #5. It covers use cases UC-10 and UC-11. The plan is in [the plan comment on issue #18](https://github.com/daniel-kindl/kynex/issues/18#issuecomment-7449795414).

- Date: 2026-12-06.
- Branch: `feat/18-health-connect-sync`.
- Run by: the agent on the owner's workstation.
- Data: the tests use synthetic workouts, synthetic heart rate and a fake Health Connect only.
- Device pass: the device verification agent ran the device checks on the Pixel 9a after the merge. See [Device checks](#device-checks).

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1856 of 1856 |
| Format check | PASS |
| Android host restore, build with `-warnaserror`, and format check | PASS |
| Repository checks: maps, context, dashes, project writing, links, consumer, ADRs and title | PASS |
| AC-030: a repeated write gives no duplicate Kynex-owned record (`HC`) | PASS with the fake Health Connect. PASS on the Pixel 9a. See [Device checks](#device-checks). |
| AC-030: a revoked permission blocks the sync but not the local workouts (`HC`) | PASS with the fake Health Connect. PASS on the Pixel 9a. |
| AC-030: read back the exported exercise and heart rate records (`HC`) | PASS on the Pixel 9a, in the Health Connect data screens of Kynex. |
| AC-031: a correction and a delete change only the Kynex-owned records (`HC`) | PASS with the fake Health Connect. PASS on the Pixel 9a. |
| AC-032: imports by source identity, refresh, removal only on a confirmed delete, permission loss is not a delete (`IT`) | PASS |
| AC-032: no change to a record of another app (`HC`) | PASS with the fake Health Connect and the source guard. PASS on the Pixel 9a for the sessions that other apps wrote earlier. A new write and a delete by another app PASS on the SM-A146P, Android 15. See [Sessions of another app on a device](#sessions-of-another-app-on-a-device). |
| AC-033: the queue survives a restart, and a retry resolves it once (`IT`) | PASS |
| AC-033: revoke, offline and process end on a device (`HC`) | PASS on the Pixel 9a. |
| The status on Home, the imported sessions in History and the privacy screen (`UI`) | PASS in the headless tests. PASS on the Pixel 9a. |
| Device checks on Android 16 | NOT RUN. No Android 16 device is available. |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN as a Stryker run. The agent ran manual mutations of the import and of the review fixes. See [the mutation checks](#mutation-checks). |

The device checks ran on the Pixel 9a with Android 17. Checks 8, 9 and 12 are NOT RUN there. Checks 8 and 9 later ran on the SM-A146P with Android 15. A deny after a closed request opened the Health Connect settings at once. Issue #72 fixes this. The fix passed its device check on the Pixel 9a. The privacy screen and the permission request stayed in the Kynex task. Issue #71 fixes this. The fix passed its device check on a Samsung SM-A146P with Android 15. Its check on the Pixel 9a is NOT RUN. See [Findings](#findings).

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
- Schema step 19 adds the tables `health_export`, `health_queue`, `health_sync_state` and `health_import`. They keep no heart rate value. Step 19 runs after step 18 of the cardio routines from pull request #61. The migration tests compare the stored version with the version of the last step.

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
| The manifest declares only the allowed Health Connect permissions. Health Connect can open the privacy rationale. The adapter deletes only by client record ID and never updates a record. A call keeps its receiver until Health Connect answers, and the receiver can take a late answer. A call that throws at once gives a failure category and releases its receiver. With no prompt, the access opens `HEALTH_HOME_SETTINGS`, never `MANAGE_HEALTH_PERMISSIONS`, and survives a refusal. The request, the privacy screen and the settings stay out of the task of the launcher (issue #71). | AC-032, AC-059, HC-001 step 4 | `HealthConnectManifestTests` |
| Health Connect opens only the privacy screen, with no Home under it. The Back command and the Android back both report that the user left it, so the host closes. Back on Home reports nothing. | Issue #71 | `HealthPrivacyScreenTests` |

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
| `HealthPermissionActivity` | Asks for the permissions in a task of its own (`taskAffinity` `:health`, not in the recent apps), reports the answer and closes (issue #71). Each request clears an old request task, so the new activity gets the answer. When the user comes back to Kynex while a request still waits, the request ends with the answer of the permission states, as for a closed request. |
| `ActivityRequests` | Routes the intents from outside the app. The `VIEW_PERMISSION_USAGE` alias instance shows only the privacy screen, does not attach itself as the activity of the requests, and closes on Back. A restored alias instance closes at once. |

`MainActivity` sets `clearTaskOnLaunch`, so a launch from the launcher clears the task down to Home. It attaches itself to the permission requests each time it comes to the front. The Health Connect settings open with `FLAG_ACTIVITY_NEW_TASK`.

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

## Device checks

- Date: 2026-12-06, 14:24 to 14:37 local time.
- Device: Pixel 9a, Android 17 (API 37), locale `en-CZ`, with the Health Connect of the system.
- App: a Release build of commit `8c69cee` (`main`) with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `3b7d7402d7f29710883d97d9de14a073bb1c0753c39a554dde9702698cdadd0c`. Clean install.
- Run by: the device verification agent, with `adb` taps and screenshots. The agent read the queue and the export tables from a copy of the store, and the log with the `Kynex` tag.
- Data: synthetic workouts only. The heart rate came from 50 synthetic samples that the agent wrote into the store with SQL. See [the workout progress evidence](workout-progress.md#device-checks). The phone is the personal phone of the owner, and other apps had written exercise sessions to Health Connect. The agent did not change them, and this record shows none of them.

The numbers are the steps of [Device checks to run](#device-checks-to-run). The agent ran step 13 before step 11.

| Step | What the agent did | Result |
| --- | --- | --- |
| 1 | Finish a cycling workout with the synthetic samples. The store also has 4 other synthetic workouts. On Home, select Connect, then Allow all and Allow. | PASS. The log has `HealthAccessChanged ... granted=All`. Home shows "Health Connect has all your workouts." `health_export` has one row for each of the 5 completed workouts, and 1 heart rate record for the cycling workout. |
| 2 | In Health Connect, open App permissions, Kynex, See app data. | PASS. Exercise lists 5 sessions, one for each workout. The cycling workout is "Stationary cycling", 14:21 to 14:22. Heart rate shows one record, 14:21 to 14:22, 100 to 172 bpm. |
| 3 | Change the end of the cycling workout from 14:22 to 14:25. | PASS. `exported_revision` becomes 2. Health Connect shows 14:21 to 14:25 and still 5 sessions. An end of 14:30 was refused first, because 14:30 was in the future. |
| 4 | Delete the cycling workout in Kynex. | PASS. Health Connect lists 4 sessions, and Kynex has no heart rate data type. Kynex History still shows the sessions of the other apps, and `health_import` keeps them. |
| 5 | In Health Connect, turn off write Activity for Kynex. Android ends the Kynex process. Open Kynex and finish a Deadlift workout. | PASS. Home says "Kynex needs your permission to write workouts to Health Connect." and "Workout changes that wait: 1." The workout saves. The queue row has 0 attempts. |
| 6 | Select Allow access, then Allow all and Allow. | PASS. The queue is empty. Health Connect lists the new session 14:29 to 14:30 once. |
| 7 | Turn off write Activity again. Change the end of that workout to 14:31, so a change waits. Turn on airplane mode at 14:31:50, `am force-stop` Kynex, turn on write Activity in Health Connect, open Kynex. Turn off airplane mode at 14:32:44. | PASS. The queue is empty, and `exported_revision` is 2. Health Connect shows 14:29 to 14:31 once, and 5 sessions in all. |
| 8 | Write an exercise session with another app. | NOT RUN. The agent does not write records with another app on the personal phone of the owner. History already showed sessions of other apps, with "From" and the name of the app. PASS later on the SM-A146P. See [Sessions of another app on a device](#sessions-of-another-app-on-a-device). |
| 9 | Delete a session in another app. | NOT RUN. It changes a record of another app. PASS later on the SM-A146P. See [Sessions of another app on a device](#sessions-of-another-app-on-a-device). |
| 10 | Select Connect. On the request, select the privacy policy link. Select Back on the privacy screen. Select Allow access. | PASS. The privacy screen "Kynex and Health Connect" shows. Back shows Kynex Home. Allow access shows the request again. See [Findings](#findings). |
| 13 | Turn off each Kynex permission in Health Connect. Select Allow access on Home, then press Back on the request. | PASS. Kynex Home shows again. The Health Connect settings do not open. Home says that Kynex cannot read the sessions of other apps now. |
| 11 | Select Allow access, then Don't allow. Then select Allow access again. | The Health Connect home settings open at once after Don't allow. FAIL, see [Findings](#findings). Allow access then opens the same settings. The app does not stop. "See more health apps" opens App permissions, which lists Kynex under "Not allowed access". Kynex opens its access screen. |
| 12 | Remove the write permission after a failed attempt and read the log. | NOT RUN. Each write in this pass succeeded, so no attempt failed. |

After the run, the agent deleted all Kynex data in Health Connect from the app data screen of Kynex. The Kynex permissions stay off.

![The permission request](health-connect-sync/device-request.png)

![The privacy screen from the request](health-connect-sync/device-privacy.png)

![Home after the grant](health-connect-sync/device-up-to-date.png)

![The Kynex sessions in Health Connect](health-connect-sync/device-sessions.png)

![The Kynex heart rate record in Health Connect](health-connect-sync/device-heart-rate.png)

![The corrected session](health-connect-sync/device-corrected.png)

![The sessions after the delete](health-connect-sync/device-after-delete.png)

![The data types after the delete](health-connect-sync/device-after-delete-types.png)

![Home with the write permission removed](health-connect-sync/device-permission-needed.png)

![Home with a waiting workout](health-connect-sync/device-waiting.png)

![The waiting workout after the grant](health-connect-sync/device-regrant.png)

![The change after airplane mode and a process end](health-connect-sync/device-airplane-restart.png)

## Findings

These are the results of the device checks that differ from the expected behavior. The agent did not change the code.

1. The privacy screen stays as a second Kynex activity.
   - Steps: with no Health Connect permission, select Connect on Home. On the request, select the privacy policy link. Select Back on the privacy screen. Use the app. Then end the process, for example with `am force-stop` or by removing a permission in Health Connect. Open Kynex from the launcher.
   - Expected: Back closes the privacy screen. Kynex opens on Home.
   - Actual: Back shows Kynex Home inside `ViewPermissionUsageActivity`, the alias of `MainActivity`. `dumpsys activity activities` shows the Kynex task with `MainActivity`, the Health Connect `PermissionsActivity` and `ViewPermissionUsageActivity`. After the process ends, the launch opens the privacy screen. After a force-stop, the launch opens the old permission request with each switch off, or the Health Connect settings. The Health Connect settings that Kynex opens also stay in the Kynex task.
   - Fix (issue #71): the alias instance shows only the privacy screen and closes on Back, so the request shows again. Android puts a permission request in the task of the activity that asks, and a force-stop removes `MainActivity` but keeps the request. The request then became the root of the Kynex task. `HealthPermissionActivity` now asks in a task of its own that is not in the recent apps. `MainActivity` sets `clearTaskOnLaunch`, and the settings open in a new task. `HealthPrivacyScreenTests` and `HealthConnectManifestTests` cover the fix.
   - Device check of the first fix on the Pixel 9a with Android 17, smoke build of `1c4b901`. That build closes the alias on Back, sets `clearTaskOnLaunch` and opens the settings in a new task. The privacy screen showed with no bottom navigation. Back and the back arrow closed `ViewPermissionUsageActivity`, and the request showed again. After `am kill` with the privacy screen open, the launch removed the alias. FAIL: the launch still showed the request, because Android keeps the request above the root while it waits for its answer. After a force-stop with the request open, the request became the root of the Kynex task, and the launch showed it.
   - Device check of the request task on the Pixel 9a, smoke build with `HealthPermissionActivity`. The request and the privacy screen showed in the task `dev.danielkindl.kynex.smoke:health`. The Kynex task had only `MainActivity`. Back on the request showed Home and the "where to allow" line. After a force-stop with the request open, the launch showed Home in a new Kynex task. After `am kill` with the privacy screen open, the launch showed Home. FAIL: Connect then brought the old request task to the front with no request activity, because Android removed it with the process. The answer reached nothing, and Connect stayed busy. The final fix clears the old request task at each request, and ends a waiting request when Kynex comes to the front again.
   - Device check of the final fix on a Samsung SM-A146P with Android 15 (API 35), 2026-12-07. The Pixel 9a was not connected, so its check of the final fix is NOT RUN. The app needs API 36. The agent therefore built this smoke APK of `23f51b8` with `SupportedOSPlatformVersion` 35 and the analyzers off, as build properties only. The project file did not change. APK SHA-256 `fc3b831fde6a5781604ab8ae91527dcc063419e497713614c0447a136020bbec`. The phone had no exercise permission, so Home showed Allow access. Each step and its result:
     - Allow access: the request showed in the task `dev.danielkindl.kynex.smoke:health`. The Kynex task had only `MainActivity`. PASS.
     - The privacy link, then Back: the privacy screen showed with no bottom navigation, and Back showed the request. Back on the request showed Home with the "where to allow" line. PASS.
     - With the privacy screen open, Home, `am kill`, then a launch: Home showed in the Kynex task. Allow access then cleared the old request task and showed a new request with its own `HealthPermissionActivity`. Back showed Home, and Allow access stayed active. PASS. This is the case that failed on the second build.
     - With the request open, Home, then a launch while the process ran: Home showed, and Allow access was active, not busy. PASS.
     - With the request open, Home, `am force-stop`, then a launch: Home showed in a new Kynex task. PASS.
     - The Health Connect settings when Android shows no request: NOT RUN.
2. A deny can open the Health Connect settings at once.
   - Steps: turn off each Kynex permission in Health Connect. On Home, select Allow access and press Back on the request. Select Allow access again and select Don't allow.
   - Expected: a denied request opens no other screen. The settings open only at the next Connect or Allow access.
   - Actual: about 1 s after Don't allow, Kynex starts `android.health.connect.action.HEALTH_HOME_SETTINGS`. The log shows the start from the Kynex app ID. A probable cause: Android counts the closed request as a refusal, so it gives no rationale after the deny.
   - Fix (issue #72): Kynex decides before the request whether Android shows it. After a request, the answer is granted, denied or "no rationale", so a deny opens no other screen. `HealthPermissionRuleTests`, `HealthConnectScreenTests` and `HealthConnectManifestTests` cover the fix.
   - The rule: Android shows no request when each missing permission had a rationale before and has none now. Kynex keeps the record of each permission that had a rationale in its private preferences. It reads and saves the record before and after each request, and clears it when the user grants the permission.
   - No rationale: when no missing permission had a rationale before or after the request, the user closed the request, or Android showed none. Kynex cannot tell which, so it opens nothing and the line says where to allow the access.
   - Android flags on the Pixel 9a: a closed request sets no flag. A deny sets `USER_SET`, which gives the rationale. A second deny adds `USER_FIXED`, which removes the rationale. A request before any deny therefore also has no rationale, and Android still shows it.
   - Device check of the fix on the Pixel 9a with Android 17, smoke build of `092ad7e`, clean data. Each step: tap Connect, then the answer. A closed request: no other screen, the line says where to allow the access, and the request shows again at the next tap. The first deny: no other screen. A closed request: the request shows again. The second deny: no other screen for 6 s, and Home shows "Health Connect is off" with Connect. The next tap after `am force-stop`: Kynex opens the Health Connect settings with no request. With `USER_FIXED` set by `pm set-permission-flags` and no record: Android shows no request, Kynex opens nothing, and the line says where to allow the access. PASS.

## Sessions of another app on a device

This run covers checks 8 and 9 of [Device checks to run](#device-checks-to-run), which did not run on the Pixel 9a. It ran on Android 15 with the minimum API lowered to 35, not on API 36 or newer. The owner decides whether this result is enough for a release.

- Date: 2026-12-09, 06:52 to 06:55 in Europe/Prague.
- Device: Samsung SM-A146P, Android 15 (API 35), build `AP3A.240905.015.A2.A146PXXULEZJ3`. The owner gave the OK to use this phone.
- Apps: two Release builds of commit `0fdf583` (`main`) with `AndroidIncludeDebugSymbols=true`. Kynex needs API 36. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build.
  - `dev.danielkindl.kynex.smoke` is the app under test. APK SHA-256 `c1a4177afaf8eb3b8859c0a5c40b744b047545423e1b9d7f30c9e9a2a732091d`.
  - `dev.danielkindl.kynexother.smoke` is the other app. APK SHA-256 `acf318fc8950ee95de56fff3866e1eeacd9ed04ff79c6111255a191a04a0fe5f`. Kynex knows its own records by its package name, so the records of this build are records of another app.
- Both apps had all their Health Connect permissions. The other app already had one walk in Health Connect, which Kynex showed in History.
- Data: synthetic only.
- Run by: the agent, with `adb` taps through the accessibility tree and the store of Kynex through `run-as`.

| Step | What the agent did | Result |
| --- | --- | --- |
| 8 | In the other app, record a short running workout. It writes the session to Health Connect. Then open Kynex and History. | PASS. `health_import` gets the new record `4293387a-d9ad-38a3-9cbb-1ba72b89ad22` with the package of the other app, 06:52 to 06:53. History shows "Treadmill running" with "From Kynex" and no action. The accessibility tree gives the row the name "12/9/2026, 06:52 to 06:53. Treadmill running. Duration 0:47. From Kynex. Kynex cannot change this session." |
| 9 | In the other app, delete that workout. It deletes its session in Health Connect. Then open Kynex and History. | PASS. `health_import` no longer has the record, and History no longer shows the session. The first walk of the other app stays. |

![History with the new session of the other app](health-connect-sync/device-other-app-new-session.png)

![History after the other app deleted the session](health-connect-sync/device-other-app-after-delete.png)

Three observations:

- Both apps have the name Kynex, so History says "From Kynex" for the other app. The store tells the apps apart by the package name.
- In step 9, History was already open when Kynex came to the front. The import removed the record, but History kept the old row until the agent opened it again. A list that is on screen gets the change only at its next open.
- History lists the Kynex workouts of a date first, then the sessions of other apps. So the 06:52 session shows after the 06:40 workout.

## Known limits

- The framework API has no flag for an expired change token. The adapter reads an invalid argument error of the change log as an expired token. A device check must confirm this.
- When Android does not show an app to Kynex, History says "From another app".
- After the user denies the permission request twice, Android shows no prompt. At the next tap on Connect or Allow access, Kynex then opens the Health Connect home settings. It cannot open the permission screen of Kynex, because Android 15 and later allow only the system to open it. The user selects App permissions, then Kynex. The decision uses the rationale of Android before the request, and the record of each permission that had a rationale. A closed request is not a refusal.
- Android can fix a permission that Kynex has no record of. Kynex then asks, and Android shows nothing. Each tap then only shows where to allow the access in the line. Kynex cannot open the settings in that case, because the line is the same as after a closed request. See [Findings](#findings).
- A request that the user leaves with Home stays in its own task. It is not in the recent apps. When the user opens Kynex again, the request ends as a closed request, and the next Connect shows a new request.
- After an expired token, a session that the other app deleted while the token was expired stays in History. Only a delete in the change log is a proof of deletion. History says that older sessions can be missing or out of date.
