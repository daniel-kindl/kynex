# Release evidence

This record gives the release evidence that was collected for issue #25, "Verify Android release evidence", on 2026-12-07 to 2026-12-11. The [evidence ledger](ledger.md) traces the requirements of the current specification. Results of removed features are not kept here.

- Data: synthetic only. The PERF-001 data set comes from a fixed seed. No health data of a person is in a test, a log or this record.
- The reference device is now the Galaxy A14 5G (SM-A146P) on Android 15 (API 35). The runs of this record on the Pixel 9a, Android 17, are dated records of earlier builds.

## Summary

| Check | Result |
| --- | --- |
| PERF-001 data set: 1,000 workouts, 20,000 sets, 250,000 heart rate samples, fixed seed | PASS in the tests. |
| PERF-001 statistics: nearest-rank p95, each failed trial counted | PASS in the tests, in C# and in the summary script. |
| PERF-001 on the Pixel 9a, Android 17, on the build before the refocus | Set save PASS: p95 9.39 ms (`6db2898`). Cold start: 25 valid trials, p95 715 ms, and 5 trials behind the lock screen. Navigation PASS on `a505d33`. Reconnect NOT RUN. See [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md). |
| PERF-001 on the SM-A146P, Android 15 | Cold start PASS: p95 1,285 ms. Set save PASS: p95 6.18 ms. Navigation PASS in 6 of 7 runs: p95 from 136 ms to 152 ms, against the 150 ms limit. All on `df1ce68`. Reconnect NOT RUN. See [PERF-001 on the SM-A146P](perf-001-sm-a146p.md). |
| Release audit of the source: permissions, network clients, web hosts, log calls | PASS in the tests. |
| Release audit of the APK: permissions, debuggable flag | PASS on a local Release build before the refocus. NOT RUN on the current build. |
| Vulnerable packages | PASS. No project has a known vulnerable package. |
| Logcat and storage audit of a release build on a device | PARTIAL. PASS for a locally signed Release build on the Pixel 9a: the app log lines that the buffer kept, the crash buffer, the shared storage and the granted permissions. See [Other checks](screen-matrix.md#other-checks). |
| Screen and accessibility matrix on the Pixel 9a | PARTIAL. See the [screen matrix](screen-matrix.md). The connected sensor state and loading placeholders are NOT RUN. |

## PERF-001

### What the run measures

| Operation | Trials | p95 limit | Start | End |
| --- | --- | --- | --- | --- |
| `cold-start` | 30 | 3,000 ms | `am start` after a force-stop | "Fully drawn" in logcat. The app reports it when Train has its data. |
| `setsave` | 100 | 200 ms | The change of a working set, with the command of the active workout | The store acknowledges the durable commit. |
| `navigation` | 100: 20 rounds of 5 transitions | 150 ms | The request for the screen | The screen has its data, and the UI thread finished its layout and render work. |
| `reconnect` | 30 | 5,000 ms | The disconnect callback of the app, or the check that finds a silent link | The capture issues the connect attempt. |

The five transitions go from Train to History, to the detail of a workout and back to History. Then they go to Settings and to Train. A trial that fails or does not end in 5 s (15 s for a cold start) is a failure. It stays in the count and ranks after each time. When a mode stops with an error or a timeout, the script writes an ABORTED line. Each trial that the mode did not report then counts as a failure, so the operation fails and is not NOT RUN. The nearest-rank p95 of an operation must be at or under its limit, with at least the trial count in the table.

The reconnect time starts when the app gets the disconnect callback. The time that Android takes to report a lost link is not in it. The log event is `HeartRateReconnectAttempt`. A retry after a failed attempt is not timed.

### How to run it

1. Connect an Android device with USB debugging on. Turn on airplane mode. For the reconnect, turn on Bluetooth only.
2. Let the device rest until it is cool, and connect it to power. Unlock it, and set the screen lock to a time longer than the run, for example 30 minutes. Android starts an app behind the lock screen, but the app does not draw. So the script checks the lock screen before the build, before and after each mode, and before each cold start. When the lock screen shows at a check, the script stops. It keeps no trial of the mode that ran then, and records no failure for it.
3. Run `scripts/perf-001.sh`. Add `--reconnect` when a standard heart rate sensor is ready. The script asks a person to make the sensor lose the link 30 times. To time only one operation, add `--only cold-start`, `--only setsave` or `--only navigation`. The other operations are then NOT RUN.
4. Read `summary.tsv` in the output folder. Keep the whole folder as the evidence.

The script installs the app as `dev.danielkindl.kynex.smoke`, so it never touches a real Kynex install. It removes the smoke app at the end, unless you give `--keep`.

The script writes these files:

- `device.txt`: the device model, the SoC, the RAM and the Android build. Also airplane mode, Bluetooth, battery saver, the battery state and the thermal state. Also the .NET SDK, the Avalonia version, the commit and the APK hash.
- `samples.tsv`: each raw sample in milliseconds, or FAIL.
- `logcat-*.txt`: the raw logcat lines of each mode, with their timestamps.
- `meminfo.txt`: the memory baseline after the navigation run. It has no pass limit.
- `summary.tsv`: the trials, the failures, the median, the p95 and the result of each operation.

The exit status is 0 when each operation passed and 1 when an operation failed. It is 2 for a usage or build error or a locked device, and 3 when an operation is NOT RUN.

### Run on the SM-A146P

On 2026-12-07 the script read the device and stopped before the build. It installed nothing, because Kynex needed API 36 then.

```text
model=samsung SM-A146P
soc=Mediatek MT6833
release=15
sdk=35
abi=arm64-v8a
NOT RUN: PERF-001 needs Android 16 (API 36) or later on ARM64. This device has API 35 and ABI arm64-v8a.
```

Exit status: 3. Each operation in the summary is NOT RUN. Kynex now runs on API 35. The script limit has since moved to API 35.

## Release audit

The tests in `tests/Kynex.App.Tests/Release/ReleaseAuditTests.cs` read the source on each CI run:

- The app asks for exactly 7 permissions. Each has a reason in the test. No permission is for location, and the Bluetooth scan has `neverForLocation`. `INTERNET` and `REQUEST_INSTALL_PACKAGES` are for the updater only (R20 to R23).
- Only `UpdateHost.cs`, the composition of the updater, makes a network client.
- The only web address in the code is `https://api.github.com`, in `GitHubUpdateSource.cs`.
- Only the Android logger and the smoke report write a log line. The smoke report writes only check outcomes and PERF-001 times.

A deliberate break of each rule made its test fail.

`dotnet list package --vulnerable --include-transitive` found no vulnerable package in the projects of `Kynex.slnx` and in the Android host.

The log tests of each feature check that no event holds a health value. The audit of the logcat, the crash reports and the storage paths of a release build on a device is in the [screen matrix](screen-matrix.md#other-checks). It ran on the build before the refocus.

## Screens and accessibility

| Check | Result |
| --- | --- |
| Headless render of each screen and state, with the touch targets, the accessible names, the focus order and 200% text | PASS. `TargetAudit`, `FocusOrderTests` and the view tests. |
| Contrast of the color tokens | PASS. `TokenContrastTests`. |
| Loading and empty states with a next action and no layout jump | PASS in the headless tests of the routine editor and the top-level screens. The empty states PASS on the SM-A146P and on the Pixel 9a. Loading placeholders on a device are NOT RUN. |
| Device render at 320 dp, in landscape and at font scale 2.0, of the workout screens | PASS on the SM-A146P, Android 15, in earlier builds. See [workout UI](workout-ui.md). |
| Device render of each screen on the Pixel 9a, at the narrowest width and a wider width | PARTIAL. PASS at 320 dp, 485 dp and in landscape, and at font scale 2.0. The connected sensor state and the loading placeholders are NOT RUN. See the [screen matrix](screen-matrix.md). |
| TalkBack speech on a device | NOT RUN. The owner decided on 2026-12-09 not to run TalkBack device checks. |
| Reduced motion on a device | PASS on the Pixel 9a, with the three Android animation scales at 0. |

## Empty states on the SM-A146P

- Date: 2026-12-09. Run by: the agent, through `adb`. Nobody used the phone during the run.
- Device: Samsung SM-A146P, Android 15 (API 35), 384 dp wide. Animations were already off on the phone.
- App: a Release build of commit `a32e3c1` (`main`) with the app ID `dev.danielkindl.kynex.smoke`, built with `--no-incremental`. APK SHA-256 `55a19e5f5eeaef34e62a53d0e238f65437ec0cbeda4bc94f2fe58973a16fbf63`. Kynex needed API 36 then. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. `aapt2` showed the smoke app ID and minSdk 35.
- Data: a clean install with no data. The agent uninstalled the app after the run and set the font scale back to 1.0.

| Screen | Font scale 1.0 | Font scale 2.0 |
| --- | --- | --- |
| Workouts with no routine | PASS. "You have no routines yet. Start a free workout. After you finish it, you can save it as a routine." with the buttons Start free workout and New routine. | PASS. The text wraps, and nothing is clipped. |
| History with no finished workout | PASS. "No finished workouts yet. Your workouts show here after you finish them." with the button Start free workout. | PASS. |

In the same run, Home opened scrolled past its title at each cold launch (issue #121). The fix was checked on the same phone with a smoke build of `1249567` (`fix/121-home-scroll`, minSdk 35 for this run only, APK SHA-256 `04cc5a8c55d61e481c116fb7032842ae48c58d6b6bb85cc3822f35c48821eb30`). In 3 of 3 cold launches, the title "Kynex" was at the top (`[45,109][1035,205]`) and Start free workout was below it. The app was uninstalled after the run.

This run does not cover loading placeholders or failure states on a device.

## NOT RUN

1. A PERF-001 navigation PASS in each run on the SM-A146P. One of 7 runs missed the limit by 2 ms. See [PERF-001 on the SM-A146P](perf-001-sm-a146p.md).
2. PERF-001 with `scripts/perf-001.sh --reconnect`, with a standard heart rate sensor.
3. A 60-minute battery baseline with the screen off.
4. A capture of the network calls of a release build. The release audit tests limit the network client and its address to the updater.
5. The connected sensor state and the loading placeholders on a device.
6. The device checks that the [ledger](ledger.md) lists as NOT RUN for R1 to R24.
