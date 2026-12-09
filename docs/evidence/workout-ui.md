# Workout UI evidence

This record gives the evidence for issue #11, "Add accessible workout flow". It covers AC-007 (UI), AC-027, AC-040, AC-055, AC-056, AC-057, AC-058, AC-060, AC-061 and AC-063 of the approved Kynex v0.5 specification. It also covers the boot-time clock that the owner asked for in finding N1 of the #47 review.

- Date: 2026-12-05.
- Device revision: commit `53048ce` on branch `feat/11-workout-flow`, with the local build change in [Device build](#device-build).
- Run by: the agent on the owner's workstation. Nobody was at the device.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 659 of 659 |
| Format check | PASS |
| Android host build with `-warnaserror`, and its format check | PASS |
| Headless UI tests: targets, names, focus, keyboard space, 200% text | PASS |
| Device flow on an Android 15 phone | PASS, with the findings below fixed |
| Smoke harness on the device, `clock.boottime` included | PASS, except the BLE checks |
| Device sleep counted by the clock | NOT RUN |
| Pixel 9a reference device | NOT RUN |
| TalkBack speech | NOT RUN |
| Back gesture of gesture navigation after the keyboard (#110) | The Pixel 9a uses three-button navigation, and the check did not change the settings of the phone. The gesture closes the keyboard with the same predictive back animation as the back button. |
| Tap outside the field to close the keyboard (#110) | Does not apply. On the Pixel 9a a tap outside the Weight box left the keyboard open (`mInputShown=true`). |
| Keyboard space on the SM-A146P (#110) | The check ran on the Pixel 9a only. |
| Mutation tests | NOT RUN |

## Headless UI tests

`tests/Kynex.App.Tests` renders each screen with Avalonia.Headless, Skia and the Inter font. The tests use the same theme as the app.

| Check | Criteria | Test |
| --- | --- | --- |
| Each control that takes input is at least 48 x 48 dp and has an accessible name. An edit box names its visible label. | AC-027, AC-056, AC-061 | `TargetAudit.Run` in the view tests, at 320 dp, 411 dp and in landscape |
| Complete set is at least 56 dp high and is outside the scroll area. | AC-056 | `CompleteSetIsAtLeast56DpHighAndOutsideTheScrollArea` |
| Complete set stays in the window when the keyboard takes 300 dp. | AC-056 | `CompleteSetStaysInTheWindowWhenTheNumericKeyboardTakesHalfTheScreen` |
| The screen is in a `KeyboardSpace` that resizes it. | AC-056 | `TheKeyboardResizesTheScreenSoThatTheBottomActionStaysAboveIt` |
| The space gets shorter by the part that the keyboard covers. A closed keyboard gives back the full height, also with a duration of -1 ms. | AC-056 | `KeyboardSpaceTests` |
| With 200% text, no text is cut off, and the targets and Complete set stay in the window. | AC-060 | `TextScaleTests` |
| Each font size reads a dynamic token. | AC-055, AC-060 | `EachFontSizeUsesADynamicToken` |
| Text contrast is at least 4.5:1. State and focus contrast is at least 3:1. | AC-060 | `TokenContrastTests` |
| No color is outside the token file. No literal text is outside the string file. | AC-055 | `TokenAuditTests`, `StringAuditTests` |
| A question or the picker takes the focus, and hides the workout from a screen reader. | AC-060, AC-063 | `DiscardAsksANamedQuestionThatMeetsTheTargetRules`, `ThePickerMeetsTheTargetRules` |
| Back from the detail puts the focus on the History row that opened it. Done puts it on the first Home action. | AC-058, AC-060 | `BackFromTheDetailFocusesTheHistoryRowThatOpenedIt`, `TheSummaryFocusesDoneAndMeetsTheTargetRules` |
| From 640 dp wide, the active workout has two panes: the inputs, and next to them the sets, the heart rate and the rest. Cardio shows its values next to the time. A narrow window keeps one column with 16 dp between the inputs and the sets, and the layout changes when the window turns. | AC-057, AC-060 | `AWideShortWindowShowsTheSetsNextToTheInputs`, `ANarrowWindowKeepsTheSpaceBetweenTheInputsAndTheSets`, `AnEmptyNarrowWorkoutAddsNoSpaceAboveTheSidePane`, `TheCardioBlockInAWideWindowShowsTheValuesNextToTheTime`, `AnEmptyWorkoutInAWideWindowUsesTheFullWidth`, `TheTwoPanesKeepTheTargetRulesAtTheSmallestWideWindowWithTheLargestText`, `TheLayoutChangesWhenTheWindowTurns`, `ANarrowWindowShowsTheSetsBelowTheInputs` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at each capture.

## Device

| Property | Value |
| --- | --- |
| Model | Samsung SM-A146P |
| Android | 15 (API 35) |
| Build | AP3A.240905.015.A2 |
| ABI | arm64-v8a |
| Screen | 1080 x 2408 px, density 450 (384 dp wide) |

The owner said that an Android device was available. The connected device was this phone, not the Pixel 9a reference device.

### Device build

Kynex needs Android 16 (API 36) or later (D-020, C-007). This phone has API 35, so the release APK does not install. For these checks only, the agent built the APK with `SupportedOSPlatformVersion` 35 and restored the project file after the build. The commit does not have this change. The Android host build with the real minimum (API 36) passes with `-warnaserror`.

## Device checks

| Check | Result | Notes |
| --- | --- | --- |
| Cold start of the workout app | PASS | `TotalTime` 1055 ms and 1155 ms. The target is 3000 ms or less (D-022). |
| Free workout, add an exercise, record a set, rest | PASS | The rest timer started at 1:30 and counted down. |
| An open workout after a reinstall and a process restart | PASS | Home showed "Workout in progress" and Resume. The set was there (AC-007). |
| Finish, summary, Done, History, detail | PASS | |
| Android back | PASS | Back closed the keyboard first, then the picker. Back from the detail focused the same History row. Back on Home left the app. |
| Numeric keyboard and Complete set | PASS after a fix | Complete set stays above the keyboard. |
| 320 dp width (`wm density 540`) | PASS | Restored to 450 after the check. |
| Landscape | PASS | Complete set stays at the bottom. The content scrolls. Rotation restored after the check. This check used one column. See [the two panes on the SM-A146P](#two-panes-and-inter-on-the-sm-a146p) for the later layout. |
| Largest font setting (`font_scale` 2.0) | PASS after a fix | Restored to 1.0 after the check. |
| Accessible names and roles in the Android tree | PASS after a fix | Read with `uiautomator dump`. |
| Rest timer with the screen locked | PASS | After 157 s locked, the rest showed 0:00 and "Rest is over". |

### Smoke harness

The harness ran with the intent extra `smoke` and `pm grant` permissions.

| Check | Result |
| --- | --- |
| `launch.activity` | PASS |
| `clock.boottime` | PASS, `slept_ms=0` |
| `permission.notifications`, `permission.bluetooth`, `permission.health` | PASS |
| `service.foreground`, `notification.posted`, `notification.actions` | PASS |
| `ble.scan` | FAIL: Bluetooth was off on the phone |
| `ble.connect`, `ble.subscribe`, `ble.measurement` | NOT RUN, because `ble.scan` failed |
| `healthconnect.available`, `.cleanup`, `.insert`, `.read`, `.delete` | PASS, with one synthetic record |
| `service.stop` | PASS |

The BLE checks do not test this change. The [Android host compatibility evidence](android-host-compatibility.md) has the last BLE result.

## Two panes and Inter on the SM-A146P

These checks ran the two-pane landscape layout and the Inter typeface on a device.

- Date: 2026-12-09, 09:28 to 09:31 in Europe/Prague.
- Device: Samsung SM-A146P, Android 15 (API 35), no screen lock. The owner gave the OK to use this phone and to change its settings.
- App: a Release build of commit `3b9a70b` with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `0362c0fbe014fab9ca9f0fb9dbaab2017c85031e6d36308e968ee24ddfbc728d`. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. The build ran with `-warnaserror` and gave 0 warnings.
- Run by: the agent, with `adb` taps through the accessibility tree and screenshots. The screenshots are at one third of the device size.
- Data: synthetic only. One Back squat set of 60 kg × 5.
- After the run, the agent set the font scale to 1.0 and auto-rotate on again, and uninstalled the app.
- The result is on Android 15 with the minimum API lowered to 35, not on API 36 or newer.

| Check | Result |
| --- | --- |
| The app text uses Inter | PASS. The letter shapes match the headless captures, not Roboto. |
| Turn to landscape with an open workout | PASS. The layout changed to two panes on the open screen. The set stayed. Set 1 and the heart rate show next to the inputs, and Complete set stays at the bottom. |
| Landscape with `font_scale` 2.0 | PASS. No text is cut off. The content scrolls. |
| Portrait with `font_scale` 2.0 | PASS. One column, as before. No text is cut off. |
| Navigation labels with `font_scale` 2.0 | PASS. Each label shrinks only as much as it must to fit, so Workouts and Progress are smaller than Home and History. The owner let the agent decide, and the agent kept this behavior: one shared size would make each label as small as Workouts. |
| System bars | PASS. The content stays below the status bar and clear of the navigation bar in both orientations. |

![Home with the Inter typeface](workout-ui/device-inter-home.png)

![The two panes in landscape](workout-ui/device-two-panes-landscape.png)

![The two panes in landscape with the largest text](workout-ui/device-two-panes-landscape-text200.png)

![One column in portrait with the largest text](workout-ui/device-one-column-text200.png)

## Findings that the device check found

Each finding has a test now, and the fix is in commit `53048ce`.

1. The numeric keyboard covered Complete set. Android 15 and later draw the app edge to edge, so soft input `AdjustResize` does not resize the view. An `InputPaneAwareDecorator` now resizes the screen.
2. Avalonia did not apply the Android font scale. The host now converts each font token with the Android sp conversion. This conversion uses the non-linear font scale. The views read the tokens as dynamic resources.
3. With 200% text, button labels and the "Workouts" navigation label were cut off, and the title broke inside a word. Button labels wrap, the navigation labels shrink to fit their item, and Pause and Resume are named icon buttons.
4. The edit boxes had no name in the Android accessibility tree. Avalonia.Android names an edit box from `LabeledBy` or from the placeholder only. Each edit box now names its visible label.
5. A search in the picker showed the cardio kinds above the found exercises, so the keyboard covered the result.
6. The selected navigation line covered its label. The focus showed a keyboard ring after a touch start.

## The keyboard space after the back button

Issue #110. On 2026-12-09 the Pixel 9a (Android 17, three-button navigation) kept the space of the keyboard after the keyboard closed. The page and Complete set ended about 840 px above the bottom of the screen.

- Cause: the back button closes the keyboard with the predictive back animation. Avalonia 12.2.1 then reports the closed keyboard with an animation duration of -1 ms. `InputPaneAwareDecorator` made a transition with that duration, and the space stayed. A build with temporary log lines showed the event: state closed, a covered height of 0 and a duration of -1 ms. The check key of the keyboard gives a duration of 285 ms.
- Fix: `KeyboardSpace` replaces the decorator. It animates only a change with a duration above zero, so with -1 ms the space goes at once. A closed keyboard takes no space.
- Device check on a smoke build of commit `d43443c`: the keyboard opened from the Weight box 9 times. Three closes used a key event `KEYCODE_BACK`. Three used the check key of the keyboard, and three used the back button of the navigation bar. The logcat shows the predictive back animation for the back button (`CONTROL_WINDOW_INSETS_ANIMATION`, then `onUserFinished hidden`). After each close, the accessibility tree gave Complete set the bounds y = 2174 to 2299 of 2424 px. That is just above the navigation bar. With the keyboard open, the bounds were y = 1440 to 1565. Before the fix, the back button left it at the same place as with the keyboard open. With the keyboard open, Complete set stays above the keyboard.

An `adb shell input text` command typed one letter twice in the search box. Key events typed the same text correctly. This record does not claim that the app has a typing defect.

## Not run

| Item | Reason |
| --- | --- |
| Device sleep counted by the clock (AC-009 `DT`) | The phone did not suspend while the USB cable was connected. `clock.boottime` reported `slept_ms=0` before and after the locked test, so CLOCK_BOOTTIME and CLOCK_MONOTONIC were equal. The locked test proves the rest timer against the wall clock, but not the sleep time. Run the test again with the cable out, then run the harness and check that `slept_ms` is above 0 and the detail says `distinguishes=True`. Since the review of #49, `clock.boottime` reads the timestamp of `AppHost.Clock`, not of a new `BootTimeProvider`. This device run was before that change. |
| Pixel 9a reference device and API 36 or later | The Pixel 9a was not connected. |
| TalkBack speech | The agent read the Android accessibility tree, not the TalkBack speech. A person must listen to the reading order and the status announcements. |
| External keyboard focus order on the device | Not run. The headless tests check the focus after each navigation, and `FocusOrderTests` sends Tab key presses through the active workout and checks the visual order. |
| Mutation tests | `stryker-config.json` uses the solution, so the next run also changes `Kynex.App`. The run did not take place for this change. |

## Known limits

- A locale or keyboard change recreates the activity. The app then shows Home, and typed text that was not saved is lost. Each saved value stays in the store, and Home offers the open workout. The recreation is wanted for a locale change, because the app reads the culture when it starts.
