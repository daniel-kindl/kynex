# PERF-001 on the Pixel 9a

This record gives the PERF-001 runs on a device, for AC-039 of issue #25. The first run measured each operation. [Later runs](#later-navigation-runs) measured navigation. The runs used the Pixel 9a on Android 17 (API 37). The specification names Android 16 for the device checks. On 2026-12-10 the owner decided that a result on Android 17 stands for Android 16, and that AC-039 passes. See [Owner decision of 2026-12-10](#owner-decision-of-2026-12-10).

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

## Later navigation runs

Five more runs on the Pixel 9a (`5fae9db`, `c187217`, `5378db9`, `803ce72`, `a505d33`) measured the fixes of History and of the Progress screen. The navigation p95 passed on `a505d33`. Kynex no longer has the Progress screen, so this page no longer keeps those runs. The benchmark now has five transitions: Train, History, the detail, History, Settings and Train. No run has measured them yet.

## Owner decision of 2026-12-09

The owner decided that navigation is fast enough for now and closed issue #86. The navigation p95 passes on build `a505d33`. AC-039 stayed NOT RUN on that date, because the Android 16 run was open.

## Owner decision of 2026-12-10

The owner decided that the Pixel 9a on Android 17 stands for the Android 16 reference device. The owner also decided that AC-039 passes with the PERF-001 results: set save and cold start on `6db2898`, and navigation on `a505d33`. The cold start failed in the script, because 5 trials stopped at the lock screen. The reconnect stays NOT RUN.
