# PERF-001 on the Pixel 9a

This record gives the PERF-001 runs on a device, for AC-039 of issue #25. The first run measured each operation. Later runs measured [navigation after the History and Progress fix](#navigation-after-the-history-and-progress-fix) and [navigation after the Progress view change](#navigation-after-the-progress-view-change). The runs used the Pixel 9a on Android 17 (API 37). The specification names Android 16 for the device checks. The owner decides later whether a result on Android 17 stands for Android 16. Until then, the AC-039 result stays NOT RUN, and these runs are extra evidence.

- Date: 2026-12-07.
- App: a Release build of commit `6db2898` (`main`) with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `1393262adf87d65947d58b95b2bf6f014c8519da912e62b86c8a0e8e526143c0`. Clean install.
- Script: `scripts/perf-001.sh` at commit `6db2898`, with no option. So the reconnect was NOT RUN.
- Device: Pixel 9a, Google Tensor G4, 7.4 GiB RAM, build `CP4A.261105.040.A1`. Airplane mode on, Wi-Fi off, Bluetooth on, battery saver off. On USB power at 66%, thermal status 0.
- Run by: the agent, through `adb`. The owner did not use the phone during the run.
- Data: the synthetic PERF-001 data set only. The smoke app was removed after the run. The real Kynex install and its data were not touched.
- Raw files: [device record](perf-001-pixel-9a/device.txt), [samples](perf-001-pixel-9a/samples.tsv), [summary](perf-001-pixel-9a/summary.tsv) and the [launch output](perf-001-pixel-9a/launch.txt) of `am start -W`.

## Summary

