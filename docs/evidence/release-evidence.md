# Release evidence

This record gives the release evidence for issue #25, "Verify Android release evidence". It covers AC-036, AC-039, AC-059, AC-062 and AC-066 of the Kynex v0.6 specification in issue #5. The [evidence ledger](ledger.md) traces all 66 criteria. The decisions are in the [plan of issue #25](https://github.com/daniel-kindl/kynex/issues/25#issuecomment-7476711101).

- Date: 2026-12-07. Updated on 2026-12-10 with the owner decisions and the [screen matrix on the Pixel 9a](screen-matrix.md).
- Branch: `test/25-release-evidence`.
- Run by: the agent on the owner's workstation.
- Data: synthetic only. The PERF-001 data set comes from a fixed seed. No health data of a person is in a test, a log or this record.

The owner decided on 2026-12-07 to do the portable part first. The only connected phone, the SM-A146P on Android 15 (API 35), cannot install Kynex, because Kynex needs API 36. Later, PERF-001 ran on the Pixel 9a, the empty states ran on the SM-A146P, and the screen matrix ran on the Pixel 9a. The release stays blocked.

## Summary

| Check | Result |
| --- | --- |
| Evidence ledger for all 66 criteria, and its repository check | PASS. 41 PASS, 24 PORTABLE PASS, 1 NOT RUN. See the [evidence ledger](ledger.md). |
| PERF-001 data set: 1,000 workouts, 20,000 sets, 250,000 heart rate samples, fixed seed (AC-039) | PASS in the tests. |
| PERF-001 statistics: nearest-rank p95, each failed trial counted (AC-039) | PASS in the tests, in C# and in the summary script. |
| PERF-001 timing harness in the smoke build and `scripts/perf-001.sh` (AC-039) | PASS in the tests and the Android host build. The runs on the Pixel 9a are in the next rows. |
| PERF-001 on an Android 16 ARM64 device (AC-039) | NOT RUN. No Android 16 device was available. On the SM-A146P the script stopped with NOT RUN and changed nothing. The Pixel 9a run stands for it by the owner decision of 2026-12-10. |
| PERF-001 on the Pixel 9a, Android 17 (AC-039) | PASS by the owner decision of 2026-12-10. The first run (`6db2898`) FAILED. Set save PASS: p95 9.39 ms. Cold start: 25 valid trials, p95 715 ms, and 5 trials behind the lock screen. Navigation FAIL: History and Progress are too slow. Reconnect NOT RUN. After the History and Progress fix (`5fae9db`), navigation still FAILS: p95 311 ms, with Progress at a median of 270 ms. After the Progress view change (`5378db9`), it still FAILS: p95 238 ms, with Progress at a median of 213 ms. On build `a505d33` the navigation p95 passes, but the first open of Progress and of History after the launch is above 150 ms. On 2026-12-10 the owner decided that AC-039 passes. See [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md). |
| Release audit of the source: permissions, network clients, web hosts, log calls (AC-036) | PASS in the tests. |
| Release audit of the APK: permissions, debuggable flag (AC-036) | PASS on a local Release build. |
| Vulnerable packages (AC-038) | PASS. No project has a known vulnerable package. |
| Logcat and storage audit of a release build on a device (AC-036) | PARTIAL. PASS for a locally signed Release build on the Pixel 9a: the app log lines that the buffer kept, the crash buffer, the shared storage and the granted permissions. The network calls and a build with the production keys are NOT RUN. See [Other checks](screen-matrix.md#other-checks). |
| Screen and accessibility matrix on the reference device (AC-059, AC-062, AC-066) | PARTIAL. The matrix ran on the Pixel 9a. The update check failure showed text and no icon (issue #126). The fix gives the status an icon. The connected sensor state and loading placeholders are NOT RUN. See the [screen matrix](screen-matrix.md). |

## Devices

| Device | Android | Use |
| --- | --- | --- |
| Pixel 9a | 17 (API 37), ARM64 | The reference device for the earlier device checks. It holds the owner's own data, so a run uses only the smoke app and synthetic data. It ran PERF-001 on 2026-12-07. See [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md). |
| SM-A146P (MediaTek MT6833, 3.5 GB RAM) | 15 (API 35), ARM64 | Connected. It cannot install Kynex. |
| An Android 16 (API 36) device | none | Not available. The Pixel 9a stands for it by the owner decision of 2026-12-10. |

The specification names Android 16 as the platform of the device checks. On 2026-12-10 the owner decided that the Pixel 9a on Android 17 stands for the Android 16 reference device. A check that names Android 16 passes with a run on the Pixel 9a. A run on the SM-A146P on Android 15 does not stand for it.

## PERF-001

### What the run measures

| Operation | Trials | p95 limit | Start | End |
| --- | --- | --- | --- | --- |
| `cold-start` | 30 | 3,000 ms | `am start` after a force-stop | "Fully drawn" in logcat. The app reports it when Home has its data. |
| `setsave` | 100 | 200 ms | The change of a working set, with the command of the active workout | The store acknowledges the durable commit. |
| `navigation` | 120: 20 rounds of 6 transitions | 150 ms | The request for the screen | The screen has its data, and the UI thread finished its layout and render work. |
| `reconnect` | 30 | 5,000 ms | The disconnect callback of the app, or the check that finds a silent link | The capture issues the connect attempt. |

The six transitions go from Home to History, to the detail of a workout and back to History. Then they go to Progress, to Workouts and to Home. A trial that fails or does not end in 5 s (15 s for a cold start) is a failure. It stays in the count and ranks after each time. When a mode stops with an error or a timeout, the script writes an ABORTED line. Each trial that the mode did not report then counts as a failure, so the operation fails and is not NOT RUN. The nearest-rank p95 of an operation must be at or under its limit, with at least the trial count in the table.

The reconnect time starts when the app gets the disconnect callback. The time that Android takes to report a lost link is not in it. The log event is `HeartRateReconnectAttempt`. A retry after a failed attempt is not timed.

### How to run it

1. Connect an Android 16 or later ARM64 device with USB debugging on. Turn on airplane mode. For the reconnect, turn on Bluetooth only.
2. Let the device rest until it is cool, and connect it to power. Unlock it, and set the screen lock to a time longer than the run, for example 30 minutes. Android starts an app behind the lock screen, but the app does not draw. So the script checks the lock screen before the build, before and after each mode, and before each cold start. When the lock screen shows at a check, the script stops. It keeps no trial of the mode that ran then, and records no failure for it.
3. Run `scripts/perf-001.sh`. Add `--reconnect` when a standard heart rate sensor is ready. The script asks a person to make the sensor lose the link 30 times. To time only one operation, add `--only cold-start`, `--only setsave` or `--only navigation`. The other operations are then NOT RUN.
4. Read `summary.tsv` in the output folder. Keep the whole folder as the evidence.

The script installs the app as `dev.danielkindl.kynex.smoke`, so it never touches a real Kynex install. It removes the smoke app at the end, unless you give `--keep`. Do not give the smoke app the Health Connect permissions during a run. Then the synthetic workouts cannot go to Health Connect.

The script writes these files:

- `device.txt`: the device model, the SoC, the RAM and the Android build. Also airplane mode, Bluetooth, battery saver, the battery state and the thermal state. Also the .NET SDK, the Avalonia version, the commit and the APK hash.
- `samples.tsv`: each raw sample in milliseconds, or FAIL.
- `logcat-*.txt`: the raw logcat lines of each mode, with their timestamps.
- `meminfo.txt`: the memory baseline after the navigation run. It has no pass limit.
- `summary.tsv`: the trials, the failures, the median, the p95 and the result of each operation.

The exit status is 0 when each operation passed and 1 when an operation failed. It is 2 for a usage or build error or a locked device, and 3 when an operation is NOT RUN.

A battery baseline needs a 60-minute recording with the screen off. Record the battery level before and after, and the thermal state. The specification gives no pass number, so the record has no pass number.

### Run on the Pixel 9a

The first run on a device was on the Pixel 9a, on Android 17, on 2026-12-07. Set save passed. Navigation failed, because History and Progress are too slow with the PERF-001 data set. The cold start had 25 valid trials, at 640 ms to 728 ms. In the last 5 trials the phone showed its lock screen, so the app did not draw. Since that run, the script stops when the lock screen shows. A navigation run on 2026-12-08 came after the History and Progress fix. Each History step was near or under the limit, but Progress still took 162 ms to 540 ms. After the Progress view change for issue #86, Progress took 117 ms to 268 ms in two runs. See [PERF-001 on the Pixel 9a](perf-001-pixel-9a.md).

### Run on the SM-A146P

The script read the device and stopped before the build. It installed nothing.

```text
model=samsung SM-A146P
soc=Mediatek MT6833
release=15
sdk=35
abi=arm64-v8a
NOT RUN: PERF-001 needs Android 16 (API 36) or later on ARM64. This device has API 35 and ABI arm64-v8a.
```

Exit status: 3. Each operation in the summary is NOT RUN.

## Release audit

The tests in `tests/Kynex.App.Tests/Release/ReleaseAuditTests.cs` read the source on each CI run:

- The app asks for exactly 15 permissions. Each has a reason in the test. No permission is for location, and the Bluetooth scan has `neverForLocation`.
- Only the updater in `src/Kynex.Infrastructure/Updates` makes a network client.
- Each web address in the source is `https://github.com` or `https://api.github.com`.
- Only the Android logger and the smoke report write a log line. The smoke report writes only check outcomes and PERF-001 times.

A deliberate break of each rule made its test fail. The breaks were a location permission, a `new HttpClient` outside the updater, another web host and a `Console.WriteLine`.

`aapt2` read the Release APK of the Android host, version 0.1.0, built on 2026-12-07:

- It has the same 15 permissions. The one other permission, `dev.danielkindl.kynex.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`, comes from AndroidX and is limited to Kynex itself.
- The APK is not debuggable.
- The native code is `arm64-v8a` and `x86_64`.

`dotnet list package --vulnerable --include-transitive` found no vulnerable package in the eight projects of `Kynex.slnx` and in the Android host.

The log tests of each feature check that no event holds a health value. They are in the ledger row of AC-036. The audit of the logcat, the crash reports and the storage paths of a release build on a device is NOT RUN.

## Screens and accessibility

| Check | Result |
| --- | --- |
| Headless render of each screen and state, with the touch targets, the accessible names, the focus order and 200% text | PASS. `TargetAudit`, `FocusOrderTests`, `TextScaleTests` and the view tests in the [ledger](ledger.md). |
| Contrast of the color tokens | PASS. `TokenContrastTests`. |
| Status with text and an icon, never color only (AC-059) | PARTIAL. PASS in the headless tests. On the Pixel 9a, the Home status, the completed set, paused and the disconnected sensor PASS. The recovery card has text and actions, but no icon. The update check status has an icon since the fix of issue #126: the up-to-date status PASS on the Pixel 9a, and the failure state PASS in the headless tests. |
| Loading and empty states with a next action and no layout jump (AC-062) | PASS in the headless tests of the routine editor and the top-level screens. The empty states PASS on the SM-A146P, Android 15. See [Empty states on the SM-A146P](#empty-states-on-the-sm-a146p). On the Pixel 9a, the empty states PASS, and the routine name and backup password failures keep the typed data. Loading placeholders on a device are NOT RUN. |
| Device render at 320 dp, in landscape and at font scale 2.0, of the workout screens | PASS on the SM-A146P, Android 15, in an earlier issue. See [workout UI](workout-ui.md). The two-pane landscape layout of the active workout and the Inter typeface PASS on the SM-A146P, Android 15, with the minimum API lowered to 35. See [workout UI](workout-ui.md#two-panes-and-inter-on-the-sm-a146p). |
| Device render of each screen on the Pixel 9a, at the narrowest width and a wider width (AC-066) | PARTIAL. PASS at 320 dp, 485 dp and in landscape, and at font scale 2.0. The update failure state failed AC-059 before the fix of issue #126. The connected sensor state and the loading placeholders are NOT RUN. See the [screen matrix](screen-matrix.md). |
| TalkBack speech on a device | NOT RUN. The owner decided on 2026-12-09 not to run TalkBack device checks. |
| Reduced motion on a device | PASS on the Pixel 9a, with the three Android animation scales at 0. |

## Empty states on the SM-A146P

- Date: 2026-12-09. Run by: the agent, through `adb`. Nobody used the phone during the run.
- Device: Samsung SM-A146P, Android 15 (API 35), 384 dp wide. Animations were already off on the phone.
- App: a Release build of commit `a32e3c1` (`main`) with the app ID `dev.danielkindl.kynex.smoke`, built with `--no-incremental`. APK SHA-256 `55a19e5f5eeaef34e62a53d0e238f65437ec0cbeda4bc94f2fe58973a16fbf63`. Kynex needs API 36. For this run only, the agent set `SupportedOSPlatformVersion` to 35 and restored the project file after the build. `aapt2` showed the smoke app ID and minSdk 35.
- Data: a clean install with no data. No Health Connect permission. The agent uninstalled the app after the run and set the font scale back to 1.0.

| Screen | Font scale 1.0 | Font scale 2.0 |
| --- | --- | --- |
| Workouts with no routine | PASS. "You have no routines yet. Start a free workout. After you finish it, you can save it as a routine." with the buttons Start free workout and New routine. | PASS. The text wraps, and nothing is clipped. |
| Progress with no finished workout | PASS. "No finished workouts in this period. Finish a workout to see your progress." The next action is in the text. The page has no button that starts a workout. | PASS. The period choices wrap to two lines, and nothing is clipped. |
| History with no finished workout | PASS. "No finished workouts yet. Your workouts show here after you finish them." with the button Start free workout. | PASS. |

In the same run, Home opened scrolled past its title at each cold launch (issue #121). The fix was checked on the same phone with a smoke build of `1249567` (`fix/121-home-scroll`, minSdk 35 for this run only, APK SHA-256 `04cc5a8c55d61e481c116fb7032842ae48c58d6b6bb85cc3822f35c48821eb30`). In 3 of 3 cold launches, the title "Kynex" was at the top (`[45,109][1035,205]`) and Start free workout was below it. The app was uninstalled after the run.

At font scale 2.0 the label History of the navigation bar ends close to the right edge, but it is not clipped. This run does not cover loading placeholders or failure states on a device, and Android 15 does not stand for Android 16.

## NOT RUN

These checks need the Pixel 9a, a sensor or the owner:

1. PERF-001 with `scripts/perf-001.sh --reconnect` on the Pixel 9a, with a standard heart rate sensor. AC-039 passes without it by the owner decision of 2026-12-10, so this run is optional.
2. A 60-minute battery baseline with the screen off.
3. The network calls of a release build on the Pixel 9a (AC-036).
4. The log audit of a build with the production keys (AC-036).
5. The connected sensor state and the loading placeholders on the Pixel 9a (AC-062, AC-066).
6. The update failure state on a device (AC-059). Blocking the network of one app on the Pixel 9a needs a firewall setting for the whole phone. TalkBack is NOT RUN by the owner decision of 2026-12-09.
7. The open device checks of the other criteria. Each row of the [ledger](ledger.md) with PORTABLE PASS names its open check.
