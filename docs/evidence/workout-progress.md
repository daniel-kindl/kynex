# Workout progress evidence

This record gives the evidence for issue #15, "Calculate workout metrics". It covers AC-008, AC-021, AC-025, AC-026 and AC-064 of the Kynex v0.6 specification in issue #5. The plan is in [the plan comment on issue #15](https://github.com/daniel-kindl/kynex/issues/15#issuecomment-7449775738).

- Date: 2026-12-06.
- Branch: `feat/15-workout-metrics`.
- Run by: the agent on the owner's workstation. Nobody was at a device.
- Data: synthetic workouts and synthetic heart rate values in the tests only. This record keeps no health data.

## Summary

| Item | Result |
| --- | --- |
| Portable restore in locked mode | PASS |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 1707 of 1707 after the second review fixes |
| Format check | PASS |
| Repository checks | PASS |
| Headless UI tests: targets, names, edit box labels, headings, focus order, 200% text | PASS |
| Android host restore, build with `-warnaserror` and format check | PASS, 0 warnings |
| Device checks on the Pixel 9a, Android 17: Progress with data, 200% text, zones not configured and configured | PASS. See [Device checks](#device-checks). |
| Device checks on the SM-A146P, Android 15: the warm-up toggle | PASS. See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| Device checks on Android 16 | NOT RUN. No Android 16 device is available. |
| TalkBack speech | NOT RUN for the charts. On 2026-12-09 the owner decided not to run TalkBack device checks, and closed issue #15. TalkBack spoke the period radio buttons on the SM-A146P. See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| Mutation tests | NOT RUN. Manual mutations of the 5 s limit, the zone snapshot at the start, the warm-up column and the warm-up toggle each made tests fail. |

## What the change does

- Kynex calculates each progress value from the stored workouts and their corrections at each read. It stores no result.
- A set can be a warm-up set. A warm-up set adds no lifted volume, no personal record and no trend point. A repeat and a new routine copy only the working sets as targets, because a target has no warm-up mark. Schema step 17 adds the `warmup` column to `working_set`.
- The lifted volume (STR-001) counts only working sets of completed workouts. A bodyweight set gives only its added load. An assisted set and a duration set give 0. The primary muscle groups of an exercise share its volume equally. A custom exercise has no muscle group.
- A personal record comes from all completed workouts. The period filter changes only the trends, the volume and the muscle shares. A personal record has a fixed tie rule: the set that was completed first, then the lower session identifier, then the earlier activity and set. A deleted workout or a removed set gives the record to the next best set.
- The heart rate summary follows HR-001. A valid sample covers the time to the next ledger entry, at most 5 s, and never past the end of its active period. A pause, a gap, a sensor event, an invalid value and no skin contact end the sample before them. Two samples at the same time do not count twice. The average is time weighted and exact. The display rounds it half away from zero.
- With zero coverage, the average, the peak and the zone times are Unavailable. A missing sample lowers the coverage. It never adds 0 bpm.
- The zone settings have six limits from 30 to 100 percent that rise strictly. The age is from 13 to 100, and the maximum heart rate is from 100 to 250 bpm. The defaults are 50, 60, 70, 80, 90 and 100 percent with no age and no maximum: not configured. A boundary is the maximum times the percent, rounded half away from zero. A zone includes its lower boundary and not its upper boundary. Zone 5 includes its top.
- Each workout freezes the zone settings of its start as revision 0 of its zone views. A later change applies only to later workouts. "Recalculate using current zones" adds the next revision. The newest view shows. The store refuses a change of a view, and it refuses a delete unless the workout has a tombstone. A workout from before schema step 17 has no snapshot and shows Not configured until a recalculation.
- The Progress tab sits between Workouts and History. It has a period filter: 4 weeks, 12 weeks or all. Radio buttons select the exercise, the muscle group, the cardio type and the cardio value. Each bar chart has the unit in its title. A time chart uses m:ss, or h:mm:ss for each value when one value is 1 hour or more. The muscle trend shows the volume of one muscle group in each workout. The heart rate chart shows the measured average by HR-001, the same value as the detail. The detail labels a typed heart rate of a cardio block as typed. A workout with no value shows an outline, and a cue counts these workouts. Each chart has a text summary and a table of the same values.

## Tests for each criterion

| Criterion | What the tests prove | Tests |
| --- | --- | --- |
| AC-008 (`UT`) | Warm-up sets add no volume, record or trend point. A bodyweight set gets no invented load. Ties and deleted records give the same record in any input order. Assisted records keep the least assistance for each rep count. | `StrengthMetricsTests` |
| AC-008 (`IT`, `UI`) | A warm-up mark survives a restart and a correction. The toggle turns off after each set. The set lists and the detail mark a warm-up set. A repeat and a new routine do not copy a warm-up set as a target. | `WorkoutProgressStoreTests.AWarmUpSetSurvivesARestartAndAddsNoVolume`, `WarmUpSetTests`, `RepeatWorkoutTests.ARepeatLeavesOutTheWarmUpSets...`, `SaveAsRoutineTests.AWarmUpSetDoesNotBecomeATargetOfTheRoutine` |
| AC-021 (`UT`) | HR-F01 to HR-F06 give the exact covered seconds, the time-weighted average, the peak and the zone seconds. Zone boundaries are half open, and zone 5 includes its top. Each sensor event ends the sample before it. | `HeartRateMetricsTests`, `ZoneSettingsTests` |
| AC-021 (`IT`, `UI`) | The zone settings have defaults and a not configured state, and a saved change survives a restart. Each start freezes the settings of that moment. A recalculation adds exactly one row and changes no ledger entry, no workout row and no earlier view. The detail shows the coverage, the average, the peak and the zone times. | `ZoneSnapshotStoreTests`, `ZoneRecalculationStoreTests`, `HeartRateZonesScreenTests`, `WorkoutHeartRateTests` |
| AC-025 (`UT`, `IT`) | STR-001 fixtures 3 and 4 give the same exact outputs from memory and from the store, before and after a correction and after a restart. The Progress screen shows the corrected trend and record. A record from before the period still shows. The muscle trend gives the volume of a muscle group in each workout. | `StrengthMetricsTests.Str001FixtureThree...`, `StrengthMetricsTests.Str001FixtureFour...`, `WorkoutProgressStoreTests`, `ProgressScreenTests.ACorrectionChangesTheTrendAndTheRecords`, `ProgressScreenTests.APersonalRecordComesFromAllWorkoutsAndNotOnlyFromThePeriod`, `ProgressScreenTests.TheMuscleTrendShowsTheVolumeOfTheSelectedMuscleGroupInEachWorkout` |
| AC-026 (`UT`, `UI`) | Missing samples lower the coverage and add no 0 bpm. Zero coverage gives Unavailable for the average, the peak and the zones. The detail shows Unavailable and no number. The cardio trend keeps a workout with no value as a missing value and compares the newest workout of a type with the one before. The heart rate chart uses the measured average and not a typed value. | `HeartRateMetricsTests.MissingSamplesLowerTheCoverageAndAddNoZeroToTheAverage`, `HeartRateMetricsTests.HrF06...`, `WorkoutHeartRateTests.AWorkoutWithoutHeartRateShowsUnavailableAndNoNumber`, `ProgressScreenTests.TheCardioTrendMarksAMissingValueAndComparesTheNewestWorkoutWithTheOneBefore`, `ProgressScreenTests.TheAverageHeartRateSeriesUsesTheMeasuredAverageAndNotATypedValue` |
| AC-064 (`UI`, `A11Y`) | Each chart has the unit in its title, an axis with zero and the highest value, a cue for missing values and a text summary. The bars have the summary as their accessible name, and each bar names its date and value. A toggle shows a table. The period filter and the choices are named radio buttons. The title of a time chart agrees with its values. | `ProgressScreenTests`, `ProgressViewTests`, `ProgressFullViewTests`, `FocusOrderTests.TabMovesFocusInTheVisualOrderOfProgress` |

## Headless UI tests

`tests/Kynex.App.Tests` renders each screen with Avalonia.Headless, Skia and the Inter font. The window sizes are 320 x 640 dp, 411 x 914 dp and 914 x 411 dp (landscape). One more run uses 320 x 640 dp with 200% text.

| Check | Test |
| --- | --- |
| Each control that takes input is at least 48 x 48 dp and has an accessible name. This covers Progress, the zone settings, the heart rate of the detail and the warm-up toggle. Each edit box names its visible label. No text is cut off. | `ProgressViewTests`, `HeartRateZonesViewTests`, `ShellViewTests.EachTopLevelScreenMeetsTheTargetRules` |
| The headings have levels 1 to 3. | `ProgressViewTests`, `HeartRateZonesViewTests` |
| Progress shows the five exercises of the newest workouts and the selected exercise. A More exercises button below them shows each exercise, and it meets the target and text rules at 100% and 200% text. A period change shows the five newest again. | `ProgressExerciseChoiceTests`, `ProgressExerciseChoiceViewTests` |
| Tab moves the focus in the visual order on Progress and on the zone settings. Save is the last stop of the zone settings. | `FocusOrderTests` |
| Each navigation label fits its item at 200% text, with four tabs. | `TextScaleTests.At200PercentEachNavigationLabelFitsItsItem` |
| A window of the height of the whole screen shows each section: the strength chart, the muscle trend, the cardio chart with the outline of a missing value, the zone totals and the zone settings button. No text outside the bars ends past the right edge. | `ProgressFullViewTests` |
| The bar and the outline use only the color tokens. The existing token contrast and token audit tests pass. | `TokenContrastTests`, `TokenAuditTests` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`: `Progress-*`, `Progress-full-*`, `Progress-cardio-table-*`, `Zones-*`, `Detail-heart-rate-*` and `Active-warm-up-*`. The `Progress-full-*` captures show the whole screen at 320 dp, 411 dp and 320 dp with 200% text. The agent looked at the captures. The audit found three problems, and the agent fixed them. A radio button label did not wrap at 200% text. A zone range took the row from the zone name. At 200% text, the label of the table toggle went past the right edge of the button.

## Device checks

- Date: 2026-12-06, 14:11 to 14:27 local time.
- Device: Pixel 9a, Android 17 (API 37), locale `en-CZ`, display density 356 dpi.
- App: a Release build of commit `8c69cee` (`main`) with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `3b7d7402d7f29710883d97d9de14a073bb1c0753c39a554dde9702698cdadd0c`. Clean install.
- Run by: the device verification agent, with `adb` taps and screenshots. The [offline workout evidence](offline-workouts.md#second-device-pass) gives the same run.
- Data: synthetic workouts only. No sensor was connected. For the heart rate check, the agent wrote 50 synthetic samples into the store with SQL, while the app was stopped during an active workout. The samples are 1 s apart, from 100 to 172 bpm, and use the sensor address `02:00:00:00:00:01`.

| Check | Result |
| --- | --- |
| Progress with 3 workouts: Bench press 60 kg x 8 and 62,5 kg x 8, Back squat 80 kg x 5, Deadlift 100 kg x 3 | PASS. The total is "1 680 kg × reps". The Bench press chart shows 480 and 500. The record is 62,5 kg × 8. The Chest trend shows 240, 250 and 0, because each Bench press set shares its volume between two muscle groups. |
| Cardio chart: Running with 3,1 km, and a repeat with no value | PASS. The chart shows 3,1 km and one outline marked "No value". The cue counts 1 workout with no value. |
| Zones not configured | PASS. Progress shows "0 of 3 workouts have zone times." Each summary and detail shows "Not configured". |
| Configure zones: maximum heart rate 190 bpm, default limits | PASS. The settings show zone 1 95 to 113, zone 2 114 to 132, zone 3 133 to 151, zone 4 152 to 170 and zone 5 171 to 190 bpm. These are the hand-calculated boundaries. |
| A cycling workout with the synthetic samples, started after the zone change | PASS. Coverage 0:54 of 1:26, average 139 bpm, peak 172 bpm. The zone times are 0:10, 0:12, 0:14, 0:12 and 0:06. The agent calculated each value by hand from HR-001. The last sample covers 5 s, because the next ledger entry comes later. |
| Progress with configured zones | PASS. "1 of 5 workouts have zone times." The zone totals agree with the summary. The measured average heart rate chart shows 139. |
| 200% text (`font_scale` 2.0) | PASS. Progress, the zone totals and the zone settings show whole words, and no text is cut off. The radio rows are 108 pixels apart, which is 48.5 dp. The bar labels touch each other, as the known limits say. After the run, `font_scale` is 1.0. |

![Progress with strength data](workout-progress/device-strength.png)

![The cardio chart with a missing value](workout-progress/device-cardio.png)

![Zone times with zones not configured](workout-progress/device-zones-unconfigured.png)

![The zone settings with a maximum of 190 bpm](workout-progress/device-zone-settings.png)

![The heart rate summary of the synthetic samples](workout-progress/device-heart-rate-summary.png)

![Zone times with zones configured](workout-progress/device-zones-configured.png)

![The measured average heart rate chart](workout-progress/device-heart-rate-trend.png)

![Progress at 200% text](workout-progress/device-200-top.png)

![Zone totals at 200% text](workout-progress/device-200-zones.png)

![The zone settings at 200% text](workout-progress/device-200-zone-settings.png)

Finding that is not a criterion: the chart summary says "1 workouts" for one workout, for example "Measured average heart rate per workout (bpm): 1 workouts." The plural does not agree with the number.

## Device checks on the SM-A146P

These checks ran the warm-up toggle on a device, and tried TalkBack on Progress.

- Date: 2026-12-09, 06:20 to 07:10 in Europe/Prague.
- Device: Samsung SM-A146P, Android 15 (API 35), no screen lock. The owner gave the OK to use this phone and to change its settings.
- App: a Release build of commit `0fdf583` (`main`) with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `c1a4177afaf8eb3b8859c0a5c40b744b047545423e1b9d7f30c9e9a2a732091d`. Kynex needs API 36. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. The build ran with `-warnaserror` and gave 0 warnings.
- Run by: the agent, with `adb` taps through the accessibility tree, screenshots and the store through `run-as`.
- Data: synthetic only. The other workouts on the phone were short cardio workouts with no lifted volume.
- The result is on Android 15 with the minimum API lowered to 35, not on API 36 or newer. The owner decides whether it is enough for a release.

| Check | Result |
| --- | --- |
| Back squat: turn on "Warm-up set", log 20 kg × 10, then log 60 kg × 5 | PASS. After the first set, the toggle is off again. The set list shows "Set 1, warm-up". The store has the 20 kg set with the warm-up mark and the 60 kg set without it. |
| The workout detail and the summary | PASS. Both show "Set 1, warm-up" for the 20 kg set. |
| Progress, 4 weeks | PASS. "Workouts: 4. Volume: 300 kg × reps." Only the 60 kg set adds volume. The Back squat chart has one bar of 300. The only record is "Heaviest for 5 reps 60 kg × 5". The agent read this line from the accessibility tree and did not save it. |
| Save as routine "Synthetic legs" | PASS. The routine has one Back squat target, 60 kg × 5. The warm-up set is not a target. |
| TalkBack on Progress | NOT RUN for the charts. The agent moved the focus with the keyboard shortcut of the next item, because TalkBack ignores taps and swipes that `adb` sends. TalkBack said "not checked, 12 weeks, Radio button" and "not checked, All, Radio button", with the hint "Double-tap to toggle". After "All", the focus did not move on. So the agent did not hear the chart summary, the bars or the table button. |

![The toggle is off after the warm-up set](workout-progress/device-warm-up-toggle-off.png)

![Progress counts only the working set](workout-progress/device-warm-up-progress.png)

The TalkBack result does not show a defect, and it does not rule one out. The keyboard focus can stop where a swipe does not. A person must swipe through Progress with TalkBack to check the chart speech. After the run, the agent turned TalkBack off, turned its speech output display off and revoked the phone permission that it had given to TalkBack. A later reading shows TalkBack off and the permission not granted, as before the run.

## Decisions made in place of the owner

| Decision | Reason |
| --- | --- |
| The warm-up toggle turns off after each set. | A working set is then never a warm-up by mistake. |
| Zone settings with no age and no maximum are the not configured state. Save with both empty stores it. | The issue asks for an unconfigured state. |
| A repeat and a new routine leave out a warm-up set. They do not carry the mark. | A target has no warm-up mark in the schema. A copied warm-up set would become a working target (AC-008). |
| The muscle trend gives 0 for a workout with lifted volume that did not train the muscle group. A workout with no lifted volume has no bar. | A 0 is a real value for a strength workout. A cardio workout has no muscle volume to show. |

## Not run

| Item | Reason |
| --- | --- |
| Device checks on Android 16 | No Android 16 device is available. The Samsung phone has Android 15 (API 35), and Kynex needs API 36, so the app does not install. The Pixel 9a checks ran on Android 17. See [Device checks](#device-checks). |
| TalkBack speech of the charts | The owner decided on 2026-12-09 not to run it. On the SM-A146P, the agent could not move the focus past the period buttons. See [the SM-A146P run](#device-checks-on-the-sm-a146p). |
| Mutation tests | The Stryker run did not take place for this change. |

## Known limits

- Schema step 16 is the weekly schedule of pull request #57, which merged first. This change takes step 17. Health Connect (#18) must take the next free number.
- The bar labels show the short date. Many workouts, or 200% text at 320 dp, make the bars scroll sideways. The table and the summary give the same values.
