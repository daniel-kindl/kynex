# PERF-001 on the SM-A146P

This record gives the PERF-001 runs on the reference device, the Galaxy A14 5G (SM-A146P) on Android 15 (API 35), on 2026-12-17, 2026-12-18 and 2026-12-26. Cold start and set save pass. Navigation is at the 150 ms limit: on `df1ce68` it passed 6 of 7 runs, with a p95 from 136 ms to 152 ms. `main` at `01291ef` failed each of its 6 runs. The reconnect is NOT RUN.

- Device: SM-A146P, Mediatek MT6833, 3.5 GiB RAM, build `AP3A.240905.015.A2`. Airplane mode off, Bluetooth off, battery saver off. On USB power at 79% or 80%, thermal status 0. The script warns when airplane mode is off.
- App: a Release build with the app ID `dev.danielkindl.kynex.smoke`, built by `scripts/perf-001.sh`. The real Kynex install and its data were not touched.
- Run by: the agent, through `adb`. Before each navigation run, the agent waited until the phone CPU was at least 87% idle. Before that rule, one run overlapped an app update from Google Play and was dropped.
- Data: the synthetic PERF-001 data set only. The smoke app was removed after each run.
- Raw files of 2026-12-17 and 2026-12-18: [`main` at `e498476`](perf-001-sm-a146p/main-e498476/) and [the branch at `73e0995`](perf-001-sm-a146p/branch-73e0995/), each with the device record, the samples and the summary.
- Raw files of 2026-12-26: [`main` at `01291ef`](perf-001-sm-a146p/main-01291ef/), [the branch at `607b054`](perf-001-sm-a146p/branch-607b054/), [the branch at `df1ce68`](perf-001-sm-a146p/branch-df1ce68/) and [the alternating runs](perf-001-sm-a146p/alternating-df1ce68/).

## Summary

| Operation | Commit | Trials | Failures | Median | p95 | Limit | Result |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `cold-start` | `e498476` | 30 | 0 | 1,245 ms | 1,287 ms | 3,000 ms | PASS |
| `setsave` | `e498476` | 100 | 0 | 3.59 ms | 9.35 ms | 200 ms | PASS |
| `navigation` | `e498476` | 100 | 0 | 123.81 ms | 213.37 ms | 150 ms | FAIL |
| `navigation` | `73e0995` | 100 | 0 | 80.48 ms | 158.22 ms | 150 ms | FAIL |
| `cold-start` | `df1ce68` | 30 | 0 | 1,235 ms | 1,285 ms | 3,000 ms | PASS |
| `setsave` | `df1ce68` | 100 | 0 | 2.89 ms | 6.18 ms | 200 ms | PASS |
| `navigation` | `df1ce68`, run 1 | 100 | 0 | 94.09 ms | 135.77 ms | 150 ms | PASS |
| `navigation` | `df1ce68`, run 2 | 100 | 0 | 97.45 ms | 144.09 ms | 150 ms | PASS |
| `navigation` | `df1ce68`, run 3 | 100 | 0 | 106.91 ms | 151.81 ms | 150 ms | FAIL |
| `reconnect` | none | 0 | 0 | none | none | 5,000 ms | NOT RUN. It needs a heart rate sensor. |

## Navigation on 2026-12-17 and 2026-12-18

The p95 covers all five steps. At most 5 of the 100 trials may be over 150 ms. On `main`, 42 trials were over: 20 Train to History, 20 back from the detail and 2 History to detail. On `73e0995`, 13 were over: 10 History to detail and 3 Train to History.

| Step | `e498476` median | `e498476` p95 | `73e0995` median | `73e0995` p95 |
| --- | --- | --- | --- | --- |
| `train-history` | 174.06 ms | 189.95 ms | 132.10 ms | 184.65 ms |
| `history-detail` | 123.81 ms | 151.22 ms | 148.70 ms | 170.01 ms |
| `detail-history` | 200.44 ms | 228.77 ms | 76.16 ms | 107.77 ms |
| `history-settings` | 43.40 ms | 68.39 ms | 52.51 ms | 77.67 ms |
| `settings-train` | 59.90 ms | 89.57 ms | 69.75 ms | 89.68 ms |

The branch formats History rows and date headings only when the list shows them. It keeps the rows when back from the detail finds no workout or zone change. It places a workout with a stored offset on its date without a zone lookup. The detail reads its three values at the same time.

The phone varies by about 15% from run to run. Four runs of this code gave a p95 of 139 ms (with timing logs), 162 ms, 155 ms and 158 ms. The steps that the change does not touch varied by the same amount.

What was left then, measured with timing logs on the phone:

- Train to History: the store read of the 1,000 workouts takes about 60 ms, and the layout about 45 ms.
- History to detail: the three reads take about 55 ms together. The layout and render of the detail take about 100 ms after the data arrives.

## Navigation on 2026-12-26

All navigation runs of the day on a committed build, in order. The three runs of `df1ce68` in the summary and the runs of `607b054` used `scripts/perf-001.sh`.

| Build | Runs | p95 | Result |
| --- | --- | --- | --- |
| `main` at `01291ef`, with the script | 1 | 177.3 ms | FAIL |
| `main` at `01291ef`, single run on the kept data set | 1 | 170.5 ms | FAIL |
| The branch at `607b054`, with the script | 2 | 150.5 and 159.5 ms | FAIL |
| The branch at `df1ce68`, with the script | 3 | 135.8, 144.1 and 151.8 ms | 2 PASS, 1 FAIL |
| `main` at `01291ef`, alternating | 4 | 177.4, 183.4, 171.0 and 159.7 ms | FAIL |
| The branch at `df1ce68`, alternating | 4 | 146.9, 143.3, 147.8 and 141.0 ms | PASS |

In the alternating runs the phone kept one data set, and the agent installed `main` and the branch in turn over the same smoke app. These two builds hold only the ARM64 code. The benchmark in the app is the same as in the script runs. The medians of the four runs, as a range:

| Step | `01291ef` | `df1ce68` |
| --- | --- | --- |
| `train-history` | 136 to 152 ms | 122 to 131 ms |
| `history-detail` | 146 to 168 ms | 118 to 131 ms |
| `detail-history` | 75 to 90 ms | 72 to 79 ms |
| `history-settings` | 84 to 95 ms | 84 to 96 ms |
| `settings-train` | 63 to 70 ms | 55 to 64 ms |

What changed on the branch:

- A screen starts its store read before the app builds its view.
- The History read counts the sets with one grouped statement and sorts in memory.
- History fills its calendar only when the calendar shows.
- The detail builds its name sheet and its delete question when they first show, and its short lists without item containers.
- The vertical scroll bar has no line buttons. Fluent shows them only under a mouse pointer.

`history-settings` is slower than on 2026-12-18, on `main` and on the branch alike. It stays under the limit.

## NOT RUN

1. `reconnect`. It needs a standard heart rate sensor and `--reconnect`.
2. A navigation run with airplane mode on.
