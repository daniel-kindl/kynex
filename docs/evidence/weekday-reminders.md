# Weekday reminders evidence

This record gives the evidence for issue #17, "Add weekday reminders". It covers AC-022 and AC-023 of the Kynex v0.6 specification in issue #5. It covers use case UC-08 and the decisions D-007 and D-008. The approved plan is in [the plan comment on issue #17](https://github.com/daniel-kindl/kynex/issues/17#issuecomment-7448340735).

- Date: 2026-12-06.
- Branch: `feat/17-weekday-reminders`.
- Run by: the agent on the owner's workstation.
- Data: the tests use synthetic routines and workouts only. No device ran the app, so this record keeps no device data.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1384 of 1384 after the merge of `main`. See [the test runs](#test-runs). |
| Format check | PASS |
| Android host restore, build with `-warnaserror`, and format check | PASS |
| Repository checks: maps, context, dashes, project writing, links and consumer | PASS |
| AC-022: moving or skipping an occurrence changes no routine and no workout (`IT`, `UI`) | PASS in the headless tests. |
| AC-023: reminders are off by default (`DT`) | PASS in the headless tests. NOT RUN on a device. |
| AC-023: no alert for a done occurrence or an open workout (`DT`) | PASS in the headless tests. NOT RUN on a device. |
| AC-023: the alarm is set again after a restart and after a clock change (`DT`) | PASS in the headless tests, with the platform as a fake. NOT RUN on a device. |
| Device: a real restart sets the alarm again | NOT RUN |
| Device: a notification shows at the set time, and the notification permission prompt works | NOT RUN |
| Device: the exact alarm access on Android 16 and 17 | NOT RUN |
| Device: a change of the clock or the time zone on a phone | NOT RUN |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

AC-023 is a device criterion. It stays open until the device checks run. The device checks are NOT RUN for these reasons.

- The Pixel 9a is the reference device, and the brief for this work does not allow its use.
- The other available phone runs Android 15 (API 35). The app needs API 36, so the phone cannot install it.
- The owner does not allow the Android emulator, because it makes the workstation slow.

The procedure for the device checks is in [the device checks to run](#device-checks-to-run).

## Test runs

After the merge of `main`, the solution tests passed 1384 of 1384. Before the merge, the branch alone had 1075 tests.

Three earlier full runs each had 1 failed test, and the same tests passed in the next run. The agent captured the error of one failure: `IOException: Directory not empty` while a test removed its database folder. The cause was a reminder check that a schedule change started in the background and that still wrote a file. The harness and the app test workspace now wait for those checks before they remove the folder. After that fix, the full solution passed 6 runs in a row. The agent did not capture the error of the other two failures. They are probably the same fault.

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| The schedule rules: one assignment for a routine on a weekday, a move, a skip for one date, a move that clears the skips, and the validation of a time. | AC-022 | `WeeklyScheduleTests` |
| The reminder planner decides the due reminders and the next one from the state, the instant and the time zone. It covers a gap and an overlap of daylight saving time, the late tolerance, a skipped date, a done date and an open workout. | AC-023 | `ReminderPlannerTests` |
| The store keeps the assignments, the times, the skips and the switch after a reopen. A move, a skip and a remove change no routine and no workout. A migration from schema 13 keeps the routines and the workouts. | AC-022 | `ScheduleCommandsTests` |
| The reminder check shows a reminder once, also for a repeated alarm and for two checks at once. It sets the alarm for the next reminder after a restart and after a change of the clock or the time zone. | AC-023 | `ReminderCoordinatorTests` |
| An active or paused workout and a completed workout on the date suppress the reminder. A blocked notification, a failed show, a store failure and a fault of the platform each give a stored or reported outcome. | AC-023 | `ReminderDecisionTests` |
| The log has an event for each alarm outcome, decision and failure, with the trigger. It never has a routine name. | Observability | `ReminderLogTests` |
| The weekly schedule screen plans, moves, skips and removes with a question. It validates the time, toggles the reminders, asks for the notification permission and shows a store failure. Back closes the sheet, then the question, then the screen. | AC-022, AC-023 | `ScheduleScreenTests` |
| Home lists the routines for today that are not skipped and not done, hides them while a workout is open, and opens the schedule. | UC-08 | `HomePlannedTests` |
| The schedule, its sheets and Home meet the 48 dp target rule, have accessible names, fit at 320 dp, 411 dp and 200 percent text, and move the focus in order. | AC-027, AC-060 | `ScheduleViewTests` |
| The manifest has the permissions that the reminders need, and the receiver listens to each broadcast that loses or changes the alarms. The receiver is not exported. | AC-023 | `ReminderManifestTests` |
| The app checks the reminders when it starts. | AC-023 | `WorkoutAppReminderTests` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at these captures: `Schedule-320x640-100`, `Schedule-320x640-200`, `Schedule-320x2600-200`, `Schedule-411x914-100`, `Schedule-time-error-100` and `Home-planned-200`. The first look found two faults at 200 percent text. A title broke inside a word. A Start button left no room for the reminder text. Both were fixed, and the captures were checked again.

## Android host

The host has an alarm scheduler, a notifier, a broadcast receiver and an access object for the notification permission. They only adapt the platform. The reminder decisions are in portable code.

- The scheduler asks for an exact alarm when the app has the exact alarm access. If not, or if the platform refuses, it asks for an inexact alarm. If the platform refuses that too, the outcome is `Rejected`.
- The receiver handles the alarm, the restart and the update of the app. It also handles a change of the clock or the time zone, and a change of the exact alarm access. Each runs the same check. A change of the time zone clears the cached zone first.
- The notification uses its own channel. The lock screen shows a text with no routine name. The notification opens the app.
- The manifest has `RECEIVE_BOOT_COMPLETED` and `SCHEDULE_EXACT_ALARM`. It does not have `USE_EXACT_ALARM`, because that permission is only for alarm clock and calendar apps.

The build and the format check of the host passed. The generated manifest has the receiver with its five broadcast filters and with `exported` set to false. No device ran the host.

## Observability

The reminder log uses these events. No event has a routine name or a health value.

| Id | Name | Level | When |
| --- | --- | --- | --- |
| 40 | `ReminderAlarmSet` | Information | The host set an exact alarm. |
| 41 | `ReminderAlarmInexact` | Warning | The host set an inexact alarm, so the reminder can come late. |
| 42 | `ReminderAlarmRejected` | Error | The platform refused the alarm request. |
| 43 | `ReminderNoneNext` | Debug | No reminder is next. |
| 44 | `ReminderDecided` | Information | Kynex stored the decision for an occurrence. |
| 45 | `ReminderShown` | Information | The notification showed. |
| 46 | `ReminderNotShown` | Warning | The notification was blocked or failed. |
| 47 | `ReminderStoreFailed` | Warning | The store failed during the check. It has the exception. |
| 48 | `ReminderFault` | Warning | The platform raised an unexpected fault. It has the exception type and no message. |

## Decisions made in place of the owner

The owner was not in the session. The agent made these choices. Each one is easy to change.

- The app asks for `SCHEDULE_EXACT_ALARM` and falls back to an inexact alarm. The other choice, `USE_EXACT_ALARM`, is for alarm and calendar apps.
- A reminder can show up to 30 minutes after its time, but only after an alarm, a restart or a change of the clock. An edit or a launch never shows a reminder whose time has passed.
- An occurrence is done when a completed workout started on its local date. A workout has no link to a routine, so any completed workout counts.
- A skip belongs to one date. A move to another weekday clears the skips of the assignment.
- Reminders are off by default. Kynex keeps a decision for 14 days.
- When the notifications are blocked at the due time, Kynex stores the decision and does not show the reminder later.
- The lock screen shows a generic text. The routine name shows only when the phone is unlocked.
- The schedule screen has its own words. It says "scheduled", not "planned", because the glossary lists "plan" as a word to avoid for a routine.

## Order of the work

The plan listed the screen before the Android host. The agent built the Android host first. The new arguments of the app services would not compile in the host without it, and a commit that does not compile is not reviewable.

## Device checks to run

An owner or an agent with a device on API 36 or newer runs these checks. Use synthetic routines only.

1. Install the app. Put a routine on today with a reminder two minutes ahead. Turn the reminders on. Allow the notifications.
2. Wait. Check that one notification shows at the set time and that the log has `ReminderShown`.
3. Open the notification. Check that the app opens.
4. Put a routine on today with a reminder two minutes ahead. Restart the phone before that time. Check that the notification shows once after the restart.
5. Start a workout, wait for the time, and check that no notification shows.
6. Turn the exact alarm access off in the Android settings. Check that the log has `ReminderAlarmInexact`.
7. Change the time zone. Check that the next reminder moves to the new local time.
8. Block the notifications of Kynex. Check that the schedule screen says so and that no notification shows.

## Known risks

- The platform behavior of the alarm, the broadcasts and the notification is not run on a device. The fakes follow the documented API.
- A phone maker can stop an app that the user does not open for a long time, and then it gets no alarm. The reminder check runs again when the user opens the app.
- Android can delay an inexact alarm. The log says when the host used one.
- The schema step number 14 can change when issue #14 merges first.
