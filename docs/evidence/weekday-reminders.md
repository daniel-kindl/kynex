# Weekday reminders evidence

This record gives the evidence for issue #17, "Add weekday reminders". It covers AC-022 and AC-023 of the Kynex v0.6 specification in issue #5. It covers use case UC-08 and the decisions D-007 and D-008. The approved plan is in [the plan comment on issue #17](https://github.com/daniel-kindl/kynex/issues/17#issuecomment-7448340735).

- Date: 2026-12-06.
- Branch: `feat/17-weekday-reminders`.
- Run by: the agent on the owner's workstation.
- Data: the tests use synthetic routines and workouts only. The [device checks](#device-checks) of 2026-12-06 also use synthetic routines.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1559 of 1559 at the merge of #57. PASS, 1707 of 1707 on 2026-12-06 at `6ddefd8`, after #59. See [the test runs](#test-runs). |
| Format check | PASS |
| Android host restore, build with `-warnaserror`, and format check | PASS |
| Repository checks: maps, context, dashes, project writing, links and consumer | PASS |
| AC-022: moving or skipping an occurrence changes no routine and no workout (`IT`, `UI`) | PASS in the headless tests. |
| AC-023: reminders are off by default (`DT`) | PASS in the headless tests and on the Pixel 9a (A1, B3). |
| AC-023: no alert for an open workout (`DT`) | PASS in the headless tests and on the Pixel 9a (A4). The setup used SQL. |
| AC-023: no alert for a done occurrence (`DT`) | PASS in the headless tests. NOT RUN on the Pixel 9a, because SQL step A2 removed the done state for part A. PASS at planning time on the SM-A146P, Android 15 (D1). See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| AC-023: the alarm is set again after a package update (`DT`) | PASS on the Pixel 9a (A3). |
| AC-023: the alarm is set again after a reboot and after a clock change (`DT`) | PASS in the headless tests, with the platform as a fake. PASS on the SM-A146P, Android 15 (D3, D4, D5). See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| AC-023: a late alarm of an inexact alarm still shows (`DT`) | PASS in the headless tests and on the Pixel 9a (A5). The alarm for 11:53 showed at 11:57, inside its window. |
| AC-023: a lost reminder is stored and logged (`DT`) | PASS in the headless tests. NOT RUN on a device. |
| AC-023: a launch keeps a reminder that is pending today, with no second alert (`DT`) | PASS in the headless tests and on the Pixel 9a (A5, A7). An edit is PASS in the headless tests only. |
| The schedule screen says when the platform rejected the alarm (`UI`) | PASS in the headless tests. |
| Device: a notification shows once at the set time, and opens the app | PASS on the Pixel 9a (A5 to A7). The setup used SQL. |
| Device: the notification permission prompt, Allow and Don't allow | PASS on the Pixel 9a (B4, C1). |
| Device: the exact alarm access on Android 17: grant broadcast with no app open, grant with the app open, revoke | PASS on the Pixel 9a (C3, B1, B2). |
| Device: the exact alarm access on Android 16 | NOT RUN. No Android 16 device is available. |
| Device: a real reboot sets the alarm again | PASS on the SM-A146P, Android 15 (D3). NOT RUN on the Pixel 9a. See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| Device: a change of the clock or the time zone on a phone | PASS on the SM-A146P, Android 15 (D4, D5). NOT RUN on the Pixel 9a. See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| Device: the schedule screen says that the notifications are blocked | PASS on the Pixel 9a (C1). |
| Device: a due reminder while the notifications are blocked, and a Reminders channel that is off | NOT RUN |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

AC-023 is a device criterion. The [device checks](#device-checks) give the results of 2026-12-06 on the Pixel 9a. The reboot, the clock change and a done occurrence ran on 2026-12-09 on the SM-A146P. See [the SM-A146P run](#device-checks-on-the-sm-a146p).

## Test runs

On 2026-12-06, the device verification agent ran the solution tests at `6ddefd8` (pull request #62, after #59). They passed 1707 of 1707. The counts below are from the work on #17.

The solution tests passed 1559 of 1559 in 5 runs in a row. These runs came after the review fixes and the merge of `main`. That merge brought schema steps 14 and 15 of issue #14.

Three earlier full runs each had 1 failed test, and the same tests passed in the next run. The agent captured the error of one failure: `IOException: Directory not empty` while a test removed its database folder. The cause was a reminder check that a schedule change started in the background and that still wrote a file. The harness and the app test workspace now wait for those checks before they remove the folder. After that fix, the full solution passed 6 runs in a row, and it passed 5 more runs after the review fixes. The agent did not capture the error of the other two failures. They are probably the same fault.

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| The schedule rules: one assignment for a routine on a weekday, a move, a skip for one date, a move that clears the skips, and the validation of a time. | AC-022 | `WeeklyScheduleTests` |
| The reminder planner decides the due reminders and the next one from the state, the instant and the time zone. It covers a gap and an overlap of daylight saving time, the late tolerance of 70 minutes, a reminder that is too late, a reminder that stays next after a launch or an edit, a skipped date, a done date and an open workout. It also finds the reminders that an edit armed after their time. | AC-023 | `ReminderPlannerTests` |
| The store keeps the assignments, the times, the skips and the switch after a reopen. A move, a skip and a remove change no routine and no workout. A migration from schema 15 keeps the routines and the workouts. | AC-022 | `ScheduleCommandsTests` |
| Each committed change says when the user made it and which reminders it armed. | AC-023 | `ScheduleChangeArmingTests` |
| The reminder check shows a reminder once, also for a repeated alarm and for two checks at once. It sets the alarm for the next reminder after a restart and after a change of the clock or the time zone. A late alarm shows inside 70 minutes, and a later one is dropped once, stored and logged. A launch or an edit of another assignment keeps the reminder that is pending today. An edit that arms a reminder after its time stores no alert. A change of the time zone after the alert gives no second alert. The check keeps the outcome of its last alarm request. | AC-023 | `ReminderCoordinatorTests` |
| An active or paused workout and a completed workout on the date suppress the reminder. A blocked notification, a failed show, a store failure and a fault of the platform each give a stored or reported outcome. The store keeps each kind of decision. | AC-023 | `ReminderDecisionTests` |
| The log has an event for each alarm outcome, decision and failure, with the trigger. A dropped reminder is a warning. It never has a routine name. | Observability | `ReminderLogTests` |
| The weekly schedule screen plans, moves, skips and removes with a question. It validates the time and refuses 24:00, toggles the reminders, asks for the notification permission, shows a line when the platform rejected the alarm, and shows a store failure. Back closes the sheet, then the question, then the screen. | AC-022, AC-023 | `ScheduleScreenTests`, `ValueFormatterTests` |
| Home lists the routines for today that are not skipped and not done, hides them while a workout is open, and opens the schedule. | UC-08 | `HomePlannedTests` |
| The schedule, its sheets, the rejected alarm line and Home meet the 48 dp target rule, have accessible names, fit at 320 dp, 411 dp and 200 percent text, and move the focus in order. | AC-027, AC-060 | `ScheduleViewTests` |
| The manifest has the permissions that the reminders need, and the receiver listens to each broadcast that loses or changes the alarms. The receiver is not exported. These tests read the source text of the host, because the host is outside the solution. They guard the structure and do not run Android code. | AC-023 | `ReminderManifestTests` |
| The app checks the reminders when it starts and each time it comes to the front, also after Android took back the exact alarm access with no broadcast. | AC-023 | `WorkoutAppReminderTests` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at these captures: `Schedule-320x640-100`, `Schedule-320x640-200`, `Schedule-320x2600-200`, `Schedule-411x914-100`, `Schedule-time-error-100` and `Home-planned-200`. The first look found two faults at 200 percent text. A title broke inside a word. A Start button left no room for the reminder text. Both were fixed, and the captures were checked again.

## Android host

The host has an alarm scheduler, a notifier, a broadcast receiver and one requester for the notification permission. They only adapt the platform. The reminder decisions are in portable code.

- The scheduler asks for an exact alarm when the app has the exact alarm access. If not, or if the platform refuses, it asks for an inexact alarm. If the platform refuses that too, the outcome is `Rejected`, and the schedule screen says so.
- The receiver handles the alarm, the restart and the update of the app. It also handles a change of the clock or the time zone, and the grant of the exact alarm access. Each runs the same check. A change of the time zone clears the cached zone first.
- Android sends the exact alarm broadcast only when the user allows the access. When the user takes the access back, Android cancels the alarms and sends nothing. The app checks the reminders each time it comes to the front, and the check then sets an inexact alarm. Until the user opens Kynex, no reminder shows.
- The notification uses its own channel. The lock screen shows a text with no routine name. The notification opens the app. A channel that the user turned off counts as blocked before the check stores its decision.
- One requester asks for the notification permission for the workout notification and for the reminders. It asks on the UI thread, shares a pending request, and refreshes the workout notification after each answer.
- The manifest has `RECEIVE_BOOT_COMPLETED` and `SCHEDULE_EXACT_ALARM`. It does not have `USE_EXACT_ALARM`, because that permission is only for alarm clock and calendar apps.

The build and the format check of the host passed. The generated manifest has the receiver with one intent filter that has five actions, and with `exported` set to false. No device ran the host.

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
| 49 | `ReminderDroppedTooLate` | Warning | A reminder came more than 70 minutes after its time, or its alarm was lost, so the user got no alert. It has no routine name. |

## Decisions made in place of the owner

The owner was not in the session. The agent made these choices. Each one is easy to change.

- The app asks for `SCHEDULE_EXACT_ALARM` and falls back to an inexact alarm. The other choice, `USE_EXACT_ALARM`, is for alarm and calendar apps.
- A reminder can show up to 70 minutes after its time, when an alarm, a restart or a change of the clock runs the check. Android can delay an inexact alarm by up to 60 minutes, and 10 minutes is the margin. One tolerance for these triggers keeps the result the same when two checks run in a different order. An example is a change of the clock and the alarm. A later reminder is dropped, stored as too late and logged as a warning.
- A launch or an edit does not show a reminder. It keeps a reminder that is pending today as the next one, so that the alarm shows it at once. An edit that arms a reminder after its time, for example a new time earlier today, stores that reminder as already past and shows nothing.
- A reminder time of 24:00 is refused, like any text that is not a time from 00:00 to 23:59. The shared time parser of the app reads 24:00 as midnight, and a workout time keeps that reading. The reminder time has its own parser.
- An occurrence is done when a completed workout started on its local date. A workout has no link to a routine, so any completed workout counts.
- A skip belongs to one date. A move to another weekday clears the skips of the assignment.
- Reminders are off by default. Kynex keeps a decision for 14 days.
- When the notifications are blocked at the due time, Kynex stores the decision and does not show the reminder later.
- The lock screen shows a generic text. The routine name shows only when the phone is unlocked.
- The schedule screen has its own words. It says "scheduled", not "planned", because the glossary lists "plan" as a word to avoid for a routine.

## Order of the work

The plan listed the screen before the Android host. The agent built the Android host first. The new arguments of the app services would not compile in the host without it, and a commit that does not compile is not reviewable.

## Device checks

- Date: 2026-12-06.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`, zone Europe/Prague, on USB power.
- App: a Release build of commit `89d0be2` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`. Clean install. The app did not have the exact alarm access, so it used inexact alarms.
- Run by: the device verification agent, with `adb`, screenshots, logcat (tag `Kynex`), `dumpsys alarm`, `dumpsys notification` and the store through `run-as`.

The run has three parts. Part A used SQL for its setup. Parts B and C used only the app UI, `appops` and `pm`.

### Part A: delivery and suppression, 11:42 to 11:58

The app has no UI to create a routine. Also, the theft protection of the phone locked the screen at 11:39, and the agent cannot unlock it. So the agent stopped the app and wrote the setup into the store with SQL. The table gives each SQL step and the check that needed it.

| SQL setup | Check that needed it |
| --- | --- |
| A1. Routine "Synthetic legs", its assignment on Sunday at 11:47, and `reminders_enabled` 1. | A3, A4 |
| A2. The completed strength workout of the day (11:34) set to discarded. | A4 and A5. Without it, the occurrences of the day were done, and the check decides `completed` for each. |
| A3. The open indoor cycling workout set to discarded, its open period and its cardio period closed. | A5. The phone was locked, so the agent could not end the workout in the UI. |
| A4. Routine "Synthetic push" and its assignment on Sunday at 11:53. | A5 |
| A5. The workout of A2 set back to completed, at 11:58. | The History checks of #14. |

`pm grant` gave the notification permission before step A3.

| Step | Result |
| --- | --- |
| A1. After the clean install, the store has no `schedule_setting` row. | PASS |
| A2. The open workout of A4 is the indoor cycling workout. The agent started it in the UI at 11:39. | Done |
| A3. After SQL step A1, install the same APK again (`MY_PACKAGE_REPLACED`) and start the activity. The log has `ReminderAlarmInexact` with `trigger=Restart` and `trigger=Launch`. `dumpsys alarm` has the alarm for 11:47 with a window of about 3 minutes. | PASS |
| A4. At 11:47:11, the alarm runs. The log has `ReminderDecided ... WorkoutOpen`. No notification shows. The store has the decision `workout-open`. | PASS |
| A5. After SQL steps A3 and A4, start the activity. The alarm is for 11:53. At 11:57:06, the alarm runs. The log has `ReminderDecided ... Shown` and `ReminderShown`. `dumpsys notification` has one notification on the `reminders` channel with the visibility `PRIVATE` and a public version. | PASS |
| A6. A person with the phone unlocked it at about 11:57. The owner was present in the session. The agent did not unlock the phone. The shade shows "Time to train" and "Synthetic push is scheduled for today." | PASS |
| A7. Open the notification. MainActivity comes to the front, and the notification goes away. The launch check runs and shows no second notification. | PASS |

Because of SQL step A2, part A has no device result for "no alert for a done occurrence". The step removed the done state on purpose.

### Part B: settings and the exact alarm access, 12:11 to 12:14

| Step | Result |
| --- | --- |
| B1. Grant the exact alarm access (`appops set ... SCHEDULE_EXACT_ALARM allow`) with the app open in the front. The log has `ReminderAlarmSet ... trigger=Launch`, and `dumpsys alarm` has an exact alarm with `exactAllowReason=permission`. | PASS for a grant while the app is open |
| B2. Revoke the access (`appops set ... default`). Android ends the process and sends no broadcast. Launch the app. The log has `ReminderAlarmInexact ... trigger=Launch`. | PASS |
| B3. `pm clear`, launch, open the schedule. The screen shows "Reminders are off" and "Turn reminders on". | PASS |
| B4. Turn reminders on with no notification permission. Android shows "Allow Kynex to send you notifications?". Allow. The screen shows "Reminders are on", and the store has `reminders_enabled` 1. | PASS |

### Part C: denied notifications, the schedule screen and the grant broadcast, 12:28 to 12:35

Part C started from `pm clear`. SQL wrote only the routine "Synthetic legs", because the app has no UI to create a routine.

| Step | Result |
| --- | --- |
| C1. Turn reminders on and select Don't allow at the notification question. The schedule screen shows "Reminders are on" and "Notifications are off for Kynex. Allow them in the Android settings to get a reminder." | PASS |
| C2. On the schedule screen, add "Synthetic legs" on Monday and set the time 07:30. The store has weekday 1 and 450 minutes. `dumpsys alarm` has the alarm for 2026-12-07 07:30 with a window of 1 hour. The image below shows this state. | PASS |
| C3. Press Home and end the process with `am kill`. `pidof` finds no process. Grant the exact alarm access. A new process starts with no activity. The log has `ReminderAlarmSet ... trigger=Launch`. `dumpsys alarm` has the 07:30 alarm with `window=0` and `exactAllowReason=permission`. The top activity stays the launcher. | PASS |
| C4. Revoke the access again (`appops set ... default`). | Done |

The receiver maps the grant broadcast to the trigger name `Launch`. In C3, no launch ran, so the broadcast set the exact alarm.

### Not run

| Step | Result |
| --- | --- |
| Reboot the phone and check that the reminder shows once. | NOT RUN |
| Change the time zone with `adb` and check that the next reminder moves. | NOT RUN |
| A reminder that is due while the notifications are blocked, and a Reminders channel that is off. | NOT RUN |

The reboot and the zone change are NOT RUN. The Pixel 9a is the owner's personal phone, and it runs other apps that must keep running. After a reboot, Android keeps those apps stopped until the owner unlocks the phone. A zone change can also affect them. The rules of the lead for this run did not allow a reboot or a zone change of the owner's personal phone.

The inexact alarm showed the reminder 4 minutes after its time, inside the 70 minute tolerance.

![The weekly schedule on the Pixel 9a after step C2: reminders on and Synthetic legs on Monday at 07:30](weekday-reminders/device-schedule.png)

## Device checks on the SM-A146P

These checks ran the steps that the Pixel 9a run left open. They are a done occurrence, a reboot, a time zone change and a clock change. They are steps 4 and 8 of [Device checks to run](#device-checks-to-run), and a clock change.

- Date: 2026-12-09, 07:10 to 07:36 in Europe/Prague.
- Device: Samsung SM-A146P, Android 15 (API 35), build `AP3A.240905.015.A2.A146PXXULEZJ3`, no screen lock, on USB power. The owner gave the OK to use this phone, to restart it and to change its settings.
- App: a Release build of commit `0fdf583` (`main`) with the app ID `dev.danielkindl.kynex.smoke` and `AndroidIncludeDebugSymbols=true`. APK SHA-256 `c1a4177afaf8eb3b8859c0a5c40b744b047545423e1b9d7f30c9e9a2a732091d`. Kynex needs API 36. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. The build ran with `-warnaserror` and gave 0 warnings.
- Run by: the agent, with `adb` taps through the accessibility tree, logcat (tag `Kynex`), `dumpsys alarm`, `dumpsys notification` and the store through `run-as`.
- Data: synthetic only. The routine "Synthetic legs" came from a synthetic workout with Save as routine, so no SQL made it.
- The result is on Android 15 with the minimum API lowered to 35, not on API 36 or newer. The owner decides whether it is enough for a release.

| Step | Result |
| --- | --- |
| D1. The phone has completed workouts today, Wednesday. Turn reminders on and allow the notifications. Put "Synthetic legs" on Wednesday with a reminder at 07:15. | PASS. The alarm is for 2026-12-16 07:15, next Wednesday, not for today. The planner arms only an occurrence on a date with no completed workout. At 07:16, Kynex had no notification. Exact alarms were not allowed yet, so the alarm was inexact, with a window of 1 hour. An alarm that fires on a date with a workout ran only in the headless tests. |
| D2. Delete the completed workouts of today at 07:18. Allow the exact alarm access with `appops`. | Setup step, no criterion. Kynex logged `trigger=Launch` at 07:18:08. The grant broadcast and the app coming to the front both give this trigger, so the log does not show which one it was. The 07:15 occurrence then had no workout and no decision, and it was inside the tolerance of 70 minutes. So Kynex set an alarm for it, which fired at once. At 07:18:13, the log has `ReminderDecided ... Shown`, `ReminderShown` and `trigger=Alarm`. This is the designed late reminder. |
| D3. SQL setup, with the app stopped: delete the decision of today and set the reminder to 07:32. Kynex allows one assignment of a routine on a day, so the agent could not add a second one. Start the app, then restart the phone at 07:20. | PASS. Before the restart, the alarm is for today 07:32. The phone finished the start at 07:20:54. At 07:21:06, the log has `ReminderAlarmSet ... trigger=Restart`, and `dumpsys alarm` has the 07:32 alarm again. At 07:32:01, the log has `ReminderDecided ... Shown` and `ReminderShown`, once. `dumpsys notification` has one Kynex notification on the `reminders` channel, and the store has one decision, shown at 06:32:00 UTC. The log also has `trigger=Restart` at 07:19:48, when the agent started the app after the SQL setup. Kynex maps the boot broadcast and the package update broadcast to this trigger. The run did not show which broadcast came. |
| D4. Turn off the automatic time zone and set the zone to Europe/London with `cmd alarm set-timezone`. | PASS. The log has `ReminderAlarmSet ... trigger=ClockChanged`. The next alarm moved from 07:32 in Prague (epoch 1797402720000) to 07:32 in London (epoch 1797406320000), one hour later. The agent then set Europe/Prague and the automatic time zone again. |
| D5. Put "Synthetic legs" on Thursday with a reminder at 07:40. Turn off the automatic time and set the clock to Thursday 07:39 with `cmd alarm set-time`. | PASS. The log has `ReminderAlarmSet ... trigger=ClockChanged` at 07:39:00. At 07:40:00, the log has `ReminderDecided ... Shown` and `ReminderShown`, and a notification for Thursday shows. The agent then set the clock to the time of the workstation and turned the automatic time on. |

![The reminder after the restart in D3](weekday-reminders/device-reminder-after-reboot.png)

After the run, the agent reset the exact alarm access and removed the smoke app. Each changed setting then had its value from before the run. The clock of the phone matched the workstation to the second.

## Device checks to run

The checks above ran steps 1 to 3 (part A), 5 (A4), 6 (B2) and 7 (C3), and the screen part of step 9 (C1). Steps 4 and 8 ran on the SM-A146P, Android 15, with the minimum API lowered to 35. See [the SM-A146P run](#device-checks-on-the-sm-a146p). Steps 10, 11 and the rest of step 9 stay to run on a device on API 36 or newer. Use synthetic routines only.

1. Install the app. Put a routine on today with a reminder two minutes ahead. Turn the reminders on. Allow the notifications.
2. Wait. Check that one notification shows at the set time and that the log has `ReminderShown`.
3. Open the notification. Check that the app opens.
4. Put a routine on today with a reminder two minutes ahead. Restart the phone before that time. Check that the notification shows once after the restart.
5. Start a workout, wait for the time, and check that no notification shows.
6. Turn the exact alarm access off in the Android settings, then open Kynex. Check that the log has `ReminderAlarmInexact`. Android sends no broadcast for the revoke, so the check runs when the app comes to the front.
7. Turn the exact alarm access on again. Check that the log has `ReminderAlarmSet` without opening Kynex, because Android sends the broadcast for a grant.
8. Change the time zone. Check that the next reminder moves to the new local time.
9. Block the notifications of Kynex. Check that the schedule screen says so and that no notification shows.
10. Turn off only the Reminders channel in the Android settings. Check that the log has no `ReminderShown` and that the decision is `Blocked`.
11. Start a workout, then turn the notification permission on. Check that the workout notification shows without a restart of the service.

## Known risks

- The reboot, the clock change and the zone change ran only on the SM-A146P with Android 15. A blocked channel did not run on a device. The fakes follow the documented API for it.
- A phone maker can stop an app that the user does not open for a long time, and then it gets no alarm. The reminder check runs again when the user opens the app.
- Android can delay an inexact alarm. The log says when the host used one. A reminder that comes more than 70 minutes late is dropped, and the log has event 49.
- When the user takes the exact alarm access back, Android cancels the alarms and sends no broadcast. No reminder shows until the user opens Kynex, which then sets an inexact alarm.
- The reminders use schema step 16. Issue #14 took steps 14 and 15, and the step was renumbered after that merge.
- The host classes have no unit test, because the host is outside the solution. The source text tests guard their structure only. The device checks cover part of their behavior.
