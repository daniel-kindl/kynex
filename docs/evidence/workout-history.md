# Workout history evidence

This record gives the evidence for issue #14, "Correct workout history". It covers AC-011, AC-012, AC-013 and AC-024 of the Kynex v0.6 specification in issue #5. The plan is in [the plan comment on issue #14](https://github.com/daniel-kindl/kynex/issues/14#issuecomment-7447102662).

- Date: 2026-12-06.
- Branch: `feat/14-history-corrections`.
- Run by: the agent on the owner's workstation. Nobody was at a device.
- Data: synthetic workouts and synthetic heart rate values in the tests only. This record keeps no health data.

## Summary

| Item | Result |
| --- | --- |
| Portable restore in locked mode | PASS |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1001 of 1001 |
| Format check | PASS |
| Repository checks | PASS |
| Headless UI tests: targets, names, edit box labels, focus, 200% text | PASS |
| Android host build | NOT RUN, the change does not touch `src/Kynex.Android` |
| Device checks | NOT RUN |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

## What the change does

- A completed workout keeps a revision. It is 1 when the workout starts, and each correction adds 1.
- The user corrects a completed workout from History: the date and times, the notes, the exercises, the sets and the cardio values. Each save is one transaction.
- A new start moves the whole workout. A new end moves the end of the last active period. The pauses stay. An end at or before the start is on the next day.
- Kynex stores the UTC offset of the start of each workout. History shows each workout in that offset, so a later change of the device zone does not move its date or times.
- The heart rate ledger never changes when the times change. The inclusion window, which selects the samples inside the active periods, moves with the times.
- A delete asks first. Confirm removes the workout, its sets and its heart rate ledger, and keeps a tombstone with the identifier, the next revision and the delete time. The tombstone has no health data. Kynex cannot undo a delete.
- Schema step 14 adds the revision, the notes and the UTC offset. Schema step 15 adds the tombstone table and two triggers. One trigger refuses a new workout with a deleted identifier. The other refuses a heart rate delete when the workout has no tombstone.

## Tests for each criterion

| Criterion | What the tests prove | Tests |
| --- | --- | --- |
| AC-011 (`IT`) | Each kind of correction changes only its rows and the revision of its workout. A correction of one workout does not change another workout of the same day. Each correction survives a restart. A failed correction changes nothing. The detail shows the new values after a correction. | `WorkoutCorrectionTests`, `WorkoutCorrectionStoreTests`, `WorkoutCorrectionScreenTests` |
| AC-012 (`UT`, `IT`) | A corrected time moves the inclusion window and keeps each ledger entry with its receipt time, value and sensor. | `HeartRateWindowTests.ACorrectedTimeMovesTheWindowAndKeepsEachLedgerEntry`, `WorkoutTimeStoreTests.ACorrectedTimeKeepsEachHeartRateEntryAndMovesTheInclusionWindow` |
| AC-013 (`UI`) | Delete, and a remove in the correction, ask a named question with a danger action. Cancel and Android back change nothing: the revision stays and no tombstone exists. Confirm shows History without the workout. | `WorkoutDeletionScreenTests`, `WorkoutCorrectionScreenTests.ARemovedActivityAsksFirstAndCancelChangesNothing`, `WorkoutCorrectionScreenTests.ARemovedSetAsksFirstAndBackChangesNothing` |
| AC-013 (`IT`) | A confirmed delete removes each row and keeps one tombstone with the next revision. A deleted identifier cannot come back. A heart rate entry goes only with its workout. A failed delete changes nothing. A migration from schema 14 keeps each workout. | `WorkoutDeletionStoreTests` |
| AC-024 (`UT`) | Two workouts on one day are one date, newest first. A workout across midnight is on the date of its start. A workout keeps its date and times when the device is later in another zone. | `WorkoutCalendarTests` |
| AC-024 (`UI`) | History shows one heading for each local date. A row and the detail show "(next day)" for an end after midnight. The date stays after a zone change. | `HistoryScreenTests`, `HistoryViewTests.AWorkoutAcrossMidnightShowsTheNextDayInItsRow`, `WorkoutDetailTests.TheDetailOfAWorkoutAcrossMidnightShowsTheEndOnTheNextDay` |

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

## Not run

| Item | Reason |
| --- | --- |
| Device checks of History, the correction and the delete | No Android 16 device was available. The brief for this work said not to use the Pixel 9a. The Samsung phone has Android 15 (API 35), and Kynex needs API 36, so the app does not install. The minimum SDK stays at 36. No emulator was started. The headless UI tests are the visual check. |
| A zone change on a device | Not run for the same reason. `WorkoutCalendarTests` and `HistoryScreenTests` change the zone of the test clock. |
| TalkBack speech | No device. A person must listen to the questions and the status announcements. |
| Mutation tests | The run did not take place for this change. |

## Known limits

- Kynex stores a fixed UTC offset, not a zone name. A typed time in a correction uses the offset of the stored start. A correction can move a workout across a daylight saving change. The workout then keeps the old offset, so the shown time can be one hour from the local clock time of that day.
- A workout from before schema step 14 has no stored offset. Kynex shows it in the current zone of the device.
- A delete is final. Kynex keeps no copy of the deleted workout.
