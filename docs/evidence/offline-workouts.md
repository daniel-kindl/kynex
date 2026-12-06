# Offline workout evidence

This record gives the device evidence for issue #16, "Verify offline workouts". It covers AC-001, AC-006 (`DT`) and AC-028 of the Kynex v0.6 specification in issue #5. The large text check also covers AC-027 and AC-060.

- Date: 2026-12-06.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`, on USB power.
- App: a Release build of commit `89d0be2` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`, so that `run-as` can read the store. APK SHA-256 `8525dddbfe4641eebc24b58bf07933f142f439ebc455ebc3ff32f99c83aaa682`. Clean install.
- Run by: the device verification agent. The agent drove the app with `adb` taps and screenshots. `uiautomator dump` failed on this device ("null root node"), so the agent read each screen from a screenshot.
- Data: synthetic workouts only. The agent read the stored state from a copy of the SQLite store.

## Summary

| Check | Criteria | Result |
| --- | --- | --- |
| Strength workout in airplane mode: free start, two exercises, three sets, finish | AC-001 | PASS |
| Process end right after an acknowledged set: the set survives | AC-001 | PASS |
| Cardio workout in airplane mode: free start, walking, start, stop, distance, finish | AC-001 | PASS |
| Mixed workout in airplane mode: strength and running in one workout, finish | AC-001 | PASS in the second run, 12:31 to 12:32. In the first run, the finish came after airplane mode ended. |
| Start from a routine in airplane mode | AC-006 | PASS. The routine came from the store, not from the UI. See [Routine source](#routine-source). |
| Free start in airplane mode | AC-006 | PASS |
| Repeat a completed workout on the device | AC-006 | FAIL. The app has no Repeat action. |
| Save a finished workout as a routine, restart, start the routine | AC-006 | FAIL. The app has no Save as routine action. |
| Strength workout with the notification and Bluetooth permissions denied | AC-028 | PASS, with the network on. This run did not use airplane mode. The cardio run below covers both conditions together. A strength run in airplane mode with the permissions denied is NOT RUN. See [Denied permissions](#denied-permissions). |
| Basic cardio workout in airplane mode with the notification and Bluetooth permissions denied | AC-028 | PASS. See [Denied permissions](#denied-permissions). |
| Data after a restart | AC-001 | PASS |
| Large text (font scale 2.0) and keyboard: the main action stays above the keyboard | AC-027, AC-060 | PASS. See [Large text](#large-text). |
| Edit a completed workout and reopen it from History | AC-001 | PASS with the network on, in the #14 run. NOT RUN in airplane mode. See [workout history evidence](workout-history.md#device-checks). |
| The same flows on Android 16 (API 36) | All | NOT RUN. No Android 16 device is available. |

AC-006 stays open. The core has the repeat and save as routine commands, and the `IT` tests of #9 cover them. The Android UI has no entry for them. Issue #16 lists these entry paths under "Work".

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

The app has no UI to create a routine. The agent wrote two synthetic routines into the store with SQL while the app was stopped: "Synthetic legs" (Back squat) and "Synthetic push" (Bench press). Workouts then listed both, and the start from a routine used the normal UI.

## Findings that are not a criterion

- Number format: with the device locale `en-CZ`, the distance box rejects "3.1" and accepts "3,1". The number keyboard shows a "." key. The error status shows at the top of the screen, out of view, so Save values seems to do nothing.
- Search: the picker hides the cardio kinds when the search box has text. A search for "cycling" finds nothing.
- Resume: after a process end, Resume selects the first exercise, not the exercise of the last set.

## Not run

| Item | Reason |
| --- | --- |
| Android 16 (API 36) | No Android 16 device is available. |
| Long airplane mode runs | The offline device lock locks the phone after about 5 minutes. |
| Save as routine and Repeat on the device | The app has no UI for them. |
| Editing and History reopen in airplane mode | The #14 run did them with the network on. Kynex has no network code. |
