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
| Device checks | NOT RUN |
| TalkBack speech | NOT RUN |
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
| Tab moves the focus in the visual order on Progress and on the zone settings. Save is the last stop of the zone settings. | `FocusOrderTests` |
| Each navigation label fits its item at 200% text, with four tabs. | `TextScaleTests.At200PercentEachNavigationLabelFitsItsItem` |
| A window of the height of the whole screen shows each section: the strength chart, the muscle trend, the cardio chart with the outline of a missing value, the zone totals and the zone settings button. No text outside the bars ends past the right edge. | `ProgressFullViewTests` |
| The bar and the outline use only the color tokens. The existing token contrast and token audit tests pass. | `TokenContrastTests`, `TokenAuditTests` |

The tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`: `Progress-*`, `Progress-full-*`, `Progress-cardio-table-*`, `Zones-*`, `Detail-heart-rate-*` and `Active-warm-up-*`. The `Progress-full-*` captures show the whole screen at 320 dp, 411 dp and 320 dp with 200% text. The agent looked at the captures. The audit found three problems, and the agent fixed them. A radio button label did not wrap at 200% text. A zone range took the row from the zone name. At 200% text, the label of the table toggle went past the right edge of the button.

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
| Device checks of Progress, the zone settings and the warm-up toggle | No Android 16 device was available. The brief for this work said not to use the Pixel 9a. The Samsung phone has Android 15 (API 35), and Kynex needs API 36, so the app does not install. The minimum SDK stays at 36. No emulator was started. The headless UI tests are the visual check. |
| TalkBack speech | No device. A person must listen to the chart summaries and the radio buttons. |
| Mutation tests | The Stryker run did not take place for this change. |

## Known limits

- Schema step 16 is the weekly schedule of pull request #57, which merged first. This change takes step 17. Health Connect (#18) must take the next free number.
- The bar labels show the short date. Many workouts, or 200% text at 320 dp, make the bars scroll sideways. The table and the summary give the same values.
