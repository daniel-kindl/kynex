# Screen matrix on the Pixel 9a

This page records the device render of the Kynex screens and states on the reference device (AC-066). It also records device checks of AC-009, AC-036, AC-040, AC-057, AC-059, AC-061, AC-062 and AC-063. The [evidence ledger](ledger.md) gives the result of each criterion.

## Run

- Date: 2026-12-10. Run by: the agent, through `adb`. Nobody used the phone during the run.
- Device: Pixel 9a, Android 17 (API 37), 1080 x 2424 px. By the owner decision of 2026-12-10, the Pixel 9a stands for the Android 16 reference device.
- App: a Release build of commit `67a05a0` (`main`), built with `--no-incremental`. The app ID is `dev.danielkindl.kynex.smoke`. APK SHA-256 `539c06503093c077a081873818b0c3acc5fabd4f88c21fc8f6e39fafa260b283`. `aapt2` showed the smoke app ID and no `debuggable` flag. The SHA-256 of the installed APK was the same.
- Data: a clean install with synthetic data only: one strength set, one short cardio activity and one routine. No runtime permission was granted. The agent uninstalled the app after the run.
- Phone settings: the agent saved the display size, the font scale, the animation scales and the rotation before the run. After the run, it set each one back. A read-back showed the saved values.
- Screenshots: the agent cut off the status bar of each screenshot. `uiautomator dump` fails on this phone ("null root node"), so the agent read each screen from its screenshot.

## Widths

| Width | How | Screenshots |
| --- | --- | --- |
| 485 dp | The owner's display size (density 356) | The files that start with `485-` |
| 320 dp, the narrowest supported width | `wm density 540` | The files that start with `320-` |
| 1089 dp, landscape | Density 356, the phone turned | [485-landscape-strength](screen-matrix/485-landscape-strength.png) |

## Screens and states

