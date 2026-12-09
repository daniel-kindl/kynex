# Background recording evidence

This record gives the evidence for issue #13, "Recover recording sessions". It covers AC-018, AC-019 and AC-020 of the Kynex v0.6 specification in issue #5, and the REC-001 procedure. The approved plan is in [the plan comment on issue #13](https://github.com/daniel-kindl/kynex/issues/13#issuecomment-7444028615).

- Date: 2026-12-05.
- Branch: `feat/recover-recording-sessions`.
- Run by: the agent on the owner's workstation. The owner unlocked the phone and wore the sensor. The agent did the other steps.
- Data: the checks used a live heart rate broadcast and the smoke app ID `dev.danielkindl.kynex.smoke`. This record keeps no heart rate value, no sensor address and no sensor serial number.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 834 of 834 |
| Format check | PASS |
| Android host build with `-warnaserror`, and its format check | PASS |
| Device: pause and resume from the notification with no UI (AC-019) | PASS |
| Device: Finish in the notification opens the finish question, and only the confirmation finishes (AC-019) | PASS |
| Device: cold restart after a process end offers Resume, Finish and Discard, keeps the samples and shows the gap (AC-020) | PASS |
| Device: recording with the screen off, 3 minutes | PASS |
| REC-001 recorder side, 60 minutes with the screen off, Pixel 9a, Android 17 | PASS on the recorder side. See [REC-001 run](#rec-001-run). |
| REC-001 transmitter side: a separately logged 1 Hz reference sender | NOT RUN. No reference sender that logs its own transmissions was available. The run used the WHOOP 5.0 broadcast. |
| REC-001 on Android 16 (API 36) | NOT RUN. No Android 16 device was available. |
| Bluetooth permission revoked during a recording | PASS. See [Bluetooth permission revoked](#bluetooth-permission-revoked). |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

Without the transmitter log, this record cannot prove that each sent notification arrived. It proves what the recorder received and stored, and that no gap of more than 5 s appeared in the stored samples. On 2026-12-09 the owner accepted the transmitter side and Android 16 as NOT RUN and closed issue #13.

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| A recording that ended with no stop gets an interruption entry when it starts again. The outage is reported only on the same boot. Schema 12 migrates to schema 13. | AC-020 | `HeartRateCaptureTests`, `HeartRateCaptureStoreTests`, `HeartRateLedgerTests`, `HeartRateInterruptionTests` |
| The recording follows the open session. A command from the notification or from the UI starts, pauses or stops the capture and shows or hides the notification. | AC-019 | `WorkoutRecordingTests`, `SessionChangedTests`, `HeartRateScreenTests` |
| The next launch offers Resume, Finish and Discard and names when the recording stopped. Finish and Discard open the confirmation. Resume shows the gap. A pause from the notification shows in the open workout. Blocked notifications show one line. | AC-019, AC-020 | `RecoveryScreenTests`, `RecoveryViewTests`, `WorkoutAppTests` |
| The log has the service start, state changes, receive counts each minute and the stop, with the time since boot. It has no health value. | Observability | `RecordingLogTests`, `HeartRateCaptureLogTests` |

## Device checks

Device: Pixel 9a, Android 17 (API 37). App: a Release build of commit `37f499b` with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`, so that `run-as` can copy the app store. The build was installed over the earlier smoke install, so the store migrated from schema 12 to schema 13 on real data.

| Step | Result |
| --- | --- |
| Start a free workout. The recording service starts in the foreground with the type connectedDevice and shows "Workout in progress" with a chronometer, Pause and Finish. | PASS |
| Pause in the notification. The session pauses, the notification changes to "Workout paused" with Resume, and the open workout shows Paused with no input. | PASS |
| Resume. The notification changes back to "Workout in progress". | PASS |
| Force-stop the app, wait 60 s and launch it. Home shows "Unfinished workout", "Kynex stopped recording at 21:04", and Resume, Finish and Discard. | PASS |
| Resume. The workout shows "No heart rate from 21:04 to 21:05. Kynex was not recording." The log reports `outageMilliseconds=75201`. | PASS |
| Lock the screen for 3 minutes. The counts each minute are 60, 120 and 180 valid samples, all stored, with 1 connect attempt. | PASS |
| Finish in the notification. The app opens at "Finish this workout?". The session stays active until Finish workout. | PASS |
| Confirm. The service stops with `expected=True`, and the notification goes away. | PASS |

The store after the finish had schema 13. The session was completed. Its ledger events were, in order: `connected`, `interrupted`, `connected`, `stopped`. It had 349 samples. The largest step between two samples was 1536 ms, and no step was more than 5 s. The step at the interruption was 75201 ms, the same as the logged outage.

The phone was on USB power during the device checks. The 3-minute screen-off check reached the `Dozing` power state.

## REC-001 run

Date: 2026-12-05, from 21:18 to 22:18. Device: Pixel 9a, Android 17 (API 37), on USB power. Sensor: the WHOOP 5.0 heart rate broadcast, on the owner's wrist. The script started a free workout, went to the home screen and turned the screen off. Every 5 minutes, it read the power state and the foreground service.

| Check | Result |
| --- | --- |
| Foreground service at each 5-minute check, 12 of 12 | PASS |
| Power state | `Awake` at 21:23, then `Dozing` at each check from 21:28 to 22:18. The owner probably touched the phone once near the start. |
| Receive counts, 60 events, 1 each minute | PASS. The last event, 3600 s after the service start, had `valid=3600 invalid=0 stored=3600 connectAttempts=1`. |
| Status changes after `Live` | None. No reconnect, no stale value, no disconnect. |
| Stored samples at the end | 3641 samples over 3640 s. The only sensor event was `connected`. |
| Largest step between two stored samples | 1738 ms. No step was more than 2 s, so no step was more than the 5 s limit of REC-001. |
| Battery | 70% at the start and 77% at the end, on USB power. Temperature 21.8 °C and 21.7 °C. |

Each received notification was stored, and the recorder saw no gap. The run cannot show the transmitter side. A notification that the sensor sent and the phone never received leaves no trace in this record. On USB power, Android can be less strict with background work than on battery. A run on battery is NOT RUN.

## Bluetooth permission revoked

Date: 2026-12-05, after the REC-001 run, on the same open workout.

| Step | Result |
| --- | --- |
| Revoke `BLUETOOTH_CONNECT` with `pm revoke` during the recording. | Android ended the process ("permissions revoked") and removed the notification. |
| Launch the app. | Home shows "Unfinished workout", "Kynex stopped recording at 22:19", and Resume, Finish and Discard. PASS |
| Resume with the permission still off. | The app did not crash. The log has `HeartRateRecordingInterrupted outageMilliseconds=54029` and the status `PermissionDenied`. The service started in the foreground. The workout shows "No heart rate from 22:19 to 22:20. Kynex was not recording." PASS |
| Grant the permission again. | The capture went from `PermissionDenied` to `Connecting`, `Connected` and `Live` with no input. PASS |
| Finish through the confirmation. | The service stopped with `expected=True`. PASS |

The ledger of the session had these events, in order: `connected`, `interrupted`, `permission-denied`, `connected`, `stopped`. The session was completed.

## Process termination

REC-001 step 3 asks for a repeat with a process termination. The device check above force-stopped the process during a recording. The next launch did not restart the recording. It offered recovery. Resume wrote one interruption and no sample for the downtime. The ledger shows the gap and Kynex did not fill it.

## Observability

The service log events are:

- `RecordingServiceStarted` (30): the state of the session and the time since boot.
- `RecordingServiceStateChanged` (31): the new state and the time since boot.
- `RecordingServiceStopped` (32): whether the session end asked for the stop, and the time since boot. An unexpected stop logs a warning.
- `RecordingReceiveCounts` (33): each minute, the valid, invalid and stored counts and the connect attempts, with the time since boot.
- `HeartRateRecordingInterrupted` (27): a recording ended with no stop. The capture logs it when the recording starts again, or when a confirmed Finish or Discard ends a session that does not record. It has the outage in milliseconds when the interruption is on the same boot. The runs above used ID 25, which `HeartRateScanNotStarted` also uses. The review fix changed it to 27.
- `RecordingProcessStarted` (34): the time since boot when the process starts. A REC-001 run uses it to see a process end and restart.
- `RecordingServiceNotStarted` (35): Android refused the service in the foreground. A warning, with the exception type and the time since boot.

No event has a heart rate value, a sensor address or a sensor name.

## Changes after the review

The review of pull request #52 found these problems. The fixes came after the device runs above, at the commits after `d411dc3`.

- A recording service that stopped before it went to the foreground could end the app. The service now always goes to the foreground first. Without a Bluetooth permission, the app does not start the service, and a later grant starts it.
- Finish or Discard on the recovery card started the recording before the answer. The recording now starts only when the user cancels the question. A confirmed finish writes the interruption and the stop with no new link.
- Pause or Resume in the notification during a finish could stop the service. The actions now run through the recording queue.

The automated tests cover the portable part of each fix.

### Device checks of the fixes

Device: Pixel 9a, Android 17 (API 37), on USB power. App: a Release build of commit `94e8efe` with the app ID `dev.danielkindl.kynex.smoke`, installed over the earlier smoke install. The agent drove the app through `adb`. The owner unlocked the phone.

| Step | Result |
| --- | --- |
| Start a free workout. The service starts in the foreground with the type connectedDevice, and the capture goes `Live`. | PASS |
| Pause in the notification. The notification changes to "Workout paused", and the log has the state `Paused`. Resume changes it back to `Active`. | PASS |
| Force-stop, launch and select Discard on the recovery card. While the question shows, no service runs, and the log has no interruption and no capture status. | PASS |
| Cancel. The log has `HeartRateRecordingInterrupted`, then `Connecting`, `Connected` and `Live`. The service runs in the foreground. | PASS |
| Force-stop, launch, select Finish on the recovery card and confirm. The log has the interruption and no capture status, and no service starts. | PASS |
| The ledger of that completed session has the events `connected`, `interrupted`, `connected`, `interrupted`, `stopped`. It ends with `sample`, `interrupted`, `stopped`. | PASS |
| Revoke `BLUETOOTH_CONNECT` and `BLUETOOTH_SCAN`, launch and start a free workout. The workout runs, the app does not crash, no service starts, and the status is `PermissionDenied`. | PASS |
| Allow Bluetooth on the sensor screen. The service starts in the foreground, and the capture goes from `PermissionDenied` to `Live`. | PASS |
| Finish through the confirmation. The service stops with `expected=True`. | PASS |

Not run on the device: a Pause from the notification during a finish, and a service that Android starts after the session ended. The timing of both is too short to make by hand. `WorkoutRecordingTests` covers the first. The second is reasoned from the Android rule that a service from `StartForegroundService` must call `StartForeground`.

## Device checks on main

Date: 2026-12-06. Device: Pixel 9a, Android 17 (API 37), on USB power. App: a Release build of commit `89d0be2` (`main`) with the app ID `dev.danielkindl.kynex.smoke`, clean install. Sensor: the WHOOP 5.0 heart rate broadcast. The run checked that the merged code still behaves as in the runs above. It is not a REC-001 run.

| Step | Result |
| --- | --- |
| Start a free workout with no Bluetooth permission. The workout runs in the app, and no service starts. | PASS |
| Allow Bluetooth on the sensor screen. Android shows the nearby devices question. After Allow, the service starts in the foreground with `state=Active`. | PASS |
| Select the sensor. The capture goes from `NoSensor` to `Connecting`, `Connected` and `Live` with 1 connect attempt. The shade shows "Workout in progress" with the Kynex icon. | PASS |
| Android ends the process: a revoke of the exact alarm access ends it. Launch the app. Home shows "Unfinished workout" and "Kynex stopped recording at 12:11". | PASS |
| Resume. The log has `HeartRateRecordingInterrupted outageMilliseconds=25199`, and the capture goes `Live` again. The workout shows "No heart rate from 12:11 to 12:11. Kynex was not recording." | PASS |
| Finish through the question. The service stops with `expected=True`, and the notification goes away. | PASS |

The workout notification uses a low importance channel. Android shows it in the Silent group of the shade, with no status bar icon.

The REC-001 transmitter side, REC-001 on Android 16, and a REC-001 run on battery stay NOT RUN. The screen-off check was not repeated: a screen lock needs the owner to unlock the phone again.

## Known limits

- The service does not restart on its own after Android ends the process (`NotSticky`). The next launch offers recovery.
- With notifications blocked, the workout shows one line, and the service still runs. Android then hides the notification.