| Operation | Trials | Failures | Median | p95 | Limit | Result |
| --- | --- | --- | --- | --- | --- | --- |
| `cold-start` | 30 | 5 | 678 ms | none | 3,000 ms | FAIL in the script. The 5 failures came from the lock screen, not from the app. See [Cold start](#cold-start). |
| `setsave` | 100 | 0 | 4.34 ms | 9.39 ms | 200 ms | PASS |
| `navigation` | 120 | 60 | 2,411 ms | none | 150 ms | FAIL. See [Navigation](#navigation). |
| `reconnect` | 0 | 0 | none | none | 5,000 ms | NOT RUN. It needs a person and a heart rate sensor. |

The script exit status was 1.

## Cold start

Trials 0 to 24 drew Home with its data. Their times were 640 ms to 728 ms. The median was 662 ms and the nearest-rank p95 was 715 ms, well inside the 3,000 ms limit.

Trials 25 to 29 failed. In each of them, `am start -W` gave `LaunchState: UNKNOWN (0)` and no `TotalTime`. A second run with 40 cold starts showed the cause. The lock screen showed (`isKeyguardShowing=true`). Android started the process of the app, but the app did not come to the front and did not draw. So no "Fully drawn" line came. In the first run, the phone locked after about 25 trials.

The owner decided on 2026-12-07 to record this run as it is, with no new cold start run. Since this run, the script checks the lock screen before and after each mode and before each cold start. When the lock screen shows at a check, the script stops and keeps no trial of that mode. Its tests are in `scripts/perf-001.test.mjs`.

## Navigation

Each move into History and into Progress failed, 20 of 20 each, because no trial ended in the 5 s limit:

| Transition | Failures | Times of the trials that ended |
| --- | --- | --- |
| `home-history` | 20 of 20 | none |
| `history-detail` | 0 of 20 | 1,126 ms to 2,411 ms |
| `detail-history` | 20 of 20 | none |
| `history-progress` | 20 of 20 | none |
| `progress-workouts` | 0 of 20 | 41 ms to 188 ms |
| `workouts-home` | 0 of 20 | 60 ms to 227 ms |

A trial that does not end in time leaves its screen change running. So a slow History can also make the next trial slower.

To find the cause, the agent ran the same steps with the same data set on the workstation (Linux x64). The run used the headless UI and had no time limit. Each step showed the right screen. The test was not committed.

| Transition | Data read | Read, layout and render |
| --- | --- | --- |
| Home to History | 227 ms to 335 ms | 1,132 ms to 2,337 ms |
| History to the detail | 259 ms to 393 ms | 270 ms to 440 ms |
| The detail back to History | 238 ms to 282 ms | 1,198 ms to 1,537 ms |
| History to Progress | 929 ms to 1,374 ms | 929 ms to 1,374 ms |
| Progress to Workouts, Workouts to Home | under 20 ms | under 20 ms |

The causes on the workstation:

- History reads each of the 1,000 workouts in full. The view then makes the controls of each row at once, because its list is not virtualized. The layout is most of the time.
- Progress takes about 1 s to read and calculate its values from the data set.
- The detail of one workout takes about 250 ms to 400 ms.

The phone is slower than the workstation. So History and Progress go past the 5 s limit there. A fix for History, Progress and the detail is product work, outside issue #25.

## Navigation after the History and Progress fix

The branch `perf/history-progress-speed` changed History and Progress for issue #25. The run used the same phone and the same script with `--only navigation`, so the other operations were NOT RUN.

- Date: 2026-12-08.
- App: a Release build of commit `5fae9db` with the app ID `dev.danielkindl.kynex.smoke`. APK SHA-256 `5fa26f0a66cbc57972c24d418e547dc5e6c8422c174147a9eab71e738eeebfdb`. Clean install.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`. Airplane mode off, Bluetooth on, battery saver off. On USB power at 77%, thermal status 0. The phone stayed unlocked.
- Data: the synthetic PERF-001 data set, seeded on the clean install with the seed date 2026-12-08, the UTC date of the run. Since this branch, the newest workout is on the day before the seed date, one workout each day. So the default four-week period of Progress has 28 workouts. Before, all workouts were in 2024 to 2026, and the period was empty.
- Raw files: [device record](perf-001-pixel-9a/navigation-5fae9db/device.txt), [samples](perf-001-pixel-9a/navigation-5fae9db/samples.tsv) and [summary](perf-001-pixel-9a/navigation-5fae9db/summary.tsv).
- Later commits: PR #85 merged three commits after `5fae9db`. Two change only the evidence pages. The third, `77aeacd`, adds a guard that runs only when two reads of the records overlap. The benchmark never starts two such reads. So these timings also stand for the merged code.

| Transition | Trials | Failures | Median | p95 | Before |
| --- | --- | --- | --- | --- | --- |
| `home-history` | 20 | 0 | 95.8 ms | 162.1 ms | 20 of 20 failed at 5 s |
| `history-detail` | 20 | 0 | 60.0 ms | 82.5 ms | 1,126 ms to 2,411 ms |
| `detail-history` | 20 | 0 | 98.8 ms | 129.7 ms | 20 of 20 failed at 5 s |
| `history-progress` | 20 | 0 | 270.2 ms | 454.7 ms | 20 of 20 failed at 5 s |
| `progress-workouts` | 20 | 0 | 38.8 ms | 73.8 ms | 41 ms to 188 ms |
| `workouts-home` | 20 | 0 | 29.9 ms | 61.0 ms | 60 ms to 227 ms |
| `navigation`, all 120 trials | 120 | 0 | 75.8 ms | 310.9 ms | FAIL, 60 failures |

Navigation still FAILS the 150 ms limit. Each trial ended, so the summary counts no failure, but 22 of 120 trials took more than 150 ms:

- `history-progress`: 20 of 20, from 162 ms to 540 ms.
- `home-history`: 2 of 20. Trial 0, the first move into History after the launch, took 198 ms. Trial 72 took 162 ms. So its p95 is 162 ms.

### Where the time goes

`scripts/perf-001-headless.sh` runs the same steps with the same data set on the workstation (Linux x64) in the headless UI. It splits each step into the store read, the activation of the screen and the layout. The table gives 5 rounds at commit `5fae9db`. Before the fix, History and Progress took about 1 s or more on the workstation. See the table in [Navigation](#navigation). The workstation is faster than the phone, so the times compare only with each other.

| Transition | Store read | Activation and layout |
| --- | --- | --- |
| `home-history` | 9 ms to 14 ms | 34 ms to 49 ms |
| `history-detail` | 1 ms to 2 ms | 42 ms to 54 ms |
| `detail-history` | 9 ms to 10 ms | 36 ms to 65 ms |
| `history-progress` | 34 ms to 38 ms | 167 ms to 205 ms |

- History reads a summary of each workout in one read, in place of a full read of each workout. Its list builds only the rows on the screen.
- The detail was slow because the History view with 1,000 rows was taken down in the same step. It needed no change of its own.
- Progress reads only the 28 workouts of its period with their heart rate, and the workouts of the selected exercise for its records. A choice of the All period reads all workouts with their heart rate, as each Progress read did before.
- On the workstation, Progress still takes about 35 ms to read the period and about 30 ms to read the workouts of the exercise. It then takes about 70 ms of UI work to build its charts, choices and lines. The UI work is the largest part. Issue #86 is the follow-up. See [Navigation after the Progress view change](#navigation-after-the-progress-view-change).

## Navigation after the Progress view change

The branch `perf/86-progress-speed` made Progress faster for issue #86. It kept the screen output: the 15 headless captures of Progress are the same as on `main`, pixel for pixel. Two runs used the same phone and the same script with `--only navigation`, so the other operations were NOT RUN.

- Date: 2026-12-08.
- App: Release builds with the app ID `dev.danielkindl.kynex.smoke`, each on a clean install. Commit `c187217`, APK SHA-256 `897ef9acfb6b61394df71b40ea9177565d11cc11d8f00aebaec28ee903ff4d24`. Commit `5378db9`, APK SHA-256 `707b08936bb7722b93f4b14ef7ca19be4a301838df06e7eb9618c6783063596d`. The Progress code of the two commits differs only in when the records of an old exercise go away.
- Device: Pixel 9a, Android 17 (API 37), build `CP4A.261105.040.A1`. Airplane mode off, Bluetooth on, battery saver off. On USB power at 90% and 92%, thermal status 0. The phone stayed unlocked.
- Data: the synthetic PERF-001 data set, seeded on each clean install with the seed date 2026-12-08.
- Raw files: [device record](perf-001-pixel-9a/navigation-c187217/device.txt), [samples](perf-001-pixel-9a/navigation-c187217/samples.tsv) and [summary](perf-001-pixel-9a/navigation-c187217/summary.tsv) of `c187217`. [Device record](perf-001-pixel-9a/navigation-5378db9/device.txt), [samples](perf-001-pixel-9a/navigation-5378db9/samples.tsv) and [summary](perf-001-pixel-9a/navigation-5378db9/summary.tsv) of `5378db9`.

| Transition | `5fae9db` median | `5fae9db` p95 | `c187217` median | `c187217` p95 | `5378db9` median | `5378db9` p95 |
| --- | --- | --- | --- | --- | --- | --- |
| `home-history` | 95.8 ms | 162.1 ms | 108.8 ms | 143.2 ms | 104.3 ms | 121.2 ms |
| `history-detail` | 60.0 ms | 82.5 ms | 59.7 ms | 100.6 ms | 55.6 ms | 91.2 ms |
| `detail-history` | 98.8 ms | 129.7 ms | 107.4 ms | 124.3 ms | 106.2 ms | 145.2 ms |
| `history-progress` | 270.2 ms | 454.7 ms | 205.2 ms | 231.4 ms | 212.6 ms | 249.7 ms |
| `progress-workouts` | 38.8 ms | 73.8 ms | 34.7 ms | 67.2 ms | 36.1 ms | 54.2 ms |
| `workouts-home` | 29.9 ms | 61.0 ms | 34.0 ms | 67.6 ms | 31.9 ms | 61.4 ms |
| `navigation`, all 120 trials | 75.8 ms | 310.9 ms | 79.7 ms | 214.7 ms | 79.9 ms | 238.1 ms |

Navigation still FAILS the 150 ms limit. No trial failed, but Progress is still too slow:

- `c187217`: all 20 `history-progress` trials took more than 150 ms, from 162 ms to 268 ms. One `home-history` trial took more than 150 ms.
- `5378db9`: 18 of 20 `history-progress` trials took more than 150 ms, from 117 ms to 260 ms. One `detail-history` trial took more than 150 ms.

### What changed

| Change | Headless `history-progress`, median of the total |
| --- | --- |
| `main` at `1bb9cbd` | 177 ms to 180 ms |
| Each chart bar is one control that draws its value, bar, base line and date. It is one text element for a screen reader, with the date and the value as its name. | 153 ms |
| Each choice is a radio button with a theme that draws its round mark as one control, with static brushes | 134 ms |
| The records of the selected exercise come from one query of its sets, in place of a full read of each of its workouts | 131 ms |
| Later, on 2026-12-09: Progress shows the five newest exercise choices and a More button (#102). `main` before it was 126 ms to 128 ms | 109 ms |
| Progress reads a stored heart rate summary of each completed workout in place of its samples (#101). The store read went from about 32 ms to 7 ms | 84 ms to 87 ms |

The workstation is Linux x64, with the headless UI and 5 rounds for each run. The ranges of a run are about 20 ms wide.

### Where the time goes on the phone

A build of `c187217` with temporary timing marks split the 20 `history-progress` trials on the phone. The marks are not in the branch, and the build is not evidence of the limit.

| Stage | Median | Range |
| --- | --- | --- |
| Make the screen and its view | 12 ms | 7 ms to 48 ms |
| Read the display units | 7 ms | 4 ms to 46 ms |
| Read the 28 workouts of the period | 22 ms | 10 ms to 57 ms |
| Read and decode their heart rate samples, about 250 for each workout | 54 ms | 23 ms to 85 ms |
| Lay out the screen while the records read runs | 71 ms | 44 ms to 116 ms |

- The heart rate is the largest read. On the workstation, 90% of its time is the read and decode of the samples, and 10% is the calculation.
- The layout is the largest part on the phone. A run with text in place of the choices, no records and no heart rate gave a p95 of 129 ms. So the limit needs both a cheaper heart rate read and less layout.
- The owner decided on 2026-12-08 to ship these gains and keep issue #86 open. Each next step needs a decision. The options are a stored heart rate summary for each workout (a schema step), fewer exercise choice controls, or data kept in memory between visits.