| Screen and state | Result | Screenshot |
| --- | --- | --- |
| Home, no workout | PASS | [485-home](screen-matrix/485-home.png) |
| Workouts, no routine | PASS. The text gives the next action, with Start free workout and New routine. | [485-workouts-empty](screen-matrix/485-workouts-empty.png) |
| Progress, no finished workout | PASS. The text gives the next action. | [485-progress-empty](screen-matrix/485-progress-empty.png) |
| History, no finished workout | PASS. The text and Start free workout. | [485-history-empty](screen-matrix/485-history-empty.png) |
| Active strength, one completed set, rest running | PASS. The exercise, the set inputs, the sets and Complete set come before the heart rate and the times. The completed set has a check icon and its values. Heart rate shows "Unavailable" with a reason, not a value. | [485-strength](screen-matrix/485-strength.png) |
| Active strength, paused | PASS. The subtitle is "Paused", the pause icon changes to a play icon, and Complete set is disabled. The rest time and the active time stopped for 12 s and went on after resume. | [485-strength-paused](screen-matrix/485-strength-paused.png) |
| Active cardio, before the start | PASS. Elapsed comes first, then the heart rate. Each value that is not known shows "Not recorded" or "Unavailable". | [485-cardio](screen-matrix/485-cardio.png) |
| Finish workout | PASS. A named confirmation: "Finish this workout?", with Finish workout and Cancel. | [485-finish-confirm](screen-matrix/485-finish-confirm.png) |
| Discard workout | PASS. A named confirmation: "Discard this workout?", with Discard workout and Cancel. Cancel kept the workout. | [485-discard-confirm](screen-matrix/485-discard-confirm.png) |
| Workout finished | PASS. The summary shows the saved state, the times, each exercise and the heart rate state. Done opened Home, and the workout was in History. The run did not check the keyboard focus after Done. | [485-summary](screen-matrix/485-summary.png) |
| Workouts with a routine and a last workout | PASS | [485-workouts](screen-matrix/485-workouts.png) |
| History with one workout, and its detail | PASS | [485-history](screen-matrix/485-history.png), [485-history-detail](screen-matrix/485-history-detail.png) |
| Progress with one workout | PASS. The chart text says "1 workouts" (issue #128). | [485-progress](screen-matrix/485-progress.png) |
| Heart rate sensor, no permission and no sensor | PASS. "Unavailable" with a description, Allow Bluetooth, and the disabled Forget sensor and Search again. | [485-sensor-disconnected](screen-matrix/485-sensor-disconnected.png) |
| Recovery after the process stopped | PASS for the text and the actions: "Unfinished workout", the reason, and Resume workout, Finish workout and Discard workout. The card has no icon. | [485-home-recovery](screen-matrix/485-home-recovery.png) |
| Save as routine with no name | PASS. A warning icon and "Type a name for the routine." | [485-routine-name-error](screen-matrix/485-routine-name-error.png) |
| Backup with a short password | PASS for the data: the typed passwords stay. The error has no icon, unlike the other errors (issue #127). | [485-backup-error](screen-matrix/485-backup-error.png) |
| App updates, check failed | FAIL. The failure text has no icon or state (AC-059). The phone was online, and the next check said "Kynex is up to date." (issue #126). | [485-update-check-failed](screen-matrix/485-update-check-failed.png) |
| Keyboard focus on Home | PASS. Tab moved the focus in the visual order, and the focused button has a visible ring. | [485-keyboard-focus](screen-matrix/485-keyboard-focus.png) |
| Active strength at 320 dp | PASS. Nothing is clipped. Complete set stays above the scroll area. | [320-strength](screen-matrix/320-strength.png) |
| Progress at 320 dp | PASS | [320-progress](screen-matrix/320-progress.png) |
| Active strength, Progress and History at 320 dp and font scale 2.0 | PASS for the fit: nothing is clipped. The navigation labels have different sizes, and the radio circles sit high (issue #129). | [320-text200-strength](screen-matrix/320-text200-strength.png), [320-text200-progress](screen-matrix/320-text200-progress.png), [320-text200-history](screen-matrix/320-text200-history.png) |
| Active strength in landscape | PASS. Two panes: the inputs, and next to them the sets, the heart rate and the times. | [485-landscape-strength](screen-matrix/485-landscape-strength.png) |
| Reduced motion | PASS. With the three Android animation scales at 0, the active workout and the tabs opened and worked. | none |

## Other checks

| Check | Criterion | Result |
| --- | --- | --- |
| Rest timer after a process stop | AC-009 | PASS. The rest showed 1:36. The agent stopped the app with `am force-stop`, started it again and resumed the workout. 36.3 s after the first screenshot, the rest showed 1:00. |
| Rest timer with the device asleep | AC-009 | NOT RUN. The phone locks with the owner's credential when it sleeps. |
| Locale formats | AC-040 | PASS. The phone uses English with the Czech region (`en-CZ`). The text is English, and the values use the region formats: "0,05 km", "10/12/2026" and "Thursday, 10 December 2026". The app has no translated string resource, so a name in another language is NOT RUN. |
| Icons | AC-061 | PASS. Each icon on the screens of this run is from one outline family with the same stroke: navigation, pause, play, flag, check, pencil, trash, arrows, plus, timer, heart rate, settings and warning. No screen uses an emoji. The headless `TargetAudit` checks the accessible names of the icon-only actions. The type is not the same on each screen: the navigation labels at font scale 2.0 and the Weekly schedule title (issue #129). |
| App log of the Release build | AC-036 | PASS for the lines that the log still had. The agent read only the lines of the app's own UID (286 lines). The 5 `Kynex` lines give only states and outcomes, for example `UpdateCheckFinished ... NotDue, failure None`. No line has a heart rate, a weight, a repetition count, a routine name or a password. The main log buffer had dropped the lines of the first part of the run. |
| Crash reports | AC-036 | PASS. The crash buffer was empty, and `dumpsys dropbox` had no Kynex entry. |
| Shared storage | AC-036 | PASS. The app had no folder in `/sdcard/Android/data` and `/sdcard/Android/media`. The private app storage cannot be read, because the build is not debuggable. |
| Granted permissions | AC-036 | PASS. Only install-time permissions were granted: foreground service, connected device service, boot completed, internet, network state, user-initiated jobs and the app's own receiver permission. |
| Network calls | AC-036 | NOT RUN. The run did not capture the network traffic. |

## After the fix of the update status

- Date: 2026-12-10. Build: a smoke Release build of commit `f8ccca8` (`fix/126-update-status`), APK SHA-256 `1cf44d43fe1aed894b2edbe0c80b084a9fc0a0818d4a23fc150052d9b397ed8e`. The installed APK had the same hash. The agent uninstalled the app after the run.
- After the first check, App updates shows "Kynex is up to date." with a check icon. PASS.
- After a restart, the log has `UpdateCheckFinished Update check Scheduled finished: NotDue`. The screen still shows "Kynex is up to date." with the check icon. PASS. Before the fix, a status that was not due showed the failure text. This explains the failure text of the first run. See [485-update-current-after-fix](screen-matrix/485-update-current-after-fix.png).
- The failure state: NOT RUN on the device. `cmd connectivity set-package-networking-enabled false` did not block the check, and a block needs a firewall setting for the whole phone. The headless test `TheCheckStatusHasTextAndOneIcon` shows the warning icon for a failed check.

## Not in this run

- The connected heart rate state. It needs a heart rate sensor.
- Loading placeholders. Each screen loaded at once with this small data set, so no placeholder showed.
- A release build with the production keys, and the update states after a published release.
- TalkBack. NOT RUN by the owner decision of 2026-12-09.
- The themed launcher icon (AC-065). It changes the owner's home screen, so it needs the owner. It passed later, on 2026-12-11, with the owner's OK. See [brand assets](brand-assets.md#themed-icon-on-a-device).
