# Offline workout evidence

This record gives the device evidence for issue #16, "Verify offline workouts". It covers AC-001, AC-006 (`DT`) and AC-028 of the Kynex v0.6 specification in issue #5. The large text check also covers AC-027 and AC-060.

- Date: 2026-12-06.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`, on USB power.
- App, first pass: a Release build of commit `89d0be2` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`, so that `run-as` can read the store. APK SHA-256 `8525dddbfe4641eebc24b58bf07933f142f439ebc455ebc3ff32f99c83aaa682`. Clean install.
- App, second pass: the same build options at commit `8c69cee` (`main`). APK SHA-256 `3b7d7402d7f29710883d97d9de14a073bb1c0753c39a554dde9702698cdadd0c`. Clean install. See [Second device pass](#second-device-pass).
- Run by: the device verification agent. The agent drove the app with `adb` taps and screenshots. `uiautomator dump` failed on this device ("null root node"), so the agent read each screen from a screenshot.
- Data: synthetic workouts only. The agent read the stored state from a copy of the SQLite store.

## Summary

| Check | Criteria | Result |
| --- | --- | --- |
| Strength workout in airplane mode: free start, two exercises, three sets, finish | AC-001 | PASS |
| Process end right after an acknowledged set: the set survives | AC-001 | PASS |
| Cardio workout in airplane mode: free start, walking, start, stop, distance, finish | AC-001 | PASS |
| Mixed workout in airplane mode: strength and running in one workout, finish | AC-001 | PASS in the second run, 12:31 to 12:32. In the first run, the finish came after airplane mode ended. |
| Start from a routine in airplane mode | AC-006 | PASS. In the first pass, the routine came from the store, not from the UI. See [Routine source](#routine-source). In the second pass, the routine came from Save as routine. |
| Free start in airplane mode | AC-006 | PASS |
| Repeat a completed workout on the device | AC-006 | FAIL in the first pass. The app had no Repeat action. PASS in airplane mode in the second pass. |
| Save a finished workout as a routine, restart, start the routine | AC-006 | FAIL in the first pass. The app had no Save as routine action. PASS in airplane mode in the second pass. |
| Create a routine with strength and cardio in the editor, change it, start it | AC-006, R-006 | PASS in airplane mode in the second pass. |
| Strength workout with the notification and Bluetooth permissions denied | AC-028 | PASS, with the network on, in the first pass. PASS in airplane mode in the second pass. See [Denied permissions](#denied-permissions) and [Second device pass](#second-device-pass). |
| Basic cardio workout in airplane mode with the notification and Bluetooth permissions denied | AC-028 | PASS. See [Denied permissions](#denied-permissions). |
| Data after a restart | AC-001 | PASS |
| Large text (font scale 2.0) and keyboard: the main action stays above the keyboard | AC-027, AC-060 | PASS. See [Large text](#large-text). |
| Edit a completed workout and reopen it from History | AC-001 | PASS with the network on, in the #14 run. PASS in airplane mode in the second pass. See [workout history evidence](workout-history.md#device-checks). |
| The same flows on Android 16 (API 36) | All | NOT RUN. No Android 16 device is available. |

In the first pass, AC-006 failed, because the Android UI had no entry for repeat and save as routine. Pull requests #61 and #67 added these entry paths. The second pass ran each AC-006 path on the Pixel 9a in airplane mode, and each passed. Only the Android 16 results are not run.

## Device checks

| Step | Result |
| --- | --- |
| Turn on airplane mode (`cmd connectivity airplane-mode enable`). Android reports no active network. Bluetooth stays on. | Done |
| Start a free workout. Search "squat" in the picker, select Back squat. Enter 60 kg and 5 reps. | PASS |
| Select Complete set, then `am force-stop` the app 0.6 s later. The store has the set, committed at 10:35:34.81 UTC. | PASS |
| Launch the app (cold start, 875 ms). Home shows "Unfinished workout ... Sets: 1". Resume shows Set 1 and the rest timer. | PASS |
| Add a second set and Bench press with one set. Finish through the question. The summary shows 2 exercises and 3 sets. | PASS |
| Start a routine from Workouts. Add one set of Back squat, then Running with a distance and a resistance. Stop the running and save the values. Airplane mode ended at 12:01:24, before the finish at 12:02. | PASS for the start, the set and the cardio. The finish ran with the network on. |
| Second run, 12:31:10 to 12:32:31, all in airplane mode: start the routine, one set of Back squat, Running for 30 s, finish at 12:32:30. Then end airplane mode. | PASS |
| Start a free workout. Add Walking, start it, stop it after 20 s, enter 1,5 km, finish. | PASS |
| Restart the app (force-stop and cold start, 733 ms). History shows each workout with its values. | PASS |
| Look for Repeat and Save as routine in History, the workout detail, the summary and Workouts. | FAIL. No such action. Workouts has no way to create a routine. |
| Set `font_scale` to 2.0. Start a free workout, add Back squat, type in Reps. Complete set stays above the keyboard. Restore `font_scale` 1.0. | PASS. See [Large text](#large-text). |

The airplane mode runs were short bursts: 11:34 to 11:39, 11:59 to 12:01, 12:02 to 12:03, 12:31 to 12:32 and 12:51 to 12:52 local time. After about 5 minutes in airplane mode, the Android theft protection "offline device lock" locked the phone. The agent cannot unlock the phone. A person with the phone unlocks it. So the agent kept the later runs shorter than 3 minutes. Kynex has no network code, so a longer run would test the same paths.

## Denied permissions

Second run, 12:28 to 12:30, with the network on.

| Step | Result |
| --- | --- |
| Clear the app data (`pm clear`). `dumpsys package` shows each runtime permission with `granted=false`. | Done |
| On the sensor screen, select Allow Bluetooth. Android asks for the nearby devices access. Select Don't allow. | Done |
| On the schedule screen, select Turn reminders on. Android asks for the notification access. Select Don't allow. The screen shows "Notifications are off for Kynex". | PASS |
| `dumpsys package` shows `POST_NOTIFICATIONS`, `BLUETOOTH_CONNECT` and `BLUETOOTH_SCAN` with `granted=false` and the flag `USER_SET`. | Done |
| Start a free workout, add Back squat, record 60 kg x 5. The workout shows "Notifications are off" and "No heart rate sensor is connected". | PASS |
| `dumpsys activity services` has no `RecordingService`, and `dumpsys notification` has no Kynex notification. | PASS |
| Finish through the question. The store has the completed workout and its set. | PASS |

The Health Connect permissions were not granted. The workout does not ask for them.

Third run, 12:51:13 to 12:52:50, all in airplane mode:

| Step | Result |
| --- | --- |
| Revoke `POST_NOTIFICATIONS`, `BLUETOOTH_CONNECT` and `BLUETOOTH_SCAN` with `pm revoke`. `dumpsys package` shows each with `granted=false` and `USER_SET`. The Health Connect permissions stay not granted. | Done |
| Turn on airplane mode. Start a free workout and add Walking. Start it, stop it after 20 s. | PASS |
| The workout shows "Notifications are off" and "The Bluetooth permission is off. Kynex does not record heart rate." | PASS |
| Type 1,2 in the distance box and select Save values. The workout shows 1,2 km. | PASS |
| Finish through the question at 12:52:48. The summary shows Walking, 0:20 and 1,2 km. Then turn off airplane mode. | PASS |
| `dumpsys activity services` has no `RecordingService`, and `dumpsys notification` has no Kynex notification. The store has the completed workout with `walking`, 1200 m and the start and stop instants. | PASS |

![A cardio workout in airplane mode with the permissions denied](offline-workouts/cardio-permissions-denied.png)

![A workout with the permissions denied](offline-workouts/permissions-denied.png)

## Large text

`settings put system font_scale 2.0`, then `settings get system font_scale` printed `2.0`. The configuration in `dumpsys activity a` started with `{2.0 230mcc3mnc`. After the run, `settings get system font_scale` printed `1.0`.

Android 14 and later scale large text less than small text (nonlinear font scaling). On Kynex Home, the button text is about 1.7 times as wide at 2.0 as at 1.0. The title "Kynex" is about 1.3 times as wide. The body text wraps to more lines. This agrees with the Android curve, in which 2.0 makes 14 sp text 26 sp and 30 sp text 38 sp.

![Kynex Home at font scale 1.0](offline-workouts/home-font-scale-1.png)

![Kynex Home at font scale 2.0](offline-workouts/home-font-scale-2.png)

![Large text at font scale 2.0 with the number keyboard. Complete set stays above the keyboard.](offline-workouts/large-text-keyboard.png)

## Built-in exercise names

This check is for issue #50 (AC-040), in the same run. The device locale is `en-CZ`.

| Check | Result |
| --- | --- |
| The picker lists each of the 36 built-in exercises with its English shown name and its measurement form, for example "Farmer's carry" and "Weight and time". | PASS |
| A search for "squat" finds Back squat, Front squat and Goblet squat. A search for "bench" finds Bench press and Dumbbell bench press. | PASS |
| The store keeps the snapshot name "Back squat" and the key `back-squat` on the activity. | PASS |
| A shown name in another language | NOT RUN. The app has no translated string resource yet. |

## Routine source

In the first pass, the app had no UI to create a routine. The agent wrote two synthetic routines into the store with SQL while the app was stopped: "Synthetic legs" (Back squat) and "Synthetic push" (Bench press). Workouts then listed both, and the start from a routine used the normal UI. The second pass created each routine in the app.

## Second device pass

This pass checks the entry paths of pull requests #61 and #67, and the fixes of pull request #66 for issues #63, #64 and #65. The device, the locale `en-CZ` and the method are the same as in the first pass. The display density is 356 dpi, so 1 dp is 2.225 pixels.

### Airplane mode runs

Each run stayed shorter than 3 minutes, because of the offline device lock. Times are local time, CET.

| Run | Airplane mode | Steps | Result |
| --- | --- | --- | --- |
| A | 14:14:35 to 14:16:23 | Finish a workout with Bench press 60 kg x 8, Back squat 80 kg x 5 and Running 3,1 km. Select Save as routine, type "Synthetic A", save. | PASS. The summary says "Kynex saved the routine Synthetic A. You can start it from Workouts." |
| A | | Restart the app (force-stop and cold start). Open Workouts. Select Start on "Synthetic A". | PASS. Workouts lists the routine with 3 exercises. The workout starts with Bench press, Back squat and Running in order, and with the target 60 kg x 8. |
| A | | Discard that workout. Open History, open the finished workout, select Repeat workout. | PASS. The new workout has the 3 activities in order and the target 60 kg x 8. |
| A | | Record 62,5 kg x 8 in the repeat and finish it. Open it from History, select the pencil, type a note, select Save notes, go back. | PASS. The detail shows the note. |
| B | 14:16:32 to 14:18:03 | On Workouts, select New routine, type "Synthetic B", select Create routine. In the editor, add Deadlift with the target 100 kg x 3, then add Walking. Move Walking up. | PASS. The editor shows Walking, then Deadlift with 1 target. |
| B | | Go back to Workouts and select Start on "Synthetic B". | PASS. The workout starts with Walking, then Deadlift with the target 100 kg x 3. The agent recorded one set and finished the workout. |
| C | 14:36:36 to 14:37:17 | With `POST_NOTIFICATIONS`, `BLUETOOTH_CONNECT` and `BLUETOOTH_SCAN` not granted and flagged `USER_SET`, start a free workout. Record Back squat 70 kg x 5 and finish. | PASS. The workout shows "Notifications are off". `dumpsys` shows no `RecordingService` and no Kynex notification. The store has the completed workout and its set. |
| D | 14:38:51 to 14:39:30 | On Workouts, select Repeat workout under "Repeat a workout". Record a set and finish. On the summary, select Repeat workout. Discard that workout. | PASS. Each repeat starts a workout with Back squat and the target 70 kg x 5. |

A short run from 14:35:58 to 14:36:25 had no check. The launch showed Health Connect settings in place of Kynex, so the agent ended airplane mode and started run C. See [Findings](#findings-that-are-not-a-criterion).

The Health Connect check in [the Health Connect sync evidence](health-connect-sync.md#device-checks) also used airplane mode, from 14:31:50 to 14:32:44.

![Save as routine on the summary](offline-workouts/second-save-routine.png)

![Workouts after the restart, in airplane mode](offline-workouts/second-workouts.png)

![The workout from the saved routine](offline-workouts/second-routine-start.png)

![The routine editor with Walking and Deadlift](offline-workouts/second-routine-editor.png)

![The workout from the edited routine](offline-workouts/second-routine-editor-start.png)

![The note saved in airplane mode](offline-workouts/second-history-edit.png)

![A strength workout in airplane mode with the permissions denied](offline-workouts/second-strength-denied.png)

### Fixes of pull request #66

| Issue | Check | Result |
| --- | --- | --- |
| #63 | In a Running block, type "3.1" in the distance box and select Save values. | PASS. The block shows 3,1 km. |
| #63 | Type "3,2", then "3,1", and select Save values each time. | PASS. The block shows 3,2 km, then 3,1 km. |
| #63 | Type "3..1" and select Save values. | PASS. "Check the values. Distance is a number of zero or more. Resistance is a whole number." shows right above Save values, in view. |
| #63 | Select + on a weight of 60 kg. | PASS. The box shows 62,5, and the set shows 62,5 kg x 8. |
| #64 | In the exercise picker, type "cycling". | PASS. The list shows Indoor cycling, "Time, distance and resistance". |
| #65 | Record a set of Bench press, then a set of Back squat. Force-stop the app, open it and select Resume workout. | PASS. The workout selects Back squat, Set 2, and the rest timer still runs. |

![3.1 typed with a dot gives 3,1 km](offline-workouts/decimal-point.png)

![3,2 typed with a comma gives 3,2 km](offline-workouts/decimal-comma.png)

![The error shows above Save values](offline-workouts/decimal-error.png)

![The search for cycling finds Indoor cycling](offline-workouts/cycling-search.png)

![Resume selects the second exercise](offline-workouts/resume-second-exercise.png)

## Findings that are not a criterion

First pass. Pull request #66 fixed these, and the second pass confirms each fix.

- Number format: with the device locale `en-CZ`, the distance box rejects "3.1" and accepts "3,1". The number keyboard shows a "." key. The error status shows at the top of the screen, out of view, so Save values seems to do nothing.
- Search: the picker hides the cardio kinds when the search box has text. A search for "cycling" finds nothing.
- Resume: after a process end, Resume selects the first exercise, not the exercise of the last set.

Second pass:

- Kynex starts Health Connect screens in its own task. After the Kynex process ends, the Kynex icon can open a Health Connect screen or the Kynex privacy screen, not Home. The [Health Connect sync evidence](health-connect-sync.md#findings) gives the steps.

## Not run

| Item | Reason |
| --- | --- |
| Android 16 (API 36) | No Android 16 device is available. |
| Long airplane mode runs | The offline device lock locks the phone after about 5 minutes. |
