# Routine entry paths evidence

This record gives the evidence for the "Work" part of issue #16, "Verify offline workouts". That part adds the Android entry paths for routine starts, routine editing, repeat and save as routine. The device pass in PR #62 found that the app had no screen for these commands. This change adds the screens. It covers AC-006 (`UI` and `IT`) of the Kynex v0.6 specification in issue #5. The routine editor traces to R-006, D-006 and D-047 (editable targets), and to the use cases UC-01 and UC-02. AC-007 is about an active workout, so this record does not claim it. The plan is in [the plan comment on issue #16](https://github.com/daniel-kindl/kynex/issues/16#issuecomment-7456612156).

- Date: 2026-12-06.
- Branch: `feat/16-routine-entry-paths`.
- Run by: the agent on the owner's workstation. Nobody was at a device.
- Data: the tests use synthetic routines and workouts only. No device ran the app, so this record keeps no device data.

## Summary

| Item | Result |
| --- | --- |
| Portable restore in locked mode | PASS |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1959 of 1959 after the merge of `main` |
| Format check | PASS |
| Repository checks: maps, context, dashes, project writing, links and consumer | PASS |
| AC-006: repeat, save as routine and start from a routine in the UI (`UI`, `IT`) | PASS in the headless tests. |
| AC-006: the same paths on a phone in airplane mode (`DT`) | PASS on the Pixel 9a with Android 17. See [the offline workout evidence](offline-workouts.md#second-device-pass). |
| R-006, D-047, UC-01: add, remove and reorder the strength and cardio activities of a routine, and change their targets and rest (`UI`, `IT`) | PASS in the headless tests. |
| AC-013 and AC-063: a remove and a delete ask first, and Cancel or back changes nothing (`UI`) | PASS in the headless tests. The tombstone part of AC-013 does not apply to a routine. See [Decisions](#decisions). |
| AC-062: a refused change shows its message next to the control that caused it, in view (`UI`) | PASS in the headless tests. |
| AC-058: back closes an overlay first, and back from the editor returns to Workouts (`UI`) | PASS in the headless tests. |
| AC-027, AC-056 and AC-060: 48 dp targets, names that contain the visible label, labelled boxes, focus, 200% text at 320 dp (`UI`) | PASS in the headless tests. |
| Android host restore, build and format check | PASS in the CI job `Android host`. Not run locally. |
| TalkBack speech | NOT RUN |
| Android 16 | NOT RUN. No Android 16 device is available. |

## What the change does

- The summary after Finish and the detail from History have Repeat workout and Save as routine.
- Workouts offers a repeat of the newest finished workout, because the specification puts repeat on Workouts. It reads only that workout, not the full history. A failed read of it still shows the routines.
- Save as routine asks for a name in a sheet. Kynex removes the spaces at the start and the end. An empty name shows an error and saves nothing. A failed save keeps the sheet and the typed name. After the save, the screen says where the routine is.
- Workouts has New routine. It asks for a name, creates an empty routine and opens it in the routine editor. A routine row opens the editor, and Start starts a workout from the routine.
- The routine editor renames the routine and deletes it after a question. It adds an exercise or a cardio kind from the exercise picker, moves an activity up or down, and removes an activity after a question. For a selected strength activity, it adds, changes and removes targets in the display unit. It also sets the rest after each set, or goes back to the default. A cardio activity of a routine has no targets and no rest. After a move or a select, the focus stays on the same action of the same activity. A refused change shows its message next to the control that caused it.
- A new Core command deletes a routine with its strength and cardio activities and its targets in one transaction. A workout from the routine does not change, because no workout row refers to a routine. Kynex refuses to delete a routine that the weekly schedule plans, and says to remove it from the schedule first. The change has no schema step.

## Decisions

The plan gives each decision. These change what the user sees:

- A routine that the weekly schedule plans is not deleted. The specification does not settle this. The schedule is separate from the routines, so Kynex does not change the schedule or the reminders on its own.
- Rename and delete are in the editor, not on the list row. Each row has two actions, so it stays readable at 320 dp with the largest font.
- A routine delete keeps no tombstone. Routines do not go to Health Connect. BK-001.1 and BK-001.4 show a missing ID in an import as an addition in the preview. So a backup merge never brings a routine back without telling the user. Kynex has no backup archive before #19, so no archive can hold a routine that a delete removes now. Issue #19 must decide whether the backup merge needs a routine tombstone.

## Tests for each criterion

| Criterion | What the tests prove | Tests |
| --- | --- | --- |
| AC-006 repeat | Repeat on the summary, the detail and Workouts starts a workout with the activities in order and the recorded sets as targets. The finished workout keeps its revision, periods and sets. Back from the new workout does not end it. With a workout open, Repeat opens that workout. | `RepeatAndSaveTests` |
| AC-006 save as routine | A routine with the name, the activities and the targets is stored. It starts a workout with the same targets after a restart. An empty name and a failed save store nothing. | `RepeatAndSaveTests` |
| R-006, D-047, UC-01 | An exercise from the picker becomes the last activity. Move up and down change the stored order. A remove asks first. Targets are added, changed and removed in pounds. An invalid target or rest shows a status. Each change is in the store after a restart. A workout from the edited routine gets the new order and targets, and an earlier workout does not change. A cardio kind becomes the last activity with no targets or rest, and it moves. | `RoutineEditorTests`, `RoutineEditorCardioTests` |
| Create, rename, delete | New routine opens the editor. Rename stores the name. A delete asks first. Cancel and back keep the routine. Confirm deletes it and returns to Workouts. A planned routine stays. | `RoutineListTests` |
| Delete in the store | A delete removes only the routine rows, also the cardio rows. A planned routine, an unknown routine and a failed write change nothing. | `RoutineDeletionTests` |
| Repeat on Workouts | Workouts reads only the newest finished workout. A failed read of it keeps the routine list. The read starts no write transaction. | `RepeatAndSaveTests`, `ListQueryTests` |
| Views | Each new screen and state meets the target and name rules and fits at 320 dp and 411 dp, and at 200% text at 320 dp. Each overlay takes the focus. When it closes, the focus goes back to the control that opened it. Back from the editor puts the focus on the routine row. A move or a select keeps the focus on the same action of the activity. A refused delete, target or rest shows its message in view, as an assertive live region. Each button name contains its visible label. | `RepeatAndSaveViewTests`, `RoutineViewTests`, `RoutineEditorViewTests` |

## Visual verification

The headless tests save each capture to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. Git ignores them. The agent looked at these captures: `Detail-saved-320-100`, `Routine-name-error-320-200`, `Routines-320-200`, `Routine-editor-320-100`, `Routine-editor-320-200`, `Routine-editor-411-100` and `Routine-rest-error-320-200`. The first captures at 200% text showed words cut in the middle in the routine row and the activity row. The rows now put their actions under the name, and the captures show whole words.

| Check | Result |
| --- | --- |
| 320 dp and 411 dp renders of each new screen and state | PASS, headless |
| 200% text at 320 dp, no clipped text | PASS, headless |
| Touch targets of 48 x 48 dp and accessible names | PASS, headless |
| Focus into each overlay and back, and after a move or a select | PASS, headless |
| Each message of a refused change in the viewport | PASS, headless |
| Contrast | PASS. The views use only the existing tokens, which the token contrast tests check. |
| Android 17 render on the Pixel 9a | PASS at 100% text. See [the offline workout evidence](offline-workouts.md#second-device-pass). |
| TalkBack speech | NOT RUN |

## Device checks

The second device pass ran the AC-006 paths of issue #16 on the Pixel 9a in airplane mode. Each path passed. The pass saved a routine, restarted the app and started the routine. It used Repeat on the detail, on Workouts and on the summary. It also made a new routine with strength and cardio in the editor. The [offline workout evidence](offline-workouts.md#second-device-pass) gives the steps and the screenshots. Android 16 is NOT RUN.
