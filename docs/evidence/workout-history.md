# Workout history evidence

This record gives the evidence for issue #14, "Correct workout history". It covers AC-011, AC-012, AC-013 and AC-024 of the Kynex v0.6 specification in issue #5. The plan is in [the plan comment on issue #14](https://github.com/daniel-kindl/kynex/issues/14#issuecomment-7447102662).

- Date: 2026-12-06.
- Branch: `feat/14-history-corrections`.
- Run by: the agent on the owner's workstation. Nobody was at a device. The [device checks](#device-checks) ran on 2026-12-06, and the [zone change on a device](#zone-change-on-a-device) ran on 2026-12-08.
- Data: synthetic workouts and synthetic heart rate values in the tests only. This record keeps no health data.

## Summary

| Item | Result |
| --- | --- |
| Portable restore in locked mode | PASS |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1340 of 1340, in 6 full runs in a row and 10 more runs of the UI tests |
| Format check | PASS |
| Repository checks | PASS |
| Headless UI tests: targets, names, edit box labels, focus, 200% text | PASS |
| Android host build with `-warnaserror`, and its format check | PASS |
| Device checks of History, the correction, the delete and a restart (Pixel 9a, Android 17) | PASS. See [Device checks](#device-checks). |
| Device: the heart rate ledger stays the same after a time correction | PASS. See [Raw observations](#raw-observations). |
| A zone change on a device (Pixel 9a, Android 17) | PASS on 2026-12-08. See [Zone change on a device](#zone-change-on-a-device). |
| Device checks on Android 16 | NOT RUN |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

## What the change does

- A completed workout keeps a revision. It is 1 when the workout starts, and each correction adds 1.
- The user corrects a completed workout from History: the date and times, the notes, the exercises, the sets and the cardio values. Each save is one transaction.
- A new start moves the whole workout. A new end moves the end of the last active period. The pauses stay. An end at or before the start is on the next day.
- Kynex stores the UTC offset of the start of each workout. When the zone of the device gave that offset at the start, the device is in the zone of the workout. History then shows each instant of the workout in that zone. A correction reads a typed time in it. A new date takes the offset of the zone on that date. In another zone, History and the correction use the stored offset. So a later change of the device zone does not move the date or the times.
- At a daylight saving change, a typed time that the clock skips moves later by the skipped time. A typed time that the clock shows twice is the first of the two. A time that the user did not change keeps its seconds.
- A date before 2000 or after 2099 shows a status and changes nothing.
- The screens ask the clock for the zone at each read. The Android host clears the cached zone of .NET when the device zone changes.
- The heart rate ledger never changes when the times change. The inclusion window, which selects the samples inside the active periods, moves with the times.
- A delete asks first. Confirm removes the workout, its sets and its heart rate ledger, and keeps a tombstone with the identifier, the next revision and the delete time. The tombstone has no health data. Kynex cannot undo a delete.
- Schema step 14 adds the revision, the notes and the UTC offset. Schema step 15 adds the tombstone table and two triggers. One trigger refuses a new workout with a deleted identifier. The other refuses a heart rate delete when the workout has no tombstone.

## Tests for each criterion

| Criterion | What the tests prove | Tests |
| --- | --- | --- |
| AC-011 (`IT`) | For each kind of correction, before and after fixtures of each table show that only rows of the corrected workout change, only in the tables of that kind. The heart rate ledger and the other workout of the day stay the same. Each correction survives a restart. A failed correction changes nothing. The detail and History show the new values, also the recalculated active and paused time. | `WorkoutCorrectionTests`, `WorkoutCorrectionRowTests`, `WorkoutCorrectionStoreTests`, `WorkoutCorrectionScreenTests` |
| AC-012 (`UT`, `IT`) | A corrected time moves the inclusion window and keeps each ledger entry with its receipt time, value and sensor. | `HeartRateWindowTests.ACorrectedTimeMovesTheWindowAndKeepsEachLedgerEntry`, `WorkoutTimeStoreTests.ACorrectedTimeKeepsEachHeartRateEntryAndMovesTheInclusionWindow` |
| AC-013 (`UI`) | Delete, and a remove in the correction, ask a named question with a danger action. The delete question names the date and the start time. Cancel, Android back and a failed delete change no row of the store, also no heart rate entry. Confirm shows History without the workout. | `WorkoutDeletionScreenTests`, `WorkoutCorrectionScreenTests.ARemovedActivityAsksFirstAndCancelChangesNothing`, `WorkoutCorrectionScreenTests.ARemovedSetAsksFirstAndBackChangesNothing` |
| AC-013 (`IT`) | A confirmed delete removes each row and keeps one tombstone with the next revision. A deleted identifier cannot come back. A heart rate entry goes only with its workout. A failed delete changes nothing. A migration from schema 14 keeps each workout. | `WorkoutDeletionStoreTests` |
| AC-024 (`UT`) | Two workouts on one day are one date, newest first. A workout across midnight is on the date of its start. A workout keeps its date and times when the device is later in another zone. In a zone with daylight saving time, a time that the spring change skips moves later by one hour, a time that the autumn change shows twice is the first of the two, and the end of a workout across the autumn change shows its own clock time. | `WorkoutCalendarTests`, `WorkoutZoneTests` |
| AC-024 (`UI`) | History shows one heading for each local date. A row and the detail show "(next day)" for an end after midnight. The date stays after a zone change, and Home shows a zone change at the next read. A correction to a summer date stores the summer offset. The spring change, the autumn change, a workout across midnight and the autumn change, and a correction after a zone change store the expected instants. A date-only correction keeps the seconds. | `HistoryScreenTests`, `HistoryViewTests.AWorkoutAcrossMidnightShowsTheNextDayInItsRow`, `WorkoutDetailTests.TheDetailOfAWorkoutAcrossMidnightShowsTheEndOnTheNextDay`, `WorkoutCorrectionZoneTests`, `RecoveryScreenTests.HomeReadsTheZoneOfTheDeviceEachTimeItShows` |

The tombstone part of AC-013 covers only the local state. Health Connect sync (#18) and backup (#19) will read the revision and the tombstones. Those issues own the sync tombstone checks.

## Headless UI tests

`tests/Kynex.App.Tests` renders each screen with Avalonia.Headless, Skia and the Inter font.

| Check | Criteria | Test |
| --- | --- | --- |
| Each control that takes input in History, the detail and the correction is at least 48 x 48 dp and has an accessible name. Each edit box names its visible label. | AC-027, AC-056, AC-061 | `TargetAudit.Run` in `HistoryViewTests` and `WorkoutCorrectionViewTests`, at 320 dp and 411 dp |
| With 200% text, no text is cut off and the targets stay in the window. | AC-060 | `TheCorrectionMeetsTheTargetAndTextRules`, `TheDeleteQuestionTakesTheFocusAndHidesTheDetail` |
| A question takes the focus and hides the screen behind it from a screen reader. Cancel returns to the screen. | AC-060, AC-063 | `ARemoveQuestionTakesTheFocusAndCancelReturnsToTheForm`, `TheDeleteQuestionTakesTheFocusAndHidesTheDetail` |
| The cardio inputs, a status and the picker in the correction meet the target rules. | AC-027, AC-059 | `TheCardioValuesAStatusAndThePickerMeetTheTargetRules` |
| The correction shows the shown name of a built-in exercise. | AC-040 | `ExerciseNameTests.TheCorrectionShowsTheResourceNameInItsActivitiesAndItsPicker` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at each capture of History, the detail, the correction and the questions. At 200% text the delete question is taller than a 320 x 640 dp window. The question now scrolls, and the focus on Cancel brings Cancel into view.

## Review fixes

The independent review at `be3f57c` gave CHANGES-REQUESTED with 14 findings. Each fix has a test. For a code fix, the test failed before the fix.

| Finding | Fix | Test |
| --- | --- | --- |
| Q-H1 | A date before 2000 or after 2099 shows a status. Before, 12/31/9999 ended the app. | `ADateOrTimeThatIsNotValidShowsAStatusAndChangesNothing` |
| S-M1 | A typed time is read in the zone of the workout, with the rule for the daylight saving changes. | `WorkoutZoneTests`, `WorkoutCorrectionZoneTests` |
| S-M3, R-L1 | The screens read the zone at each use. The Android host clears the cached zone after a zone change. | `HomeReadsTheZoneOfTheDeviceEachTimeItShows` |
| T-M1 | A test reads a typed time after a zone change. It fails when the correction uses the device zone. | `AfterAZoneChangeATypedTimeIsReadInTheOffsetOfTheWorkout` |
| T-L1 | An unchanged hour and minute keep the seconds. | `ADateOnlyChangeKeepsTheSecondsOfTheStartAndTheEnd` |
| S-L1 | The delete question names the date and the start time. | `DeleteAsksANamedQuestionWithADangerAction` |
| S-M2 | A theory compares the rows for each kind of correction. | `WorkoutCorrectionRowTests` |
| S-L2 | Cancel, back and a failed delete compare the whole store. | `WorkoutDeletionScreenTests` |
| S-L3 | The detail and History show the recalculated active and paused time. | `ATimeCorrectionRecalculatesTheActiveAndThePausedTime` |
| Q-L1 | `Confirmation.Destructive` builds the question of the detail and of the correction. | The existing question tests |
| Q-L2 | The unused tombstone read is removed. The tests read the table. | `WorkoutDeletionStoreTests` |
| Q-L3 | The correction commands get a narrow runner. `SessionResults` holds the shared results. | The existing command tests |
| Q-L4 | History keeps its rows only in `Days`. | The existing History tests |

The re-review at `f54f863` found two more problems:

| Finding | Fix | Test |
| --- | --- | --- |
| N-H1 | The delete tests read the store before the capture wrote the stop entry of the finished workout, so CI read 3 entries and the test expected 2. The test helpers now wait for the recording and then the capture after a start and after a completion. The test expects the settled ledger. Before the fix, 5 runs of the class failed 1 to 3 tests each. | `TheStoreComparisonSeesTheRowsOfTheWorkoutAndItsLedger` |
| N-L1 | A test changes only the end of a workout that starts in the second copy of the repeated autumn hour. The start keeps its instant. Without the rule, the start moved one hour earlier. | `AStartThatTheUserDidNotChangeKeepsItsInstantInTheSecondCopyOfTheRepeatedHour` |

## Device checks

- Date: 2026-12-06.
- Device: Pixel 9a, Android 17 (API 37), zone Europe/Prague (UTC+1).
- App: a Release build of commit `89d0be2` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`. Clean install, schema 16.
- Run by: the device verification agent, with `adb` taps and screenshots. After each save, the agent read the store through `run-as`.
- Data: three synthetic workouts on one day: strength (11:34 to 11:37), mixed from a routine (11:59 to 12:02) and walking (12:02 to 12:03). The [offline workout evidence](offline-workouts.md) gives the airplane mode times. The correction and the delete ran with the network on.

| Step | Result |
| --- | --- |
| History shows one heading "Sunday, 6 December 2026" with three rows, newest first. | PASS |
| Edit the mixed workout. Set the start to 10:00 and the end to 10:45, then Save date and time. The store has 09:00 to 09:45 UTC and revision 2. | PASS |
| Type the notes "Synthetic note" and save. The store has the notes and revision 3. | PASS |
| Correct Set 1 of Back squat from 3 to 5 reps. The store has 70 kg x 5 and revision 4. | PASS |
| Change the running resistance from 4 to 6, and add 140 bpm average and 165 bpm peak. The store has the values and revision 5. | PASS |
| Change the date to 05/12/2026. The store has 2026-12-05 09:00 to 09:45 UTC and revision 6. The set and the cardio period moved with the workout. | PASS |
| The detail shows the date, 10:00 to 10:45, active time 45:00, the notes, 70 kg x 5 and the cardio values. History shows the workout under "Saturday, 5 December 2026". | PASS |
| Open the walking workout and select Delete workout. The question is "Delete the workout of 06/12/2026 at 12:02?" with a red Delete workout and Cancel. | PASS |
| Cancel, then Android back. The workout is in History and in the store. The store has no tombstone. | PASS |
| Delete and confirm. History no longer shows the workout. The store has no session row and no cardio row for it, and one tombstone with revision 2. | PASS |
| Force-stop and launch the app. History shows the corrected workout under Saturday and no deleted workout. The detail shows each corrected value. | PASS |

The save buttons of the correction show no confirmation on the screen. The detail after Back shows the new values.

The images below come from a second run at 12:29 to 12:34, with two synthetic workouts.

![History before a time correction](workout-history/device-history-before.png)

![History after the correction to 12:00 to 12:05. The list order changes.](workout-history/device-history-after.png)

![The delete question of the second run. Cancel kept the workout, and the store had no tombstone.](workout-history/device-delete-question.png)

In the second run, the agent opened this question on the 12:29 workout and selected Cancel. Then the store had no tombstone, and History still showed the workout.

## Zone change on a device

The owner allowed a short zone change of the Pixel 9a on 2026-12-08. The agent turned off the automatic zone, set the zone, and then set Europe/Prague and the automatic zone again.

- Date: 2026-12-08, 18:29 to 18:35 in Europe/Prague (UTC+1).
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`.
- App: a Release build of commit `68f93b3` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`, so that `run-as` can read the store. APK SHA-256 `b0c51dfe2498ce0874b67ba6d0fe3ebf50dd0fdc928ebc864339ef13d78f1bd2`. Clean install.
- Run by: the agent, with `adb` taps, screenshots and the store through `run-as`.
- Zone commands: `settings put global auto_time_zone 0` and `service call alarm 3 s16 <zone>`. Before and after the run the phone had the zone Europe/Prague and `auto_time_zone` 1.
- Data: synthetic workouts only.

| Step | Result |
| --- | --- |
| In Europe/Prague, record a strength workout (18:30 to 18:31) and a walking workout (18:31 to 18:32). History shows "Tuesday, 8 December 2026" with both. The store has the offset +60 minutes for each. | PASS |
| Set the zone to Pacific/Auckland (UTC+13). The phone shows 06:33 on 9 December. History still shows both workouts under "Tuesday, 8 December 2026", at 18:30 to 18:31 and 18:31 to 18:32. | PASS |
| The detail of the strength workout shows 08/12/2026, 18:30 to 18:31. The correction screen shows the same date and times. | PASS |
| Record a new workout in Pacific/Auckland. It shows 09/12/2026, 06:33 to 06:34, and History shows it under "Wednesday, 9 December 2026". The store has the offset +780 minutes. So the app reads the new zone. | PASS |
| In Pacific/Auckland, correct the start of the strength workout to 18:00. The store has `2026-12-08T17:00:00Z` and revision 2. So the typed time uses the offset of the workout, not the zone of the phone. | PASS |
| Set Europe/Prague again. History shows the corrected workout at 18:00 to 18:31 on Tuesday, and the Auckland workout at 06:33 to 06:34 on Wednesday, in its own offset. | PASS |

The app process ran through both zone changes with no restart. The Android receiver clears the cached zone of .NET. It worked on the device, because each screen that the agent opened after a change used the new zone.

![History in Pacific/Auckland: the workouts of 8 December keep their date and times, and a new workout is on 9 December](workout-history/device-zone-auckland-history.png)

![The detail in Pacific/Auckland keeps 08/12/2026, 18:30 to 18:31](workout-history/device-zone-auckland-detail.png)

![History after the phone is in Europe/Prague again](workout-history/device-zone-prague-after.png)

## Raw observations

Second run, 2026-12-06. The agent recorded a mixed workout from a routine with the WHOOP 5.0 broadcast as the sensor, 12:31 to 12:32. Then the agent read the ledger of the workout with `run-as` and `sqlite3`. The hash is a SHA-256 of all ledger columns of all rows, in sequence order.

| Read | Revision | Entries | Samples | Events | SHA-256 of the rows |
| --- | --- | --- | --- | --- | --- |
| Before the correction | 1 | 80 | 78 | `connected`, `stopped` | `aa0fdc7b2d78eac4168a2bf647f1656cf7027c8fbf87077e325da0afa084fa4a` |
| After the start 12:00 and end 12:05 were saved in the UI | 2 | 80 | 78 | `connected`, `stopped` | `aa0fdc7b2d78eac4168a2bf647f1656cf7027c8fbf87077e325da0afa084fa4a` |

The active period moved to 11:00 to 11:05 UTC. Each ledger row stayed the same, with its receipt time, value and sensor. The record keeps no heart rate value and no sensor address. `HeartRateWindowTests` and `WorkoutTimeStoreTests` cover the moved inclusion window.

## Not run

| Item | Reason |
| --- | --- |
| Device checks on Android 16 (API 36) | No Android 16 device is available. |
| TalkBack speech | A person must listen to the questions and the status announcements. |
| Mutation tests | The run did not take place for this change. |

## Known limits

- Kynex stores a UTC offset, not a zone name. When the device is in another zone than the workout, Kynex does not know the zone of the workout. History and the correction then use the fixed stored offset, also for a new date in another season.
- Kynex finds the zone of a workout by its offset at the start. Two zones with the same offset on that day look the same. A correction then uses the rules of the device zone.
- A workout from before schema step 14 has no stored offset. Kynex shows it in the current zone of the device.
- A delete is final. Kynex keeps no copy of the deleted workout.
